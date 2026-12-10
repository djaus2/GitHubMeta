using System.Text.Json.Serialization;

namespace GitHubMetaLib;

public sealed class ReposConfig
{
    [JsonPropertyName("_comment")]
    public string Comment { get; init; } = "Used only on first app startup to seed repositories into the shared database; ignored after first run.";

    public List<RepoConfig> Repositories { get; init; } = new();
}

public sealed class RepoConfig
{
    public string Owner { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;

    public override string ToString() => $"{Owner}/{Name}";
}

public sealed record RepoOwner(long Id, string Login, bool Admin);

public sealed record TrafficDay(DateTime Date, int Count, int Uniques);

public sealed record DailyTrafficRow(
    DateTime Date,
    int Clones,
    int UniqueCloners,
    int Views,
    int UniqueViewers);

public sealed record TrafficTotals(
    int TotalClones,
    int TotalUniqueCloners,
    int TotalViews,
    int TotalUniqueViewers);

public sealed record RepositoryListItem(long Id, string Name);

public sealed record TrafficTrendPoint(
    string DateLabel,
    int Views,
    int Clones,
    int UniqueViewers,
    int UniqueCloners,
    int MaxViews,
    int MaxClones);

public sealed record TokenResolutionResult(string? Token, string Source)
{
    public bool HasToken => !string.IsNullOrWhiteSpace(Token);
}

public sealed record StartupInitializationResult(
    int InitialRepositoryCount,
    int SeededRepositoryCount,
    int FinalRepositoryCount,
    int StartupConfigRepositoryCount)
{
    public bool SeedAttempted => InitialRepositoryCount == 0;
}

public sealed record SyncFailure(string Repository, string Message);

public sealed record SyncBatchResult(
    int TotalRepositories,
    int SucceededRepositories,
    IReadOnlyList<SyncFailure> Failures)
{
    public bool Succeeded => Failures.Count == 0;
}

public sealed record RecentDataRefreshResult(
    bool SkippedDueToMissingToken,
    bool NoRepositoriesConfigured,
    bool UsedTodayOnly,
    SyncBatchResult? SyncResult);

public sealed record PublicVisitorDay(DateTime Date, int UniqueVisitors);

public sealed record PublicVisitorSummary(int UniqueVisitorDaysTotal, int UniqueIpCount);

public sealed record RefreshSchedule(bool Enabled, int IntervalHours, DateTime? LastRunUtc, string? LastResult)
{
    public const int DefaultIntervalHours = 24;
    public const int MinIntervalHours = 1;
    public const int MaxIntervalHours = 168;

    public DateTime? NextRunUtc => !Enabled ? null : LastRunUtc?.AddHours(IntervalHours) ?? DateTime.UtcNow;
}

public sealed record OwnerRefreshToken(string Login, string ProtectedToken, DateTime GrantedUtc);
