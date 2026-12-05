using System.IO;
using System.Windows.Input;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GitHubMetaLib;
using Microsoft.VisualBasic;

namespace GitHubMetaWPF;

public partial class MainWindow : Window
{
    private const int DefaultRangeDays = 14;
    private const long TotalsId = -1;
    private const double ChartRightPadding = 10;
    private const double ChartBottomPadding = 10;
    private readonly string _repoRoot;
    private readonly string _reposPath;
    private readonly TrafficDataService _service;
    private List<int> _currentViewSeries = new();
    private List<int> _currentCloneSeries = new();
    private List<DateTime> _currentDates = new();
    private List<HoverPoint> _leftHoverPoints = new();
    private List<HoverPoint> _rightHoverPoints = new();
    private ChartHoverUi? _leftHoverUi;
    private ChartHoverUi? _rightHoverUi;
    private int _currentMaxViews = 1;
    private int _currentMaxClones = 1;
    private int _currentRangeDays = DefaultRangeDays;
    private string _leftSeriesName = "Value";
    private string _rightSeriesName = "Value";
    private bool _isAdjustingDateRange;
    private bool _isBusy;

    private const double HoverSnapDistance = 12;
    private const double ClickSnapDistance = 18;

    private sealed record HoverPoint(Point Position, DateTime Date, int Value, string SeriesName);

    private sealed class ChartHoverUi
    {
        public required System.Windows.Shapes.Ellipse OuterRing { get; init; }
        public required System.Windows.Shapes.Ellipse InnerRing { get; init; }
        public required System.Windows.Shapes.Ellipse Dot { get; init; }
        public required Border Tooltip { get; init; }
        public required TextBlock TooltipText { get; init; }
    }

    public MainWindow()
    {
        InitializeComponent();

        var clonesModeRadio = GetClonesModeRadioButton();
        if (clonesModeRadio is not null)
        {
            clonesModeRadio.Checked += DashboardModeRadioButton_Checked;
        }

        var viewsModeRadio = GetViewsModeRadioButton();
        if (viewsModeRadio is not null)
        {
            viewsModeRadio.Checked += DashboardModeRadioButton_Checked;
        }

        var tableModeRadio = GetTableModeRadioButton();
        if (tableModeRadio is not null)
        {
            tableModeRadio.Checked += DashboardModeRadioButton_Checked;
        }

        var viewsHost = GetViewsChartHost();
        if (viewsHost is not null)
        {
            viewsHost.SizeChanged += ChartHost_SizeChanged;
        }

        var clonesHost = GetClonesChartHost();
        if (clonesHost is not null)
        {
            clonesHost.SizeChanged += ChartHost_SizeChanged;
        }

        var viewsPointsCanvas = GetViewsPointsCanvas();
        if (viewsPointsCanvas is not null)
        {
            viewsPointsCanvas.MouseMove += PointsCanvas_MouseMove;
            viewsPointsCanvas.MouseLeave += PointsCanvas_MouseLeave;
            viewsPointsCanvas.MouseLeftButtonDown += PointsCanvas_MouseLeftButtonDown;
        }

        var clonesPointsCanvas = GetClonesPointsCanvas();
        if (clonesPointsCanvas is not null)
        {
            clonesPointsCanvas.MouseMove += PointsCanvas_MouseMove;
            clonesPointsCanvas.MouseLeave += PointsCanvas_MouseLeave;
            clonesPointsCanvas.MouseLeftButtonDown += PointsCanvas_MouseLeftButtonDown;
        }

        _repoRoot = RepoEnvironment.ResolveRepoRoot();
        _reposPath = Path.Combine(_repoRoot, "startup_repos.json");
        _service = TrafficDataService.CreateForRepoRoot(_repoRoot);

        DbPathTextBox.Text = _service.DatabasePath;
        ReposPathTextBox.Text = _reposPath;
        TokenPasswordBox.Password = TrafficDataService.ResolveEnvironmentOrStoreToken().Token ?? string.Empty;
        GitHubUserTextBox.Text = SecureTokenStore.LoadUser() ?? string.Empty;

        var today = DateTime.Today;
        ToDatePicker.SelectedDate = today;
        FromDatePicker.SelectedDate = today.AddDays(-(DefaultRangeDays - 1));
        ApplyDisplayMode();

        Loaded += async (_, _) => await MainWindow_Loaded();
    }

    private async Task MainWindow_Loaded()
    {
        _ = RefreshGitHubUserAsync();
        await RunBusyOperationAsync(async () =>
        {
            var initResult = await _service.InitializeAsync(_reposPath);
            if (initResult.SeedAttempted)
            {
                StatusTextBlock.Text = initResult.StartupConfigRepositoryCount == 0
                    ? "No startup repositories found for first run."
                    : "Seeded repositories from startup_repos.json.";
            }

            await RefreshRepositoriesAsync();
            await EnsureRecentDataUpToDateAsync();
            await RefreshRepositoriesAsync();
            await LoadDataAsync();
        });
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

            var syncResult = await _service.SyncAllRepositoriesAsync(
                token,
                onSyncingRepository: repo => StatusTextBlock.Text = $"Syncing {repo.Owner}/{repo.Name}...");

            if (syncResult.TotalRepositories == 0)
            {
                StatusTextBlock.Text = "No repositories in database. Add one first.";
                return;
            }

            await RefreshRepositoriesAsync();
            await LoadDataAsync();

            StatusTextBlock.Text = syncResult.Succeeded
                ? "Sync completed."
                : $"Sync completed with {syncResult.Failures.Count} failure(s).";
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

        var items = repos.Select(r => new RepositoryListItem(r.Id, r.Name)).ToList();
        if (items.Count > 0)
        {
            items.Add(new RepositoryListItem(TotalsId, $"Totals ({items.Count} repositories)"));
        }

        RepositoryComboBox.ItemsSource = items;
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
            ClearDashboard();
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
            ClearDashboard();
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

        var (rows, totals) = repo.Id == TotalsId
            ? await LoadCombinedAsync(fromDate, toDate)
            : (await _service.GetDailyRowsAsync(repo.Id, fromDate, toDate), await _service.GetTotalsAsync(repo.Id, fromDate, toDate));

        DailyDataGrid.ItemsSource = rows;
        ApplyTotals(totals);
        ApplyDashboard(rows, totals, fromDate, toDate);
        StatusTextBlock.Text = $"Loaded {rows.Count} day(s) for {repo.Name}.";
    }

    private async Task<(IReadOnlyList<DailyTrafficRow> Rows, TrafficTotals Totals)> LoadCombinedAsync(DateTime fromDate, DateTime toDate)
    {
        var rows = new List<DailyTrafficRow>();
        var totals = new TrafficTotals(0, 0, 0, 0);
        foreach (var repo in ((IReadOnlyList<RepositoryListItem>)RepositoryComboBox.ItemsSource).Where(r => r.Id != TotalsId))
        {
            rows.AddRange(await _service.GetDailyRowsAsync(repo.Id, fromDate, toDate));
            var t = await _service.GetTotalsAsync(repo.Id, fromDate, toDate);
            totals = new TrafficTotals(
                totals.TotalClones + t.TotalClones,
                totals.TotalUniqueCloners + t.TotalUniqueCloners,
                totals.TotalViews + t.TotalViews,
                totals.TotalUniqueViewers + t.TotalUniqueViewers);
        }

        var combined = rows.GroupBy(r => r.Date.Date)
            .OrderBy(g => g.Key)
            .Select(g => new DailyTrafficRow(
                g.Key,
                g.Sum(r => r.Clones),
                g.Sum(r => r.UniqueCloners),
                g.Sum(r => r.Views),
                g.Sum(r => r.UniqueViewers)))
            .ToList();
        return (combined, totals);
    }

    private void ApplyTotals(TrafficTotals totals)
    {
        TotalClonesText.Text = totals.TotalClones.ToString("N0");
        TotalUniqueClonersText.Text = totals.TotalUniqueCloners.ToString("N0");
        TotalViewsText.Text = totals.TotalViews.ToString("N0");
        TotalUniqueViewersText.Text = totals.TotalUniqueViewers.ToString("N0");
    }

    private void ApplyDashboard(IReadOnlyList<DailyTrafficRow> rows, TrafficTotals totals, DateTime fromDate, DateTime toDate)
    {
        var rangeDays = (toDate.Date - fromDate.Date).Days + 1;
        _currentRangeDays = Math.Max(1, rangeDays);
        RangeLabelTextBlock.Text = $"Range: {fromDate:yyyy-MM-dd} to {toDate:yyyy-MM-dd} ({rangeDays} days)";

        if (rows.Count == 0)
        {
            RangeSummaryTextBlock.Text = "Summary: no traffic data in selected range.";
            TopDayTextBlock.Text = "Top day: -";
            _currentDates = new List<DateTime>();
            RenderTrendLines(new PointCollection(), new PointCollection());
            return;
        }

        var ordered = rows.OrderBy(r => r.Date).ToList();
        var activeDays = ordered.Count;
        _currentDates = ordered.Select(r => r.Date).ToList();

        if (IsClonesModeSelected())
        {
            LeftChartTitleTextBlock.Text = "Clones";
            RightChartTitleTextBlock.Text = "Unique Cloners";
            _leftSeriesName = "Clones";
            _rightSeriesName = "Unique Cloners";

            _currentViewSeries = ordered.Select(r => r.Clones).ToList();
            _currentCloneSeries = ordered.Select(r => r.UniqueCloners).ToList();
            _currentMaxViews = Math.Max(1, _currentViewSeries.Max());
            _currentMaxClones = Math.Max(1, _currentCloneSeries.Max());

            var avgClones = totals.TotalClones / (double)activeDays;
            var avgUniqueCloners = totals.TotalUniqueCloners / (double)activeDays;
            RangeSummaryTextBlock.Text =
                $"Summary: {activeDays} active day(s) • Avg Clones/Day {avgClones:N1} • Avg Unique Cloners/Day {avgUniqueCloners:N1}";

            var topDay = ordered.OrderByDescending(r => r.Clones).First();
            TopDayTextBlock.Text =
                $"Top day: {topDay.Date:yyyy-MM-dd} • Clones {topDay.Clones:N0} • Unique cloners {topDay.UniqueCloners:N0}";

            ViewsTrendLine.Stroke = new SolidColorBrush(Color.FromRgb(45, 164, 78));
            ClonesTrendLine.Stroke = new SolidColorBrush(Color.FromRgb(26, 127, 55));
        }
        else
        {
            LeftChartTitleTextBlock.Text = "Total Views";
            RightChartTitleTextBlock.Text = "Unique Visitors";
            _leftSeriesName = "Total Views";
            _rightSeriesName = "Unique Visitors";

            _currentViewSeries = ordered.Select(r => r.Views).ToList();
            _currentCloneSeries = ordered.Select(r => r.UniqueViewers).ToList();
            _currentMaxViews = Math.Max(1, _currentViewSeries.Max());
            _currentMaxClones = Math.Max(1, _currentCloneSeries.Max());

            var avgViews = totals.TotalViews / (double)activeDays;
            var avgUniqueViewers = totals.TotalUniqueViewers / (double)activeDays;
            RangeSummaryTextBlock.Text =
                $"Summary: {activeDays} active day(s) • Avg Views/Day {avgViews:N1} • Avg Unique Visitors/Day {avgUniqueViewers:N1}";

            var topDay = ordered.OrderByDescending(r => r.Views).First();
            TopDayTextBlock.Text =
                $"Top day: {topDay.Date:yyyy-MM-dd} • Views {topDay.Views:N0} • Unique visitors {topDay.UniqueViewers:N0}";

            ViewsTrendLine.Stroke = new SolidColorBrush(Color.FromRgb(31, 111, 235));
            ClonesTrendLine.Stroke = new SolidColorBrush(Color.FromRgb(99, 102, 241));
        }

        UpdateTrendLinesFromCurrentData();
    }

    private void ClearDashboard()
    {
        RangeLabelTextBlock.Text = "Range: -";
        RangeSummaryTextBlock.Text = "Summary: -";
        TopDayTextBlock.Text = "Top day: -";
        _currentViewSeries = new List<int>();
        _currentCloneSeries = new List<int>();
        _currentDates = new List<DateTime>();
        _currentMaxViews = 1;
        _currentMaxClones = 1;
        _currentRangeDays = DefaultRangeDays;
        _leftSeriesName = "Value";
        _rightSeriesName = "Value";
        RenderTrendLines(new PointCollection(), new PointCollection());
        RenderAxesAndTicks();
    }

    private void ChartHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_currentViewSeries.Count == 0 && _currentCloneSeries.Count == 0)
        {
            return;
        }

        UpdateTrendLinesFromCurrentData();
    }

    private void UpdateTrendLinesFromCurrentData()
    {
        var viewsHostWidth = Math.Max(1, ViewsChartHost.ActualWidth);
        var viewsHostHeight = Math.Max(1, ViewsChartHost.ActualHeight);
        var clonesHostWidth = Math.Max(1, ClonesChartHost.ActualWidth);
        var clonesHostHeight = Math.Max(1, ClonesChartHost.ActualHeight);

        var viewPoints = BuildLinePoints(
            _currentViewSeries,
            _currentMaxViews,
            chartWidth: viewsHostWidth,
            chartHeight: viewsHostHeight);

        var clonePoints = BuildLinePoints(
            _currentCloneSeries,
            _currentMaxClones,
            chartWidth: clonesHostWidth,
            chartHeight: clonesHostHeight);

        RenderTrendLines(viewPoints, clonePoints);
        RenderAxesAndTicks();
        RenderPointPopups(viewPoints, clonePoints);
    }

    private void RenderTrendLines(PointCollection viewPoints, PointCollection clonePoints)
    {
        // Clear first to force redraw in long-running sessions/hot-reload scenarios.
        ViewsTrendLine.Points = new PointCollection();
        ClonesTrendLine.Points = new PointCollection();

        ViewsTrendLine.Points = viewPoints;
        ClonesTrendLine.Points = clonePoints;

        ViewsTrendLine.InvalidateVisual();
        ClonesTrendLine.InvalidateVisual();

        var graphBorder = GetDashboardGraphBorder();
        graphBorder?.UpdateLayout();
    }

    private void RenderPointPopups(PointCollection leftPoints, PointCollection rightPoints)
    {
        var leftCanvas = GetViewsPointsCanvas();
        var rightCanvas = GetClonesPointsCanvas();
        if (leftCanvas is null || rightCanvas is null)
        {
            return;
        }

        leftCanvas.Children.Clear();
        rightCanvas.Children.Clear();

        _leftHoverPoints = RenderPointMarkers(leftCanvas, leftPoints, _currentViewSeries, _currentDates, _leftSeriesName, Colors.DodgerBlue);
        _rightHoverPoints = RenderPointMarkers(rightCanvas, rightPoints, _currentCloneSeries, _currentDates, _rightSeriesName, Colors.MediumSeaGreen);

        _leftHoverUi = CreateHoverUi(leftCanvas, Colors.DodgerBlue);
        _rightHoverUi = CreateHoverUi(rightCanvas, Colors.MediumSeaGreen);
    }

    private static List<HoverPoint> RenderPointMarkers(
        Canvas canvas,
        PointCollection points,
        IReadOnlyList<int> values,
        IReadOnlyList<DateTime> dates,
        string seriesName,
        Color markerColor)
    {
        var hoverPoints = new List<HoverPoint>();
        var count = Math.Min(points.Count, Math.Min(values.Count, dates.Count));
        for (var i = 0; i < count; i++)
        {
            var point = points[i];
            hoverPoints.Add(new HoverPoint(point, dates[i], values[i], seriesName));

            var marker = new System.Windows.Shapes.Ellipse
            {
                Width = 4,
                Height = 4,
                Fill = new SolidColorBrush(markerColor),
                Stroke = Brushes.White,
                StrokeThickness = 0.8,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(marker, point.X - 2);
            Canvas.SetTop(marker, point.Y - 2);
            canvas.Children.Add(marker);
        }

        return hoverPoints;
    }

    private static ChartHoverUi CreateHoverUi(Canvas canvas, Color color)
    {
        var outer = new System.Windows.Shapes.Ellipse
        {
            Width = 22,
            Height = 22,
            Fill = new SolidColorBrush(Color.FromArgb(70, color.R, color.G, color.B)),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };

        var inner = new System.Windows.Shapes.Ellipse
        {
            Width = 12,
            Height = 12,
            Fill = new SolidColorBrush(Color.FromArgb(130, color.R, color.G, color.B)),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };

        var dot = new System.Windows.Shapes.Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = new SolidColorBrush(color),
            Stroke = Brushes.White,
            StrokeThickness = 1,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };

        var tooltipText = new TextBlock
        {
            Foreground = Brushes.White,
            FontSize = 11
        };

        var tooltip = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(230, 20, 20, 20)),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8, 4, 8, 4),
            Child = tooltipText,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };

        Panel.SetZIndex(outer, 30);
        Panel.SetZIndex(inner, 31);
        Panel.SetZIndex(dot, 32);
        Panel.SetZIndex(tooltip, 40);

        canvas.Children.Add(outer);
        canvas.Children.Add(inner);
        canvas.Children.Add(dot);
        canvas.Children.Add(tooltip);

        return new ChartHoverUi
        {
            OuterRing = outer,
            InnerRing = inner,
            Dot = dot,
            Tooltip = tooltip,
            TooltipText = tooltipText
        };
    }

    private void PointsCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (sender is not Canvas canvas)
        {
            return;
        }

        var position = e.GetPosition(canvas);
        UpdateNearestPointHover(canvas, position, HoverSnapDistance);
    }

    private void PointsCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Canvas canvas)
        {
            return;
        }

        var position = e.GetPosition(canvas);
        var shown = UpdateNearestPointHover(canvas, position, ClickSnapDistance);
        if (shown)
        {
            e.Handled = true;
        }
    }

    private void PointsCanvas_MouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is not Canvas canvas)
        {
            return;
        }

        HideHoverUi(canvas);
    }

    private bool UpdateNearestPointHover(Canvas canvas, Point mouse, double snapDistance)
    {
        var (points, hoverUi) = ResolveCanvasHoverContext(canvas);
        if (points.Count == 0 || hoverUi is null)
        {
            return false;
        }

        HoverPoint? nearest = null;
        var nearestDistanceSquared = double.MaxValue;
        var thresholdSquared = snapDistance * snapDistance;

        foreach (var point in points)
        {
            var dx = point.Position.X - mouse.X;
            var dy = point.Position.Y - mouse.Y;
            var distanceSquared = (dx * dx) + (dy * dy);
            if (distanceSquared <= thresholdSquared && distanceSquared < nearestDistanceSquared)
            {
                nearest = point;
                nearestDistanceSquared = distanceSquared;
            }
        }

        if (nearest is null)
        {
            HideHoverUi(canvas);
            return false;
        }

        ShowHoverUi(canvas, hoverUi, nearest);
        return true;
    }

    private (IReadOnlyList<HoverPoint> Points, ChartHoverUi? Ui) ResolveCanvasHoverContext(Canvas canvas)
    {
        if (ReferenceEquals(canvas, GetViewsPointsCanvas()))
        {
            return (_leftHoverPoints, _leftHoverUi);
        }

        return (_rightHoverPoints, _rightHoverUi);
    }

    private static void ShowHoverUi(Canvas canvas, ChartHoverUi ui, HoverPoint point)
    {
        PositionEllipse(ui.OuterRing, point.Position, 22);
        PositionEllipse(ui.InnerRing, point.Position, 12);
        PositionEllipse(ui.Dot, point.Position, 6);

        ui.OuterRing.Visibility = Visibility.Visible;
        ui.InnerRing.Visibility = Visibility.Visible;
        ui.Dot.Visibility = Visibility.Visible;

        ui.TooltipText.Text = $"{point.Date:yyyy-MM-dd}\n{point.SeriesName}: {point.Value:N0}";
        ui.Tooltip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        var tooltipOffsetX = 12;
        var tooltipOffsetY = -8;
        var tooltipLeft = point.Position.X + tooltipOffsetX;
        var tooltipTop = point.Position.Y + tooltipOffsetY - ui.Tooltip.DesiredSize.Height;

        if (tooltipLeft + ui.Tooltip.DesiredSize.Width > canvas.ActualWidth)
        {
            tooltipLeft = point.Position.X - ui.Tooltip.DesiredSize.Width - 12;
        }

        if (tooltipTop < 0)
        {
            tooltipTop = point.Position.Y + 10;
        }

        Canvas.SetLeft(ui.Tooltip, Math.Max(0, tooltipLeft));
        Canvas.SetTop(ui.Tooltip, Math.Max(0, tooltipTop));
        ui.Tooltip.Visibility = Visibility.Visible;
    }

    private static void PositionEllipse(System.Windows.Shapes.Ellipse ellipse, Point center, double diameter)
    {
        Canvas.SetLeft(ellipse, center.X - (diameter / 2));
        Canvas.SetTop(ellipse, center.Y - (diameter / 2));
    }

    private void HideHoverUi(Canvas canvas)
    {
        var (_, ui) = ResolveCanvasHoverContext(canvas);
        if (ui is null)
        {
            return;
        }

        ui.OuterRing.Visibility = Visibility.Collapsed;
        ui.InnerRing.Visibility = Visibility.Collapsed;
        ui.Dot.Visibility = Visibility.Collapsed;
        ui.Tooltip.Visibility = Visibility.Collapsed;
    }

    private void RenderAxesAndTicks()
    {
        var viewsAxesCanvas = GetViewsAxesCanvas();
        var clonesAxesCanvas = GetClonesAxesCanvas();

        if (viewsAxesCanvas is null || clonesAxesCanvas is null)
        {
            return;
        }

        RenderChartAxes(
            axesCanvas: viewsAxesCanvas,
            chartWidth: Math.Max(1, ViewsChartHost.ActualWidth),
            chartHeight: Math.Max(1, ViewsChartHost.ActualHeight),
            maxValue: _currentMaxViews,
            rangeDays: _currentRangeDays);

        RenderChartAxes(
            axesCanvas: clonesAxesCanvas,
            chartWidth: Math.Max(1, ClonesChartHost.ActualWidth),
            chartHeight: Math.Max(1, ClonesChartHost.ActualHeight),
            maxValue: _currentMaxClones,
            rangeDays: _currentRangeDays);
    }

    private static void RenderChartAxes(Canvas axesCanvas, double chartWidth, double chartHeight, int maxValue, int rangeDays)
    {
        axesCanvas.Children.Clear();

        var usableWidth = Math.Max(1, chartWidth - ChartRightPadding);
        var usableHeight = Math.Max(1, chartHeight - ChartBottomPadding);

        axesCanvas.Width = chartWidth;
        axesCanvas.Height = chartHeight;

        var axisBrush = new SolidColorBrush(Color.FromRgb(200, 200, 200));
        var tickBrush = new SolidColorBrush(Color.FromRgb(150, 150, 150));
        var labelBrush = new SolidColorBrush(Color.FromRgb(90, 90, 90));

        // Main axes
        axesCanvas.Children.Add(new System.Windows.Shapes.Line
        {
            X1 = 0,
            Y1 = 0,
            X2 = 0,
            Y2 = usableHeight,
            Stroke = axisBrush,
            StrokeThickness = 1
        });
        axesCanvas.Children.Add(new System.Windows.Shapes.Line
        {
            X1 = 0,
            Y1 = usableHeight,
            X2 = usableWidth,
            Y2 = usableHeight,
            Stroke = axisBrush,
            StrokeThickness = 1
        });

        var yTickCount = GetTickCountByLength(usableHeight);
        var tickStep = GetVerticalTickStep(maxValue);
        var yAxisMax = Math.Max(tickStep, (int)Math.Ceiling(maxValue / (double)tickStep) * tickStep);

        for (var tickValue = tickStep; tickValue <= yAxisMax; tickValue += tickStep)
        {
            var ratio = tickValue / (double)yAxisMax;
            var y = usableHeight - (ratio * usableHeight);

            axesCanvas.Children.Add(new System.Windows.Shapes.Line
            {
                X1 = 0,
                Y1 = y,
                X2 = usableWidth,
                Y2 = y,
                Stroke = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)),
                StrokeThickness = 1
            });

            axesCanvas.Children.Add(new System.Windows.Shapes.Line
            {
                X1 = 0,
                Y1 = y,
                X2 = 5,
                Y2 = y,
                Stroke = tickBrush,
                StrokeThickness = 1
            });

            var label = new TextBlock
            {
                Text = tickValue.ToString("N0"),
                FontSize = 10,
                Foreground = labelBrush
            };
            Canvas.SetLeft(label, 8);
            Canvas.SetTop(label, y - 8);
            axesCanvas.Children.Add(label);
        }

        if (rangeDays <= 0)
        {
            return;
        }

        var xTickIntervalDays = GetHorizontalTickIntervalDays(rangeDays);
        var xDenominator = Math.Max(1, rangeDays - 1);

        // Start after origin so a 14-day range shows 13 ticks away from 0.
        for (var day = 1 + xTickIntervalDays; day <= rangeDays; day += xTickIntervalDays)
        {
            var xRatio = (day - 1) / (double)xDenominator;
            var x = xRatio * usableWidth;
            axesCanvas.Children.Add(new System.Windows.Shapes.Line
            {
                X1 = x,
                Y1 = usableHeight,
                X2 = x,
                Y2 = usableHeight - 5,
                Stroke = tickBrush,
                StrokeThickness = 1
            });
        }

        // Ensure final day is always ticked.
        if (rangeDays > 1 && (rangeDays - 1) % xTickIntervalDays != 0)
        {
            var x = usableWidth;
            axesCanvas.Children.Add(new System.Windows.Shapes.Line
            {
                X1 = x,
                Y1 = usableHeight,
                X2 = x,
                Y2 = usableHeight - 5,
                Stroke = tickBrush,
                StrokeThickness = 1
            });
        }
    }

    private static int GetVerticalTickStep(int maxValue)
    {
        if (maxValue <= 0)
        {
            return 1;
        }

        // User-defined scale progression:
        // <=10 -> 1, <=25 -> 5, <=50 -> 10, then repeat by powers of 10.
        var scale = 1;
        while (scale <= int.MaxValue / 10)
        {
            if (maxValue <= 10 * scale)
            {
                return 1 * scale;
            }

            if (maxValue <= 25 * scale)
            {
                return 5 * scale;
            }

            if (maxValue <= 50 * scale)
            {
                return 10 * scale;
            }

            scale *= 10;
        }

        return Math.Max(1, maxValue / 10);
    }

    private static int GetTickCountByLength(double length)
    {
        if (length >= 700)
        {
            return 10;
        }

        if (length >= 450)
        {
            return 8;
        }

        if (length >= 260)
        {
            return 6;
        }

        return 5;
    }

    private static int GetHorizontalTickIntervalDays(int rangeDays)
    {
        if (rangeDays <= 14)
        {
            return 1;
        }

        if (rangeDays <= 30)
        {
            return 5;
        }

        if (rangeDays <= 60)
        {
            return 7;
        }

        if (rangeDays <= 120)
        {
            return 14;
        }

        return 30;
    }

    private async void DashboardModeRadioButton_Checked(object sender, RoutedEventArgs e)
    {
        ApplyDisplayMode();

        if (IsLoaded && !_isBusy)
        {
            await LoadDataAsync();
        }
    }

    private void ApplyDisplayMode()
    {
        var graphBorder = GetDashboardGraphBorder();
        var dashboardRow = GetDashboardRowDefinition();
        var tableRow = GetTableRowDefinition();

        var showTable = IsTableModeSelected();
        if (graphBorder is not null)
        {
            graphBorder.Visibility = showTable ? Visibility.Collapsed : Visibility.Visible;
        }

        DailyDataGrid.Visibility = showTable ? Visibility.Visible : Visibility.Collapsed;

        if (dashboardRow is not null)
        {
            dashboardRow.Height = showTable
                ? new GridLength(0)
                : new GridLength(1, GridUnitType.Star);
        }

        if (tableRow is not null)
        {
            tableRow.Height = showTable
                ? new GridLength(1, GridUnitType.Star)
                : new GridLength(0);
        }
    }

    private bool IsTableModeSelected() => GetTableModeRadioButton()?.IsChecked == true;

    private bool IsClonesModeSelected() => GetClonesModeRadioButton()?.IsChecked != false;

    private RadioButton? GetClonesModeRadioButton() =>
        FindName("ClonesModeRadioButton") as RadioButton;

    private RadioButton? GetViewsModeRadioButton() =>
        FindName("ViewsModeRadioButton") as RadioButton;

    private RadioButton? GetTableModeRadioButton() =>
        FindName("TableModeRadioButton") as RadioButton;

    private Border? GetDashboardGraphBorder() =>
        FindName("DashboardGraphBorder") as Border;

    private Grid? GetViewsChartHost() =>
        FindName("ViewsChartHost") as Grid;

    private Grid? GetClonesChartHost() =>
        FindName("ClonesChartHost") as Grid;

    private Canvas? GetViewsAxesCanvas() =>
        FindName("ViewsAxesCanvas") as Canvas;

    private Canvas? GetClonesAxesCanvas() =>
        FindName("ClonesAxesCanvas") as Canvas;

    private Canvas? GetViewsPointsCanvas() =>
        FindName("ViewsPointsCanvas") as Canvas;

    private Canvas? GetClonesPointsCanvas() =>
        FindName("ClonesPointsCanvas") as Canvas;

    private RowDefinition? GetDashboardRowDefinition() =>
        FindName("DashboardRowDefinition") as RowDefinition;

    private RowDefinition? GetTableRowDefinition() =>
        FindName("TableRowDefinition") as RowDefinition;

    private static PointCollection BuildLinePoints(IReadOnlyList<int> values, int maxValue, double chartWidth, double chartHeight)
    {
        var points = new PointCollection();
        if (values.Count == 0)
        {
            return points;
        }

        var usableWidth = Math.Max(1, chartWidth - ChartRightPadding);
        var usableHeight = Math.Max(1, chartHeight - ChartBottomPadding);

        if (values.Count == 1)
        {
            var y = maxValue == 0
                ? usableHeight
                : usableHeight - (values[0] / (double)maxValue * usableHeight);
            points.Add(new Point(0, y));
            return points;
        }

        for (var i = 0; i < values.Count; i++)
        {
            // Standard orientation:
            // - X axis = date/time left-to-right
            // - Y axis = count bottom-to-top
            var x = i / (double)(values.Count - 1) * usableWidth;
            var y = maxValue == 0
                ? usableHeight
                : usableHeight - (values[i] / (double)maxValue * usableHeight);
            points.Add(new Point(x, y));
        }

        return points;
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
            var syncResult = await _service.SyncRepositoriesAsync(
                [new RepoConfig { Owner = owner, Name = name }],
                token,
                onSyncingRepository: repo => StatusTextBlock.Text = $"Scanning {repo.Owner}/{repo.Name}...");

            await RefreshRepositoriesAsync();
            await LoadDataAsync();

            StatusTextBlock.Text = syncResult.Succeeded
                ? $"Added and scanned {repoFullName}."
                : $"Added {repoFullName}, but scan failed: {syncResult.Failures[0].Repository}: {syncResult.Failures[0].Message}";
        });
    }

    private async Task EnsureRecentDataUpToDateAsync()
    {
        var refreshResult = await _service.EnsureRecentDataUpToDateAsync(
            TokenPasswordBox.Password,
            onSyncingRepository: (repo, todayOnly) =>
            {
                StatusTextBlock.Text = todayOnly
                    ? $"Refreshing today for {repo.Owner}/{repo.Name}..."
                    : $"Reloading all data for {repo.Owner}/{repo.Name}...";
            });

        if (refreshResult.SkippedDueToMissingToken)
        {
            StatusTextBlock.Text = "Token not set. Skipping startup refresh.";
            return;
        }

        if (refreshResult.NoRepositoriesConfigured || refreshResult.SyncResult is null)
        {
            return;
        }

        StatusTextBlock.Text = refreshResult.SyncResult.Succeeded
            ? refreshResult.UsedTodayOnly
                ? "Startup refresh completed (today only)."
                : "Startup refresh completed (full reload)."
            : $"Startup refresh completed with {refreshResult.SyncResult.Failures.Count} failure(s).";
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
        var clonesModeRadio = GetClonesModeRadioButton();
        if (clonesModeRadio is not null)
        {
            clonesModeRadio.IsEnabled = false;
        }

        var viewsModeRadio = GetViewsModeRadioButton();
        if (viewsModeRadio is not null)
        {
            viewsModeRadio.IsEnabled = false;
        }

        var tableModeRadio = GetTableModeRadioButton();
        if (tableModeRadio is not null)
        {
            tableModeRadio.IsEnabled = false;
        }
        RepositoryComboBox.IsEnabled = false;
        FromDatePicker.IsEnabled = false;
        ToDatePicker.IsEnabled = false;
        TokenPasswordBox.IsEnabled = false;
        LoadTokenButton.IsEnabled = false;
        SaveTokenButton.IsEnabled = false;
        DeleteTokenButton.IsEnabled = false;
        GitHubUserTextBox.IsEnabled = false;
        SaveUserButton.IsEnabled = false;
        DeleteUserButton.IsEnabled = false;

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
            var clonesModeRadioAfter = GetClonesModeRadioButton();
            if (clonesModeRadioAfter is not null)
            {
                clonesModeRadioAfter.IsEnabled = true;
            }

            var viewsModeRadioAfter = GetViewsModeRadioButton();
            if (viewsModeRadioAfter is not null)
            {
                viewsModeRadioAfter.IsEnabled = true;
            }

            var tableModeRadioAfter = GetTableModeRadioButton();
            if (tableModeRadioAfter is not null)
            {
                tableModeRadioAfter.IsEnabled = true;
            }
            RepositoryComboBox.IsEnabled = true;
            FromDatePicker.IsEnabled = true;
            ToDatePicker.IsEnabled = true;
            TokenPasswordBox.IsEnabled = true;
            LoadTokenButton.IsEnabled = true;
            SaveTokenButton.IsEnabled = true;
            DeleteTokenButton.IsEnabled = true;
            GitHubUserTextBox.IsEnabled = true;
            SaveUserButton.IsEnabled = true;
            DeleteUserButton.IsEnabled = true;
            _isBusy = false;
        }
    }

    private string? _lookedUpToken;
    private string? _patOwner;
    private string _patOwnerProblem = string.Empty;

    private void TokenPasswordBox_LostFocus(object sender, RoutedEventArgs e) => _ = RefreshGitHubUserAsync();

    private void GitHubUserTextBox_LostFocus(object sender, RoutedEventArgs e) => ShowPatOwnerMatch();

    private async Task RefreshGitHubUserAsync()
    {
        var token = TokenPasswordBox.Password.Trim();
        if (token == _lookedUpToken)
        {
            return;
        }

        _lookedUpToken = token;
        _patOwner = null;
        _patOwnerProblem = token.Length == 0 ? "(no token)" : "Checking PAT...";
        ShowPatOwnerMatch();
        if (token.Length == 0)
        {
            return;
        }

        string? owner = null;
        string problem;
        try
        {
            owner = await TrafficDataService.GetAuthenticatedUserLoginAsync(token);
            problem = owner is null ? "(PAT owner unknown)" : string.Empty;
        }
        catch (System.Net.Http.HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            problem = "(invalid token)";
        }
        catch (Exception)
        {
            problem = "(PAT lookup failed)";
        }

        if (token != _lookedUpToken)
        {
            return;
        }

        _patOwner = owner;
        _patOwnerProblem = problem;
        if (owner is not null && string.IsNullOrWhiteSpace(GitHubUserTextBox.Text))
        {
            GitHubUserTextBox.Text = owner;
        }

        ShowPatOwnerMatch();
    }

    private void ShowPatOwnerMatch()
    {
        if (_patOwner is null)
        {
            PatOwnerTextBlock.Text = _patOwnerProblem;
            PatOwnerTextBlock.Foreground = Brushes.Gray;
        }
        else if (string.Equals(GitHubUserTextBox.Text.Trim(), _patOwner, StringComparison.OrdinalIgnoreCase))
        {
            PatOwnerTextBlock.Text = "Matches PAT";
            PatOwnerTextBlock.Foreground = Brushes.Green;
        }
        else
        {
            PatOwnerTextBlock.Text = $"PAT belongs to {_patOwner}";
            PatOwnerTextBlock.Foreground = Brushes.OrangeRed;
        }
    }

    private void SaveUserButton_Click(object sender, RoutedEventArgs e)
    {
        var user = GitHubUserTextBox.Text.Trim();
        if (user.Length == 0)
        {
            StatusTextBlock.Text = "Enter a GitHub user to save.";
            return;
        }

        SecureTokenStore.SaveUser(user);
        StatusTextBlock.Text = "GitHub user saved to the encrypted store.";
        ShowPatOwnerMatch();
    }

    private void DeleteUserButton_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "Delete the saved GitHub user?", "Delete user", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        SecureTokenStore.DeleteUser();
        GitHubUserTextBox.Clear();
        StatusTextBlock.Text = "Saved GitHub user deleted.";
        ShowPatOwnerMatch();
    }

    private void LoadTokenButton_Click(object sender, RoutedEventArgs e)
    {
        var token = SecureTokenStore.LoadToken()?.Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            StatusTextBlock.Text = "No saved token in the encrypted store.";
            return;
        }

        TokenPasswordBox.Password = token;
        StatusTextBlock.Text = "Token loaded from the encrypted store.";
        _ = RefreshGitHubUserAsync();
    }

    private void SaveTokenButton_Click(object sender, RoutedEventArgs e)
    {
        var token = TokenPasswordBox.Password.Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            StatusTextBlock.Text = "Enter a token to save.";
            return;
        }

        SecureTokenStore.SaveToken(token);
        StatusTextBlock.Text = "Token saved to the encrypted store.";
        _ = RefreshGitHubUserAsync();
    }

    private void DeleteTokenButton_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "Delete the saved GitHub token?", "Delete token", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        SecureTokenStore.DeleteToken();
        TokenPasswordBox.Clear();
        _ = RefreshGitHubUserAsync();
        StatusTextBlock.Text = string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GITHUB_TOKEN"))
            ? "Saved token deleted."
            : "Saved token deleted. GITHUB_TOKEN is still set and will be used next start.";
    }

    private async void RemoveRepositoryMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (RepositoryComboBox.SelectedItem is not RepositoryListItem selected || selected.Id == TotalsId)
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
}