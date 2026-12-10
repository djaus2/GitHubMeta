using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace GitHubMetaLib;

public sealed class TrafficDataService
{
    private readonly string _dbPath;

    public string DatabasePath => _dbPath;

    public static TrafficDataService CreateForRepoRoot(string repoRoot)
    {
        return new TrafficDataService(RepoEnvironment.GetDatabasePath(repoRoot));
    }

    public TrafficDataService(string dbPath)
    {
        _dbPath = dbPath;
    }

    /// <summary>
    /// Token order for command-line hosts: <c>--token</c>/<c>-t</c> argument, then environment variable,
    /// then the encrypted <see cref="SecureTokenStore"/> (Windows). Argument/environment tokens are never persisted.
    /// </summary>
    public static TokenResolutionResult ResolveCommandLineToken(IReadOnlyList<string> args, string environmentVariableName = "GITHUB_TOKEN")
    {
        var argToken = GetTokenArgument(args);
        if (!string.IsNullOrWhiteSpace(argToken))
        {
            return new TokenResolutionResult(argToken, "CommandLine");
        }

        return ResolveEnvironmentOrStoreToken(environmentVariableName);
    }

    private static string? GetTokenArgument(IReadOnlyList<string> args)
    {
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (arg.StartsWith("--token=", StringComparison.OrdinalIgnoreCase))
            {
                return arg["--token=".Length..].Trim();
            }

            if ((string.Equals(arg, "--token", StringComparison.OrdinalIgnoreCase) || arg == "-t")
                && i + 1 < args.Count)
            {
                return args[i + 1].Trim();
            }
        }

        return null;
    }

    /// <summary>
    /// Token order for desktop/server hosts: environment variable, then the encrypted <see cref="SecureTokenStore"/> (Windows).
    /// Nothing is persisted; hosts save explicitly with <see cref="SecureTokenStore.SaveToken"/>.
    /// </summary>
    public static TokenResolutionResult ResolveEnvironmentOrStoreToken(string environmentVariableName = "GITHUB_TOKEN")
    {
        var envToken = Environment.GetEnvironmentVariable(environmentVariableName)?.Trim();
        if (!string.IsNullOrWhiteSpace(envToken))
        {
            return new TokenResolutionResult(envToken, "Environment");
        }

        var secureStoreToken = LoadTokenIfSupported()?.Trim();
        if (!string.IsNullOrWhiteSpace(secureStoreToken))
        {
            return new TokenResolutionResult(secureStoreToken, "SecureStore");
        }

        return new TokenResolutionResult(null, "None");
    }

    public async Task<StartupInitializationResult> InitializeAsync(string startupReposPath)
    {
        await EnsureSchemaAsync();

        var repositories = await GetRepositoryConfigsAsync();
        var initialRepositoryCount = repositories.Count;
        var seededRepositoryCount = 0;
        var startupConfigRepositoryCount = 0;

        if (initialRepositoryCount == 0)
        {
            var config = await ReposConfigLoader.LoadAsync(startupReposPath);
            startupConfigRepositoryCount = config.Repositories.Count;
            foreach (var repo in config.Repositories)
            {
                if (string.IsNullOrWhiteSpace(repo.Owner) || string.IsNullOrWhiteSpace(repo.Name))
                {
                    continue;
                }

                await AddOrGetRepositoryAsync(repo.Owner.Trim(), repo.Name.Trim());
                seededRepositoryCount++;
            }

            repositories = await GetRepositoryConfigsAsync();
        }

        return new StartupInitializationResult(
            initialRepositoryCount,
            seededRepositoryCount,
            repositories.Count,
            startupConfigRepositoryCount);
    }

    public async Task<SyncBatchResult> SyncAllRepositoriesAsync(
        string token,
        bool todayOnly = false,
        Action<RepoConfig>? onSyncingRepository = null)
    {
        var repositories = await GetRepositoryConfigsAsync();
        return await SyncRepositoriesAsync(repositories, token, todayOnly, onSyncingRepository);
    }

    public async Task<SyncBatchResult> SyncRepositoriesAsync(
        IReadOnlyList<RepoConfig> repositories,
        string token,
        bool todayOnly = false,
        Action<RepoConfig>? onSyncingRepository = null)
    {
        var failures = new List<SyncFailure>();
        var succeeded = 0;
        var normalizedToken = token?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(normalizedToken))
        {
            foreach (var repo in repositories)
            {
                failures.Add(new SyncFailure($"{repo.Owner}/{repo.Name}", "Token is required."));
            }

            return new SyncBatchResult(repositories.Count, 0, failures);
        }

        foreach (var repo in repositories)
        {
            try
            {
                onSyncingRepository?.Invoke(repo);
                await SyncRepositoryAsync(repo, normalizedToken, todayOnly);
                succeeded++;
            }
            catch (Exception ex)
            {
                failures.Add(new SyncFailure($"{repo.Owner}/{repo.Name}", ex.Message));
            }
        }

        return new SyncBatchResult(repositories.Count, succeeded, failures);
    }

    public async Task<RecentDataRefreshResult> EnsureRecentDataUpToDateAsync(
        string token,
        Action<RepoConfig, bool>? onSyncingRepository = null)
    {
        var normalizedToken = token?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedToken))
        {
            return new RecentDataRefreshResult(
                SkippedDueToMissingToken: true,
                NoRepositoriesConfigured: false,
                UsedTodayOnly: false,
                SyncResult: null);
        }

        var repositories = await GetRepositoryConfigsAsync();
        if (repositories.Count == 0)
        {
            return new RecentDataRefreshResult(
                SkippedDueToMissingToken: false,
                NoRepositoriesConfigured: true,
                UsedTodayOnly: false,
                SyncResult: null);
        }

        var today = DateTime.Today;
        var hasTodayForAllRepos = true;
        foreach (var repo in repositories)
        {
            if (!await HasTrafficForDateAsync(repo, today))
            {
                hasTodayForAllRepos = false;
                break;
            }
        }

        var syncResult = await SyncRepositoriesAsync(
            repositories,
            normalizedToken,
            todayOnly: hasTodayForAllRepos,
            onSyncingRepository: repo => onSyncingRepository?.Invoke(repo, hasTodayForAllRepos));

        return new RecentDataRefreshResult(
            SkippedDueToMissingToken: false,
            NoRepositoriesConfigured: false,
            UsedTodayOnly: hasTodayForAllRepos,
            SyncResult: syncResult);
    }

    private static string? LoadTokenIfSupported()
    {
        if (OperatingSystem.IsWindows())
        {
            return SecureTokenStore.LoadToken();
        }

        return null;
    }

    public async Task EnsureSchemaAsync()
    {
        await using var db = await OpenAsync();
        var sql = """
                  CREATE TABLE IF NOT EXISTS GitHubRepOwner (
                      Id INTEGER PRIMARY KEY AUTOINCREMENT,
                      Login TEXT NOT NULL COLLATE NOCASE,
                      Admin INTEGER NOT NULL DEFAULT 0,
                      UNIQUE(Login)
                  );

                  CREATE TABLE IF NOT EXISTS Repository (
                      Id INTEGER PRIMARY KEY AUTOINCREMENT,
                      Owner INTEGER NOT NULL,
                      ProjectName TEXT NOT NULL,
                      UNIQUE(Owner, ProjectName),
                      FOREIGN KEY (Owner) REFERENCES GitHubRepOwner(Id)
                  );

                  CREATE TABLE IF NOT EXISTS SyncRun (
                      Id INTEGER PRIMARY KEY AUTOINCREMENT,
                      Owner INTEGER NOT NULL,
                      StartedUtc TEXT NOT NULL,
                      CompletedUtc TEXT,
                      Status TEXT NOT NULL,
                      ErrorMessage TEXT,
                      FOREIGN KEY (Owner) REFERENCES GitHubRepOwner(Id)
                  );

                  CREATE TABLE IF NOT EXISTS ViewDay (
                      DayIndex INTEGER PRIMARY KEY AUTOINCREMENT,
                      [Date] TEXT NOT NULL,
                      UNIQUE([Date])
                  );

                  CREATE TABLE IF NOT EXISTS CloneDay (
                      RepositoryId INTEGER NOT NULL,
                      DayIndex INTEGER NOT NULL,
                      Clones INTEGER NOT NULL,
                      UniqueCloners INTEGER NOT NULL,
                      Views INTEGER NOT NULL,
                      UniqueViewers INTEGER NOT NULL,
                      SyncRunId INTEGER NOT NULL,
                      PRIMARY KEY (RepositoryId, DayIndex),
                      FOREIGN KEY (RepositoryId) REFERENCES Repository(Id) ON DELETE CASCADE,
                      FOREIGN KEY (DayIndex) REFERENCES ViewDay(DayIndex),
                      FOREIGN KEY (SyncRunId) REFERENCES SyncRun(Id)
                  );

                  CREATE TABLE IF NOT EXISTS PublicVisit (
                      VisitDate TEXT NOT NULL,
                      RemoteIp TEXT NOT NULL,
                      FirstSeenUtc TEXT NOT NULL,
                      LastPath TEXT,
                      PRIMARY KEY (VisitDate, RemoteIp)
                  );

                  CREATE TABLE IF NOT EXISTS AppSetting (
                      [Key] TEXT PRIMARY KEY,
                      Value TEXT NOT NULL
                  );

                  CREATE TABLE IF NOT EXISTS OwnerRefreshToken (
                      Owner INTEGER PRIMARY KEY,
                      ProtectedToken TEXT NOT NULL,
                      GrantedUtc TEXT NOT NULL,
                      FOREIGN KEY (Owner) REFERENCES GitHubRepOwner(Id) ON DELETE CASCADE
                  );
                  """;

        await using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();

        await MigrateOwnerTablesIfNeededAsync(db);
        await EnsureOwnerAdminAsync(db);
        await MigrateTrafficTablesIfNeededAsync(db);
        await MergeDuplicateRepositoriesAsync(db);
    }

    /// <summary>
    /// The owner record for <paramref name="login"/>, or null if that login is not in GitHubRepOwner.
    /// If there are no owners yet, the login is added as the first owner and so becomes the admin.
    /// </summary>
    public async Task<RepoOwner?> GetSignInOwnerAsync(string login)
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();

        await using (var countCmd = db.CreateCommand())
        {
            countCmd.CommandText = "SELECT COUNT(*) FROM GitHubRepOwner;";
            if (Convert.ToInt64(await countCmd.ExecuteScalarAsync()) == 0)
            {
                await UpsertOwnerAsync(db, login);
                await EnsureOwnerAdminAsync(db);
            }
        }

        await using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT Id, Login, Admin FROM GitHubRepOwner WHERE Login = $login;";
        cmd.Parameters.AddWithValue("$login", login);
        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync()
            ? new RepoOwner(reader.GetInt64(0), reader.GetString(1), reader.GetInt64(2) == 1)
            : null;
    }

    public async Task<IReadOnlyList<RepoOwner>> GetOwnersAsync()
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT Id, Login, Admin FROM GitHubRepOwner ORDER BY Id;";
        await using var reader = await cmd.ExecuteReaderAsync();
        var owners = new List<RepoOwner>();
        while (await reader.ReadAsync())
        {
            owners.Add(new RepoOwner(reader.GetInt64(0), reader.GetString(1), reader.GetInt64(2) == 1));
        }

        return owners;
    }

    public async Task<long> AddOwnerAsync(string login)
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();
        var id = await UpsertOwnerAsync(db, login.Trim());
        await EnsureOwnerAdminAsync(db);
        return id;
    }

    /// <summary>
    /// Removes a non-admin owner that has no repositories or sync runs. Returns false if it cannot be removed.
    /// </summary>
    public async Task<bool> RemoveOwnerAsync(long ownerId)
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
                          DELETE FROM OwnerRefreshToken
                          WHERE Owner = (SELECT Id FROM GitHubRepOwner WHERE Id = $id AND Admin = 0
                            AND NOT EXISTS (SELECT 1 FROM Repository WHERE Owner = $id)
                            AND NOT EXISTS (SELECT 1 FROM SyncRun WHERE Owner = $id));

                          DELETE FROM GitHubRepOwner
                          WHERE Id = $id AND Admin = 0
                            AND NOT EXISTS (SELECT 1 FROM Repository WHERE Owner = $id)
                            AND NOT EXISTS (SELECT 1 FROM SyncRun WHERE Owner = $id);
                          """;
        cmd.Parameters.AddWithValue("$id", ownerId);
        await cmd.ExecuteNonQueryAsync();

        await using var check = db.CreateCommand();
        check.CommandText = "SELECT NOT EXISTS (SELECT 1 FROM GitHubRepOwner WHERE Id = $id);";
        check.Parameters.AddWithValue("$id", ownerId);
        return Convert.ToInt32(await check.ExecuteScalarAsync()) == 1;
    }

    /// <summary>The periodic background refresh settings (off, every 24 hours, until set).</summary>
    public async Task<RefreshSchedule> GetRefreshScheduleAsync()
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT [Key], Value FROM AppSetting WHERE [Key] LIKE 'Refresh.%';";
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                values[reader.GetString(0)] = reader.GetString(1);
            }
        }

        return new RefreshSchedule(
            values.TryGetValue(RefreshEnabledKey, out var enabled) && enabled == "1",
            values.TryGetValue(RefreshIntervalKey, out var hours) && int.TryParse(hours, out var h) ? h : RefreshSchedule.DefaultIntervalHours,
            values.TryGetValue(RefreshLastRunKey, out var lastRun) && DateTime.TryParse(lastRun, null, DateTimeStyles.RoundtripKind, out var last) ? last : null,
            values.GetValueOrDefault(RefreshLastResultKey));
    }

    public async Task SetRefreshScheduleAsync(bool enabled, int intervalHours)
    {
        if (intervalHours is < RefreshSchedule.MinIntervalHours or > RefreshSchedule.MaxIntervalHours)
        {
            throw new ArgumentOutOfRangeException(nameof(intervalHours),
                $"Hours between refreshes must be {RefreshSchedule.MinIntervalHours} to {RefreshSchedule.MaxIntervalHours}.");
        }

        await SetSettingsAsync((RefreshEnabledKey, enabled ? "1" : "0"), (RefreshIntervalKey, intervalHours.ToString()));
    }

    public Task SetRefreshLastRunAsync(DateTime utc, string result) =>
        SetSettingsAsync((RefreshLastRunKey, utc.ToUniversalTime().ToString("O")), (RefreshLastResultKey, result));

    /// <summary>
    /// Saves an owner's consent for background refresh, with their GitHub token already encrypted by the host
    /// (this library never sees it in plain text). Replaces any earlier token for that owner.
    /// </summary>
    public async Task SaveOwnerRefreshTokenAsync(string login, string protectedToken)
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO OwnerRefreshToken (Owner, ProtectedToken, GrantedUtc)
                          SELECT Id, $token, $now FROM GitHubRepOwner WHERE Login = $login
                          ON CONFLICT(Owner) DO UPDATE SET ProtectedToken = excluded.ProtectedToken;
                          """;
        cmd.Parameters.AddWithValue("$login", login);
        cmd.Parameters.AddWithValue("$token", protectedToken);
        cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Withdraws an owner's background refresh consent and deletes their saved token.</summary>
    public async Task DeleteOwnerRefreshTokenAsync(string login)
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = "DELETE FROM OwnerRefreshToken WHERE Owner = (SELECT Id FROM GitHubRepOwner WHERE Login = $login);";
        cmd.Parameters.AddWithValue("$login", login);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Owners who allow background refresh, with their encrypted tokens.</summary>
    public async Task<IReadOnlyList<OwnerRefreshToken>> GetOwnerRefreshTokensAsync()
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();
        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
                          SELECT o.Login, t.ProtectedToken, t.GrantedUtc
                          FROM OwnerRefreshToken t
                          INNER JOIN GitHubRepOwner o ON o.Id = t.Owner
                          ORDER BY o.Id;
                          """;
        var tokens = new List<OwnerRefreshToken>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            tokens.Add(new OwnerRefreshToken(
                reader.GetString(0),
                reader.GetString(1),
                DateTime.Parse(reader.GetString(2), null, DateTimeStyles.RoundtripKind)));
        }

        return tokens;
    }

    private const string RefreshEnabledKey = "Refresh.Enabled";
    private const string RefreshIntervalKey = "Refresh.IntervalHours";
    private const string RefreshLastRunKey = "Refresh.LastRunUtc";
    private const string RefreshLastResultKey = "Refresh.LastResult";

    private async Task SetSettingsAsync(params (string Key, string Value)[] settings)
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();
        foreach (var (key, value) in settings)
        {
            await using var cmd = db.CreateCommand();
            cmd.CommandText = """
                              INSERT INTO AppSetting ([Key], Value) VALUES ($key, $value)
                              ON CONFLICT([Key]) DO UPDATE SET Value = excluded.Value;
                              """;
            cmd.Parameters.AddWithValue("$key", key);
            cmd.Parameters.AddWithValue("$value", value);
            await cmd.ExecuteNonQueryAsync();
        }
    }

    public async Task SyncRepositoryAsync(RepoConfig repo, string token, bool todayOnly = false)
    {
        await EnsureSchemaAsync();

        using var client = CreateGitHubClient(token);
        var views = await GetTrafficDaysAsync(client, repo.Owner, repo.Name, "views");
        var clones = await GetTrafficDaysAsync(client, repo.Owner, repo.Name, "clones");

        if (todayOnly)
        {
            views = FilterRecentDaysForIncrementalSync(views);
            clones = FilterRecentDaysForIncrementalSync(clones);
        }

        await using var db = await OpenAsync();
        var ownerId = await UpsertOwnerAsync(db, repo.Owner);
        var syncRunId = await CreateSyncRunAsync(db, ownerId, DateTime.UtcNow);

        try
        {
            var repositoryId = await UpsertRepositoryAsync(db, repo.Owner, repo.Name);
            await UpsertTrafficDaysAsync(db, repositoryId, syncRunId, views, clones);
            await CompleteSyncRunAsync(db, syncRunId, DateTime.UtcNow, "Succeeded", null);
        }
        catch (Exception ex)
        {
            await CompleteSyncRunAsync(db, syncRunId, DateTime.UtcNow, "Failed", ex.Message);
            throw;
        }
    }

    private static List<TrafficDay> FilterRecentDaysForIncrementalSync(List<TrafficDay> days)
    {
        if (days.Count == 0)
        {
            return days;
        }

        // Keep local today plus previous 2 days.
        // This avoids dropping needed rows when API includes a future UTC day (timezone skew).
        var localToday = DateTime.Today;
        var minDateToKeep = localToday.AddDays(-2);
        var maxDateToKeep = localToday;
        return days.Where(d => d.Date.Date >= minDateToKeep && d.Date.Date <= maxDateToKeep).ToList();
    }

    public async Task<bool> HasTrafficForDateAsync(RepoConfig repo, DateTime date)
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();

        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
                          SELECT EXISTS (
                              SELECT 1
                              FROM Repository r
                              INNER JOIN CloneDay c ON c.RepositoryId = r.Id
                              INNER JOIN ViewDay v ON v.DayIndex = c.DayIndex
                              INNER JOIN GitHubRepOwner o ON o.Id = r.Owner
                              WHERE o.Login = $owner
                                AND r.ProjectName = $name COLLATE NOCASE
                                AND date(v.[Date]) = date($date)
                          );
                          """;
        cmd.Parameters.AddWithValue("$owner", repo.Owner);
        cmd.Parameters.AddWithValue("$name", repo.Name);
        cmd.Parameters.AddWithValue("$date", date.Date.ToString("yyyy-MM-dd"));

        var result = await cmd.ExecuteScalarAsync();
        return Convert.ToInt32(result ?? 0) == 1;
    }

    public async Task<long> AddOrGetRepositoryAsync(string owner, string projectName)
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();
        return await UpsertRepositoryAsync(db, owner, projectName);
    }

    public async Task RemoveRepositoryAsync(long repositoryId)
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();

        await using var deleteRepo = db.CreateCommand();
        deleteRepo.CommandText = "DELETE FROM Repository WHERE Id = $repositoryId;";
        deleteRepo.Parameters.AddWithValue("$repositoryId", repositoryId);
        await deleteRepo.ExecuteNonQueryAsync();
    }

    public async Task LogPublicVisitAsync(DateTime utcNow, string remoteIp, string? path)
    {
        var normalizedIp = remoteIp?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedIp))
        {
            return;
        }

        if (normalizedIp.Length > 128)
        {
            normalizedIp = normalizedIp[..128];
        }

        var normalizedPath = string.IsNullOrWhiteSpace(path) ? null : path.Trim();
        if (normalizedPath is not null && normalizedPath.Length > 512)
        {
            normalizedPath = normalizedPath[..512];
        }

        await EnsureSchemaAsync();
        await using var db = await OpenAsync();

        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO PublicVisit (VisitDate, RemoteIp, FirstSeenUtc, LastPath)
                          VALUES ($visitDate, $remoteIp, $firstSeenUtc, $lastPath)
                          ON CONFLICT(VisitDate, RemoteIp) DO NOTHING;
                          """;
        cmd.Parameters.AddWithValue("$visitDate", utcNow.Date.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("$remoteIp", normalizedIp);
        cmd.Parameters.AddWithValue("$firstSeenUtc", utcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$lastPath", (object?)normalizedPath ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<PublicVisitorDay>> GetPublicVisitorDaysAsync(DateTime fromDate, DateTime toDate)
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();

        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
                          WITH RECURSIVE DateRange([Date]) AS (
                              SELECT date($fromDate)
                              UNION ALL
                              SELECT date([Date], '+1 day')
                              FROM DateRange
                              WHERE date([Date]) < date($toDate)
                          )
                          SELECT
                              d.[Date],
                              COALESCE(COUNT(v.RemoteIp), 0) AS UniqueVisitors
                          FROM DateRange d
                          LEFT JOIN PublicVisit v ON date(v.VisitDate) = date(d.[Date])
                          GROUP BY d.[Date]
                          ORDER BY date(d.[Date]) DESC;
                          """;
        cmd.Parameters.AddWithValue("$fromDate", fromDate.Date.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("$toDate", toDate.Date.ToString("yyyy-MM-dd"));

        var days = new List<PublicVisitorDay>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            days.Add(new PublicVisitorDay(
                DateTime.Parse(reader.GetString(0)),
                reader.GetInt32(1)));
        }

        return days;
    }

    public async Task<PublicVisitorSummary> GetPublicVisitorSummaryAsync(DateTime fromDate, DateTime toDate)
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();

        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
                          SELECT
                              COALESCE(COUNT(*), 0),
                              COALESCE(COUNT(DISTINCT RemoteIp), 0)
                          FROM PublicVisit
                          WHERE date(VisitDate) >= date($fromDate)
                            AND date(VisitDate) <= date($toDate);
                          """;
        cmd.Parameters.AddWithValue("$fromDate", fromDate.Date.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("$toDate", toDate.Date.ToString("yyyy-MM-dd"));

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return new PublicVisitorSummary(0, 0);
        }

        return new PublicVisitorSummary(reader.GetInt32(0), reader.GetInt32(1));
    }

    public async Task<IReadOnlyList<DailyTrafficRow>> GetDailyRowsAsync(long repositoryId, DateTime fromDate, DateTime toDate)
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();

        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
                          WITH RECURSIVE DateRange([Date]) AS (
                              SELECT date($fromDate)
                              UNION ALL
                              SELECT date([Date], '+1 day')
                              FROM DateRange
                              WHERE date([Date]) < date($toDate)
                          )
                          SELECT
                              d.[Date],
                              COALESCE(c.Clones, 0) AS Clones,
                              COALESCE(c.UniqueCloners, 0) AS UniqueCloners,
                              COALESCE(c.Views, 0) AS Views,
                              COALESCE(c.UniqueViewers, 0) AS UniqueViewers
                          FROM DateRange d
                          LEFT JOIN ViewDay v ON date(v.[Date]) = date(d.[Date])
                          LEFT JOIN CloneDay c ON c.DayIndex = v.DayIndex AND c.RepositoryId = $repositoryId
                          ORDER BY date(d.[Date]) DESC;
                          """;
        cmd.Parameters.AddWithValue("$repositoryId", repositoryId);
        cmd.Parameters.AddWithValue("$fromDate", fromDate.Date.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("$toDate", toDate.Date.ToString("yyyy-MM-dd"));

        var rows = new List<DailyTrafficRow>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new DailyTrafficRow(
                DateTime.Parse(reader.GetString(0)),
                reader.GetInt32(1),
                reader.GetInt32(2),
                reader.GetInt32(3),
                reader.GetInt32(4)));
        }

        return rows;
    }

    public async Task<TrafficTotals> GetTotalsAsync(long repositoryId, DateTime fromDate, DateTime toDate)
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();

        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
                          SELECT
                              COALESCE(SUM(c.Clones), 0),
                              COALESCE(SUM(c.UniqueCloners), 0),
                              COALESCE(SUM(c.Views), 0),
                              COALESCE(SUM(c.UniqueViewers), 0)
                          FROM CloneDay c
                          INNER JOIN ViewDay v ON v.DayIndex = c.DayIndex
                          WHERE c.RepositoryId = $repositoryId
                            AND date(v.[Date]) >= date($fromDate)
                            AND date(v.[Date]) <= date($toDate);
                          """;
        cmd.Parameters.AddWithValue("$repositoryId", repositoryId);
        cmd.Parameters.AddWithValue("$fromDate", fromDate.Date.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("$toDate", toDate.Date.ToString("yyyy-MM-dd"));

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return new TrafficTotals(0, 0, 0, 0);
        }

        return new TrafficTotals(
            reader.GetInt32(0),
            reader.GetInt32(1),
            reader.GetInt32(2),
            reader.GetInt32(3));
    }

    public async Task<IReadOnlyList<(long Id, string Name)>> GetRepositoriesAsync()
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();

        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
                          SELECT r.Id, o.Login || '/' || r.ProjectName AS Name
                          FROM Repository r
                          INNER JOIN GitHubRepOwner o ON o.Id = r.Owner
                          ORDER BY Name;
                          """;

        var list = new List<(long Id, string Name)>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add((reader.GetInt64(0), reader.GetString(1)));
        }

        return list;
    }

    public async Task<IReadOnlyList<RepoConfig>> GetRepositoryConfigsAsync()
    {
        await EnsureSchemaAsync();
        await using var db = await OpenAsync();

        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
                          SELECT o.Login, r.ProjectName
                          FROM Repository r
                          INNER JOIN GitHubRepOwner o ON o.Id = r.Owner
                          ORDER BY o.Login, r.ProjectName;
                          """;

        var list = new List<RepoConfig>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new RepoConfig
            {
                Owner = reader.GetString(0),
                Name = reader.GetString(1)
            });
        }

        return list;
    }

    private async Task<SqliteConnection> OpenAsync()
    {
        var dbDirectory = Path.GetDirectoryName(_dbPath);
        if (!string.IsNullOrWhiteSpace(dbDirectory))
        {
            Directory.CreateDirectory(dbDirectory);
        }

        var connectionString = new SqliteConnectionStringBuilder { DataSource = _dbPath }.ToString();
        var db = new SqliteConnection(connectionString);
        await db.OpenAsync();

        await using var pragma = db.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        await pragma.ExecuteNonQueryAsync();

        return db;
    }

    /// <summary>Returns the GitHub login that owns <paramref name="token"/>, or null if no token. Throws <see cref="HttpRequestException"/> on API errors (e.g. 401).</summary>
    public static async Task<string?> GetAuthenticatedUserLoginAsync(string token, CancellationToken cancellationToken = default)
    {
        var normalized = token?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return null;
        }

        using var client = CreateGitHubClient(normalized);
        using var response = await client.GetAsync("user", cancellationToken);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return doc.RootElement.TryGetProperty("login", out var login) ? login.GetString() : null;
    }

    private static HttpClient CreateGitHubClient(string token)
    {
        var client = new HttpClient { BaseAddress = new Uri("https://api.github.com/") };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("GitHubMetaTraffic/1.0");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        return client;
    }

    private static async Task<List<TrafficDay>> GetTrafficDaysAsync(HttpClient httpClient, string owner, string repo, string trafficKind)
    {
        using var response = await httpClient.GetAsync($"repos/{owner}/{repo}/traffic/{trafficKind}");
        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"GitHub API {response.StatusCode}: {body}");
        }

        using var doc = JsonDocument.Parse(body);
        var arrayName = trafficKind == "views" ? "views" : "clones";
        if (!doc.RootElement.TryGetProperty(arrayName, out var daysElement) || daysElement.ValueKind != JsonValueKind.Array)
        {
            return new List<TrafficDay>();
        }

        var result = new List<TrafficDay>();
        foreach (var item in daysElement.EnumerateArray())
        {
            var timestamp = item.GetProperty("timestamp").GetDateTime();
            var count = item.GetProperty("count").GetInt32();
            var uniques = item.GetProperty("uniques").GetInt32();
            result.Add(new TrafficDay(timestamp.Date, count, uniques));
        }

        return result;
    }

    private static async Task<long> CreateSyncRunAsync(SqliteConnection db, long ownerId, DateTime startedUtc)
    {
        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO SyncRun (Owner, StartedUtc, Status)
                          VALUES ($owner, $startedUtc, 'Running');
                          SELECT last_insert_rowid();
                          """;
        cmd.Parameters.AddWithValue("$owner", ownerId);
        cmd.Parameters.AddWithValue("$startedUtc", startedUtc.ToString("O"));
        var value = await cmd.ExecuteScalarAsync();
        return (long)(value ?? 0L);
    }

    private static async Task CompleteSyncRunAsync(SqliteConnection db, long syncRunId, DateTime completedUtc, string status, string? errorMessage)
    {
        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
                          UPDATE SyncRun
                          SET CompletedUtc = $completedUtc,
                              Status = $status,
                              ErrorMessage = $errorMessage
                          WHERE Id = $id;
                          """;
        cmd.Parameters.AddWithValue("$completedUtc", completedUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$status", status);
        cmd.Parameters.AddWithValue("$errorMessage", (object?)errorMessage ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$id", syncRunId);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<long> UpsertOwnerAsync(SqliteConnection db, string login)
    {
        await using var selectCmd = db.CreateCommand();
        selectCmd.CommandText = "SELECT Id FROM GitHubRepOwner WHERE Login = $login;";
        selectCmd.Parameters.AddWithValue("$login", login);
        if (await selectCmd.ExecuteScalarAsync() is { } existing)
        {
            return Convert.ToInt64(existing);
        }

        await using var insertCmd = db.CreateCommand();
        insertCmd.CommandText = """
                                INSERT INTO GitHubRepOwner (Login) VALUES ($login);
                                SELECT last_insert_rowid();
                                """;
        insertCmd.Parameters.AddWithValue("$login", login);
        return Convert.ToInt64(await insertCmd.ExecuteScalarAsync());
    }

    private static async Task<long> UpsertRepositoryAsync(SqliteConnection db, string owner, string projectName)
    {
        var ownerId = await UpsertOwnerAsync(db, owner);

        await using var insertCmd = db.CreateCommand();
        insertCmd.CommandText = """
                                INSERT INTO Repository (Owner, ProjectName)
                                SELECT $owner, $projectName
                                WHERE NOT EXISTS (
                                    SELECT 1 FROM Repository
                                    WHERE Owner = $owner AND ProjectName = $projectName COLLATE NOCASE);
                                """;
        insertCmd.Parameters.AddWithValue("$owner", ownerId);
        insertCmd.Parameters.AddWithValue("$projectName", projectName);
        await insertCmd.ExecuteNonQueryAsync();

        await using var selectCmd = db.CreateCommand();
        selectCmd.CommandText = "SELECT Id FROM Repository WHERE Owner = $owner AND ProjectName = $projectName COLLATE NOCASE;";
        selectCmd.Parameters.AddWithValue("$owner", ownerId);
        selectCmd.Parameters.AddWithValue("$projectName", projectName);
        var value = await selectCmd.ExecuteScalarAsync();
        return Convert.ToInt64(value);
    }

    private static async Task<long> UpsertViewDayAsync(SqliteConnection db, DateTime date)
    {
        await using var insertCmd = db.CreateCommand();
        insertCmd.CommandText = """
                                INSERT INTO ViewDay ([Date])
                                VALUES ($date)
                                ON CONFLICT([Date]) DO NOTHING;
                                """;
        insertCmd.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
        await insertCmd.ExecuteNonQueryAsync();

        await using var selectCmd = db.CreateCommand();
        selectCmd.CommandText = "SELECT DayIndex FROM ViewDay WHERE [Date] = $date;";
        selectCmd.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
        var value = await selectCmd.ExecuteScalarAsync();
        return Convert.ToInt64(value);
    }

    private static async Task UpsertTrafficDaysAsync(SqliteConnection db, long repositoryId, long syncRunId, IEnumerable<TrafficDay> viewDays, IEnumerable<TrafficDay> cloneDays)
    {
        var viewsByDate = viewDays.ToDictionary(d => d.Date, d => d);
        var clonesByDate = cloneDays.ToDictionary(d => d.Date, d => d);

        var allDates = viewsByDate.Keys.Union(clonesByDate.Keys).OrderBy(d => d).ToList();
        foreach (var date in allDates)
        {
            var dayIndex = await UpsertViewDayAsync(db, date);
            viewsByDate.TryGetValue(date, out var views);
            clonesByDate.TryGetValue(date, out var clones);

            await using var cmd = db.CreateCommand();
            cmd.CommandText = """
                              INSERT INTO CloneDay (RepositoryId, DayIndex, Clones, UniqueCloners, Views, UniqueViewers, SyncRunId)
                              VALUES ($repositoryId, $dayIndex, $clones, $uniqueCloners, $views, $uniqueViewers, $syncRunId)
                              ON CONFLICT(RepositoryId, DayIndex) DO UPDATE SET
                                  Clones = MAX(CloneDay.Clones, excluded.Clones),
                                  UniqueCloners = MAX(CloneDay.UniqueCloners, excluded.UniqueCloners),
                                  Views = MAX(CloneDay.Views, excluded.Views),
                                  UniqueViewers = MAX(CloneDay.UniqueViewers, excluded.UniqueViewers),
                                  SyncRunId = excluded.SyncRunId;
                              """;
            cmd.Parameters.AddWithValue("$repositoryId", repositoryId);
            cmd.Parameters.AddWithValue("$dayIndex", dayIndex);
            cmd.Parameters.AddWithValue("$clones", clones?.Count ?? 0);
            cmd.Parameters.AddWithValue("$uniqueCloners", clones?.Uniques ?? 0);
            cmd.Parameters.AddWithValue("$views", views?.Count ?? 0);
            cmd.Parameters.AddWithValue("$uniqueViewers", views?.Uniques ?? 0);
            cmd.Parameters.AddWithValue("$syncRunId", syncRunId);
            await cmd.ExecuteNonQueryAsync();
        }
    }

    /// <summary>
    /// One-off upgrade of pre-owner databases: Repository.[User] text becomes Repository.Owner (GitHubRepOwner.Id),
    /// and SyncRun gains Owner (from the repository it synced, else the first owner). Ids are preserved; a backup is written first.
    /// </summary>
    private async Task MigrateOwnerTablesIfNeededAsync(SqliteConnection db)
    {
        var repositoryColumns = await GetColumnNamesAsync(db, "Repository");
        if (!repositoryColumns.Contains("User"))
        {
            return;
        }

        await BackupDatabaseAsync(db, "pre-owner");

        await using (var fkOff = db.CreateCommand())
        {
            fkOff.CommandText = "PRAGMA foreign_keys = OFF;";
            await fkOff.ExecuteNonQueryAsync();
        }

        try
        {
            await using var tx = await db.BeginTransactionAsync();
            await using (var cmd = db.CreateCommand())
            {
                cmd.Transaction = (SqliteTransaction)tx;
                cmd.CommandText = """
                                  INSERT INTO GitHubRepOwner (Login)
                                  SELECT [User] FROM Repository WHERE true
                                  GROUP BY [User] COLLATE NOCASE ORDER BY MIN(Id)
                                  ON CONFLICT(Login) DO NOTHING;

                                  CREATE TABLE Repository_new (
                                      Id INTEGER PRIMARY KEY AUTOINCREMENT,
                                      Owner INTEGER NOT NULL,
                                      ProjectName TEXT NOT NULL,
                                      UNIQUE(Owner, ProjectName),
                                      FOREIGN KEY (Owner) REFERENCES GitHubRepOwner(Id)
                                  );
                                  INSERT INTO Repository_new (Id, Owner, ProjectName)
                                  SELECT r.Id, o.Id, r.ProjectName
                                  FROM Repository r
                                  INNER JOIN GitHubRepOwner o ON o.Login = r.[User];

                                  CREATE TABLE SyncRun_new (
                                      Id INTEGER PRIMARY KEY AUTOINCREMENT,
                                      Owner INTEGER NOT NULL,
                                      StartedUtc TEXT NOT NULL,
                                      CompletedUtc TEXT,
                                      Status TEXT NOT NULL,
                                      ErrorMessage TEXT,
                                      FOREIGN KEY (Owner) REFERENCES GitHubRepOwner(Id)
                                  );
                                  INSERT INTO SyncRun_new (Id, Owner, StartedUtc, CompletedUtc, Status, ErrorMessage)
                                  SELECT s.Id, x.Owner, s.StartedUtc, s.CompletedUtc, s.Status, s.ErrorMessage
                                  FROM SyncRun s
                                  INNER JOIN (
                                      SELECT s2.Id,
                                             COALESCE(
                                                 (SELECT r.Owner FROM CloneDay c
                                                  INNER JOIN Repository_new r ON r.Id = c.RepositoryId
                                                  WHERE c.SyncRunId = s2.Id LIMIT 1),
                                                 (SELECT MIN(Id) FROM GitHubRepOwner)) AS Owner
                                      FROM SyncRun s2
                                  ) x ON x.Id = s.Id
                                  WHERE x.Owner IS NOT NULL;

                                  DROP TABLE Repository;
                                  ALTER TABLE Repository_new RENAME TO Repository;
                                  DROP TABLE SyncRun;
                                  ALTER TABLE SyncRun_new RENAME TO SyncRun;
                                  """;
                await cmd.ExecuteNonQueryAsync();
            }

            await using (var check = db.CreateCommand())
            {
                check.Transaction = (SqliteTransaction)tx;
                check.CommandText = "PRAGMA foreign_key_check;";
                await using var reader = await check.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    throw new InvalidOperationException(
                        $"Owner migration failed foreign key check on table {reader.GetString(0)}; database left unchanged.");
                }
            }

            await tx.CommitAsync();
        }
        finally
        {
            await using var fkOn = db.CreateCommand();
            fkOn.CommandText = "PRAGMA foreign_keys = ON;";
            await fkOn.ExecuteNonQueryAsync();
        }
    }

    /// <summary>
    /// Adds GitHubRepOwner.Admin to older databases, then makes the first owner (lowest Id) the only admin.
    /// </summary>
    private static async Task EnsureOwnerAdminAsync(SqliteConnection db)
    {
        if (!(await GetColumnNamesAsync(db, "GitHubRepOwner")).Contains("Admin"))
        {
            await using var alter = db.CreateCommand();
            alter.CommandText = "ALTER TABLE GitHubRepOwner ADD COLUMN Admin INTEGER NOT NULL DEFAULT 0;";
            await alter.ExecuteNonQueryAsync();
        }

        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
                          UPDATE GitHubRepOwner
                          SET Admin = CASE WHEN Id = (SELECT MIN(Id) FROM GitHubRepOwner) THEN 1 ELSE 0 END
                          WHERE Admin <> CASE WHEN Id = (SELECT MIN(Id) FROM GitHubRepOwner) THEN 1 ELSE 0 END;
                          """;
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// A repository is tracked once per owner, whatever the case of its name (GitHub names are case-insensitive).
    /// Existing duplicates are merged into the lowest Id, keeping its traffic and adding days only the duplicate has;
    /// a backup is written first. A case-insensitive unique index then stops new duplicates.
    /// </summary>
    private async Task MergeDuplicateRepositoriesAsync(SqliteConnection db)
    {
        await using (var check = db.CreateCommand())
        {
            check.CommandText = "SELECT EXISTS (SELECT 1 FROM Repository GROUP BY Owner, lower(ProjectName) HAVING COUNT(*) > 1);";
            if (Convert.ToInt32(await check.ExecuteScalarAsync()) == 1)
            {
                await BackupDatabaseAsync(db, "pre-dedupe");
                await using var tx = await db.BeginTransactionAsync();
                await using var merge = db.CreateCommand();
                merge.Transaction = (SqliteTransaction)tx;
                merge.CommandText = """
                                    CREATE TEMP TABLE RepoMerge AS
                                    SELECT r.Id AS DuplicateId, k.KeepId
                                    FROM Repository r
                                    INNER JOIN (
                                        SELECT Owner, lower(ProjectName) AS Name, MIN(Id) AS KeepId
                                        FROM Repository GROUP BY Owner, lower(ProjectName)
                                    ) k ON k.Owner = r.Owner AND k.Name = lower(r.ProjectName)
                                    WHERE r.Id <> k.KeepId;

                                    INSERT OR IGNORE INTO CloneDay (RepositoryId, DayIndex, Clones, UniqueCloners, Views, UniqueViewers, SyncRunId)
                                    SELECT m.KeepId, c.DayIndex, c.Clones, c.UniqueCloners, c.Views, c.UniqueViewers, c.SyncRunId
                                    FROM CloneDay c INNER JOIN RepoMerge m ON m.DuplicateId = c.RepositoryId;

                                    DELETE FROM CloneDay WHERE RepositoryId IN (SELECT DuplicateId FROM RepoMerge);
                                    DELETE FROM Repository WHERE Id IN (SELECT DuplicateId FROM RepoMerge);
                                    DROP TABLE RepoMerge;
                                    """;
                await merge.ExecuteNonQueryAsync();
                await tx.CommitAsync();
            }
        }

        await using var index = db.CreateCommand();
        index.CommandText = "CREATE UNIQUE INDEX IF NOT EXISTS UX_Repository_Owner_ProjectName_NoCase ON Repository(Owner, ProjectName COLLATE NOCASE);";
        await index.ExecuteNonQueryAsync();
    }

    private async Task BackupDatabaseAsync(SqliteConnection db, string suffix)
    {
        var backupPath = $"{_dbPath}.{suffix}.{DateTime.Now:yyyyMMddHHmmss}.bak";
        await using var cmd = db.CreateCommand();
        cmd.CommandText = "VACUUM INTO $path;";
        cmd.Parameters.AddWithValue("$path", backupPath);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task MigrateTrafficTablesIfNeededAsync(SqliteConnection db)
    {
        var viewDayColumns = await GetColumnNamesAsync(db, "ViewDay");
        var cloneDayColumns = await GetColumnNamesAsync(db, "CloneDay");
        var hasRepositoryCascadeDelete = await HasRepositoryCascadeDeleteAsync(db);

        var requiresViewMigration = viewDayColumns.Contains("RepositoryId") ||
                                    viewDayColumns.Contains("Visitors") ||
                                    viewDayColumns.Contains("UniqueVisitors");

        var requiresCloneMigration = cloneDayColumns.Contains("Date") ||
                                     !cloneDayColumns.Contains("Views") ||
                                     !cloneDayColumns.Contains("UniqueViewers") ||
                                     !cloneDayColumns.Contains("DayIndex") ||
                                     !hasRepositoryCascadeDelete;

        if (!requiresViewMigration && !requiresCloneMigration)
        {
            return;
        }

        await using var cmd = db.CreateCommand();
        cmd.CommandText = """
                          DROP TABLE IF EXISTS CloneDay;
                          DROP TABLE IF EXISTS ViewDay;

                          CREATE TABLE ViewDay (
                              DayIndex INTEGER PRIMARY KEY AUTOINCREMENT,
                              [Date] TEXT NOT NULL,
                              UNIQUE([Date])
                          );

                          CREATE TABLE CloneDay (
                              RepositoryId INTEGER NOT NULL,
                              DayIndex INTEGER NOT NULL,
                              Clones INTEGER NOT NULL,
                              UniqueCloners INTEGER NOT NULL,
                              Views INTEGER NOT NULL,
                              UniqueViewers INTEGER NOT NULL,
                              SyncRunId INTEGER NOT NULL,
                              PRIMARY KEY (RepositoryId, DayIndex),
                              FOREIGN KEY (RepositoryId) REFERENCES Repository(Id) ON DELETE CASCADE,
                              FOREIGN KEY (DayIndex) REFERENCES ViewDay(DayIndex),
                              FOREIGN KEY (SyncRunId) REFERENCES SyncRun(Id)
                          );
                          """;
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<HashSet<string>> GetColumnNamesAsync(SqliteConnection db, string tableName)
    {
        await using var cmd = db.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info({tableName});";
        await using var reader = await cmd.ExecuteReaderAsync();

        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (await reader.ReadAsync())
        {
            columns.Add(reader.GetString(1));
        }

        return columns;
    }

    private static async Task<bool> HasRepositoryCascadeDeleteAsync(SqliteConnection db)
    {
        await using var cmd = db.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_key_list(CloneDay);";
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var referencedTable = reader.GetString(2);
            var fromColumn = reader.GetString(3);
            var onDelete = reader.GetString(6);

            if (string.Equals(referencedTable, "Repository", StringComparison.OrdinalIgnoreCase)
                && string.Equals(fromColumn, "RepositoryId", StringComparison.OrdinalIgnoreCase)
                && string.Equals(onDelete, "CASCADE", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
