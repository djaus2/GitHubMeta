using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualBasic;

namespace GitHubMetaWPF;

public partial class MainWindow : Window
{
    private const int DefaultRangeDays = 14;
    private readonly string _repoRoot;
    private readonly string _dbPath;
    private readonly string _reposPath;
    private readonly TrafficDataService _service;
    private bool _isAdjustingDateRange;
    private bool _isBusy;

    public MainWindow()
    {
        InitializeComponent();

        _repoRoot = ResolveRepoRoot();
        _dbPath = Path.Combine(_repoRoot, "github-traffics.db");
        _reposPath = Path.Combine(_repoRoot, "startup_repos.json");
        var isFirstRun = !File.Exists(_dbPath);
        _service = new TrafficDataService(_dbPath);

        DbPathTextBox.Text = _dbPath;
        ReposPathTextBox.Text = _reposPath;
        TokenPasswordBox.Password = TokenStore.LoadToken()
                                  ?? Environment.GetEnvironmentVariable("GITHUB_TOKEN")
                                  ?? string.Empty;

        var today = DateTime.Today;
        ToDatePicker.SelectedDate = today;
        FromDatePicker.SelectedDate = today.AddDays(-(DefaultRangeDays - 1));

        Loaded += async (_, _) => await MainWindow_Loaded(isFirstRun);
    }

    private async Task MainWindow_Loaded(bool isFirstRun)
    {
        await RunBusyOperationAsync(async () =>
        {
            await _service.EnsureSchemaAsync();
            if (isFirstRun)
            {
                await SeedRepositoriesFromStartupConfigAsync();
            }

            await RefreshRepositoriesAsync();
            await EnsureRecentDataUpToDateAsync();
            await RefreshRepositoriesAsync();
            await LoadDataAsync();
        });
    }

    private async Task SeedRepositoriesFromStartupConfigAsync()
    {
        var config = await ReposConfigLoader.LoadAsync(_reposPath);
        if (config.Repositories.Count == 0)
        {
            StatusTextBlock.Text = "No startup repositories found for first run.";
            return;
        }

        foreach (var repo in config.Repositories)
        {
            if (string.IsNullOrWhiteSpace(repo.Owner) || string.IsNullOrWhiteSpace(repo.Name))
            {
                continue;
            }

            await _service.AddOrGetRepositoryAsync(repo.Owner.Trim(), repo.Name.Trim());
        }

        StatusTextBlock.Text = "Seeded repositories from startup_repos.json.";
    }

    private async void SyncButton_Click(object sender, RoutedEventArgs e)
    {
        await RunBusyOperationAsync(async () =>
        {
            var token = TokenPasswordBox.Password.Trim();
            if (string.IsNullOrWhiteSpace(token))
            {
                StatusTextBlock.Text = "Token is required.";
                return;
            }

            TokenStore.SaveToken(token);

            var repositories = await _service.GetRepositoryConfigsAsync();
            if (repositories.Count == 0)
            {
                StatusTextBlock.Text = "No repositories in database. Add one first.";
                return;
            }

            var failures = await SyncRepositoriesAsync(repositories, token, "Syncing");

            await RefreshRepositoriesAsync();
            await LoadDataAsync();

            StatusTextBlock.Text = failures.Count == 0
                ? "Sync completed."
                : $"Sync completed with {failures.Count} failure(s).";
        });
    }

    private async void RefreshReposButton_Click(object sender, RoutedEventArgs e)
    {
        await RefreshRepositoriesAsync();
    }

    private async Task RefreshRepositoriesAsync()
    {
        var repos = await _service.GetRepositoriesAsync();
        var selectedId = RepositoryComboBox.SelectedValue as long?;

        RepositoryComboBox.ItemsSource = repos.Select(r => new RepositoryListItem(r.Id, r.Name)).ToList();
        if (RepositoryComboBox.Items.Count > 0)
        {
            var list = (IReadOnlyList<RepositoryListItem>)RepositoryComboBox.ItemsSource;
            var selected = selectedId.HasValue
                ? list.FirstOrDefault(x => x.Id == selectedId.Value)
                : list.First();

            RepositoryComboBox.SelectedItem = selected ?? list.First();
        }
        else
        {
            RepositoryComboBox.SelectedItem = null;
            DailyDataGrid.ItemsSource = null;
            ApplyTotals(new TrafficTotals(0, 0, 0, 0));
        }
    }

    private async void LoadDataButton_Click(object sender, RoutedEventArgs e)
    {
        await LoadDataAsync();
    }

    private async Task LoadDataAsync()
    {
        if (RepositoryComboBox.SelectedItem is not RepositoryListItem repo)
        {
            DailyDataGrid.ItemsSource = null;
            ApplyTotals(new TrafficTotals(0, 0, 0, 0));
            StatusTextBlock.Text = "No repository selected.";
            return;
        }

        var today = DateTime.Today;
        var fromDate = FromDatePicker.SelectedDate ?? today.AddDays(-(DefaultRangeDays - 1));
        var toDate = ToDatePicker.SelectedDate ?? today;
        if (fromDate > toDate)
        {
            fromDate = toDate;
            FromDatePicker.SelectedDate = fromDate;
        }

        var rows = await _service.GetDailyRowsAsync(repo.Id, fromDate, toDate);
        var totals = await _service.GetTotalsAsync(repo.Id, fromDate, toDate);

        DailyDataGrid.ItemsSource = rows;
        ApplyTotals(totals);
        StatusTextBlock.Text = $"Loaded {rows.Count} day(s) for {repo.Name}.";
    }

    private void ApplyTotals(TrafficTotals totals)
    {
        TotalClonesText.Text = totals.TotalClones.ToString("N0");
        TotalUniqueClonersText.Text = totals.TotalUniqueCloners.ToString("N0");
        TotalViewsText.Text = totals.TotalViews.ToString("N0");
        TotalUniqueViewersText.Text = totals.TotalUniqueViewers.ToString("N0");
    }

    private async void RepositoryComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBusy)
        {
            return;
        }

        await LoadDataAsync();
    }

    private async void DatePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBusy)
        {
            return;
        }

        if (_isAdjustingDateRange)
        {
            return;
        }

        EnforceDateRange(sender);

        StatusTextBlock.Text = "Applying date filter...";
        await LoadDataAsync();
    }

    private void EnforceDateRange(object sender)
    {
        var today = DateTime.Today;
        var from = FromDatePicker.SelectedDate ?? today.AddDays(-(DefaultRangeDays - 1));
        var to = ToDatePicker.SelectedDate ?? today;

        _isAdjustingDateRange = true;
        try
        {
            if (sender == FromDatePicker && from > to)
            {
                ToDatePicker.SelectedDate = from;
                to = from;
            }
            else if (sender == ToDatePicker && to < from)
            {
                FromDatePicker.SelectedDate = to;
                from = to;
            }

            FromDatePicker.SelectedDate ??= from;
            ToDatePicker.SelectedDate ??= to;
        }
        finally
        {
            _isAdjustingDateRange = false;
        }
    }

    private async void AddRepositoryMenuItem_Click(object sender, RoutedEventArgs e)
    {
        var owner = Interaction.InputBox("Repository owner/user:", "Add Repository", "djaus2").Trim();
        if (string.IsNullOrWhiteSpace(owner))
        {
            return;
        }

        var name = Interaction.InputBox("Repository name:", "Add Repository", "").Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var repoFullName = $"{owner}/{name}";
        var existingRepos = await _service.GetRepositoriesAsync();
        var exists = existingRepos.Any(r =>
            string.Equals(r.Name, repoFullName, StringComparison.OrdinalIgnoreCase));

        if (exists)
        {
            StatusTextBlock.Text = $"{repoFullName} is already in the database.";
            return;
        }

        await _service.AddOrGetRepositoryAsync(owner, name);
        await RefreshRepositoriesAsync();

        var list = (IReadOnlyList<RepositoryListItem>)RepositoryComboBox.ItemsSource;
        RepositoryComboBox.SelectedItem = list.FirstOrDefault(r =>
            string.Equals(r.Name, repoFullName, StringComparison.OrdinalIgnoreCase));

        var token = TokenPasswordBox.Password.Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            StatusTextBlock.Text = $"Added {repoFullName} to database. Enter token and click Sync to scan.";
            return;
        }

        await RunBusyOperationAsync(async () =>
        {
            var failures = await SyncRepositoriesAsync(
                [new RepoConfig { Owner = owner, Name = name }],
                token,
                "Scanning");

            await RefreshRepositoriesAsync();
            await LoadDataAsync();

            StatusTextBlock.Text = failures.Count == 0
                ? $"Added and scanned {repoFullName}."
                : $"Added {repoFullName}, but scan failed: {failures[0]}";
        });
    }

    private async Task EnsureRecentDataUpToDateAsync()
    {
        var token = TokenPasswordBox.Password.Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            StatusTextBlock.Text = "Token not set. Skipping startup refresh.";
            return;
        }

        TokenStore.SaveToken(token);
        var repositories = await _service.GetRepositoryConfigsAsync();
        if (repositories.Count == 0)
        {
            return;
        }

        var failures = await SyncRepositoriesAsync(repositories, token, "Checking latest 14 days for");
        StatusTextBlock.Text = failures.Count == 0
            ? "Startup refresh completed."
            : $"Startup refresh completed with {failures.Count} failure(s).";
    }

    private async Task<List<string>> SyncRepositoriesAsync(IReadOnlyList<RepoConfig> repositories, string token, string operationPrefix)
    {
        var failures = new List<string>();
        foreach (var repo in repositories)
        {
            try
            {
                StatusTextBlock.Text = $"{operationPrefix} {repo.Owner}/{repo.Name}...";
                await _service.SyncRepositoryAsync(repo, token);
            }
            catch (Exception ex)
            {
                failures.Add($"{repo.Owner}/{repo.Name}: {ex.Message}");
            }
        }

        return failures;
    }

    private async Task RunBusyOperationAsync(Func<Task> operation)
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;
        BusyProgressBar.Visibility = Visibility.Visible;
        SyncButton.IsEnabled = false;
        RefreshReposButton.IsEnabled = false;
        AddRepositoryButton.IsEnabled = false;
        RemoveRepositoryButton.IsEnabled = false;
        LoadDataButton.IsEnabled = false;
        RepositoryComboBox.IsEnabled = false;
        FromDatePicker.IsEnabled = false;
        ToDatePicker.IsEnabled = false;
        TokenPasswordBox.IsEnabled = false;

        try
        {
            await operation();
        }
        finally
        {
            BusyProgressBar.Visibility = Visibility.Collapsed;
            SyncButton.IsEnabled = true;
            RefreshReposButton.IsEnabled = true;
            AddRepositoryButton.IsEnabled = true;
            RemoveRepositoryButton.IsEnabled = true;
            LoadDataButton.IsEnabled = true;
            RepositoryComboBox.IsEnabled = true;
            FromDatePicker.IsEnabled = true;
            ToDatePicker.IsEnabled = true;
            TokenPasswordBox.IsEnabled = true;
            _isBusy = false;
        }
    }

    private async void RemoveRepositoryMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (RepositoryComboBox.SelectedItem is not RepositoryListItem selected)
        {
            StatusTextBlock.Text = "Select a repository first.";
            return;
        }
        var result = MessageBox.Show(
            $"Remove {selected.Name} from the database?",
            "Remove Repository",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        await _service.RemoveRepositoryAsync(selected.Id);
        await RefreshRepositoriesAsync();
        await LoadDataAsync();
        StatusTextBlock.Text = $"Removed {selected.Name} from database.";
    }

    private static string ResolveRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (Directory.Exists(Path.Combine(current.FullName, ".git")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        return Directory.GetCurrentDirectory();
    }
}