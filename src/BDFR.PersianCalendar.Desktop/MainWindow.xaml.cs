using BDFR.PersianCalendar.Core;
using BDFR.PersianCalendar.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.Storage.Pickers;
using System.Diagnostics;
using Microsoft.Win32;
using System.Runtime.CompilerServices;
using System.Globalization;

namespace BDFR.PersianCalendar.Desktop;

public sealed partial class MainWindow : Window
{
    private readonly ICalendarRepository _repository;
    private readonly PlannerService _planner;
    private readonly IOccasionSource _occasionSource;
    private readonly SpecialOccasionService _specialOccasions;
    private readonly PersianQuickAddParser _quickAdd = new();
    private readonly SettingsService _settingsService;
    private readonly ThemeService _themeService;
    private readonly PictureService _pictureService;
    private readonly WallpaperProviderService _wallpaperService = new();
    private readonly AppSettings _settings;
    private ThemeDefinition _theme;

    private readonly Image _backgroundImage = new();
    private readonly Border _backgroundWash = new();
    private readonly StackPanel _settingsPanel = new();
    private readonly CheckBox _seasonalBackgroundCheck = new();
    private readonly CheckBox _glassModeCheck = new();
    private readonly Slider _backgroundOpacitySlider = new();
    private readonly TextBlock _backgroundOpacityValue = new();
    private readonly ComboBox _fontFamilyCombo = new();
    private readonly NumberBox _fontSizeBox = new();
    private readonly ComboBox _fontWeightCombo = new();
    private readonly ComboBox _fontStyleCombo = new();
    private readonly TextBlock _fontPreview = new();
    private readonly ConditionalWeakTable<DependencyObject, TypographyBaseline> _typographyBaselines = new();
    private readonly TextBlock _backgroundPathText = new();
    private readonly StackPanel _pictureLibraryPanel = new();
    private readonly TextBlock _pictureLibrarySummary = new();
    private readonly StackPanel _accentSubmenuPanel = new();
    private readonly StackPanel _aboutUsPanel = new();

    private Grid? _rootSurface;
    private Border? _leftPanelSurface;
    private Border? _centerPanelSurface;
    private Border? _rightPanelSurface;
    private Border? _navigationRailSurface;
    private Grid? _workspaceLayoutGrid;
    private Grid? _desktopModuleHost;
    private Border? _desktopCalendarPage;
    private Border? _desktopModulePage;
    private Border? _desktopSelectedDayPanel;
    private Button? _compactCalendarDetailsButton;
    private Button? _compactCalendarBackButton;
    private bool _compactCalendarDetailsOpen;
    private string _activeDesktopModule = "تقویم";
    private ColumnDefinition? _navigationRailLeftColumn;
    private ColumnDefinition? _physicalLeftSidebarColumn;
    private ColumnDefinition? _centerWorkspaceColumn;
    private ColumnDefinition? _physicalRightSidebarColumn;
    private ColumnDefinition? _navigationRailRightColumn;
    private FrameworkElement? _occasionsSectionAnchor;
    private FrameworkElement? _eventsSectionAnchor;
    private FrameworkElement? _remindersSectionAnchor;
    private FrameworkElement? _activitySectionAnchor;
    private Border? _settingsSurface;
    private Border? _accentSubmenuSurface;
    private Border? _pictureLibrarySurface;
    private Border? _aboutUsSurface;

    private readonly TextBlock MonthTitle = new();
    private readonly TextBlock MonthLeftDecoration = new();
    private readonly TextBlock MonthRightDecoration = new();
    private readonly Grid CalendarGrid = new();
    private ScrollViewer? _calendarViewport;
    private Grid? _calendarViewportBody;
    private Grid? _calendarWeekdayGrid;
    private bool _responsiveCalendarSizingBusy;
    private readonly List<Border> _weekdayHeaderBorders = new();
    private readonly List<TextBlock> _weekdayHeaderLabels = new();
    private readonly TextBlock SelectedDateTitle = new();
    private readonly TextBlock GregorianDateText = new();
    private readonly TextBlock HijriDateText = new();
    private readonly StackPanel OccasionsPanel = new();
    private readonly StackPanel EventsPanel = new();
    private readonly StackPanel TasksPanel = new();
    private readonly StackPanel _dayMediaPanel = new();
    private readonly TextBox NoteBox = new();
    private readonly CheckBox NotePinnedCheck = new() { Content = "سنجاق‌کردن یادداشت" };
    private readonly TextBox EventTitleBox = new();
    private readonly TextBox EventTimeBox = new();
    private readonly TextBox ReminderMinutesBox = new();
    private readonly TextBox TaskTitleBox = new();
    private readonly TextBox TaskTimeBox = new();
    private readonly TextBox SpecialTitleBox = new();
    private readonly ComboBox SpecialCalendarBox = new();
    private readonly ComboBox SpecialMonthBox = new();
    private readonly TextBox SpecialDayBox = new();
    private readonly TextBox SpecialHourBox = new();
    private readonly TextBox SpecialMinuteBox = new();
    private readonly ComboBox SpecialReminderDaysBox = new();
    private readonly ComboBox SpecialRingColorBox = CreateOccasionRingPicker("gold");
    private readonly TextBox QuickAddBox = new();
    private readonly TextBlock StatusText = new();
    private readonly TextBlock SyncProgress = new();
    private readonly StackPanel ActivityPanel = new();
    private StackPanel? _inAppReminderHost;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _inAppReminderTimer;
    private readonly Dictionary<string, Border> _visibleReminderCards =
        new(StringComparer.Ordinal);
    private bool _inAppReminderPollRunning;

    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _seasonCarouselTimer;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _wallpaperRotationTimer;
    private bool _wallpaperRotationBusy;
    private int _seasonCarouselIndex;
    private string? _seasonCarouselSeasonKey;
    private bool _seasonCarouselBusy;

    private readonly Dictionary<PersianDate, StackPanel> _calendarOccasionPanels = new();
    private readonly Dictionary<PersianDate, TextBlock> _calendarDayNumberLabels = new();
    private readonly Dictionary<PersianDate, TextBlock> _calendarGregorianDayLabels = new();
    private readonly Dictionary<PersianDate, TextBlock> _calendarHijriDayLabels = new();
    private readonly Dictionary<PersianDate, TextBlock> _calendarPrimaryDayLabels = new();
    private readonly Dictionary<PersianDate, Border> _calendarMourningRibbons = new();
    private readonly Dictionary<PersianDate, Button> _calendarCellButtons = new();
    private readonly HashSet<PersianDate> _calendarHolidayDates = new();
    private readonly List<TextBlock> _calendarHolidayOccasionLabels = new();
    private readonly List<TextBlock> _selectedHolidayOccasionLabels = new();
    private readonly List<(Border Card, bool IsHoliday)> _selectedOccasionCards = new();
    private long _lastLiveColorPreviewTick;
    private readonly HashSet<int> _yearSyncInFlight = new();
    private readonly HashSet<int> _yearSyncedThisSession = new();

    private PersianDate _selected = PersianDate.Today();
    private int _year;
    private int _month;
    private int _paletteEditorMonth;
    private bool _postActivationInitializationStarted;
    private bool _safeShellMode = true;
    private int _settingsDiagnosticLevel = 4;
    private Grid? _safeCalendarGrid;
    private TextBlock? _safeMonthTitle;
    private TextBlock? _safeSelectedDateText;

    public MainWindow(
        ICalendarRepository repository,
        PlannerService planner,
        IOccasionSource occasionSource,
        SpecialOccasionService specialOccasions)
    {
        StartupDiagnostics.Log("MainWindow: building programmatic UI.");

        _repository = repository;
        _planner = planner;
        _occasionSource = occasionSource;
        _specialOccasions = specialOccasions;

        _settingsService = new SettingsService();
        _themeService = new ThemeService();
        _settings = _settingsService.Load();
        if (string.Equals(_settings.AppearanceMode, "theme", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(_settings.ThemeId, "bloom-pastel", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(_settings.BackgroundMode, "custom", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(_settings.BackgroundMode, "theme-default", StringComparison.OrdinalIgnoreCase))
        {
            _settings.BackgroundMode = "theme-default";
            _settings.WallpaperMode = "manual";
            _settings.CustomBackgroundPath = null;
        }
        NormalizeCalendarOrderSettings();
        _settingsService.Save(_settings);
        StartupDiagnostics.Log(
            $"Appearance settings: mode={_settings.AppearanceMode}; theme={_settings.ThemeId}; " +
            $"glass={_settings.GlassMode}; font={_settings.FontFamilyName}/{_settings.FontSize:0.##}; " +
            $"colorOverrides={_settings.ColorOverrides.Count}; backgroundMode={_settings.BackgroundMode}; " +
            $"backgroundOpacity={_settings.BackgroundOpacity:0.##}; " +
            $"calendarOrder={string.Join(">", GetCalendarOrderKeys())}.");

        if (_settings.GlassMode)
        {
            StartupDiagnostics.Log(
                "Glass Mode is enabled in saved settings; native Acrylic rendering is suppressed in this stability build.");
        }

        _year = _selected.Year;
        _month = _selected.Month;

        _theme = _themeService.ResolveAppearance(_settings, _month);
        _pictureService = new PictureService(_themeService);

        Title = "Zurvan | زروان";

        try
        {
            var appIcon = Path.Combine(AppContext.BaseDirectory, "Assets", "zurvan.ico");
            if (File.Exists(appIcon))
                AppWindow.SetIcon(appIcon);
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Zurvan app icon could not be applied to title bar: {ex.Message}");
        }

        try
        {
            _safeShellMode = false;
            _settingsDiagnosticLevel = 4;
            StartupDiagnostics.MarkPhase("startup-full-ui-build-start");
            Content = BuildRoot();
            ApplyUserFont(Content);
            BuildCalendar();
            _ = RefreshLicensePolicyAsync();
            _ = Task.Run(ClaimAppOpenXpSafelyAsync);
            _licenseRefreshTimer = DispatcherQueue.CreateTimer();
            _licenseRefreshTimer.Interval = TimeSpan.FromMinutes(10);
            _licenseRefreshTimer.Tick += (_, _) => _ = RefreshLicensePolicyAsync();
            _licenseRefreshTimer.Start();
            ApplyCornerRadiusLive(Content);
            StartupDiagnostics.MarkPhase("startup-full-ui-build-complete");
            StartupDiagnostics.Log("MainWindow: stable full UI selected as startup interface.");
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Full UI construction failed; safe shell fallback used: {ex}");
            _safeShellMode = true;
            Content = BuildStartupSafeShell();
        }

        Activated += (_, _) =>
        {
            StartupDiagnostics.Log("MainWindow Activated event fired.");
            CrashDiagnostics.Record("WINDOW_ACTIVATED_EVENT");
            CountForegroundVisit();
        };
        Closed += (_, _) =>
        {
            _licenseRefreshTimer?.Stop();
            _inAppReminderTimer?.Stop();
            _seasonCarouselTimer?.Stop();
            _wallpaperRotationTimer?.Stop();
            StartupDiagnostics.Log("MainWindow Closed event fired.");
            CrashDiagnostics.CloseCleanly();
        };
        AppWindow.Changed += (_, e) =>
        {
            if (e.DidVisibilityChange)
                StartupDiagnostics.Log($"MainWindow visibility changed: {AppWindow.IsVisible}");
        };

        try
        {
            AppWindow.Resize(new SizeInt32(1280, 820));
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Window resize skipped: {ex.Message}");
        }

        StartupDiagnostics.MarkPhase(
            _safeShellMode ? "startup-safe-shell-built" : "startup-stable-full-ui-ready");
        StartupDiagnostics.Log(
            _safeShellMode
                ? "MainWindow: safe shell UI ready."
                : "MainWindow: stable full UI ready.");
        StartupDiagnostics.Log("MainWindow: programmatic UI ready.");
    }

    public void StartPostActivationInitialization()
    {
        if (_safeShellMode)
        {
            StartupDiagnostics.MarkPhase("startup-safe-shell-active");
            StartupDiagnostics.Log("Post-activation advanced initialization skipped because safe shell is active.");
            return;
        }

        if (_postActivationInitializationStarted)
        {
            StartupDiagnostics.Log("Post-activation UI initialization request ignored; already started.");
            return;
        }

        _postActivationInitializationStarted = true;
        StartupDiagnostics.Log("Post-activation UI initialization enqueue requested.");

        var queued = DispatcherQueue.TryEnqueue(() =>
        {
            StartupDiagnostics.Log("Post-activation UI initialization dispatcher callback entered.");
            _ = RunPostActivationInitializationAsync();
        });

        StartupDiagnostics.Log($"Post-activation UI initialization enqueue result: {queued}.");

        if (!queued)
        {
            StartupDiagnostics.Log("Post-activation UI initialization enqueue failed; starting directly on current UI context.");
            _ = RunPostActivationInitializationAsync();
        }
    }

    private async Task RunPostActivationInitializationAsync()
    {
        StartupDiagnostics.Log("Post-activation UI initialization started.");

        try
        {
            StartupDiagnostics.Log("Post-activation: selected-day load starting.");
            await LoadSelectedDayAsync();
            StartupDiagnostics.Log("Post-activation: selected-day load completed.");

            StartupDiagnostics.Log("Post-activation: activity load starting.");
            await LoadActivitiesAsync();
            StartupDiagnostics.Log("Post-activation: activity load completed.");

            StartupDiagnostics.Log("Post-activation: calendar-cell occasion load starting.");
            await LoadCalendarCellOccasionsAsync(_year, _month);
            StartupDiagnostics.Log("Post-activation: calendar-cell occasion load completed.");

            // The old startup image quarantine is no longer needed. Seasonal
            // assets now use the numbered Season Carousel resolver and raster
            // images are decoded to a bounded width. Apply the saved background
            // only after the visual tree and calendar data are fully initialized.
            var shouldApplyBackground =
                _settings.WallpaperMode is "random" or "seasonal" or "monthly" ||
                (string.Equals(
                     _settings.AppearanceMode,
                     "elena",
                     StringComparison.OrdinalIgnoreCase) &&
                 _settings.UseSeasonalBackground) ||
                (string.Equals(
                     _settings.BackgroundMode,
                     "custom",
                     StringComparison.OrdinalIgnoreCase) &&
                 !string.IsNullOrWhiteSpace(_settings.CustomBackgroundPath)) ||
                string.Equals(_settings.BackgroundMode, "theme-default", StringComparison.OrdinalIgnoreCase);

            if (shouldApplyBackground)
            {
                StartupDiagnostics.MarkPhase("startup-background-apply-start");
                await ApplyBackgroundAsync();
                StartupDiagnostics.MarkPhase("startup-background-apply-complete");
                StartupDiagnostics.Log(
                    $"Post-activation: saved background applied. mode={_settings.AppearanceMode}; backgroundMode={_settings.BackgroundMode}.");
            }
            else
            {
                _backgroundImage.Source = null;
                _backgroundWash.Opacity = 0;
                _backgroundPathText.Text = "بدون تصویر زمینه";
                StopSeasonCarousel(resetPosition: false);
                StartupDiagnostics.Log(
                    "Post-activation: no saved background requested.");
            }

            // Automatic year refresh remains deferred; manual Sync is still
            // available and cached occasions are rendered normally.
            StartupDiagnostics.Log(
                "Post-activation: automatic year occasion refresh remains deferred.");

            StartInAppReminderPolling();
            StartupDiagnostics.MarkPhase("startup-ui-stable-quarantine");
            StartupDiagnostics.Log(
                "Post-activation UI initialization completed; safe in-app reminder polling active.");
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Post-activation UI initialization failed but app will remain open: {ex}");
        }
    }

    private FrameworkElement BuildStartupSafeShell()
    {
        StartupDiagnostics.Log("Safe shell: building minimal startup UI.");

        var root = new Grid
        {
            Background = new SolidColorBrush(Colors.White),
            Padding = new Thickness(20),
            RowSpacing = 12
        };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var title = new TextBlock
        {
            Text = "Zurvan · Safe Mode",
            FontSize = 24,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Colors.Black),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        Grid.SetRow(title, 0);
        root.Children.Add(title);

        var navigation = new Grid { ColumnSpacing = 8 };
        navigation.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        navigation.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        navigation.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var previous = new Button { Content = "‹", MinWidth = 48 };
        previous.Click += (_, _) =>
        {
            _month--;
            if (_month == 0) { _month = 12; _year--; }
            RebuildSafeCalendar();
        };
        Grid.SetColumn(previous, 0);
        navigation.Children.Add(previous);

        _safeMonthTitle = new TextBlock
        {
            FontSize = 20,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Colors.Black),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(_safeMonthTitle, 1);
        navigation.Children.Add(_safeMonthTitle);

        var next = new Button { Content = "›", MinWidth = 48 };
        next.Click += (_, _) =>
        {
            _month++;
            if (_month == 13) { _month = 1; _year++; }
            RebuildSafeCalendar();
        };
        Grid.SetColumn(next, 2);
        navigation.Children.Add(next);

        Grid.SetRow(navigation, 1);
        root.Children.Add(navigation);

        _safeCalendarGrid = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        Grid.SetRow(_safeCalendarGrid, 2);
        root.Children.Add(_safeCalendarGrid);

        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        _safeSelectedDateText = new TextBlock
        {
            Text = "تقویم پایه در حالت امن اجرا شده است.",
            Foreground = new SolidColorBrush(Colors.Black),
            VerticalAlignment = VerticalAlignment.Center
        };
        footer.Children.Add(_safeSelectedDateText);

        var centerButton = new Button
        {
            Content = "۱ · تقویم مرکزی"
        };
        centerButton.Click += (_, _) => ActivateDiagnosticStage("center");
        footer.Children.Add(centerButton);

        var rightButton = new Button
        {
            Content = "۲ · تقویم + پنل راست"
        };
        rightButton.Click += (_, _) => ActivateDiagnosticStage("center-right");
        footer.Children.Add(rightButton);

        var leftBasicButton = new Button
        {
            Content = "۳A · پنل چپ بدون تنظیمات"
        };
        leftBasicButton.Click += (_, _) => ActivateDiagnosticStage("center-left-basic");
        footer.Children.Add(leftBasicButton);

        var settingsAppearanceButton = new Button
        {
            Content = "۳B1 · ظاهر"
        };
        settingsAppearanceButton.Click += (_, _) => ActivateDiagnosticStage("center-left-settings-appearance");
        footer.Children.Add(settingsAppearanceButton);

        var settingsColorsButton = new Button
        {
            Content = "۳B2 · + رنگ"
        };
        settingsColorsButton.Click += (_, _) => ActivateDiagnosticStage("center-left-settings-colors");
        footer.Children.Add(settingsColorsButton);

        var settingsFontsButton = new Button
        {
            Content = "۳B3 · + فونت"
        };
        settingsFontsButton.Click += (_, _) => ActivateDiagnosticStage("center-left-settings-fonts");
        footer.Children.Add(settingsFontsButton);

        var settingsMediaButton = new Button
        {
            Content = "۳B4 · + تصاویر/About"
        };
        settingsMediaButton.Click += (_, _) => ActivateDiagnosticStage("center-left-settings-media");
        footer.Children.Add(settingsMediaButton);

        var fullUiButton = new Button
        {
            Content = "۴ · رابط کامل"
        };
        ToolTipService.SetToolTip(
            fullUiButton,
            "اگر مراحل قبلی پایدار بودند، رابط کامل را برای مقایسه بارگذاری کنید.");
        fullUiButton.Click += (_, _) => ActivateFullInterfaceFromSafeShell();
        footer.Children.Add(fullUiButton);

        Grid.SetRow(footer, 3);
        root.Children.Add(footer);

        RebuildSafeCalendar();
        StartupDiagnostics.Log("Safe shell: minimal startup UI built.");
        return root;
    }

    private void RebuildSafeCalendar()
    {
        if (_safeCalendarGrid is null || _safeMonthTitle is null)
            return;

        _safeMonthTitle.Text = $"{PersianDate.MonthNames[_month - 1]} {ToPersianDigits(_year.ToString())}";

        _safeCalendarGrid.Children.Clear();
        _safeCalendarGrid.RowDefinitions.Clear();
        _safeCalendarGrid.ColumnDefinitions.Clear();

        for (var i = 0; i < 7; i++)
            _safeCalendarGrid.ColumnDefinitions.Add(new ColumnDefinition());

        _safeCalendarGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var i = 0; i < 6; i++)
            _safeCalendarGrid.RowDefinitions.Add(new RowDefinition());

        var weekdayNames = new[] { "شنبه", "یکشنبه", "دوشنبه", "سه‌شنبه", "چهارشنبه", "پنجشنبه", "جمعه" };
        for (var i = 0; i < weekdayNames.Length; i++)
        {
            var label = new TextBlock
            {
                Text = weekdayNames[i],
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new SolidColorBrush(i == 6 ? Colors.DarkRed : Colors.Black),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(2, 4, 2, 8)
            };
            Grid.SetRow(label, 0);
            Grid.SetColumn(label, i);
            _safeCalendarGrid.Children.Add(label);
        }

        var cells = MonthGridBuilder.Build(_year, _month);
        for (var i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            var gregorian = cell.Date.ToDateOnly();
            var dt = gregorian.ToDateTime(TimeOnly.MinValue);
            var hijri = new HijriCalendar();
            var hijriDay = ToArabicIndicDigits(hijri.GetDayOfMonth(dt).ToString(CultureInfo.InvariantCulture));

            var stack = new StackPanel
            {
                Spacing = 1,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            stack.Children.Add(new TextBlock
            {
                Text = ToPersianDigits(cell.Date.Day.ToString(CultureInfo.InvariantCulture)),
                FontSize = 18,
                FontWeight = cell.IsToday
                    ? Microsoft.UI.Text.FontWeights.Bold
                    : Microsoft.UI.Text.FontWeights.Normal,
                Foreground = new SolidColorBrush(cell.Date.DayOfWeek == DayOfWeek.Friday ? Colors.DarkRed : Colors.Black),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            stack.Children.Add(new TextBlock
            {
                Text = $"{gregorian.Day}  ·  {hijriDay}",
                FontSize = 10,
                Foreground = new SolidColorBrush(Colors.DimGray),
                FlowDirection = FlowDirection.LeftToRight,
                HorizontalAlignment = HorizontalAlignment.Center
            });

            var button = new Button
            {
                Content = stack,
                Margin = new Thickness(2),
                Padding = new Thickness(4),
                MinHeight = 64,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Opacity = cell.IsCurrentMonth ? 1 : 0.45
            };

            var captured = cell.Date;
            button.Click += (_, _) =>
            {
                _selected = captured;
                if (_safeSelectedDateText is not null)
                {
                    var g = captured.ToDateOnly();
                    _safeSelectedDateText.Text =
                        $"{captured.ToLongPersianString()}  |  {g:yyyy-MM-dd}  |  {FormatHijriDate(g)}";
                }
            };

            Grid.SetRow(button, (i / 7) + 1);
            Grid.SetColumn(button, i % 7);
            _safeCalendarGrid.Children.Add(button);
        }
    }

    private void ActivateDiagnosticStage(string stage)
    {
        try
        {
            StartupDiagnostics.MarkPhase($"diagnostic-stage-{stage}-requested");
            StartupDiagnostics.Log($"Safe shell: diagnostic stage requested: {stage}.");

            _safeShellMode = false;
            _postActivationInitializationStarted = false;
            _settingsDiagnosticLevel = stage switch
            {
                "center-left-settings-appearance" => 1,
                "center-left-settings-colors" => 2,
                "center-left-settings-fonts" => 3,
                "center-left-settings-media" => 4,
                _ => 4
            };
            StartupDiagnostics.Log($"Settings diagnostic level: {_settingsDiagnosticLevel}.");

            var root = new Grid
            {
                Background = new SolidColorBrush(Colors.White),
                Padding = new Thickness(12),
                ColumnSpacing = 12,
                FlowDirection = FlowDirection.RightToLeft
            };

            if (stage == "center")
            {
                root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var center = new Border
                {
                    Background = new SolidColorBrush(Colors.White),
                    BorderBrush = new SolidColorBrush(Colors.LightGray),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Child = BuildCalendarPanel()
                };
                Grid.SetColumn(center, 0);
                root.Children.Add(center);
            }
            else
            {
                root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });
                root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var center = new Border
                {
                    Background = new SolidColorBrush(Colors.White),
                    BorderBrush = new SolidColorBrush(Colors.LightGray),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Child = BuildCalendarPanel()
                };
                Grid.SetColumn(center, 1);
                root.Children.Add(center);

                FrameworkElement side = stage switch
                {
                    "center-left-basic" => BuildLeftPanel(includeSettings: false),
                    "center-left-settings-appearance" => BuildLeftPanel(includeSettings: true),
                    "center-left-settings-colors" => BuildLeftPanel(includeSettings: true),
                    "center-left-settings-fonts" => BuildLeftPanel(includeSettings: true),
                    "center-left-settings-media" => BuildLeftPanel(includeSettings: true),
                    _ => BuildRightPanel()
                };

                Grid.SetColumn(side, 0);
                root.Children.Add(side);
            }

            Content = root;
            BuildCalendar();
            ApplyCornerRadiusLive(Content);

            StartupDiagnostics.MarkPhase($"diagnostic-stage-{stage}-mounted");
            StartupDiagnostics.Log($"Safe shell: diagnostic stage mounted: {stage}.");

            StartPostActivationInitialization();
        }
        catch (Exception ex)
        {
            _safeShellMode = true;
            StartupDiagnostics.Log($"Diagnostic stage {stage} failed: {ex}");
            Content = BuildStartupSafeShell();
            if (_safeSelectedDateText is not null)
                _safeSelectedDateText.Text = $"مرحله {stage} بارگذاری نشد؛ حالت امن فعال ماند. {ex.Message}";
        }
    }

    private void ActivateFullInterfaceFromSafeShell()
    {
        try
        {
            StartupDiagnostics.MarkPhase("safe-shell-full-ui-requested");
            StartupDiagnostics.Log("Safe shell: user requested advanced interface mount.");

            _safeShellMode = false;
            _postActivationInitializationStarted = false;
            _settingsDiagnosticLevel = 4;
            StartupDiagnostics.MarkPhase("full-ui-buildroot-start");
            Content = BuildRoot();
            StartupDiagnostics.MarkPhase("full-ui-buildroot-complete");
            ApplyUserFont(Content);
            StartupDiagnostics.MarkPhase("full-ui-font-apply-complete");
            BuildCalendar();
            ApplyCornerRadiusLive(Content);

            StartupDiagnostics.MarkPhase("safe-shell-full-ui-mounted");
            StartupDiagnostics.Log("Safe shell: advanced interface mounted; starting deferred initialization.");
            StartPostActivationInitialization();
        }
        catch (Exception ex)
        {
            _safeShellMode = true;
            StartupDiagnostics.Log($"Safe shell: advanced interface mount failed: {ex}");
            Content = BuildStartupSafeShell();
            if (_safeSelectedDateText is not null)
                _safeSelectedDateText.Text = $"نمای کامل بارگذاری نشد؛ حالت امن فعال ماند. {ex.Message}";
        }
    }

    private FrameworkElement BuildRoot()
    {
        var outer = new Grid
        {
            Background = ThemeService.Brush(_theme.WindowBackground),
            RequestedTheme = string.Equals(
                _theme.Id,
                "graphite-night",
                StringComparison.OrdinalIgnoreCase)
                ? ElementTheme.Dark
                : ElementTheme.Light
        };

        _rootSurface = outer;

        _backgroundImage.Stretch = Stretch.UniformToFill;
        _backgroundImage.Opacity =
            Math.Clamp(_settings.BackgroundOpacity, 0, 0.95);
        outer.Children.Add(_backgroundImage);

        _backgroundWash.Background =
            ThemeService.Brush(_theme.WindowBackground);
        _backgroundWash.Opacity = string.Equals(_theme.Id, "bloom-pastel", StringComparison.OrdinalIgnoreCase) ? 0.08 : 0.62;
        outer.Children.Add(_backgroundWash);

        // Use a physical LTR grid so "left" and "right" settings always map
        // to the visible side of the window. Each content panel remains RTL.
        var root = new Grid
        {
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Thickness(0),
            ColumnSpacing = 0,
            // The wallpaper is drawn in the parent outer grid. An opaque workspace
            // background masked it completely even when the image decoded successfully.
            Background = new SolidColorBrush(Colors.Transparent)
        };
        _workspaceLayoutGrid = root;

        _navigationRailLeftColumn = new ColumnDefinition { Width = GridLength.Auto };
        _physicalLeftSidebarColumn = new ColumnDefinition { Width = new GridLength(300) };
        _centerWorkspaceColumn = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
        _physicalRightSidebarColumn = new ColumnDefinition { Width = new GridLength(0) };
        _navigationRailRightColumn = new ColumnDefinition { Width = GridLength.Auto };

        root.ColumnDefinitions.Add(_navigationRailLeftColumn);
        root.ColumnDefinitions.Add(_physicalLeftSidebarColumn);
        root.ColumnDefinitions.Add(_centerWorkspaceColumn);
        root.ColumnDefinitions.Add(_physicalRightSidebarColumn);
        root.ColumnDefinitions.Add(_navigationRailRightColumn);

        // Calendar workspace: selected-day details + calendar only.
        var physicalLeftPanel = BuildRightPanel();
        physicalLeftPanel.FlowDirection = FlowDirection.RightToLeft;
        _desktopSelectedDayPanel = physicalLeftPanel as Border;
        Grid.SetColumn(physicalLeftPanel, 1);
        root.Children.Add(physicalLeftPanel);

        _desktopModuleHost = new Grid { FlowDirection = FlowDirection.RightToLeft };
        var center = new Border
        {
            Background = CreateCenterSurfaceBrush(),
            CornerRadius = new CornerRadius(IsLiquidGlassActive() ? 24 : 18),
            BorderBrush = BrushWithAlpha("#FFFFFFFF", IsLiquidGlassActive() ? (byte)0xD0 : (byte)0xA8),
            BorderThickness = new Thickness(1),
            Child = BuildCalendarPanel(),
            FlowDirection = FlowDirection.RightToLeft
        };
        _centerPanelSurface = center;
        _desktopCalendarPage = center;
        _desktopModulePage = new Border
        {
            Background = BrushWithAlpha("#FFFAF7F5", 0xFC),
            CornerRadius = new CornerRadius(0),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(26, 14, 32, 24),
            Visibility = Visibility.Collapsed
        };
        _desktopModuleHost.Children.Add(_desktopCalendarPage);
        _desktopModuleHost.Children.Add(_desktopModulePage);
        Grid.SetColumn(_desktopModuleHost, 2);
        root.Children.Add(_desktopModuleHost);

        // The old right-hand column is intentionally no longer mounted on
        // the calendar. Its settings and utility modules are now opened from
        // dedicated navigation pages.
        _ = BuildLeftPanel();
        _navigationRailSurface = BuildNavigationRail();
        root.Children.Add(_navigationRailSurface);

        ApplyWorkspaceLayoutSettingsLive();
        // Re-evaluate the calendar layout when the usable window width changes,
        // including DPI scaling and live window resize.
        root.SizeChanged += (_, _) => ApplyWorkspaceLayoutSettingsLive();

        outer.Children.Add(root);

        _inAppReminderHost = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(24, 18, 24, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            MaxWidth = 520,
            FlowDirection = FlowDirection.RightToLeft
        };
        Canvas.SetZIndex(_inAppReminderHost, 1000);
        outer.Children.Add(_inAppReminderHost);
        _visibleReminderCards.Clear();

        return outer;
    }

    private FrameworkElement BuildLeftPanel(bool includeSettings = true)
    {
        var stack = new StackPanel
        {
            Spacing = 12,
            Padding = new Thickness(20)
        };

        stack.Children.Add(new TextBlock
        {
            Text = "زروان",
            FontSize = 24,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        stack.Children.Add(new TextBlock
        {
            Text = "تقویم، برنامه‌ریز و یادآور فارسی ویندوز",
            Opacity = 0.72,
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        var today = MakeButton("امروز");
        today.Click += Today_Click;
        stack.Children.Add(today);

        var sync = MakeButton("همگام‌سازی مناسبت‌های time.ir");
        sync.Click += Sync_Click;
        stack.Children.Add(sync);

        SyncProgress.Text = "";
        SyncProgress.Opacity = 0.65;
        stack.Children.Add(SyncProgress);

        stack.Children.Add(SectionTitle("افزودن سریع"));

        QuickAddBox.PlaceholderText = "مثلاً: فردا ساعت 16:30 جلسه تیم";
        stack.Children.Add(QuickAddBox);

        var quick = MakeButton("افزودن");
        quick.Click += QuickAdd_Click;
        stack.Children.Add(quick);

        stack.Children.Add(new Border
        {
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(12),
            Background = BrushWithAlpha(_theme.Accent, 0x24),
            Child = new TextBlock
            {
                Text = "اطلاعات و مناسبت‌ها در SQLite به‌صورت محلی نگهداری می‌شوند و برنامه بدون اینترنت هم قابل استفاده است.",
                TextWrapping = TextWrapping.Wrap
            }
        });

        StatusText.TextWrapping = TextWrapping.Wrap;
        StatusText.Opacity = 0.78;
        stack.Children.Add(StatusText);

        var activityTitle = SectionTitle("مرکز فعالیت");
        _activitySectionAnchor = activityTitle;
        stack.Children.Add(activityTitle);

        var activityActions = new Grid { ColumnSpacing = 6 };
        activityActions.ColumnDefinitions.Add(new ColumnDefinition());
        activityActions.ColumnDefinitions.Add(new ColumnDefinition());

        var refresh = MakeButton("تازه‌سازی فعالیت‌ها");
        refresh.Click += RefreshActivities_Click;
        Grid.SetColumn(refresh, 0);
        activityActions.Children.Add(refresh);

        var clearActivities = MakeButton("🗑 پاکسازی فعالیت‌ها");
        clearActivities.Click += ClearActivities_Click;
        ToolTipService.SetToolTip(
            clearActivities,
            "فقط تاریخچه مرکز فعالیت پاک می‌شود؛ یادداشت‌ها، رویدادها، کارها و مناسبت‌ها حذف نمی‌شوند.");
        Grid.SetColumn(clearActivities, 1);
        activityActions.Children.Add(clearActivities);

        stack.Children.Add(activityActions);

        ActivityPanel.Spacing = 6;
        stack.Children.Add(ActivityPanel);

        if (includeSettings)
        {
            StartupDiagnostics.MarkPhase("left-panel-settings-build-start");
            var settingsButton = MakeButton("⚙ تنظیمات");
            settingsButton.Click += (_, _) =>
                _settingsPanel.Visibility = _settingsPanel.Visibility == Visibility.Visible
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            stack.Children.Add(settingsButton);
            stack.Children.Add(BuildSettingsPanelSafe());
            StartupDiagnostics.MarkPhase("left-panel-settings-build-complete");
        }
        else
        {
            StartupDiagnostics.MarkPhase("left-panel-settings-skipped");
            stack.Children.Add(new TextBlock
            {
                Text = "تنظیمات در این تست بارگذاری نشده است.",
                Opacity = 0.55,
                Foreground = ThemeService.Brush(_theme.SecondaryText)
            });
        }

        _leftPanelSurface = new Border
        {
            Background = CreateSideSurfaceBrush(),
            CornerRadius = new CornerRadius(IsLiquidGlassActive() ? 24 : 18),
            BorderThickness = new Thickness(1),
            BorderBrush = ThemeService.Brush(_theme.Accent),
            Child = new ScrollViewer { Content = stack }
        };
        return _leftPanelSurface;
    }

    private FrameworkElement BuildCalendarPanel()
    {
        var panel = new Grid { Padding = new Thickness(12, 8, 12, 8) };
        panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var next = MakeButton("‹");
        next.FontSize = 22;
        next.Click += NextMonth_Click;
        Grid.SetColumn(next, 0);
        header.Children.Add(next);

        MonthTitle.FontSize = 28;
        MonthTitle.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        MonthTitle.Foreground = ThemeService.Brush(_theme.PrimaryText);
        MonthTitle.HorizontalAlignment = HorizontalAlignment.Center;
        MonthTitle.VerticalAlignment = VerticalAlignment.Center;
        MonthTitle.FlowDirection = FlowDirection.RightToLeft;

        MonthLeftDecoration.FontSize = 22;
        MonthLeftDecoration.Opacity = 0.82;
        MonthLeftDecoration.VerticalAlignment = VerticalAlignment.Center;

        MonthRightDecoration.FontSize = 22;
        MonthRightDecoration.Opacity = 0.82;
        MonthRightDecoration.VerticalAlignment = VerticalAlignment.Center;

        var decoratedMonthTitle = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FlowDirection = FlowDirection.LeftToRight
        };
        decoratedMonthTitle.Children.Add(MonthLeftDecoration);
        decoratedMonthTitle.Children.Add(MonthTitle);
        decoratedMonthTitle.Children.Add(MonthRightDecoration);

        Grid.SetColumn(decoratedMonthTitle, 1);
        header.Children.Add(decoratedMonthTitle);

        var prev = MakeButton("›");
        prev.FontSize = 22;
        prev.Click += PreviousMonth_Click;
        Grid.SetColumn(prev, 2);
        header.Children.Add(prev);

        Grid.SetRow(header, 0);
        panel.Children.Add(header);

        var calendarTools = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 10, 0, 2),
            FlowDirection = FlowDirection.RightToLeft
        };

        var jumpToDate = MakeButton("↗ پرش به تاریخ");
        jumpToDate.MinWidth = 132;
        jumpToDate.HorizontalAlignment = HorizontalAlignment.Center;
        jumpToDate.Click += JumpToDate_Click;
        calendarTools.Children.Add(jumpToDate);

        var dateConverter = MakeButton("⇄ مبدل تاریخ");
        dateConverter.MinWidth = 132;
        dateConverter.HorizontalAlignment = HorizontalAlignment.Center;
        dateConverter.Click += DateConverter_Click;
        calendarTools.Children.Add(dateConverter);

        var calendarVisibility = MakeButton("⚙ نمایش تاریخ‌ها");
        calendarVisibility.Click += async (_, _) =>
        {
            var inputs = CreateCalendarOrderEditor(out var readOrder, out var readVisibility, false);
            var dialog = new ContentDialog
            {
                Title = "نمایش و ترتیب تقویم‌ها", Content = inputs,
                PrimaryButtonText = "اعمال", CloseButtonText = "انصراف",
                XamlRoot = (Content as FrameworkElement)?.XamlRoot
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
            var order = readOrder();
            _settings.ShowSecondaryCalendar = readVisibility(order[1]);
            _settings.ShowTertiaryCalendar = readVisibility(order[2]);
            SaveCalendarOrder(order);
            BuildCalendar();
            ApplySelectedDateCalendarOrder();
        };
        calendarTools.Children.Add(calendarVisibility);

        _compactCalendarDetailsButton = MakeButton("جزئیات روز");
        _compactCalendarDetailsButton.MinWidth = 110;
        _compactCalendarDetailsButton.Visibility = Visibility.Collapsed;
        _compactCalendarDetailsButton.Click += (_, _) =>
        {
            _compactCalendarDetailsOpen = true;
            ApplyWorkspaceLayoutSettingsLive();
        };
        calendarTools.Children.Add(_compactCalendarDetailsButton);

        // A narrow window must not cut off the calendar actions.
        var toolsViewport = new ScrollViewer
        {
            Content = calendarTools,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollMode = ScrollMode.Disabled
        };
        Grid.SetRow(toolsViewport, 1);
        panel.Children.Add(toolsViewport);

        var weekdays = new Grid { Margin = new Thickness(0, 10, 0, 10) };
        for (var i = 0; i < 7; i++)
            weekdays.ColumnDefinitions.Add(new ColumnDefinition());

        _weekdayHeaderBorders.Clear();
        _weekdayHeaderLabels.Clear();

        var names = new[] { "شنبه", "یکشنبه", "دوشنبه", "سه‌شنبه", "چهارشنبه", "پنجشنبه", "جمعه" };
        for (var i = 0; i < names.Length; i++)
        {
            var text = new TextBlock
            {
                Text = names[i],
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = i == 6
                    ? ThemeService.Brush(_theme.HolidayText)
                    : ThemeService.Brush(_theme.PrimaryText),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            };

            var label = new Border
            {
                Margin = new Thickness(1),
                Padding = new Thickness(2, 4, 2, 4),
                CornerRadius = new CornerRadius(10),
                Background = CreateWeekdayHeaderBrush(GetWeekdayColor(i)),
                Child = text
            };

            _weekdayHeaderBorders.Add(label);
            _weekdayHeaderLabels.Add(text);

            Grid.SetColumn(label, i);
            weekdays.Children.Add(label);
        }

        // Keep weekday headings and the seven-column month grid in the SAME
        // horizontal viewport, so their columns cannot drift out of alignment.
        // On short displays, vertical scrolling keeps every week reachable.
        var calendarBody = new Grid();
        _calendarViewportBody = calendarBody;
        _calendarWeekdayGrid = weekdays;
        calendarBody.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        calendarBody.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(weekdays, 0);
        calendarBody.Children.Add(weekdays);
        Grid.SetRow(CalendarGrid, 1);
        calendarBody.Children.Add(CalendarGrid);
        var calendarViewport = new ScrollViewer
        {
            Content = calendarBody,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Enabled
        };
        _calendarViewport = calendarViewport;
        calendarViewport.SizeChanged += (_, _) => ApplyResponsiveCalendarSizing();
        Grid.SetRow(calendarViewport, 2);
        Grid.SetRowSpan(calendarViewport, 2);
        panel.Children.Add(calendarViewport);

        return panel;
    }

    private FrameworkElement BuildRightPanel()
    {
        var stack = new StackPanel
        {
            Spacing = 10,
            Padding = new Thickness(20)
        };

        _compactCalendarBackButton = MakeButton("بازگشت به تقویم");
        _compactCalendarBackButton.Visibility = Visibility.Collapsed;
        _compactCalendarBackButton.Click += (_, _) =>
        {
            _compactCalendarDetailsOpen = false;
            ApplyWorkspaceLayoutSettingsLive();
        };
        stack.Children.Add(_compactCalendarBackButton);

        SelectedDateTitle.FontSize = 24;
        SelectedDateTitle.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        SelectedDateTitle.Foreground = ThemeService.Brush(_theme.PrimaryText);
        stack.Children.Add(SelectedDateTitle);

        GregorianDateText.Opacity = 0.65;
        GregorianDateText.FlowDirection = FlowDirection.LeftToRight;
        GregorianDateText.FontFamily = new FontFamily("Segoe UI Variable");
        stack.Children.Add(GregorianDateText);

        HijriDateText.Opacity = 0.65;
        HijriDateText.FlowDirection = FlowDirection.RightToLeft;
        HijriDateText.FontFamily = new FontFamily("Traditional Arabic");
        stack.Children.Add(HijriDateText);

        // Live five-day forecast in the left information sidebar, above occasions.
        stack.Children.Add(BuildWeatherCard());

        var occasionsTitle = SectionTitle("مناسبت‌ها");
        _occasionsSectionAnchor = occasionsTitle;
        stack.Children.Add(occasionsTitle);
        OccasionsPanel.Spacing = 6;
        stack.Children.Add(OccasionsPanel);

        var eventsTitle = SectionTitle("رویدادها");
        _eventsSectionAnchor = eventsTitle;
        stack.Children.Add(eventsTitle);
        EventsPanel.Spacing = 6;
        stack.Children.Add(EventsPanel);

        stack.Children.Add(SectionTitle("کارها"));
        TasksPanel.Spacing = 6;
        stack.Children.Add(TasksPanel);

        stack.Children.Add(SectionTitle("یادداشت روز"));
        NoteBox.AcceptsReturn = true;
        NoteBox.TextWrapping = TextWrapping.Wrap;
        NoteBox.MinHeight = 100;
        stack.Children.Add(NoteBox);
        stack.Children.Add(NotePinnedCheck);

        var noteActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            FlowDirection = FlowDirection.RightToLeft,
            HorizontalAlignment = HorizontalAlignment.Left,
            Spacing = 8
        };

        var saveNote = MakeButton("ذخیره یادداشت");
        saveNote.HorizontalAlignment = HorizontalAlignment.Left;
        saveNote.HorizontalContentAlignment = HorizontalAlignment.Center;
        saveNote.MinWidth = 0;
        saveNote.Padding = new Thickness(12, 7, 12, 7);
        saveNote.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            FlowDirection = FlowDirection.RightToLeft,
            Spacing = 6,
            Children =
            {
                new TextBlock
                {
                    Text = "+",
                    FontSize = 22,
                    FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    Foreground = ThemeService.Brush("#FF214BDB"),
                    VerticalAlignment = VerticalAlignment.Center
                },
                new TextBlock { Text = "ذخیره یادداشت", VerticalAlignment = VerticalAlignment.Center }
            }
        };
        saveNote.Click += SaveNote_Click;
        noteActions.Children.Add(saveNote);

        var deleteNote = MakeButton("حذف یادداشت روز");
        deleteNote.HorizontalAlignment = HorizontalAlignment.Left;
        deleteNote.HorizontalContentAlignment = HorizontalAlignment.Center;
        deleteNote.MinWidth = 0;
        deleteNote.Padding = new Thickness(12, 7, 12, 7);
        deleteNote.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            FlowDirection = FlowDirection.RightToLeft,
            Spacing = 6,
            Children =
            {
                new TextBlock
                {
                    Text = "×",
                    FontSize = 22,
                    FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    Foreground = ThemeService.Brush("#FFE22B4C"),
                    VerticalAlignment = VerticalAlignment.Center
                },
                new TextBlock { Text = "حذف یادداشت روز", VerticalAlignment = VerticalAlignment.Center }
            }
        };
        deleteNote.Click += DeleteNote_Click;
        noteActions.Children.Add(deleteNote);

        stack.Children.Add(noteActions);

        _dayMediaPanel.Spacing = 6;
        stack.Children.Add(_dayMediaPanel);
        RefreshDayMediaPanel();

        var remindersTitle = SectionTitle("رویداد و یادآور");
        _remindersSectionAnchor = remindersTitle;
        stack.Children.Add(remindersTitle);

        stack.Children.Add(new TextBlock
        {
            Text = "ثبت رویداد در یک کادر جدا انجام می‌شود؛ نوع عمومی/خصوصی، زمان و تعداد تکرار یادآوری همان‌جا مشخص می‌شود.",
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.68
        });

        var addEvent = MakeButton("＋ ثبت رویداد / یادآور");
        addEvent.Click += AddEvent_Click;
        stack.Children.Add(addEvent);

        stack.Children.Add(SectionTitle("کار جدید"));

        TaskTitleBox.PlaceholderText = "عنوان کار";
        stack.Children.Add(TaskTitleBox);

        TaskTimeBox.PlaceholderText = "موعد اختیاری، مثل 18:00";
        stack.Children.Add(TaskTimeBox);

        var addTask = MakeButton("ثبت کار");
        addTask.Click += AddTask_Click;
        stack.Children.Add(addTask);

        stack.Children.Add(SectionTitle("مناسبت شخصی سالانه"));

        SpecialTitleBox.PlaceholderText = "مثلاً تولد علی";
        stack.Children.Add(SpecialTitleBox);

        SpecialCalendarBox.Header = "نوع تقویم";
        SpecialCalendarBox.Items.Clear();
        SpecialCalendarBox.Items.Add("شمسی");
        SpecialCalendarBox.Items.Add("قمری");
        SpecialCalendarBox.Items.Add("میلادی");
        SpecialCalendarBox.SelectedIndex = 0;
        SpecialCalendarBox.HorizontalAlignment = HorizontalAlignment.Stretch;
        SpecialCalendarBox.SelectionChanged += (_, _) => RefreshSpecialOccasionMonthChoices();
        stack.Children.Add(SpecialCalendarBox);

        stack.Children.Add(new TextBlock
        {
            Text = "این مناسبت سالانه است؛ ماه، روز، ساعت و دقیقه هرکدام در فیلد جدا وارد می‌شوند.",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 10.5,
            Opacity = 0.62
        });

        SpecialMonthBox.Header = "ماه";
        SpecialMonthBox.HorizontalAlignment = HorizontalAlignment.Stretch;
        SpecialMonthBox.SelectionChanged += (_, _) => RefreshSpecialOccasionDayChoices();
        stack.Children.Add(SpecialMonthBox);

        SpecialDayBox.Header = "روز";
        SpecialDayBox.Text = "1";
        SpecialDayBox.PlaceholderText = "1 تا 31";
        SpecialDayBox.FlowDirection = FlowDirection.LeftToRight;
        stack.Children.Add(SpecialDayBox);

        SpecialHourBox.Header = "ساعت یادآوری";
        SpecialHourBox.Text = "09";
        SpecialHourBox.PlaceholderText = "0 تا 23";
        SpecialHourBox.FlowDirection = FlowDirection.LeftToRight;
        stack.Children.Add(SpecialHourBox);

        SpecialMinuteBox.Header = "دقیقه یادآوری";
        SpecialMinuteBox.Text = "00";
        SpecialMinuteBox.PlaceholderText = "0 تا 59";
        SpecialMinuteBox.FlowDirection = FlowDirection.LeftToRight;
        stack.Children.Add(SpecialMinuteBox);

        SpecialReminderDaysBox.Header = "چند روز قبل یادآوری شود؟";
        SpecialReminderDaysBox.HorizontalAlignment = HorizontalAlignment.Stretch;
        for (var reminderDay = 1; reminderDay <= 10; reminderDay++)
            SpecialReminderDaysBox.Items.Add(reminderDay.ToString(CultureInfo.InvariantCulture));
        SpecialReminderDaysBox.SelectedItem = "7";
        stack.Children.Add(SpecialReminderDaysBox);
        stack.Children.Add(SpecialRingColorBox);
        RefreshSpecialOccasionMonthChoices();

        var addSpecial = MakeButton("ثبت مناسبت و یادآورها");
        addSpecial.Click += AddSpecialOccasion_Click;
        stack.Children.Add(addSpecial);

        _rightPanelSurface = new Border
        {
            Background = CreateSideSurfaceBrush(),
            CornerRadius = new CornerRadius(IsLiquidGlassActive() ? 24 : 18),
            BorderThickness = new Thickness(1),
            BorderBrush = ThemeService.Brush(_theme.Accent),
            Child = new ScrollViewer { Content = stack }
        };
        return _rightPanelSurface;
    }

    private TextBlock SectionTitle(string text)
        => new()
        {
            Text = text,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText),
            Margin = new Thickness(0, 10, 0, 0)
        };

    private Button MakeButton(string text)
        => new()
        {
            Content = text,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Background = ThemeService.Brush(_theme.Accent),
            Foreground = ThemeService.Brush(_theme.PrimaryText),
            BorderThickness = new Thickness(0)
        };

    private double CurrentUiCornerRadius
        => Math.Clamp(_settings.UiCornerRadius, 0, 32);

    private void ApplyCornerRadiusLive(DependencyObject? root)
    {
        if (root is null)
            return;

        var radius = new CornerRadius(CurrentUiCornerRadius);

        switch (root)
        {
            case Border border:
                border.CornerRadius = radius;
                break;
            case Control control:
                control.CornerRadius = radius;
                break;
        }

        var childCount = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < childCount; i++)
            ApplyCornerRadiusLive(VisualTreeHelper.GetChild(root, i));

        // Mourning ribbons keep their narrow ribbon shape regardless of the
        // global UI radius setting.
        foreach (var ribbon in _calendarMourningRibbons.Values)
            ribbon.CornerRadius = new CornerRadius(2);
    }

    private static SolidColorBrush BrushWithAlpha(string color, byte alpha)
    {
        var parsed = ThemeService.ParseColor(color);
        return new SolidColorBrush(
            Windows.UI.Color.FromArgb(alpha, parsed.R, parsed.G, parsed.B));
    }

    private bool IsZaraPastelActive()
        => string.Equals(
               _settings.AppearanceMode,
               "theme",
               StringComparison.OrdinalIgnoreCase) &&
           string.Equals(
               _settings.ThemeId,
               "zara-pastel",
               StringComparison.OrdinalIgnoreCase);

    private bool IsLiquidGlassActive()
        => IsZaraPastelActive() && _settings.GlassMode;

    private Brush CreateLiquidGlassBrush(
        string tintHex,
        double tintOpacity = 0.20,
        byte fallbackAlpha = 0xA8)
    {
        // Stability renderer:
        // The unpackaged WinUI build has shown a native termination immediately
        // after Window.Activate on the affected machine. That failure bypasses
        // managed exception handlers, which makes compositor-backed Acrylic a
        // prime suspect. Preserve the Glass Mode layout/opacity semantics while
        // rendering with a plain SolidColorBrush until native stability is proven.
        //
        // Keep tintOpacity in the signature for compatibility with existing call
        // sites; fallbackAlpha defines the safe translucent replacement.
        _ = tintOpacity;
        return BrushWithAlpha(tintHex, fallbackAlpha);
    }

    private Brush CreateCenterSurfaceBrush()
    {
        if (IsLiquidGlassActive())
            return CreateLiquidGlassBrush(_theme.CardBackground, 0.14, 0x9A);

        if (IsZaraPastelActive())
            return BrushWithAlpha(_theme.CardBackground, 0x44);

        if (string.Equals(_theme.Id, "bloom-pastel", StringComparison.OrdinalIgnoreCase))
            return BrushWithAlpha(_theme.CardBackground, 0x42);

        return BrushWithAlpha(_theme.CardBackground, 0x58);
    }

    private Brush CreateSideSurfaceBrush()
    {
        if (IsLiquidGlassActive())
            return CreateLiquidGlassBrush(_theme.PanelBackground, 0.22, 0xB0);

        if (string.Equals(_theme.Id, "bloom-pastel", StringComparison.OrdinalIgnoreCase))
            return BrushWithAlpha(_theme.PanelBackground, 0x58);

        return ThemeService.Brush(_theme.PanelBackground);
    }

    private Brush CreateCalendarCellBrush(string color, bool selected)
    {
        if (IsLiquidGlassActive())
            return CreateLiquidGlassBrush(
                color,
                selected ? 0.30 : 0.16,
                selected ? (byte)0xB8 : (byte)0x78);

        if (IsZaraPastelActive())
            return BrushWithAlpha(
                color,
                selected ? (byte)0xA4 : (byte)0x58);

        return BrushWithAlpha(
            color,
            selected ? (byte)0xC8 : (byte)0x76);
    }

    private Brush CreateWeekdayHeaderBrush(string color)
    {
        if (IsLiquidGlassActive())
            return CreateLiquidGlassBrush(color, 0.18, 0x86);

        if (IsZaraPastelActive())
            return BrushWithAlpha(color, 0x78);

        return BrushWithAlpha(color, 0xB0);
    }

    private string GetWeekdayColor(int column)
    {
        if (_theme.WeekdayColors is { Length: > 0 })
            return _theme.WeekdayColors[Math.Clamp(column, 0, _theme.WeekdayColors.Length - 1)];

        return _theme.CardBackground;
    }


    private FrameworkElement BuildSettingsPanelSafe()
    {
        var requestedLevel = Math.Clamp(_settingsDiagnosticLevel, 1, 4);
        Exception? lastError = null;

        // Never replace Settings with a destructive/recovery panel.
        // If an optional advanced section fails, keep the real Settings UI and
        // retry without only the failing higher tier.
        for (var level = requestedLevel; level >= 1; level--)
        {
            try
            {
                _settingsDiagnosticLevel = level;
                StartupDiagnostics.Log(
                    $"Settings UI: build starting at resilient level {level}.");

                var result = BuildSettingsPanel();

                StartupDiagnostics.Log(
                    level == requestedLevel
                        ? "Settings UI: full build completed."
                        : $"Settings UI: resilient build completed at level {level}; optional higher sections were skipped.");

                return result;
            }
            catch (Exception ex)
            {
                lastError = ex;
                StartupDiagnostics.Log(
                    $"Settings UI level {level} failed; retrying lower tier: {ex}");
            }
        }

        StartupDiagnostics.Log(
            $"Settings UI unavailable after resilient retries: {lastError}");

        _settingsPanel.Children.Clear();
        _settingsPanel.Spacing = 8;
        _settingsPanel.Padding = new Thickness(10);
        _settingsPanel.Visibility = Visibility.Collapsed;
        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "تنظیمات پیشرفته در این اجرا بارگذاری نشد.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        // No reset/recovery button is intentionally exposed here.
        return FinalizeSettingsSurface();
    }

    private FrameworkElement BuildSettingsPanel()
    {
        StartupDiagnostics.Log("Settings UI: clearing previous children.");
        _settingsPanel.Children.Clear();
        _settingsPanel.Spacing = 9;
        _settingsPanel.Padding = new Thickness(10);
        _settingsPanel.Visibility = Visibility.Collapsed;

        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "زبان برنامه",
            FontSize = 15,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });
        var languagePicker = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            PlaceholderText = "انتخاب زبان"
        };
        foreach (var (code, title) in new (string Code, string Title)[]
        {
            ("fa", "فارسی"), ("en", "English"),
            ("ckb", "کوردی (سۆرانی)"), ("bal", "بلوچی")
        })
        {
            languagePicker.Items.Add(new ComboBoxItem { Content = title, Tag = code });
        }
        languagePicker.SelectedItem = languagePicker.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => string.Equals(item.Tag as string, _settings.LanguageCode, StringComparison.OrdinalIgnoreCase))
            ?? languagePicker.Items[0];
        languagePicker.SelectionChanged += (_, _) =>
        {
            if (languagePicker.SelectedItem is ComboBoxItem item && item.Tag is string code)
            {
                _settings.LanguageCode = code;
                _settingsService.Save(_settings);
                ApplyDesktopLocalization();
            }
        };
        _settingsPanel.Children.Add(languagePicker);
        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "انتخاب زبان ذخیره می‌شود؛ ترجمه صفحات قدیمی هنوز در حال تکمیل است.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        _settingsPanel.Children.Add(BuildMobileInspiredSettingsCard());

        // Reuse the existing tested time.ir year sync workflow from Settings.
        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "به‌روزرسانی پایگاه داده مناسبت‌های سالانه",
            FontSize = 15,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });
        var updateOccasionsButton = MakeButton("🔄 دریافت مناسبت‌های سال جاری از time.ir");
        updateOccasionsButton.Click += Sync_Click;
        _settingsPanel.Children.Add(updateOccasionsButton);

        var dayMediaToggle = new CheckBox
        {
            Content = "فعال‌سازی پیوند رسانه به کارت روز (عکس، ویدیو و فایل)",
            IsChecked = _settings.DayMediaEnabled,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        };
        dayMediaToggle.Checked += (_, _) => SetDayMediaEnabled(true);
        dayMediaToggle.Unchecked += (_, _) => SetDayMediaEnabled(false);
        _settingsPanel.Children.Add(dayMediaToggle);
        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "به‌صورت پیش‌فرض خاموش است. پس از فعال‌سازی می‌توانی فایل‌های انتخابی را به تاریخ مشخص پیوند بدهی.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });
        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "اطلاعات سال انتخابی دوباره دریافت و بررسی می‌شود؛ در صورت خطا، داده‌های محلی حفظ خواهند شد.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        _settingsPanel.Children.Add(BuildDesktopPrayerSettings());

        var isElena = string.Equals(
            _settings.AppearanceMode,
            "elena",
            StringComparison.OrdinalIgnoreCase);

        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "حالت ظاهری",
            FontSize = 15,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        var elenaButton = MakeButton(
            isElena
                ? "✓ Elena Mode — پس‌زمینه فصلی خودکار"
                : "فعال‌سازی Elena Mode — پس‌زمینه فصلی خودکار");
        elenaButton.Click += async (_, _) => await SelectElenaModeAsync();
        _settingsPanel.Children.Add(elenaButton);

        var seasonName = GetCurrentSeasonName();
        var seasonalFiles = _themeService.GetSeasonalBackgroundPaths(_month);
        var seasonalFile = seasonalFiles.Count == 0
            ? null
            : seasonalFiles[Math.Clamp(_seasonCarouselIndex, 0, seasonalFiles.Count - 1)];

        _settingsPanel.Children.Add(new Border
        {
            Background = BrushWithAlpha(
                isElena ? _theme.Accent : _theme.CardBackground,
                isElena ? (byte)0x38 : (byte)0x60),
            CornerRadius = new CornerRadius(12),
            BorderBrush = BrushWithAlpha(_theme.Accent, 0x78),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10),
            Child = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new TextBlock
                    {
                        Text = isElena
                            ? $"Elena Mode فعال است · فصل: {seasonName}"
                            : "Elena Mode غیرفعال است",
                        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                        Foreground = ThemeService.Brush(_theme.PrimaryText)
                    },
                    new TextBlock
                    {
                        Text = seasonalFiles.Count == 0
                            ? "Season Carousel: تصویری برای این فصل پیدا نشد."
                            : $"Season Carousel: {ToPersianDigits(seasonalFiles.Count.ToString())} تصویر · تعویض خودکار هر ۶۰ ثانیه",
                        FontSize = 10.5,
                        Foreground = ThemeService.Brush(_theme.SecondaryText)
                    },
                    new TextBlock
                    {
                        Text = seasonalFile is null
                            ? "الگو: Spring_1 / Summer_1 / Autumn_1 / Winter_1"
                            : $"تصویر فعلی: {Path.GetFileName(seasonalFile)}",
                        FontSize = 10.5,
                        TextWrapping = TextWrapping.Wrap,
                        Foreground = ThemeService.Brush(_theme.SecondaryText)
                    }
                }
            }
        });

        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "Elena Mode تصویرهای فصل را از picture\\theme\\season backgrounds می‌خواند. فایل‌ها را با الگوی Spring_1، Spring_2 و ... (یا Summer/Autumn/Winter) نام‌گذاری کنید؛ برنامه خودش تصویر را متناسب با پنجره Fit می‌کند.",
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.72,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        var openSeasonFolder = MakeButton("📁 باز کردن پوشه Season Backgrounds");
        openSeasonFolder.Click += (_, _) =>
            OpenFolderInExplorer(_themeService.SeasonalBackgroundsRoot);
        _settingsPanel.Children.Add(openSeasonFolder);

        _settingsPanel.Children.Add(new Border
        {
            Height = 1,
            Margin = new Thickness(0, 4, 0, 4),
            Background = BrushWithAlpha(_theme.SecondaryText, 0x30)
        });

        var cornerRadiusValue = new TextBlock
        {
            Text = $"گردی گوشه‌ها: {ToPersianDigits(Math.Round(Math.Clamp(_settings.UiCornerRadius, 0, 32)).ToString(CultureInfo.InvariantCulture))} px",
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        };
        _settingsPanel.Children.Add(cornerRadiusValue);

        var cornerRadiusSlider = new Slider
        {
            Minimum = 0,
            Maximum = 32,
            StepFrequency = 1,
            Value = Math.Clamp(_settings.UiCornerRadius, 0, 32),
            Header = "Corner Radius",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        cornerRadiusSlider.ValueChanged += (_, e) =>
        {
            var value = Math.Round(Math.Clamp(e.NewValue, 0, 32));
            _settings.UiCornerRadius = value;
            cornerRadiusValue.Text =
                $"گردی گوشه‌ها: {ToPersianDigits(value.ToString(CultureInfo.InvariantCulture))} px";
            ApplyCornerRadiusLive(Content);
            _settingsService.Save(_settings);
        };
        _settingsPanel.Children.Add(cornerRadiusSlider);

        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "۰ = گوشه کاملاً مربعی · ۳۲ = گوشه بسیار گرد. تغییرات به‌صورت زنده روی کارت‌ها، دکمه‌ها، ورودی‌ها و خانه‌های تقویم اعمال می‌شود.",
            FontSize = 10.5,
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.62,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "چیدمان پنل‌ها و سربرگ",
            FontSize = 15,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText),
            Margin = new Thickness(0, 8, 0, 0)
        });

        var leftWidthValue = new TextBlock
        {
            Text = $"عرض سایدبار چپ: {ToPersianDigits(Math.Round(Math.Clamp(_settings.LeftSidebarWidth, 220, 560)).ToString(CultureInfo.InvariantCulture))} px",
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        };
        _settingsPanel.Children.Add(leftWidthValue);

        var leftWidthSlider = new Slider
        {
            Minimum = 220,
            Maximum = 560,
            StepFrequency = 10,
            Value = Math.Clamp(_settings.LeftSidebarWidth, 220, 560),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        leftWidthSlider.ValueChanged += (_, e) =>
        {
            _settings.LeftSidebarWidth = Math.Round(e.NewValue / 10.0) * 10.0;
            leftWidthValue.Text =
                $"عرض سایدبار چپ: {ToPersianDigits(_settings.LeftSidebarWidth.ToString("0", CultureInfo.InvariantCulture))} px";
            ApplyWorkspaceLayoutSettingsLive();
            _settingsService.Save(_settings);
        };
        _settingsPanel.Children.Add(leftWidthSlider);

        var rightWidthValue = new TextBlock
        {
            Text = $"عرض سایدبار راست: {ToPersianDigits(Math.Round(Math.Clamp(_settings.RightSidebarWidth, 220, 560)).ToString(CultureInfo.InvariantCulture))} px",
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        };
        _settingsPanel.Children.Add(rightWidthValue);

        var rightWidthSlider = new Slider
        {
            Minimum = 220,
            Maximum = 560,
            StepFrequency = 10,
            Value = Math.Clamp(_settings.RightSidebarWidth, 220, 560),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        rightWidthSlider.ValueChanged += (_, e) =>
        {
            _settings.RightSidebarWidth = Math.Round(e.NewValue / 10.0) * 10.0;
            rightWidthValue.Text =
                $"عرض سایدبار راست: {ToPersianDigits(_settings.RightSidebarWidth.ToString("0", CultureInfo.InvariantCulture))} px";
            ApplyWorkspaceLayoutSettingsLive();
            _settingsService.Save(_settings);
        };
        _settingsPanel.Children.Add(rightWidthSlider);

        var railWidthValue = new TextBlock
        {
            Text = $"عرض سربرگ کناری: {ToPersianDigits(Math.Round(Math.Clamp(_settings.NavigationRailWidth, 108, 210)).ToString(CultureInfo.InvariantCulture))} px",
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        };
        _settingsPanel.Children.Add(railWidthValue);

        var railWidthSlider = new Slider
        {
            Minimum = 108,
            Maximum = 210,
            StepFrequency = 6,
            Value = Math.Clamp(_settings.NavigationRailWidth, 108, 210),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        railWidthSlider.ValueChanged += (_, e) =>
        {
            _settings.NavigationRailWidth = Math.Round(e.NewValue / 6.0) * 6.0;
            railWidthValue.Text =
                $"عرض سربرگ کناری: {ToPersianDigits(_settings.NavigationRailWidth.ToString("0", CultureInfo.InvariantCulture))} px";
            ApplyWorkspaceLayoutSettingsLive();
            _settingsService.Save(_settings);
        };
        _settingsPanel.Children.Add(railWidthSlider);

        var railSideButton = MakeButton("");
        void RefreshRailSideButton()
        {
            railSideButton.Content =
                IsNavigationRailOnLeft()
                    ? "محل سربرگ: چپ  ↔"
                    : "محل سربرگ: راست  ↔";
        }

        railSideButton.Click += (_, _) =>
        {
            _settings.NavigationRailSide =
                IsNavigationRailOnLeft() ? "right" : "left";
            RefreshRailSideButton();
            ApplyWorkspaceLayoutSettingsLive();
            _settingsService.Save(_settings);
        };
        RefreshRailSideButton();
        _settingsPanel.Children.Add(railSideButton);

        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "سربرگ‌ها را از بخش «تنظیمات ← نمایش و ظاهر» می‌توانید پنهان یا آشکار کنید. تقویم و تنظیمات همیشه قابل دسترسی هستند.",
            FontSize = 10.5,
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.62,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        _settingsPanel.Children.Add(new Border
        {
            Height = 1,
            Margin = new Thickness(0, 6, 0, 4),
            Background = BrushWithAlpha(_theme.SecondaryText, 0x30)
        });

        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "ترتیب نمایش تقویم‌ها",
            FontSize = 15,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "اولی عدد بزرگ و اصلی وسط کارت است؛ دومی بالا-راست و سومی پایین-چپ. روی هر دکمه بزنید تا گزینه بعدی جابه‌جا شود.",
            FontSize = 10.5,
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.62,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        var calendarOrder = GetCalendarOrderKeys().ToList();
        var calendarOrderButtons = new List<Button>();
        var slotLabels = new[] { "تقویم اول (اصلی)", "تقویم دوم", "تقویم سوم" };

        void RefreshCalendarOrderButtons()
        {
            for (var index = 0; index < calendarOrderButtons.Count; index++)
            {
                calendarOrderButtons[index].Content =
                    $"{slotLabels[index]}: {CalendarDisplayName(calendarOrder[index])}  ↻";
            }
        }

        void CycleCalendarOrder(int index)
        {
            var allKeys = new[] { "persian", "hijri", "gregorian" };
            var current = calendarOrder[index];
            var currentPosition = Array.FindIndex(
                allKeys,
                x => string.Equals(x, current, StringComparison.OrdinalIgnoreCase));
            var next = allKeys[(Math.Max(0, currentPosition) + 1) % allKeys.Length];

            var duplicateIndex = calendarOrder.FindIndex(
                x => string.Equals(x, next, StringComparison.OrdinalIgnoreCase));

            if (duplicateIndex >= 0 && duplicateIndex != index)
                (calendarOrder[index], calendarOrder[duplicateIndex]) =
                    (calendarOrder[duplicateIndex], calendarOrder[index]);
            else
                calendarOrder[index] = next;

            SaveCalendarOrder(calendarOrder);
            RefreshCalendarOrderButtons();
            BuildCalendar();
            _ = LoadSelectedDayAsync();

            StatusText.Text =
                $"ترتیب تقویم‌ها: {CalendarDisplayName(calendarOrder[0])} ← " +
                $"{CalendarDisplayName(calendarOrder[1])} ← " +
                $"{CalendarDisplayName(calendarOrder[2])}";
        }

        for (var index = 0; index < 3; index++)
        {
            var capturedIndex = index;
            var button = MakeButton("");
            button.Click += (_, _) => CycleCalendarOrder(capturedIndex);
            calendarOrderButtons.Add(button);
            _settingsPanel.Children.Add(button);
        }

        RefreshCalendarOrderButtons();

        var showSecondCalendar = new CheckBox
        {
            Content = "نمایش تقویم دوم در کارت روز و جزئیات",
            IsChecked = _settings.ShowSecondaryCalendar,
            MinHeight = 32
        };
        showSecondCalendar.Checked += (_, _) =>
        {
            _settings.ShowSecondaryCalendar = true;
            _settingsService.Save(_settings);
            BuildCalendar();
            ApplySelectedDateCalendarOrder();
        };
        showSecondCalendar.Unchecked += (_, _) =>
        {
            _settings.ShowSecondaryCalendar = false;
            _settingsService.Save(_settings);
            BuildCalendar();
            ApplySelectedDateCalendarOrder();
        };
        _settingsPanel.Children.Add(showSecondCalendar);

        var showThirdCalendar = new CheckBox
        {
            Content = "نمایش تقویم سوم در کارت روز و جزئیات",
            IsChecked = _settings.ShowTertiaryCalendar,
            MinHeight = 32
        };
        showThirdCalendar.Checked += (_, _) =>
        {
            _settings.ShowTertiaryCalendar = true;
            _settingsService.Save(_settings);
            BuildCalendar();
            ApplySelectedDateCalendarOrder();
        };
        showThirdCalendar.Unchecked += (_, _) =>
        {
            _settings.ShowTertiaryCalendar = false;
            _settingsService.Save(_settings);
            BuildCalendar();
            ApplySelectedDateCalendarOrder();
        };
        _settingsPanel.Children.Add(showThirdCalendar);
        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "تقویم اصلی همیشه نمایش داده می‌شود؛ با دکمه‌های بالا می‌توانید شمسی، قمری یا میلادی را به عنوان تقویم اصلی انتخاب کنید.",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 11,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        _settingsPanel.Children.Add(BuildZurvanCloudSettingsPanel());

        if (isElena)
        {
            var accent = AppearanceCatalog.GetElenaAccent(_settings.ElenaAccentId, _month);
            var dayAccent = AppearanceCatalog.GetElenaDayColor(_settings.ElenaDayAccentId, _month);
            var accentToggle = MakeButton(
                $"Accent ▾  ·  کلی: {accent.DisplayName}  ·  روز: {dayAccent.DisplayName}");
            accentToggle.Click += (_, _) =>
                _accentSubmenuPanel.Visibility =
                    _accentSubmenuPanel.Visibility == Visibility.Visible
                        ? Visibility.Collapsed
                        : Visibility.Visible;
            _settingsPanel.Children.Add(accentToggle);
            _settingsPanel.Children.Add(BuildElenaAccentSubmenu());
        }

        _settingsPanel.Children.Add(new Border
        {
            Height = 1,
            Margin = new Thickness(0, 4, 0, 4),
            Background = BrushWithAlpha(_theme.SecondaryText, 0x30)
        });

        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "Themes",
            FontSize = 15,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        foreach (var item in AppearanceCatalog.Themes)
        {
            var active = !isElena &&
                         string.Equals(
                             _settings.ThemeId,
                             item.Id,
                             StringComparison.OrdinalIgnoreCase);

            var button = MakeButton($"{(active ? "✓ " : "")}{item.DisplayName}");
            var capturedId = item.Id;
            button.Click += async (_, _) => await SelectThemeAsync(capturedId);
            _settingsPanel.Children.Add(button);

            _settingsPanel.Children.Add(new TextBlock
            {
                Text = item.Description,
                FontSize = 10.5,
                Margin = new Thickness(6, -4, 6, 2),
                Opacity = 0.60,
                Foreground = ThemeService.Brush(_theme.SecondaryText)
            });
        }

        _settingsPanel.Children.Add(new Border
        {
            Height = 1,
            Margin = new Thickness(0, 6, 0, 4),
            Background = BrushWithAlpha(_theme.SecondaryText, 0x30)
        });

        if (_settingsDiagnosticLevel <= 1)
        {
            StartupDiagnostics.MarkPhase("settings-diagnostic-appearance-complete");
            return FinalizeSettingsSurface();
        }

        StartupDiagnostics.Log("Settings UI: building universal color palette.");
        _settingsPanel.Children.Add(BuildUniversalColorPalettePanel());

        var isZaraPastel = !isElena &&
                          string.Equals(
                              _settings.ThemeId,
                              "zara-pastel",
                              StringComparison.OrdinalIgnoreCase);

        if (isZaraPastel)
        {
            _settingsPanel.Children.Add(new Border
            {
                Height = 1,
                Margin = new Thickness(0, 4, 0, 4),
                Background = BrushWithAlpha(_theme.SecondaryText, 0x30)
            });

            _settingsPanel.Children.Add(new TextBlock
            {
                Text = "Zara Pastel",
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = ThemeService.Brush(_theme.PrimaryText)
            });

            _glassModeCheck.Content = "Glass Mode · Compatibility Glass";
            _glassModeCheck.IsChecked = _settings.GlassMode;
            _glassModeCheck.Click -= GlassModeCheck_Click;
            _glassModeCheck.Click += GlassModeCheck_Click;
            _settingsPanel.Children.Add(_glassModeCheck);

            _settingsPanel.Children.Add(new TextBlock
            {
                Text = "در این نسخه برای پایداری، جلوه شیشه‌ای با شفافیت امن رندر می‌شود و Acrylic بومی موقتاً غیرفعال است.",
                FontSize = 10.5,
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.62,
                Foreground = ThemeService.Brush(_theme.SecondaryText)
            });
        }

        _settingsPanel.Children.Add(new Border
        {
            Height = 1,
            Margin = new Thickness(0, 4, 0, 4),
            Background = BrushWithAlpha(_theme.SecondaryText, 0x30)
        });

        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "تصویر زمینه",
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        if (isElena)
        {
            var applySeasonalBackground = MakeButton(
                _settings.UseSeasonalBackground
                    ? "↻ اعمال دوباره تصویر فصلی"
                    : "🌦 اعمال تصویر فصلی Elena");
            applySeasonalBackground.Click += async (_, _) =>
            {
                _settings.UseSeasonalBackground = true;
                _settings.BackgroundMode = "elena";
                _settingsService.Save(_settings);
                ResetSeasonCarouselPosition();
                await ApplyBackgroundAsync();
                StatusText.Text = "Season Carousel فصلی Elena فعال شد.";
            };
            _settingsPanel.Children.Add(applySeasonalBackground);
        }

        var chooseBackground = MakeButton("🖼 انتخاب عکس زمینه دلخواه");
        chooseBackground.Click += SelectCustomBackground_Click;
        _settingsPanel.Children.Add(chooseBackground);

        var clearBackground = MakeButton("حذف / خاموش کردن تصویر زمینه");
        clearBackground.Click += (_, _) =>
        {
            _settings.CustomBackgroundPath = null;
            _settings.BackgroundMode = "none";
            _settings.UseSeasonalBackground = false;
            _settingsService.Save(_settings);
            StopSeasonCarousel();
            _backgroundImage.Source = null;
            _backgroundWash.Opacity = 0;
            _backgroundPathText.Text = "بدون تصویر زمینه";
            StatusText.Text = "تصویر زمینه خاموش شد.";
        };
        _settingsPanel.Children.Add(clearBackground);

        _backgroundPathText.TextWrapping = TextWrapping.Wrap;
        _backgroundPathText.FontSize = 11;
        _backgroundPathText.Opacity = 0.65;
        _settingsPanel.Children.Add(_backgroundPathText);

        _settingsPanel.Children.Add(new TextBlock
        {
            Text = isElena ? "شدت تصویر فصلی" : "شدت عکس زمینه",
            FontSize = 12,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        var opacityRow = new Grid { ColumnSpacing = 8 };
        opacityRow.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        opacityRow.ColumnDefinitions.Add(
            new ColumnDefinition { Width = GridLength.Auto });
        opacityRow.ColumnDefinitions.Add(
            new ColumnDefinition { Width = GridLength.Auto });

        _backgroundOpacitySlider.Minimum = 0;
        _backgroundOpacitySlider.Maximum = 95;
        _backgroundOpacitySlider.StepFrequency = 1;
        _backgroundOpacitySlider.Value = Math.Round(
            Math.Clamp(_settings.BackgroundOpacity, 0, 0.95) * 100);
        _backgroundOpacitySlider.HorizontalAlignment = HorizontalAlignment.Stretch;
        _backgroundOpacitySlider.ValueChanged -= BackgroundOpacitySlider_ValueChanged;
        _backgroundOpacitySlider.ValueChanged += BackgroundOpacitySlider_ValueChanged;
        Grid.SetColumn(_backgroundOpacitySlider, 0);
        opacityRow.Children.Add(_backgroundOpacitySlider);

        _backgroundOpacityValue.Text =
            $"{Math.Round(_backgroundOpacitySlider.Value):0}%";
        _backgroundOpacityValue.MinWidth = 42;
        _backgroundOpacityValue.VerticalAlignment = VerticalAlignment.Center;
        _backgroundOpacityValue.HorizontalAlignment = HorizontalAlignment.Center;
        _backgroundOpacityValue.Foreground = ThemeService.Brush(_theme.PrimaryText);
        Grid.SetColumn(_backgroundOpacityValue, 1);
        opacityRow.Children.Add(_backgroundOpacityValue);

        var applyBackgroundOpacity = MakeButton("اعمال");
        applyBackgroundOpacity.Click += ApplyBackgroundOpacity_Click;
        Grid.SetColumn(applyBackgroundOpacity, 2);
        opacityRow.Children.Add(applyBackgroundOpacity);

        _settingsPanel.Children.Add(opacityRow);

        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "مقدار را با اسلایدر تنظیم کنید و «اعمال» را بزنید؛ بدون تعویض تم، تصویر همان لحظه به‌روزرسانی می‌شود.",
            FontSize = 10.5,
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.62,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });


        _settingsPanel.Children.Add(new Border
        {
            Height = 1,
            Margin = new Thickness(0, 6, 0, 4),
            Background = BrushWithAlpha(_theme.SecondaryText, 0x30)
        });

        if (_settingsDiagnosticLevel <= 2)
        {
            StartupDiagnostics.MarkPhase("settings-diagnostic-colors-complete");
            return FinalizeSettingsSurface();
        }

        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "فونت و تایپوگرافی",
            FontSize = 15,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "فونت‌های نصب‌شده ویندوز از کتابخانه فونت سیستم خوانده می‌شوند. اندازه، وزن و حالت نوشته نیز مستقل قابل تنظیم‌اند.",
            FontSize = 10.5,
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.65,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        StartupDiagnostics.Log("Settings UI: building lazy safe font dropdown.");

        var selectedFontFamily = string.IsNullOrWhiteSpace(_settings.FontFamilyName)
            ? "Segoe UI Variable"
            : _settings.FontFamilyName.Trim();

        var fontDropdownButton = MakeButton($"فونت: {selectedFontFamily}  ▾");
        _settingsPanel.Children.Add(fontDropdownButton);

        var fontDropdownHost = new StackPanel
        {
            Spacing = 6,
            Padding = new Thickness(8),
            Visibility = Visibility.Collapsed
        };

        var fontSearchBox = new TextBox
        {
            PlaceholderText = "جستجوی فونت...",
            FlowDirection = FlowDirection.LeftToRight
        };
        fontDropdownHost.Children.Add(fontSearchBox);

        var fontItemsPanel = new StackPanel { Spacing = 3 };
        var fontScroll = new ScrollViewer
        {
            MaxHeight = 240,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = fontItemsPanel
        };
        fontDropdownHost.Children.Add(fontScroll);

        var fontDropdownSurface = new Border
        {
            Background = BrushWithAlpha(_theme.CardBackground, 0xF0),
            BorderBrush = BrushWithAlpha(_theme.Accent, 0x90),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Child = fontDropdownHost
        };
        _settingsPanel.Children.Add(fontDropdownSurface);

        IReadOnlyList<string>? cachedInstalledFonts = null;

        void RenderFontChoices(string? filter)
        {
            fontItemsPanel.Children.Clear();

            IEnumerable<string> fonts = cachedInstalledFonts ?? new[] { selectedFontFamily };
            var query = (filter ?? string.Empty).Trim();

            var matches = fonts
                .Where(name =>
                    string.IsNullOrWhiteSpace(query) ||
                    name.Contains(query, StringComparison.CurrentCultureIgnoreCase))
                .Take(80)
                .ToArray();

            foreach (var familyName in matches)
            {
                var item = MakeButton(
                    string.Equals(
                        familyName,
                        selectedFontFamily,
                        StringComparison.CurrentCultureIgnoreCase)
                        ? $"✓ {familyName}"
                        : familyName);

                item.HorizontalContentAlignment = HorizontalAlignment.Left;
                var capturedFamily = familyName;
                item.Click += (_, _) =>
                {
                    selectedFontFamily = capturedFamily;
                    fontDropdownButton.Content = $"فونت: {selectedFontFamily}  ▾";
                    fontDropdownHost.Visibility = Visibility.Collapsed;
                };
                fontItemsPanel.Children.Add(item);
            }

            if (matches.Length == 0)
            {
                fontItemsPanel.Children.Add(new TextBlock
                {
                    Text = "فونتی پیدا نشد.",
                    Opacity = 0.6,
                    Foreground = ThemeService.Brush(_theme.SecondaryText)
                });
            }
        }

        fontSearchBox.TextChanged += (_, _) => RenderFontChoices(fontSearchBox.Text);

        fontDropdownButton.Click += async (_, _) =>
        {
            if (fontDropdownHost.Visibility == Visibility.Visible)
            {
                fontDropdownHost.Visibility = Visibility.Collapsed;
                return;
            }

            fontDropdownHost.Visibility = Visibility.Visible;

            if (cachedInstalledFonts is null)
            {
                fontItemsPanel.Children.Clear();
                fontItemsPanel.Children.Add(new TextBlock
                {
                    Text = "در حال خواندن فونت‌های نصب‌شده...",
                    Foreground = ThemeService.Brush(_theme.SecondaryText)
                });

                try
                {
                    StartupDiagnostics.MarkPhase("font-dropdown-lazy-load-start");
                    cachedInstalledFonts = await Task.Run(GetInstalledFontFamilies);

                    if (!cachedInstalledFonts.Contains(
                            selectedFontFamily,
                            StringComparer.CurrentCultureIgnoreCase))
                    {
                        cachedInstalledFonts = cachedInstalledFonts
                            .Append(selectedFontFamily)
                            .Distinct(StringComparer.CurrentCultureIgnoreCase)
                            .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
                            .ToArray();
                    }

                    StartupDiagnostics.MarkPhase("font-dropdown-lazy-load-complete");
                }
                catch (Exception ex)
                {
                    StartupDiagnostics.Log($"Lazy font list load failed: {ex}");
                    cachedInstalledFonts =
                    [
                        selectedFontFamily,
                        "Segoe UI Variable",
                        "Segoe UI",
                        "Tahoma",
                        "Arial",
                        "Times New Roman"
                    ];
                }
            }

            RenderFontChoices(fontSearchBox.Text);
        };

        var fontSizeBox = new TextBox
        {
            Header = "اندازه پایه (10 تا 24)",
            Text = Math.Clamp(_settings.FontSize, 10.0, 24.0)
                .ToString("0.#", CultureInfo.InvariantCulture),
            FlowDirection = FlowDirection.LeftToRight
        };
        _settingsPanel.Children.Add(fontSizeBox);

        var weightMode = NormalizeFontWeightMode(_settings.FontWeightMode);
        var styleMode = NormalizeFontStyleMode(_settings.FontStyleMode);

        var modeRow = new Grid { ColumnSpacing = 8 };
        modeRow.ColumnDefinitions.Add(new ColumnDefinition());
        modeRow.ColumnDefinitions.Add(new ColumnDefinition());

        var weightButton = MakeButton($"وزن: {FontWeightModeDisplayName(weightMode)}");
        weightButton.Click += (_, _) =>
        {
            weightMode = weightMode switch
            {
                "light" => "normal",
                "normal" => "semibold",
                "semibold" => "bold",
                _ => "light"
            };
            weightButton.Content = $"وزن: {FontWeightModeDisplayName(weightMode)}";
        };
        Grid.SetColumn(weightButton, 0);
        modeRow.Children.Add(weightButton);

        var styleButton = MakeButton(
            $"حالت: {(styleMode == "italic" ? "Italic" : "Normal")}");
        styleButton.Click += (_, _) =>
        {
            styleMode = styleMode == "italic" ? "normal" : "italic";
            styleButton.Content = $"حالت: {(styleMode == "italic" ? "Italic" : "Normal")}";
        };
        Grid.SetColumn(styleButton, 1);
        modeRow.Children.Add(styleButton);
        _settingsPanel.Children.Add(modeRow);

        var preview = new TextBlock
        {
            Text = "زروان · امروز یک روز تازه است — Zurvan Calendar 1405",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(2, 6, 2, 6),
            Padding = new Thickness(10),
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        };
        _settingsPanel.Children.Add(preview);

        void UpdateSafeFontPreview()
        {
            var size = double.TryParse(
                fontSizeBox.Text,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var parsedSize)
                ? Math.Clamp(parsedSize, 10.0, 24.0)
                : 14.0;

            preview.FontFamily = ResolveUserFont(selectedFontFamily);
            preview.FontSize = size;
            preview.FontWeight = ResolveUserFontWeight(
                weightMode,
                Microsoft.UI.Text.FontWeights.Normal);
            preview.FontStyle = ResolveUserFontStyle(
                styleMode,
                Windows.UI.Text.FontStyle.Normal);
        }

        var previewButton = MakeButton("پیش‌نمایش");
        previewButton.Click += (_, _) => UpdateSafeFontPreview();
        _settingsPanel.Children.Add(previewButton);

        var applyFont = MakeButton("اعمال تنظیمات فونت");
        applyFont.Click += (_, _) =>
        {
            var size = double.TryParse(
                fontSizeBox.Text,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var parsedSize)
                ? Math.Clamp(parsedSize, 10.0, 24.0)
                : 14.0;

            _settings.FontFamilyName = selectedFontFamily;
            _settings.FontSize = size;
            _settings.FontWeightMode = weightMode;
            _settings.FontStyleMode = styleMode;
            _settingsService.Save(_settings);

            ApplyUserFont(Content);
            UpdateSafeFontPreview();

            StatusText.Text =
                $"فونت «{selectedFontFamily}» · اندازه {size:0.#} · {FontWeightModeDisplayName(weightMode)} · {styleMode}";
        };
        _settingsPanel.Children.Add(applyFont);

        var resetFont = MakeButton("بازگشت تایپوگرافی به حالت پیش‌فرض");
        resetFont.Click += (_, _) =>
        {
            selectedFontFamily = "Segoe UI Variable";
            _settings.FontFamilyName = selectedFontFamily;
            _settings.FontSize = 14.0;
            _settings.FontWeightMode = "normal";
            _settings.FontStyleMode = "normal";
            _settingsService.Save(_settings);

            fontDropdownButton.Content = $"فونت: {selectedFontFamily}  ▾";
            fontSizeBox.Text = "14";
            weightMode = "normal";
            styleMode = "normal";
            weightButton.Content = "وزن: Normal";
            styleButton.Content = "حالت: Normal";
            ApplyUserFont(Content);
            UpdateSafeFontPreview();

            StatusText.Text = "فونت و تایپوگرافی به حالت پیش‌فرض برگشت.";
        };
        _settingsPanel.Children.Add(resetFont);

        _settingsPanel.Children.Add(new TextBlock
        {
            Text = "لیست فونت‌ها فقط هنگام بازکردن منو خوانده می‌شود تا Settings و startup سبک و پایدار بمانند.",
            FontSize = 10.5,
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.62,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        if (_settingsDiagnosticLevel <= 3)
        {
            StartupDiagnostics.MarkPhase("settings-diagnostic-fonts-complete");
            return FinalizeSettingsSurface();
        }

        var pictureLibraryToggle = MakeButton("🖼 کتابخانه تصاویر");
        pictureLibraryToggle.Click += async (_, _) =>
        {
            _pictureLibraryPanel.Visibility =
                _pictureLibraryPanel.Visibility == Visibility.Visible
                    ? Visibility.Collapsed
                    : Visibility.Visible;

            if (_pictureLibraryPanel.Visibility == Visibility.Visible)
                await RefreshPictureLibraryAsync();
        };
        _settingsPanel.Children.Add(pictureLibraryToggle);
        StartupDiagnostics.Log("Settings UI: building picture library panel.");
        _settingsPanel.Children.Add(BuildPictureLibraryPanel());

        var openPictures = MakeButton("📁 باز کردن پوشه picture در Explorer");
        openPictures.Click += (_, _) => OpenFolderInExplorer(_themeService.PictureRoot);
        _settingsPanel.Children.Add(openPictures);


        var aboutToggle = MakeButton("ℹ About Us");
        aboutToggle.Click += (_, _) =>
            _aboutUsPanel.Visibility =
                _aboutUsPanel.Visibility == Visibility.Visible
                    ? Visibility.Collapsed
                    : Visibility.Visible;
        _settingsPanel.Children.Add(aboutToggle);
        StartupDiagnostics.Log("Settings UI: building About panel.");
        _settingsPanel.Children.Add(BuildAboutUsPanel());

        StartupDiagnostics.MarkPhase("settings-diagnostic-media-complete");
        return FinalizeSettingsSurface();
    }

    private FrameworkElement FinalizeSettingsSurface()
    {
        _settingsSurface ??= new Border
        {
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1)
        };
        _settingsSurface.Background = IsLiquidGlassActive()
            ? CreateLiquidGlassBrush(_theme.CardBackground, 0.18, 0xA8)
            : BrushWithAlpha(_theme.CardBackground, 0xE0);
        _settingsSurface.BorderBrush = ThemeService.Brush(_theme.Accent);
        if (!ReferenceEquals(_settingsSurface.Child, _settingsPanel))
            _settingsSurface.Child = _settingsPanel;
        return _settingsSurface;
    }

    private FrameworkElement BuildUniversalColorPalettePanel()
    {
        var root = new StackPanel
        {
            Spacing = 8,
            Padding = new Thickness(8)
        };

        root.Children.Add(new TextBlock
        {
            Text = "🎨 پالت رنگ و Accent",
            FontSize = 15,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        root.Children.Add(new TextBlock
        {
            Text = "رنگ‌های این بخش روی ظاهر انتخاب‌شده override می‌شوند. هر Theme پالت مستقل خودش را دارد و Elena برای هر فصل یک پالت جدا نگه می‌دارد.",
            FontSize = 10.5,
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.64,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        var editorHost = new StackPanel { Spacing = 7 };

        if (string.Equals(
                _settings.AppearanceMode,
                "elena",
                StringComparison.OrdinalIgnoreCase))
        {
            _paletteEditorMonth = _paletteEditorMonth switch
            {
                >= 1 and <= 3 => 1,
                >= 4 and <= 6 => 4,
                >= 7 and <= 9 => 7,
                >= 10 and <= 12 => 10,
                _ => _month switch
                {
                    <= 3 => 1,
                    <= 6 => 4,
                    <= 9 => 7,
                    _ => 10
                }
            };

            var seasonPicker = new ComboBox
            {
                Header = "پالت فصل",
                HorizontalAlignment = HorizontalAlignment.Stretch,
                ItemsSource = new[] { "بهار", "تابستان", "پاییز", "زمستان" },
                SelectedIndex = _paletteEditorMonth switch
                {
                    1 => 0,
                    4 => 1,
                    7 => 2,
                    _ => 3
                }
            };

            seasonPicker.SelectionChanged += (_, _) =>
            {
                _paletteEditorMonth = seasonPicker.SelectedIndex switch
                {
                    0 => 1,
                    1 => 4,
                    2 => 7,
                    _ => 10
                };

                BuildColorPaletteEditor(editorHost, _paletteEditorMonth);
            };

            root.Children.Add(seasonPicker);
        }
        else
        {
            _paletteEditorMonth = _month;
        }

        BuildColorPaletteEditor(editorHost, _paletteEditorMonth);
        root.Children.Add(editorHost);

        return new Border
        {
            Background = BrushWithAlpha(_theme.CardBackground, 0x84),
            BorderBrush = BrushWithAlpha(_theme.Accent, 0x74),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Child = root
        };
    }

    private void BuildColorPaletteEditor(
        StackPanel host,
        int paletteMonth)
    {
        host.Children.Clear();

        var paletteKey = ThemeService.GetColorPaletteKey(
            _settings,
            paletteMonth);

        var defaults = _themeService.ResolveBaseAppearance(
            _settings,
            paletteMonth);

        var effective = _themeService.ResolveAppearance(
            _settings,
            paletteMonth);

        var title = paletteKey switch
        {
            "elena-spring" => "Elena · بهار",
            "elena-summer" => "Elena · تابستان",
            "elena-autumn" => "Elena · پاییز",
            "elena-winter" => "Elena · زمستان",
            _ => defaults.DisplayName
        };

        host.Children.Add(new TextBlock
        {
            Text = $"پالت فعال: {title}",
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        host.Children.Add(CreateColorRoleEditor(
            "Accent کلی رابط",
            "accent",
            effective.Accent,
            defaults.Accent,
            paletteKey,
            paletteMonth));

        host.Children.Add(CreateColorRoleEditor(
            "روز انتخاب‌شده",
            "selected-day",
            effective.SelectedDay,
            defaults.SelectedDay,
            paletteKey,
            paletteMonth));

        host.Children.Add(CreateColorRoleEditor(
            "تعطیلات رسمی",
            "holiday",
            effective.HolidayText,
            defaults.HolidayText,
            paletteKey,
            paletteMonth));

        host.Children.Add(CreateColorRoleEditor(
            "پنل‌ها",
            "panel",
            effective.PanelBackground,
            defaults.PanelBackground,
            paletteKey,
            paletteMonth));

        host.Children.Add(CreateColorRoleEditor(
            "کارت‌ها",
            "card",
            effective.CardBackground,
            defaults.CardBackground,
            paletteKey,
            paletteMonth));

        host.Children.Add(CreateColorRoleEditor(
            "جدول و هدر روزهای تقویم",
            "calendar",
            effective.WeekdayColors.FirstOrDefault() ?? effective.CardBackground,
            defaults.WeekdayColors.FirstOrDefault() ?? defaults.CardBackground,
            paletteKey,
            paletteMonth));

        var resetAll = MakeButton("بازنشانی کل پالت این حالت");
        resetAll.Click += async (_, _) =>
        {
            _settings.ColorOverrides.Remove(paletteKey);
            _settingsService.Save(_settings);

            if (string.Equals(
                    ThemeService.GetColorPaletteKey(_settings, _month),
                    paletteKey,
                    StringComparison.OrdinalIgnoreCase))
            {
                await ApplyAppearanceAsync();
            }
            else
            {
                BuildColorPaletteEditor(host, paletteMonth);
                StatusText.Text = $"پالت {title} به رنگ‌های پیش‌فرض بازگشت.";
            }
        };
        host.Children.Add(resetAll);
    }

    private FrameworkElement CreateColorRoleEditor(
        string label,
        string role,
        string effectiveColor,
        string defaultColor,
        string paletteKey,
        int paletteMonth)
    {
        // Do not use the native WinUI ColorPicker here. It previously caused a
        // native compositor termination on the affected machine. This picker is
        // fully custom and uses only Canvas/Border/gradient primitives.
        const double svWidth = 210;
        const double svHeight = 145;
        const double hueWidth = 20;
        const double markerSize = 14;

        var normalizedInitial = ThemeService.NormalizeHexColor(effectiveColor);
        var initialColor = ThemeService.ParseColor(normalizedInitial);
        var (hue, saturation, value) = ColorToHsv(initialColor);
        var alpha = initialColor.A;
        var currentColor = initialColor;
        var suppressHexChange = false;
        var svDragging = false;
        var hueDragging = false;

        var root = new StackPanel
        {
            Spacing = 6,
            Margin = new Thickness(0, 3, 0, 6)
        };

        var header = new Grid { ColumnSpacing = 8 };
        header.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(
            new ColumnDefinition { Width = GridLength.Auto });

        var labelBlock = new TextBlock
        {
            Text = label,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        };
        Grid.SetColumn(labelBlock, 0);
        header.Children.Add(labelBlock);

        var colorButton = new Button
        {
            Content = normalizedInitial,
            MinWidth = 126,
            HorizontalAlignment = HorizontalAlignment.Right,
            Background = new SolidColorBrush(initialColor),
            Foreground = ContrastBrush(normalizedInitial),
            BorderBrush = BrushWithAlpha(_theme.PrimaryText, 0x48),
            BorderThickness = new Thickness(1)
        };
        ToolTipService.SetToolTip(
            colorButton,
            "باز کردن انتخاب‌گر رنگ");
        Grid.SetColumn(colorButton, 1);
        header.Children.Add(colorButton);
        root.Children.Add(header);

        var pickerPanel = new StackPanel
        {
            Spacing = 8,
            Padding = new Thickness(9),
            Visibility = Visibility.Collapsed
        };

        var pickerGrid = new Grid
        {
            ColumnSpacing = 10,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        pickerGrid.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(svWidth) });
        pickerGrid.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(hueWidth) });

        var svCanvas = new Canvas
        {
            Width = svWidth,
            Height = svHeight,
            HorizontalAlignment = HorizontalAlignment.Left
        };

        var hueBase = new Border
        {
            Width = svWidth,
            Height = svHeight,
            CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(
                HsvToColor(hue, 1, 1, 255))
        };
        Canvas.SetLeft(hueBase, 0);
        Canvas.SetTop(hueBase, 0);
        svCanvas.Children.Add(hueBase);

        var whiteGradient = new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(1, 0)
        };
        whiteGradient.GradientStops.Add(
            new GradientStop
            {
                Color = Windows.UI.Color.FromArgb(255, 255, 255, 255),
                Offset = 0
            });
        whiteGradient.GradientStops.Add(
            new GradientStop
            {
                Color = Windows.UI.Color.FromArgb(0, 255, 255, 255),
                Offset = 1
            });

        var whiteLayer = new Border
        {
            Width = svWidth,
            Height = svHeight,
            CornerRadius = new CornerRadius(6),
            Background = whiteGradient
        };
        Canvas.SetLeft(whiteLayer, 0);
        Canvas.SetTop(whiteLayer, 0);
        svCanvas.Children.Add(whiteLayer);

        var blackGradient = new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(0, 1)
        };
        blackGradient.GradientStops.Add(
            new GradientStop
            {
                Color = Windows.UI.Color.FromArgb(0, 0, 0, 0),
                Offset = 0
            });
        blackGradient.GradientStops.Add(
            new GradientStop
            {
                Color = Windows.UI.Color.FromArgb(255, 0, 0, 0),
                Offset = 1
            });

        var blackLayer = new Border
        {
            Width = svWidth,
            Height = svHeight,
            CornerRadius = new CornerRadius(6),
            Background = blackGradient
        };
        Canvas.SetLeft(blackLayer, 0);
        Canvas.SetTop(blackLayer, 0);
        svCanvas.Children.Add(blackLayer);

        var svMarker = new Microsoft.UI.Xaml.Shapes.Ellipse
        {
            Width = markerSize,
            Height = markerSize,
            Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(18, 0, 0, 0)),
            Stroke = new SolidColorBrush(Colors.White),
            StrokeThickness = 2
        };
        svCanvas.Children.Add(svMarker);

        Grid.SetColumn(svCanvas, 0);
        pickerGrid.Children.Add(svCanvas);

        var hueCanvas = new Canvas
        {
            Width = hueWidth,
            Height = svHeight,
            HorizontalAlignment = HorizontalAlignment.Left
        };

        var hueGradient = new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(0, 1)
        };

        var hueStops = new[]
        {
            (0.0,   Windows.UI.Color.FromArgb(255, 255, 0, 0)),
            (1.0/6, Windows.UI.Color.FromArgb(255, 255, 255, 0)),
            (2.0/6, Windows.UI.Color.FromArgb(255, 0, 255, 0)),
            (3.0/6, Windows.UI.Color.FromArgb(255, 0, 255, 255)),
            (4.0/6, Windows.UI.Color.FromArgb(255, 0, 0, 255)),
            (5.0/6, Windows.UI.Color.FromArgb(255, 255, 0, 255)),
            (1.0,   Windows.UI.Color.FromArgb(255, 255, 0, 0))
        };
        foreach (var (offset, color) in hueStops)
            hueGradient.GradientStops.Add(
                new GradientStop { Color = color, Offset = offset });

        var hueStrip = new Border
        {
            Width = hueWidth,
            Height = svHeight,
            CornerRadius = new CornerRadius(6),
            Background = hueGradient
        };
        Canvas.SetLeft(hueStrip, 0);
        Canvas.SetTop(hueStrip, 0);
        hueCanvas.Children.Add(hueStrip);

        var hueMarker = new Border
        {
            Width = hueWidth + 8,
            Height = 5,
            CornerRadius = new CornerRadius(2),
            Background = new SolidColorBrush(Colors.White),
            BorderBrush = new SolidColorBrush(Colors.Black),
            BorderThickness = new Thickness(1)
        };
        Canvas.SetLeft(hueMarker, -4);
        hueCanvas.Children.Add(hueMarker);

        Grid.SetColumn(hueCanvas, 1);
        pickerGrid.Children.Add(hueCanvas);
        pickerPanel.Children.Add(pickerGrid);

        var valueRow = new Grid { ColumnSpacing = 8 };
        valueRow.ColumnDefinitions.Add(
            new ColumnDefinition { Width = GridLength.Auto });
        valueRow.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var preview = new Border
        {
            Width = 42,
            Height = 34,
            CornerRadius = new CornerRadius(7),
            Background = new SolidColorBrush(currentColor),
            BorderBrush = BrushWithAlpha(_theme.PrimaryText, 0x55),
            BorderThickness = new Thickness(1)
        };
        Grid.SetColumn(preview, 0);
        valueRow.Children.Add(preview);

        var hexBox = new TextBox
        {
            Text = normalizedInitial,
            Header = "HEX",
            PlaceholderText = "#RRGGBB یا #AARRGGBB",
            FlowDirection = FlowDirection.LeftToRight,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        Grid.SetColumn(hexBox, 1);
        valueRow.Children.Add(hexBox);
        pickerPanel.Children.Add(valueRow);

        var actionRow = new Grid { ColumnSpacing = 8 };
        actionRow.ColumnDefinitions.Add(new ColumnDefinition());
        actionRow.ColumnDefinitions.Add(new ColumnDefinition());

        var apply = MakeButton("اعمال رنگ");
        Grid.SetColumn(apply, 0);
        actionRow.Children.Add(apply);

        var reset = MakeButton("پیش‌فرض");
        Grid.SetColumn(reset, 1);
        actionRow.Children.Add(reset);
        pickerPanel.Children.Add(actionRow);

        var pickerSurface = new Border
        {
            Background = BrushWithAlpha(_theme.CardBackground, 0xF4),
            BorderBrush = BrushWithAlpha(_theme.Accent, 0x88),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Child = pickerPanel
        };
        root.Children.Add(pickerSurface);

        void UpdateVisuals(bool updateHex = true)
        {
            currentColor = HsvToColor(hue, saturation, value, alpha);

            hueBase.Background = new SolidColorBrush(
                HsvToColor(hue, 1, 1, 255));

            preview.Background = new SolidColorBrush(currentColor);

            var hex = ThemeService.ColorToHex(currentColor);
            PreviewColorOverrideLive(paletteKey, role, hex);
            colorButton.Content = hex;
            colorButton.Background = new SolidColorBrush(currentColor);
            colorButton.Foreground = ContrastBrush(hex);

            Canvas.SetLeft(
                svMarker,
                Math.Clamp(
                    saturation * svWidth - markerSize / 2,
                    -1,
                    svWidth - markerSize + 1));
            Canvas.SetTop(
                svMarker,
                Math.Clamp(
                    (1 - value) * svHeight - markerSize / 2,
                    -1,
                    svHeight - markerSize + 1));

            Canvas.SetTop(
                hueMarker,
                Math.Clamp(
                    (hue / 360.0) * svHeight - 2.5,
                    -1,
                    svHeight - 4));

            if (updateHex)
            {
                suppressHexChange = true;
                hexBox.Text = hex;
                suppressHexChange = false;
            }
        }

        void SetFromColor(Windows.UI.Color color)
        {
            alpha = color.A;
            (hue, saturation, value) = ColorToHsv(color);
            UpdateVisuals();
        }

        void UpdateSvFromPoint(Windows.Foundation.Point point)
        {
            saturation = Math.Clamp(point.X / svWidth, 0, 1);
            value = 1 - Math.Clamp(point.Y / svHeight, 0, 1);
            UpdateVisuals();
        }

        void UpdateHueFromPoint(Windows.Foundation.Point point)
        {
            hue = Math.Clamp(point.Y / svHeight, 0, 1) * 359.999;
            UpdateVisuals();
        }

        svCanvas.PointerPressed += (_, e) =>
        {
            svDragging = true;
            svCanvas.CapturePointer(e.Pointer);
            UpdateSvFromPoint(e.GetCurrentPoint(svCanvas).Position);
        };
        svCanvas.PointerMoved += (_, e) =>
        {
            if (svDragging)
                UpdateSvFromPoint(e.GetCurrentPoint(svCanvas).Position);
        };
        svCanvas.PointerReleased += async (_, e) =>
        {
            svDragging = false;
            svCanvas.ReleasePointerCapture(e.Pointer);
            UpdateSvFromPoint(e.GetCurrentPoint(svCanvas).Position);

            var normalized = ThemeService.ColorToHex(currentColor);
            SetColorOverride(paletteKey, role, normalized);
            _settingsService.Save(_settings);
            await ApplyColorOverrideSafelyAsync(
                paletteKey,
                label,
                paletteMonth);
        };
        svCanvas.PointerCanceled += (_, e) =>
        {
            svDragging = false;
            svCanvas.ReleasePointerCapture(e.Pointer);
        };

        hueCanvas.PointerPressed += (_, e) =>
        {
            hueDragging = true;
            hueCanvas.CapturePointer(e.Pointer);
            UpdateHueFromPoint(e.GetCurrentPoint(hueCanvas).Position);
        };
        hueCanvas.PointerMoved += (_, e) =>
        {
            if (hueDragging)
                UpdateHueFromPoint(e.GetCurrentPoint(hueCanvas).Position);
        };
        hueCanvas.PointerReleased += async (_, e) =>
        {
            hueDragging = false;
            hueCanvas.ReleasePointerCapture(e.Pointer);
            UpdateHueFromPoint(e.GetCurrentPoint(hueCanvas).Position);

            var normalized = ThemeService.ColorToHex(currentColor);
            SetColorOverride(paletteKey, role, normalized);
            _settingsService.Save(_settings);
            await ApplyColorOverrideSafelyAsync(
                paletteKey,
                label,
                paletteMonth);
        };
        hueCanvas.PointerCanceled += (_, e) =>
        {
            hueDragging = false;
            hueCanvas.ReleasePointerCapture(e.Pointer);
        };

        hexBox.TextChanged += (_, _) =>
        {
            if (suppressHexChange)
                return;

            if (!TryNormalizeHexInput(hexBox.Text, out var normalized))
                return;

            SetFromColor(ThemeService.ParseColor(normalized));
        };

        colorButton.Click += (_, _) =>
        {
            pickerPanel.Visibility =
                pickerPanel.Visibility == Visibility.Visible
                    ? Visibility.Collapsed
                    : Visibility.Visible;

            if (pickerPanel.Visibility == Visibility.Visible)
                UpdateVisuals();
        };

        apply.Click += async (_, _) =>
        {
            if (!TryNormalizeHexInput(hexBox.Text, out var normalized))
            {
                StatusText.Text =
                    "کد رنگ معتبر نیست. نمونه: #2E7D32 یا #FF2E7D32";
                return;
            }

            SetColorOverride(paletteKey, role, normalized);
            _settingsService.Save(_settings);
            SetFromColor(ThemeService.ParseColor(normalized));

            await ApplyColorOverrideSafelyAsync(
                paletteKey,
                label,
                paletteMonth);
        };

        reset.Click += async (_, _) =>
        {
            ClearColorOverride(paletteKey, role);
            _settingsService.Save(_settings);

            SetFromColor(ThemeService.ParseColor(defaultColor));

            await ApplyColorOverrideSafelyAsync(
                paletteKey,
                label,
                paletteMonth);
        };

        root.Children.Add(new TextBlock
        {
            Text = $"پیش‌فرض: {ThemeService.NormalizeHexColor(defaultColor)}",
            FontSize = 9.5,
            Opacity = 0.55,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        UpdateVisuals();
        return root;
    }

    private static (double Hue, double Saturation, double Value) ColorToHsv(
        Windows.UI.Color color)
    {
        var r = color.R / 255.0;
        var g = color.G / 255.0;
        var b = color.B / 255.0;

        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;

        double hue;
        if (delta < 0.000001)
        {
            hue = 0;
        }
        else if (Math.Abs(max - r) < 0.000001)
        {
            hue = 60 * (((g - b) / delta) % 6);
        }
        else if (Math.Abs(max - g) < 0.000001)
        {
            hue = 60 * (((b - r) / delta) + 2);
        }
        else
        {
            hue = 60 * (((r - g) / delta) + 4);
        }

        if (hue < 0)
            hue += 360;

        var saturation = max <= 0 ? 0 : delta / max;
        return (hue, saturation, max);
    }

    private static Windows.UI.Color HsvToColor(
        double hue,
        double saturation,
        double value,
        byte alpha = 255)
    {
        hue = ((hue % 360) + 360) % 360;
        saturation = Math.Clamp(saturation, 0, 1);
        value = Math.Clamp(value, 0, 1);

        var chroma = value * saturation;
        var x = chroma * (1 - Math.Abs((hue / 60.0 % 2) - 1));
        var m = value - chroma;

        double r1;
        double g1;
        double b1;

        if (hue < 60)
            (r1, g1, b1) = (chroma, x, 0);
        else if (hue < 120)
            (r1, g1, b1) = (x, chroma, 0);
        else if (hue < 180)
            (r1, g1, b1) = (0, chroma, x);
        else if (hue < 240)
            (r1, g1, b1) = (0, x, chroma);
        else if (hue < 300)
            (r1, g1, b1) = (x, 0, chroma);
        else
            (r1, g1, b1) = (chroma, 0, x);

        return Windows.UI.Color.FromArgb(
            alpha,
            (byte)Math.Round((r1 + m) * 255),
            (byte)Math.Round((g1 + m) * 255),
            (byte)Math.Round((b1 + m) * 255));
    }

    private static bool TryNormalizeHexInput(string? value, out string normalized)
    {
        normalized = string.Empty;
        var raw = (value ?? string.Empty).Trim();

        if (raw.StartsWith("#", StringComparison.Ordinal))
            raw = raw[1..];

        if (raw.Length is not (6 or 8) || raw.Any(ch => !Uri.IsHexDigit(ch)))
            return false;

        normalized = "#" + raw.ToUpperInvariant();
        return true;
    }

    private Task ApplyColorOverrideSafelyAsync(
        string paletteKey,
        string label,
        int paletteMonth)
    {
        try
        {
            StartupDiagnostics.MarkPhase("safe-color-apply-start");

            if (string.Equals(
                    ThemeService.GetColorPaletteKey(_settings, _month),
                    paletteKey,
                    StringComparison.OrdinalIgnoreCase))
            {
                _theme = _themeService.ResolveAppearance(_settings, _month);
                ApplyAppearanceBrushesOnly();
                RefreshLiveCalendarTheme();
            }

            StartupDiagnostics.MarkPhase("safe-color-apply-complete");
            StatusText.Text = $"رنگ «{label}» برای {paletteKey} ذخیره و اعمال شد.";
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Safe color apply failed: {ex}");
            StatusText.Text =
                "رنگ ذخیره شد، اما بازآرایی زنده انجام نشد؛ برنامه را دوباره باز کنید.";
        }

        return Task.CompletedTask;
    }

    private void PreviewColorOverrideLive(
        string paletteKey,
        string role,
        string color)
    {
        if (!string.Equals(
                ThemeService.GetColorPaletteKey(_settings, _month),
                paletteKey,
                StringComparison.OrdinalIgnoreCase))
            return;

        var now = Environment.TickCount64;
        if (now - _lastLiveColorPreviewTick < 32)
            return;
        _lastLiveColorPreviewTick = now;

        var normalized = ThemeService.NormalizeHexColor(color);

        switch (role)
        {
            case "accent":
                _theme.Accent = normalized;
                break;
            case "selected-day":
                _theme.SelectedDay = normalized;
                break;
            case "holiday":
                _theme.HolidayText = normalized;
                break;
            case "panel":
                _theme.PanelBackground = normalized;
                break;
            case "card":
                _theme.CardBackground = normalized;
                break;
            case "calendar":
                _theme.WeekdayColors = Enumerable.Repeat(normalized, 7).ToArray();
                break;
        }

        RefreshLiveColorRole(role);
    }

    private void RefreshLiveColorRole(string role)
    {
        try
        {
            switch (role)
            {
                case "accent":
                    if (_leftPanelSurface is not null)
                        _leftPanelSurface.BorderBrush = ThemeService.Brush(_theme.Accent);
                    if (_rightPanelSurface is not null)
                        _rightPanelSurface.BorderBrush = ThemeService.Brush(_theme.Accent);
                    if (_settingsSurface is not null)
                        _settingsSurface.BorderBrush = ThemeService.Brush(_theme.Accent);
                    if (_accentSubmenuSurface is not null)
                        _accentSubmenuSurface.BorderBrush =
                            BrushWithAlpha(_theme.Accent, 0x80);
                    ApplyGenericTheme(Content);
                    RefreshLiveCalendarTheme();
                    break;

                case "selected-day":
                    RefreshLiveCalendarTheme();
                    break;

                case "holiday":
                    foreach (var label in _weekdayHeaderLabels.Select((x, i) => (x, i)))
                        if (label.i == 6)
                            label.x.Foreground = ThemeService.Brush(_theme.HolidayText);

                    foreach (var pair in _calendarDayNumberLabels)
                    {
                        var holiday =
                            pair.Key.DayOfWeek == DayOfWeek.Friday ||
                            _calendarHolidayDates.Contains(pair.Key);
                        if (holiday)
                            pair.Value.Foreground = ThemeService.Brush(_theme.HolidayText);
                    }

                    foreach (var text in _calendarHolidayOccasionLabels)
                        text.Foreground = ThemeService.Brush(_theme.HolidayText);
                    foreach (var text in _selectedHolidayOccasionLabels)
                        text.Foreground = ThemeService.Brush(_theme.HolidayText);
                    foreach (var (card, isHoliday) in _selectedOccasionCards)
                        if (isHoliday)
                            card.BorderBrush = ThemeService.Brush(_theme.HolidayText);
                    break;

                case "panel":
                    if (_leftPanelSurface is not null)
                        _leftPanelSurface.Background = CreateSideSurfaceBrush();
                    if (_rightPanelSurface is not null)
                        _rightPanelSurface.Background = CreateSideSurfaceBrush();
                    if (_aboutUsSurface is not null)
                        _aboutUsSurface.Background =
                            BrushWithAlpha(_theme.PanelBackground, 0xA0);
                    break;

                case "card":
                    if (_settingsSurface is not null)
                        _settingsSurface.Background =
                            BrushWithAlpha(_theme.CardBackground, 0xE0);
                    if (_pictureLibrarySurface is not null)
                        _pictureLibrarySurface.Background =
                            BrushWithAlpha(_theme.CardBackground, 0x72);
                    foreach (var (card, _) in _selectedOccasionCards)
                        card.Background = ThemeService.Brush(_theme.CardBackground);
                    break;

                case "calendar":
                    RefreshLiveCalendarTheme();
                    break;
            }
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Live color repaint skipped: {ex.Message}");
        }
    }

    private void RefreshLiveCalendarTheme()
    {
        UpdateWeekdayHeaderAppearance();

        foreach (var pair in _calendarCellButtons)
        {
            var date = pair.Key;
            var button = pair.Value;
            var column = Grid.GetColumn(button);
            var selected = date == _selected;

            button.Background = CreateCalendarCellBrush(
                selected ? _theme.SelectedDay : GetWeekdayColor(column),
                selected);

            // Calendar number typography and holiday color are applied
            // after the loop according to the saved first/second/third order.
        }

        ApplyCalendarOrderTypography();

        foreach (var text in _calendarHolidayOccasionLabels)
            text.Foreground = ThemeService.Brush(_theme.HolidayText);
        foreach (var text in _selectedHolidayOccasionLabels)
            text.Foreground = ThemeService.Brush(_theme.HolidayText);

        foreach (var (card, isHoliday) in _selectedOccasionCards)
        {
            card.Background = ThemeService.Brush(_theme.CardBackground);
            card.BorderBrush = ThemeService.Brush(
                isHoliday ? _theme.HolidayText : _theme.Accent);
        }
    }

    private void SetColorOverride(
        string paletteKey,
        string role,
        string color)
    {
        _settings.ColorOverrides ??=
            new Dictionary<string, AppearanceColorOverrides>();

        if (!_settings.ColorOverrides.TryGetValue(
                paletteKey,
                out var custom) ||
            custom is null)
        {
            custom = new AppearanceColorOverrides();
            _settings.ColorOverrides[paletteKey] = custom;
        }

        var normalized = ThemeService.NormalizeHexColor(color);

        switch (role)
        {
            case "accent":
                custom.Accent = normalized;
                break;
            case "selected-day":
                custom.SelectedDay = normalized;
                break;
            case "holiday":
                custom.Holiday = normalized;
                break;
            case "panel":
                custom.Panel = normalized;
                break;
            case "card":
                custom.Card = normalized;
                break;
            case "calendar":
                custom.Calendar = normalized;
                break;
        }
    }

    private void ClearColorOverride(
        string paletteKey,
        string role)
    {
        if (_settings.ColorOverrides is null ||
            !_settings.ColorOverrides.TryGetValue(
                paletteKey,
                out var custom) ||
            custom is null)
            return;

        switch (role)
        {
            case "accent":
                custom.Accent = null;
                break;
            case "selected-day":
                custom.SelectedDay = null;
                break;
            case "holiday":
                custom.Holiday = null;
                break;
            case "panel":
                custom.Panel = null;
                break;
            case "card":
                custom.Card = null;
                break;
            case "calendar":
                custom.Calendar = null;
                break;
        }

        if (custom.IsEmpty())
            _settings.ColorOverrides.Remove(paletteKey);
    }

    private static SolidColorBrush ContrastBrush(string color)
    {
        var parsed = ThemeService.ParseColor(color);
        var luminance =
            (0.299 * parsed.R + 0.587 * parsed.G + 0.114 * parsed.B) / 255.0;

        return new SolidColorBrush(
            luminance > 0.58
                ? Colors.Black
                : Colors.White);
    }

    private FrameworkElement BuildElenaAccentSubmenu()
    {
        _accentSubmenuPanel.Children.Clear();
        _accentSubmenuPanel.Spacing = 6;
        _accentSubmenuPanel.Padding = new Thickness(8);
        _accentSubmenuPanel.Visibility = Visibility.Collapsed;

        _accentSubmenuPanel.Children.Add(new TextBlock
        {
            Text = "Accent کلی تم",
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        foreach (var accent in AppearanceCatalog.ElenaAccents)
        {
            var active = string.Equals(
                accent.Id,
                _settings.ElenaAccentId,
                StringComparison.OrdinalIgnoreCase);

            var previewColor = string.Equals(
                    accent.Id,
                    "seasonal",
                    StringComparison.OrdinalIgnoreCase)
                ? AppearanceCatalog.GetSeasonalAccent(_month).Accent
                : accent.Accent;

            var button = new Button
            {
                Content = $"{(active ? "✓ " : "")}{accent.DisplayName}",
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Background = ThemeService.Brush(previewColor),
                Foreground = new SolidColorBrush(Colors.White),
                BorderThickness = new Thickness(0)
            };

            var capturedId = accent.Id;
            button.Click += async (_, _) => await SelectElenaAccentAsync(capturedId);
            _accentSubmenuPanel.Children.Add(button);
        }

        _accentSubmenuPanel.Children.Add(new Border
        {
            Height = 1,
            Margin = new Thickness(0, 5, 0, 5),
            Background = BrushWithAlpha(_theme.SecondaryText, 0x38)
        });

        _accentSubmenuPanel.Children.Add(new TextBlock
        {
            Text = "رنگ روز انتخاب‌شده",
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        _accentSubmenuPanel.Children.Add(new TextBlock
        {
            Text = "این رنگ مستقل از Accent کلی است و فقط خانه روز انتخاب‌شده را مشخص می‌کند.",
            FontSize = 10.5,
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.62,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        foreach (var dayColor in AppearanceCatalog.ElenaDayColors)
        {
            var active = string.Equals(
                dayColor.Id,
                _settings.ElenaDayAccentId,
                StringComparison.OrdinalIgnoreCase);

            var previewColor = string.Equals(
                    dayColor.Id,
                    "seasonal",
                    StringComparison.OrdinalIgnoreCase)
                ? AppearanceCatalog.GetSeasonalDayColor(_month).Color
                : dayColor.Color;

            var button = new Button
            {
                Content = $"{(active ? "✓ " : "")}{dayColor.DisplayName}",
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Background = ThemeService.Brush(previewColor),
                Foreground = new SolidColorBrush(Colors.White),
                BorderThickness = new Thickness(0)
            };

            var capturedId = dayColor.Id;
            button.Click += async (_, _) =>
                await SelectElenaDayAccentAsync(capturedId);
            _accentSubmenuPanel.Children.Add(button);
        }

        _accentSubmenuSurface ??= new Border
        {
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1)
        };
        _accentSubmenuSurface.Background = BrushWithAlpha("#FFFFFFFF", 0x62);
        _accentSubmenuSurface.BorderBrush = BrushWithAlpha(_theme.Accent, 0x80);
        if (_accentSubmenuSurface.Child is null)
            _accentSubmenuSurface.Child = _accentSubmenuPanel;
        return _accentSubmenuSurface;
    }

    private FrameworkElement BuildAboutUsPanel()
    {
        _aboutUsPanel.Children.Clear();
        _aboutUsPanel.Spacing = 10;
        _aboutUsPanel.Padding = new Thickness(12);
        _aboutUsPanel.Visibility = Visibility.Collapsed;

        var version = typeof(MainWindow).Assembly.GetName().Version?.ToString()
                      ?? "development";

        _aboutUsPanel.Children.Add(new TextBlock
        {
            Text = "About",
            FontSize = 20,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        _aboutUsPanel.Children.Add(new TextBlock
        {
            Text = "Created by Behdad Badfar",
            FontSize = 14,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        _aboutUsPanel.Children.Add(new TextBlock
        {
            Text = "Made with love in Iran 🇮🇷",
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        _aboutUsPanel.Children.Add(new TextBlock
        {
            Text = $"Zurvan · Version {version}",
            FontSize = 11,
            Opacity = 0.62,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        AddAboutParagraph(
            "Every project begins with an idea, but bringing an idea to life takes time, patience, countless attempts, and someone who stays beside you through all of it.");

        AddAboutParagraph("This project is a reflection of that journey.");

        _aboutUsPanel.Children.Add(new TextBlock
        {
            Text = "Special Thanks",
            FontSize = 17,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            Margin = new Thickness(0, 8, 0, 0),
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        _aboutUsPanel.Children.Add(new TextBlock
        {
            Text = "To my partner,sweet lovely elaa",
            FontSize = 14,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.Accent)
        });

        AddAboutParagraph(
            "Thank you for standing beside me through every idea, every challenge, every late night, and every moment when things didn't go as planned.");

        AddAboutParagraph(
            "Your patience, encouragement, and support have been an important part of this journey. Even when you weren't directly involved in the work, your presence made it easier to keep going.");

        AddAboutParagraph(
            "This project may carry my name as its creator, but a part of the journey behind it belongs to you too.");

        _aboutUsPanel.Children.Add(new TextBlock
        {
            Text = "Thank you for believing in me, supporting me, and being part of this journey. ❤️",
            TextWrapping = TextWrapping.Wrap,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        _aboutUsPanel.Children.Add(new TextBlock
        {
            Text = "Built with passion.\nMade with love.\nFrom Iran, with ❤️",
            TextWrapping = TextWrapping.Wrap,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Margin = new Thickness(0, 8, 0, 0),
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        _aboutUsSurface ??= new Border
        {
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1)
        };
        _aboutUsSurface.Background = IsLiquidGlassActive()
            ? CreateLiquidGlassBrush(_theme.PanelBackground, 0.16, 0x98)
            : BrushWithAlpha(_theme.PanelBackground, 0xA0);
        _aboutUsSurface.BorderBrush = BrushWithAlpha(_theme.Accent, 0x88);
        if (_aboutUsSurface.Child is null)
            _aboutUsSurface.Child = _aboutUsPanel;
        return _aboutUsSurface;
    }

    private void AddAboutParagraph(string text)
    {
        _aboutUsPanel.Children.Add(new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            LineHeight = 19,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });
    }

    private async Task SelectElenaModeAsync()
    {
        var snapshot = CaptureAppearanceSettings();

        try
        {
            StartupDiagnostics.Log("Appearance switch requested: Elena Mode.");

            _settings.AppearanceMode = "elena";
            _settings.BackgroundMode = "none";
            _settings.UseSeasonalBackground = true;

            if (_settings.BackgroundOpacity < 0.45)
                _settings.BackgroundOpacity = 0.62;

            _settingsService.Save(_settings);
            await ApplyAppearanceAsync();
            ResetSeasonCarouselPosition();
            await ApplyBackgroundAsync();

            StartupDiagnostics.Log("Appearance switch completed: Elena Mode.");
        }
        catch (Exception ex)
        {
            await RecoverAppearanceAsync(snapshot, ex, "Elena Mode");
        }
    }

    private async Task SelectElenaAccentAsync(string accentId)
    {
        var snapshot = CaptureAppearanceSettings();

        try
        {
            StartupDiagnostics.Log($"Elena accent switch requested: {accentId}.");

            _settings.AppearanceMode = "elena";
            _settings.ElenaAccentId = accentId;
            _settings.UseSeasonalBackground = true;
            _settingsService.Save(_settings);

            await ApplyAppearanceAsync();
            await ApplyBackgroundAsync();

            StartupDiagnostics.Log($"Elena accent switch completed: {accentId}.");
        }
        catch (Exception ex)
        {
            await RecoverAppearanceAsync(snapshot, ex, $"Accent {accentId}");
        }
    }

    private async Task SelectElenaDayAccentAsync(string dayAccentId)
    {
        var snapshot = CaptureAppearanceSettings();

        try
        {
            StartupDiagnostics.Log(
                $"Elena selected-day color switch requested: {dayAccentId}.");

            _settings.AppearanceMode = "elena";
            _settings.ElenaDayAccentId = dayAccentId;
            _settings.UseSeasonalBackground = true;
            _settingsService.Save(_settings);

            await ApplyAppearanceAsync();
            await ApplyBackgroundAsync();

            StartupDiagnostics.Log(
                $"Elena selected-day color switch completed: {dayAccentId}.");
        }
        catch (Exception ex)
        {
            await RecoverAppearanceAsync(
                snapshot,
                ex,
                $"Selected day color {dayAccentId}");
        }
    }

    private async Task SelectThemeAsync(string themeId)
    {
        var snapshot = CaptureAppearanceSettings();

        try
        {
            StartupDiagnostics.Log($"Theme switch requested: {themeId}.");

            _settings.AppearanceMode = "theme";
            _settings.ThemeId = themeId;
            _settings.UseSeasonalBackground = false;

            // Strict theme wallpaper policy:
            // every theme switch discards the previous custom image and starts
            // from the newly selected theme's bundled default wallpaper.
            _settings.CustomBackgroundPath = null;
            _settings.BackgroundMode = "theme-default";
            _settings.WallpaperMode = "manual";
            _settings.LastRandomWallpaperPath = null;

            _settingsService.Save(_settings);
            StopSeasonCarousel();
            await ApplyAppearanceAsync();

            StartupDiagnostics.Log($"Theme switch completed: {themeId}.");
        }
        catch (Exception ex)
        {
            await RecoverAppearanceAsync(snapshot, ex, $"Theme {themeId}");
        }
    }

    private AppearanceSettingsSnapshot CaptureAppearanceSettings()
        => new(
            _settings.AppearanceMode,
            _settings.ThemeId,
            _settings.ElenaAccentId,
            _settings.ElenaDayAccentId,
            _settings.BackgroundMode,
            _settings.UseSeasonalBackground,
            _settings.BackgroundOpacity);

    private async Task RecoverAppearanceAsync(
        AppearanceSettingsSnapshot snapshot,
        Exception ex,
        string requestedAppearance)
    {
        StartupDiagnostics.Log(
            $"Appearance switch failed ({requestedAppearance}); rolling back: {ex}");

        _settings.AppearanceMode = snapshot.AppearanceMode;
        _settings.ThemeId = snapshot.ThemeId;
        _settings.ElenaAccentId = snapshot.ElenaAccentId;
        _settings.ElenaDayAccentId = snapshot.ElenaDayAccentId;
        _settings.BackgroundMode = snapshot.BackgroundMode;
        _settings.UseSeasonalBackground = snapshot.UseSeasonalBackground;
        _settings.BackgroundOpacity = snapshot.BackgroundOpacity;
        _settingsService.Save(_settings);

        try
        {
            _theme = _themeService.ResolveAppearance(_settings, _month);
            ApplyAppearanceBrushesOnly();
            BuildCalendar();
            await LoadSelectedDayAsync();
            UpdateNavigationEntryLabels(true);
            if (_activeDesktopModule != "تقویم")
                ShowDesktopModule(_activeDesktopModule);
            ApplyUserFont(Content);
            RefreshIconFonts(Content);
            ApplyCornerRadiusLive(Content);

            StatusText.Text =
                $"اعمال {requestedAppearance} انجام نشد؛ ظاهر قبلی بازیابی شد.";
        }
        catch (Exception recoveryEx)
        {
            StartupDiagnostics.Log($"Appearance rollback UI refresh failed: {recoveryEx}");
            StatusText.Text =
                $"تعویض ظاهر انجام نشد. تنظیم قبلی حفظ شد. جزئیات در startup.log ثبت شد.";
        }
    }

    private sealed record AppearanceSettingsSnapshot(
        string AppearanceMode,
        string ThemeId,
        string ElenaAccentId,
        string ElenaDayAccentId,
        string? BackgroundMode,
        bool UseSeasonalBackground,
        double BackgroundOpacity);

    private async Task ApplyAppearanceAsync()
    {
        _theme = _themeService.ResolveAppearance(_settings, _month);
        ApplyAppearanceBrushesOnly();

        // Dynamic controls are rebuilt only after their containers are detached/cleared.
        // BuildPictureLibraryPanel now clears its own children before reusing persistent
        // UIElement instances.
        BuildSettingsPanelSafe();
        BuildCalendar();

        await LoadSelectedDayAsync();
        await LoadActivitiesAsync();

        UpdateNavigationEntryLabels(true);
        if (_activeDesktopModule != "تقویم")
            ShowDesktopModule(_activeDesktopModule);
        ApplyUserFont(Content);
        RefreshIconFonts(Content);
        ApplyCornerRadiusLive(Content);
        await ApplyBackgroundAsync();

        StatusText.Text = string.Equals(
            _settings.AppearanceMode,
            "elena",
            StringComparison.OrdinalIgnoreCase)
            ? $"Elena Mode فعال شد · Accent کلی: {AppearanceCatalog.GetElenaAccent(_settings.ElenaAccentId, _month).DisplayName} · رنگ روز: {AppearanceCatalog.GetElenaDayColor(_settings.ElenaDayAccentId, _month).DisplayName}"
            : $"Theme فعال شد: {_theme.DisplayName}";
    }

    private void ApplyAppearanceBrushesOnly()
    {
        if (_rootSurface is not null)
        {
            _rootSurface.Background = ThemeService.Brush(_theme.WindowBackground);
            _rootSurface.RequestedTheme =
                string.Equals(_theme.Id, "graphite-night", StringComparison.OrdinalIgnoreCase)
                    ? ElementTheme.Dark
                    : ElementTheme.Light;
        }

        _backgroundWash.Background = ThemeService.Brush(_theme.WindowBackground);
        UpdateWallpaperBackdropVisibility(_backgroundImage.Source is not null);

        if (_leftPanelSurface is not null)
        {
            _leftPanelSurface.Background = CreateSideSurfaceBrush();
            _leftPanelSurface.CornerRadius = new CornerRadius(IsLiquidGlassActive() ? 24 : 18);
            _leftPanelSurface.BorderBrush = IsLiquidGlassActive()
                ? BrushWithAlpha("#FFFFFFFF", 0xC8)
                : ThemeService.Brush(_theme.Accent);
        }

        if (_centerPanelSurface is not null)
        {
            _centerPanelSurface.Background = CreateCenterSurfaceBrush();
            _centerPanelSurface.CornerRadius = new CornerRadius(IsLiquidGlassActive() ? 24 : 18);
            _centerPanelSurface.BorderBrush = BrushWithAlpha(
                "#FFFFFFFF",
                IsLiquidGlassActive() ? (byte)0xD0 : (byte)0xA8);
        }

        if (_rightPanelSurface is not null)
        {
            _rightPanelSurface.Background = CreateSideSurfaceBrush();
            _rightPanelSurface.CornerRadius = new CornerRadius(IsLiquidGlassActive() ? 24 : 18);
            _rightPanelSurface.BorderBrush = IsLiquidGlassActive()
                ? BrushWithAlpha("#FFFFFFFF", 0xC8)
                : ThemeService.Brush(_theme.Accent);
        }

        if (_navigationRailSurface is not null)
        {
            _navigationRailSurface.Background = CreateSideSurfaceBrush();
            _navigationRailSurface.CornerRadius =
                new CornerRadius(CurrentUiCornerRadius);
            _navigationRailSurface.BorderBrush =
                ThemeService.Brush(_theme.Accent);
        }

        if (_settingsSurface is not null)
        {
            _settingsSurface.Background = IsLiquidGlassActive()
                ? CreateLiquidGlassBrush(_theme.CardBackground, 0.18, 0xA8)
                : BrushWithAlpha(_theme.CardBackground, 0xE0);
            _settingsSurface.BorderBrush = ThemeService.Brush(_theme.Accent);
        }

        if (_pictureLibrarySurface is not null)
        {
            _pictureLibrarySurface.Background = IsLiquidGlassActive()
                ? CreateLiquidGlassBrush(_theme.CardBackground, 0.14, 0x90)
                : BrushWithAlpha(_theme.CardBackground, 0x72);
            _pictureLibrarySurface.BorderBrush = BrushWithAlpha("#FFFFFFFF", 0xA0);
        }

        if (_aboutUsSurface is not null)
        {
            _aboutUsSurface.Background = IsLiquidGlassActive()
                ? CreateLiquidGlassBrush(_theme.PanelBackground, 0.16, 0x98)
                : BrushWithAlpha(_theme.PanelBackground, 0xA0);
            _aboutUsSurface.BorderBrush = BrushWithAlpha(_theme.Accent, 0x88);
        }

        if (_accentSubmenuSurface is not null)
            _accentSubmenuSurface.BorderBrush = BrushWithAlpha(_theme.Accent, 0x80);

        MonthTitle.Foreground = ThemeService.Brush(_theme.PrimaryText);
        SelectedDateTitle.Foreground = ThemeService.Brush(_theme.PrimaryText);

        ApplyGenericTheme(Content);
        UpdateWeekdayHeaderAppearance();
    }

    private void UpdateWeekdayHeaderAppearance()
    {
        for (var i = 0; i < _weekdayHeaderBorders.Count; i++)
        {
            _weekdayHeaderBorders[i].Background =
                CreateWeekdayHeaderBrush(GetWeekdayColor(i));

            _weekdayHeaderLabels[i].Foreground = i == 6
                ? ThemeService.Brush(_theme.HolidayText)
                : ThemeService.Brush(_theme.PrimaryText);
        }
    }

    private void ApplyGenericTheme(DependencyObject? root)
    {
        if (root is null)
            return;

        try
        {
            var userFont = ResolveUserFont();

            // FontIcon is a Control: overriding its font with the user's
            // typography font replaces Fluent glyphs with empty squares after
            // a theme switch. Icon glyphs must always keep their icon font.
            if (root is Control fontControl && root is not FontIcon && root is not SymbolIcon)
                fontControl.FontFamily = userFont;
            if (root is TextBlock fontText)
                fontText.FontFamily = userFont;

            if (root is Button button)
            {
                button.Background = ThemeService.Brush(_theme.Accent);
                button.Foreground = ThemeService.Brush(_theme.PrimaryText);
            }
            else if (root is TextBlock text &&
                     !string.Equals(text.Tag as string, "ZurvanKeepForeground", StringComparison.Ordinal))
            {
                text.Foreground = ThemeService.Brush(_theme.PrimaryText);
            }
            else if (root is TextBox textBox)
            {
                textBox.Background = BrushWithAlpha(_theme.CardBackground, 0xE8);
                textBox.Foreground = ThemeService.Brush(_theme.PrimaryText);
                textBox.BorderBrush = BrushWithAlpha(_theme.Accent, 0xB8);
            }
            else if (root is CheckBox checkBox)
            {
                checkBox.Foreground = ThemeService.Brush(_theme.PrimaryText);
            }

            var count = VisualTreeHelper.GetChildrenCount(root);
            for (var i = 0; i < count; i++)
                ApplyGenericTheme(VisualTreeHelper.GetChild(root, i));
        }
        catch (Exception ex)
        {
            // Theme changes must never terminate the application because a transient
            // WinUI template element disappeared while walking the visual tree.
            StartupDiagnostics.Log(
                $"Theme traversal skipped transient element {root.GetType().Name}: {ex.Message}");
        }
    }

    private sealed record TypographyBaseline(
        double FontSize,
        Windows.UI.Text.FontWeight FontWeight,
        Windows.UI.Text.FontStyle FontStyle);

    private static string FontWeightModeDisplayName(string? value)
        => (value ?? "normal").Trim().ToLowerInvariant() switch
        {
            "light" => "Light",
            "semibold" => "SemiBold",
            "bold" => "Bold",
            _ => "Normal"
        };

    private static string NormalizeFontWeightMode(string? value)
        => (value ?? "normal").Trim().ToLowerInvariant() switch
        {
            "light" => "light",
            "semibold" => "semibold",
            "bold" => "bold",
            _ => "normal"
        };

    private static string NormalizeFontStyleMode(string? value)
        => string.Equals(
                value?.Trim(),
                "italic",
                StringComparison.OrdinalIgnoreCase)
            ? "italic"
            : "normal";

    private static string NormalizeRegistryFontName(string valueName)
    {
        var name = valueName.Trim();

        var paren = name.LastIndexOf(" (", StringComparison.Ordinal);
        if (paren > 0)
            name = name[..paren].Trim();

        string[] suffixes =
        [
            " Bold Italic",
            " Bold Oblique",
            " SemiBold Italic",
            " Semibold Italic",
            " SemiBold",
            " Semibold",
            " ExtraBold",
            " ExtraLight",
            " UltraLight",
            " Medium",
            " Regular",
            " Light",
            " Bold",
            " Italic",
            " Oblique",
            " Black",
            " Thin"
        ];

        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var suffix in suffixes)
            {
                if (!name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    continue;

                name = name[..^suffix.Length].Trim();
                changed = true;
                break;
            }
        }

        return name;
    }

    private static IReadOnlyList<string> GetInstalledFontFamilies()
    {
        var fonts = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase)
        {
            "Segoe UI Variable",
            "Segoe UI",
            "Tahoma",
            "Arial"
        };

        static void ReadRegistryFonts(
            SortedSet<string> target,
            RegistryKey root,
            string path)
        {
            try
            {
                using var key = root.OpenSubKey(path);
                if (key is null)
                    return;

                foreach (var valueName in key.GetValueNames())
                {
                    var family = NormalizeRegistryFontName(valueName);
                    if (!string.IsNullOrWhiteSpace(family))
                        target.Add(family);
                }
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Log(
                    $"Windows font library registry read skipped ({path}): {ex.Message}");
            }
        }

        const string machineFonts =
            @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts";
        const string userFonts =
            @"Software\Microsoft\Windows NT\CurrentVersion\Fonts";

        ReadRegistryFonts(fonts, Registry.LocalMachine, machineFonts);
        ReadRegistryFonts(fonts, Registry.CurrentUser, userFonts);

        return fonts.ToArray();
    }

    private void PopulateFontLibrary()
    {
        var current = string.IsNullOrWhiteSpace(_settings.FontFamilyName)
            ? "Segoe UI Variable"
            : _settings.FontFamilyName.Trim();

        var fonts = GetInstalledFontFamilies().ToList();
        if (!fonts.Contains(current, StringComparer.CurrentCultureIgnoreCase))
        {
            fonts.Add(current);
            fonts = fonts
                .Distinct(StringComparer.CurrentCultureIgnoreCase)
                .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        _fontFamilyCombo.ItemsSource = fonts;
        _fontFamilyCombo.SelectedItem =
            fonts.FirstOrDefault(x =>
                string.Equals(
                    x,
                    current,
                    StringComparison.CurrentCultureIgnoreCase))
            ?? fonts.FirstOrDefault();
    }

    private FontFamily ResolveUserFont(string? familyName = null)
    {
        var requested = string.IsNullOrWhiteSpace(familyName)
            ? string.IsNullOrWhiteSpace(_settings.FontFamilyName)
                ? "Segoe UI Variable"
                : _settings.FontFamilyName.Trim()
            : familyName.Trim();

        try
        {
            return new FontFamily(requested);
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log(
                $"Font family '{requested}' could not be created; default used: {ex.Message}");
            return new FontFamily("Segoe UI Variable");
        }
    }

    private static Windows.UI.Text.FontWeight ResolveUserFontWeight(
        string? mode,
        Windows.UI.Text.FontWeight baseline)
        => NormalizeFontWeightMode(mode) switch
        {
            "light" => Microsoft.UI.Text.FontWeights.Light,
            "semibold" => Microsoft.UI.Text.FontWeights.SemiBold,
            "bold" => Microsoft.UI.Text.FontWeights.Bold,
            _ => baseline
        };

    private static Windows.UI.Text.FontStyle ResolveUserFontStyle(
        string? mode,
        Windows.UI.Text.FontStyle baseline)
        => NormalizeFontStyleMode(mode) == "italic"
            ? Windows.UI.Text.FontStyle.Italic
            : baseline;

    private TypographyBaseline GetTypographyBaseline(
        DependencyObject element,
        double fontSize,
        Windows.UI.Text.FontWeight fontWeight,
        Windows.UI.Text.FontStyle fontStyle)
    {
        if (_typographyBaselines.TryGetValue(element, out var baseline))
            return baseline;

        baseline = new TypographyBaseline(
            fontSize > 0 ? fontSize : 14.0,
            fontWeight,
            fontStyle);

        _typographyBaselines.Add(element, baseline);
        return baseline;
    }

    private void RefreshIconFonts(DependencyObject? root)
    {
        if (root is null) return;
        if (root is FontIcon icon)
            icon.FontFamily = new FontFamily("Segoe MDL2 Assets");
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
            RefreshIconFonts(VisualTreeHelper.GetChild(root, i));
    }

    private void ApplyUserFont(DependencyObject? root)
    {
        if (root is null)
            return;

        try
        {
            var font = ResolveUserFont();
            var sizeScale = Math.Clamp(_settings.FontSize, 10.0, 24.0) / 14.0;

            if (root is Control control && root is not FontIcon && root is not SymbolIcon)
            {
                var baseline = GetTypographyBaseline(
                    control,
                    control.FontSize,
                    control.FontWeight,
                    control.FontStyle);

                control.FontFamily = font;
                control.FontSize = Math.Clamp(
                    baseline.FontSize * sizeScale,
                    8.0,
                    52.0);
                control.FontWeight = ResolveUserFontWeight(
                    _settings.FontWeightMode,
                    baseline.FontWeight);
                control.FontStyle = ResolveUserFontStyle(
                    _settings.FontStyleMode,
                    baseline.FontStyle);
            }

            if (root is TextBlock textBlock)
            {
                var baseline = GetTypographyBaseline(
                    textBlock,
                    textBlock.FontSize,
                    textBlock.FontWeight,
                    textBlock.FontStyle);

                textBlock.FontFamily = font;
                textBlock.FontSize = Math.Clamp(
                    baseline.FontSize * sizeScale,
                    8.0,
                    52.0);
                textBlock.FontWeight = ResolveUserFontWeight(
                    _settings.FontWeightMode,
                    baseline.FontWeight);
                textBlock.FontStyle = ResolveUserFontStyle(
                    _settings.FontStyleMode,
                    baseline.FontStyle);
            }

            var count = VisualTreeHelper.GetChildrenCount(root);
            for (var i = 0; i < count; i++)
                ApplyUserFont(VisualTreeHelper.GetChild(root, i));
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log(
                $"Font traversal skipped {root.GetType().Name}: {ex.Message}");
        }
    }

    private void UpdateFontPreview()
    {
        var family = _fontFamilyCombo.SelectedItem as string
                     ?? _settings.FontFamilyName;

        var requestedSize = double.IsNaN(_fontSizeBox.Value)
            ? _settings.FontSize
            : _fontSizeBox.Value;

        var weightMode = NormalizeFontWeightMode(
            _fontWeightCombo.SelectedItem as string
            ?? _settings.FontWeightMode);

        var styleMode = NormalizeFontStyleMode(
            _fontStyleCombo.SelectedItem as string
            ?? _settings.FontStyleMode);

        _fontPreview.FontFamily = ResolveUserFont(family);
        _fontPreview.FontSize = Math.Clamp(requestedSize, 10.0, 24.0);
        _fontPreview.FontWeight = ResolveUserFontWeight(
            weightMode,
            Microsoft.UI.Text.FontWeights.Normal);
        _fontPreview.FontStyle = ResolveUserFontStyle(
            styleMode,
            Windows.UI.Text.FontStyle.Normal);
    }

    private void FontTypographyPreview_Changed(
        object sender,
        SelectionChangedEventArgs e)
        => UpdateFontPreview();

    private void FontSizeBox_ValueChanged(
        NumberBox sender,
        NumberBoxValueChangedEventArgs args)
        => UpdateFontPreview();

    private void ApplyFont_Click(object sender, RoutedEventArgs e)
    {
        var family = _fontFamilyCombo.SelectedItem as string;
        _settings.FontFamilyName = string.IsNullOrWhiteSpace(family)
            ? "Segoe UI Variable"
            : family.Trim();

        _settings.FontSize = double.IsNaN(_fontSizeBox.Value)
            ? 14.0
            : Math.Clamp(_fontSizeBox.Value, 10.0, 24.0);

        _settings.FontWeightMode = NormalizeFontWeightMode(
            _fontWeightCombo.SelectedItem as string);

        _settings.FontStyleMode = NormalizeFontStyleMode(
            _fontStyleCombo.SelectedItem as string);

        _settingsService.Save(_settings);
        ApplyUserFont(Content);
        UpdateFontPreview();

        StatusText.Text =
            $"فونت «{_settings.FontFamilyName}» · اندازه {_settings.FontSize:0.#} · {FontWeightModeDisplayName(_settings.FontWeightMode)} · {_settings.FontStyleMode}";
    }

    private void ResetFont_Click(object sender, RoutedEventArgs e)
    {
        _settings.FontFamilyName = "Segoe UI Variable";
        _settings.FontSize = 14.0;
        _settings.FontWeightMode = "normal";
        _settings.FontStyleMode = "normal";
        _settingsService.Save(_settings);

        PopulateFontLibrary();
        _fontSizeBox.Value = _settings.FontSize;
        _fontWeightCombo.SelectedItem = "Normal";
        _fontStyleCombo.SelectedItem = "Normal";

        ApplyUserFont(Content);
        UpdateFontPreview();
        StatusText.Text = "فونت و تایپوگرافی به حالت پیش‌فرض برگشت.";
    }

    private static bool IsOfficialHolidayOccasion(
        PersianDate date,
        Occasion occasion)
        => OfficialHolidayClassifier.IsOfficialHoliday(
            date,
            occasion.Title,
            occasion.IsHoliday);

    private static string GetOccasionBadge(
        string? title,
        bool isHoliday,
        bool isMourning)
    {
        var normalized = NormalizeOccasionTitle(title);

        if (isMourning)
            return "🖤";
        if (normalized.Contains("نوروز", StringComparison.OrdinalIgnoreCase))
            return "🌱";
        if (normalized.Contains("فطر", StringComparison.OrdinalIgnoreCase))
            return "🌙";
        if (normalized.Contains("قربان", StringComparison.OrdinalIgnoreCase))
            return "🕋";
        if (normalized.Contains("غدیر", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("مبعث", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("نیمه شعبان", StringComparison.OrdinalIgnoreCase))
            return "✨";
        if (normalized.Contains("یلدا", StringComparison.OrdinalIgnoreCase))
            return "🍉";
        if (normalized.Contains("چله تابستان", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("چله تموز", StringComparison.OrdinalIgnoreCase))
            return "☀️";
        if (normalized.Contains("سپندارمذگان", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("سپندرمذگان", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("اسفندگان", StringComparison.OrdinalIgnoreCase))
            return "💞";
        if (normalized.Contains("مهرگان", StringComparison.OrdinalIgnoreCase))
            return "🍂";
        if (normalized.Contains("تیرگان", StringComparison.OrdinalIgnoreCase))
            return "💧";
        if (normalized.Contains("سده", StringComparison.OrdinalIgnoreCase))
            return "🔥";
        if (normalized.Contains("سیزده بدر", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("روز طبیعت", StringComparison.OrdinalIgnoreCase))
            return "🌿";
        if (normalized.Contains("انقلاب اسلامی", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("22 بهمن", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("۲۲ بهمن", StringComparison.OrdinalIgnoreCase))
            return "🇮🇷";
        if (normalized.Contains("تولد", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("میلاد", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("ولادت", StringComparison.OrdinalIgnoreCase))
            return "🎉";
        if (isHoliday)
            return "🔴";

        return string.Empty;
    }

    private static string NormalizeOccasionTitle(string? title)
        => (title ?? string.Empty)
            .Replace('ي', 'ی')
            .Replace('ك', 'ک')
            .Replace('‌', ' ')
            .Replace('‏', ' ')
            .Trim();

    private static bool IsMourningHolidayTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
            return false;

        var normalized = NormalizeOccasionTitle(title);

        string[] keywords =
        [
            "شهادت",
            "رحلت",
            "وفات",
            "عاشورا",
            "تاسوعا",
            "اربعین",
            "عزاداری",
            "سوگواری",
            "سالروز درگذشت"
        ];

        return keywords.Any(keyword =>
            normalized.Contains(keyword, StringComparison.OrdinalIgnoreCase));
    }

    private async void GlassModeCheck_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _settings.GlassMode = _glassModeCheck.IsChecked == true;
            _settingsService.Save(_settings);

            ApplyAppearanceBrushesOnly();
            BuildCalendar();
            await LoadSelectedDayAsync();

            StatusText.Text = _settings.GlassMode
                ? "Glass Mode برای Zara Pastel فعال شد."
                : "Glass Mode غیرفعال شد؛ Zara Pastel شفاف استاندارد فعال است.";
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Glass Mode switch failed: {ex}");
            _settings.GlassMode = false;
            _glassModeCheck.IsChecked = false;
            _settingsService.Save(_settings);
            StatusText.Text = "Glass Mode اعمال نشد؛ حالت استاندارد Zara Pastel حفظ شد.";
        }
    }

    private void BackgroundOpacitySlider_ValueChanged(
        object sender,
        RangeBaseValueChangedEventArgs e)
    {
        _backgroundOpacityValue.Text = $"{Math.Round(e.NewValue):0}%";
    }

    private async void ApplyBackgroundOpacity_Click(
        object sender,
        RoutedEventArgs e)
    {
        try
        {
            _settings.BackgroundOpacity = Math.Clamp(
                _backgroundOpacitySlider.Value / 100.0,
                0,
                0.95);

            _settingsService.Save(_settings);
            await ApplyBackgroundAsync();

            var modeLabel = string.Equals(
                    _settings.AppearanceMode,
                    "elena",
                    StringComparison.OrdinalIgnoreCase)
                ? "تصویر فصلی"
                : "عکس زمینه";

            StatusText.Text =
                $"شدت {modeLabel} روی {Math.Round(_settings.BackgroundOpacity * 100):0}% اعمال شد.";
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Background opacity apply failed: {ex}");
            _backgroundOpacitySlider.Value =
                Math.Round(Math.Clamp(_settings.BackgroundOpacity, 0, 0.95) * 100);
            _backgroundOpacityValue.Text =
                $"{Math.Round(_backgroundOpacitySlider.Value):0}%";
            StatusText.Text = "اعمال شدت تصویر انجام نشد؛ مقدار قبلی حفظ شد.";
        }
    }

    private FrameworkElement BuildPictureLibraryPanel()
    {
        // This panel contains persistent UIElement instances such as
        // _pictureLibrarySummary. It MUST be cleared before a settings rebuild,
        // otherwise WinUI attempts to parent the same element twice and throws
        // COMException 0x800F1000.
        _pictureLibraryPanel.Children.Clear();
        _pictureLibraryPanel.Spacing = 10;
        _pictureLibraryPanel.Padding = new Thickness(10);
        _pictureLibraryPanel.Visibility = Visibility.Collapsed;

        _pictureLibrarySummary.Text = "برای مشاهده تصاویر، کتابخانه را باز کنید.";
        _pictureLibrarySummary.TextWrapping = TextWrapping.Wrap;
        _pictureLibrarySummary.FontSize = 11;
        _pictureLibrarySummary.Foreground = ThemeService.Brush(_theme.SecondaryText);
        _pictureLibraryPanel.Children.Add(_pictureLibrarySummary);

        var refresh = MakeButton("↻ بازخوانی کتابخانه");
        refresh.Click += async (_, _) => await RefreshPictureLibraryAsync();
        _pictureLibraryPanel.Children.Add(refresh);

        _pictureLibrarySurface ??= new Border
        {
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1)
        };
        _pictureLibrarySurface.Background = IsLiquidGlassActive()
            ? CreateLiquidGlassBrush(_theme.CardBackground, 0.14, 0x90)
            : BrushWithAlpha(_theme.CardBackground, 0x72);
        _pictureLibrarySurface.BorderBrush = BrushWithAlpha("#FFFFFFFF", 0xA0);
        if (_pictureLibrarySurface.Child is null)
            _pictureLibrarySurface.Child = _pictureLibraryPanel;
        return _pictureLibrarySurface;
    }

    private async Task RefreshPictureLibraryAsync()
    {
        try
        {
            _pictureLibraryPanel.Children.Clear();

            _pictureLibraryPanel.Children.Add(new TextBlock
            {
                Text = "📁 picture",
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                FontSize = 15,
                Foreground = ThemeService.Brush(_theme.PrimaryText)
            });

            var refresh = MakeButton("↻ بازخوانی کتابخانه");
            refresh.Click += async (_, _) => await RefreshPictureLibraryAsync();
            _pictureLibraryPanel.Children.Add(refresh);

            var themeCount = await AddPictureFolderSectionAsync(
                "🎨 Themes",
                _themeService.ThemesRoot,
                SearchOption.AllDirectories);

            var seasonalCount = await AddPictureFolderSectionAsync(
                "🌦 Season Backgrounds",
                _themeService.SeasonalBackgroundsRoot,
                SearchOption.TopDirectoryOnly);

            var eventCount = await AddPictureFolderSectionAsync(
                "🖼 Event Pictures",
                _pictureService.EventPicturesRoot,
                SearchOption.TopDirectoryOnly);

            var userCount = await AddPictureFolderSectionAsync(
                "🌄 User Backgrounds",
                _settingsService.UserBackgroundRoot,
                SearchOption.TopDirectoryOnly);

            _pictureLibraryPanel.Children.Insert(1, new TextBlock
            {
                Text = $"مجموع تصاویر: {ToPersianDigits((themeCount + seasonalCount + eventCount + userCount).ToString())}",
                FontSize = 11,
                Opacity = 0.68,
                Foreground = ThemeService.Brush(_theme.SecondaryText)
            });
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Picture library refresh failed: {ex}");
            _pictureLibraryPanel.Children.Clear();
            _pictureLibraryPanel.Children.Add(new TextBlock
            {
                Text = $"خواندن کتابخانه تصاویر انجام نشد: {ex.Message}",
                TextWrapping = TextWrapping.Wrap,
                Foreground = ThemeService.Brush(_theme.HolidayText)
            });
        }
    }

    private async Task<int> AddPictureFolderSectionAsync(
        string title,
        string folderPath,
        SearchOption searchOption)
    {
        Directory.CreateDirectory(folderPath);

        var extensions = new HashSet<string>(
            [".png", ".jpg", ".jpeg", ".webp", ".svg"],
            StringComparer.OrdinalIgnoreCase);

        var files = Directory
            .EnumerateFiles(folderPath, "*.*", searchOption)
            .Where(path => extensions.Contains(Path.GetExtension(path)))
            .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var header = new Grid { ColumnSpacing = 8 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var label = new TextBlock
        {
            Text = $"{title} · {ToPersianDigits(files.Length.ToString())}",
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeService.Brush(_theme.PrimaryText),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(label, 0);
        header.Children.Add(label);

        var open = new Button
        {
            Content = "باز کردن",
            Padding = new Thickness(9, 4, 9, 4),
            Background = BrushWithAlpha(_theme.Accent, 0xB8),
            Foreground = ThemeService.Brush(_theme.PrimaryText),
            BorderThickness = new Thickness(0)
        };
        open.Click += (_, _) => OpenFolderInExplorer(folderPath);
        Grid.SetColumn(open, 1);
        header.Children.Add(open);

        var section = new StackPanel { Spacing = 7 };
        section.Children.Add(header);
        section.Children.Add(new TextBlock
        {
            Text = folderPath,
            FontSize = 9.5,
            Opacity = 0.5,
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        if (files.Length == 0)
        {
            section.Children.Add(new TextBlock
            {
                Text = "تصویری در این پوشه نیست.",
                FontSize = 11,
                Opacity = 0.55
            });
        }
        else
        {
            var previews = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 7
            };

            foreach (var file in files.Take(12))
            {
                var source = await PictureService.LoadImageAsync(file);
                var image = new Image
                {
                    Source = source,
                    Width = 54,
                    Height = 54,
                    Stretch = Stretch.UniformToFill
                };

                var tile = new StackPanel
                {
                    Width = 66,
                    Spacing = 3
                };
                tile.Children.Add(new Border
                {
                    Width = 58,
                    Height = 58,
                    CornerRadius = new CornerRadius(10),
                    Background = BrushWithAlpha("#FFFFFFFF", 0x78),
                    BorderBrush = BrushWithAlpha("#FFFFFFFF", 0xC0),
                    BorderThickness = new Thickness(1),
                    Child = image
                });
                tile.Children.Add(new TextBlock
                {
                    Text = Path.GetFileNameWithoutExtension(file),
                    FontSize = 8.5,
                    MaxLines = 2,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextAlignment = TextAlignment.Center,
                    Foreground = ThemeService.Brush(_theme.SecondaryText)
                });
                previews.Children.Add(tile);
            }

            section.Children.Add(new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = previews
            });

            if (files.Length > 12)
            {
                section.Children.Add(new TextBlock
                {
                    Text = $"+ {ToPersianDigits((files.Length - 12).ToString())} تصویر دیگر",
                    FontSize = 10,
                    Opacity = 0.55
                });
            }
        }

        _pictureLibraryPanel.Children.Add(new Border
        {
            Background = BrushWithAlpha(_theme.PanelBackground, 0x78),
            CornerRadius = new CornerRadius(12),
            BorderBrush = BrushWithAlpha("#FFFFFFFF", 0x98),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(9),
            Child = section
        });

        return files.Length;
    }

    private static void OpenFolderInExplorer(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo("explorer.exe", path)
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Open picture folder failed ({path}): {ex}");
        }
    }

    private async void SelectCustomBackground_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker
            {
                SuggestedStartLocation = PickerLocationId.PicturesLibrary
            };
            picker.FileTypeFilter.Add(".jpg");
            picker.FileTypeFilter.Add(".jpeg");
            picker.FileTypeFilter.Add(".png");
            picker.FileTypeFilter.Add(".webp");

            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            var file = await picker.PickSingleFileAsync();
            if (file is null)
                return;

            var copied = await _settingsService.CopyCustomBackgroundAsync(file);
            if (copied is null)
            {
                StatusText.Text = "کپی تصویر زمینه انجام نشد.";
                return;
            }

            var wasElena = string.Equals(
                _settings.AppearanceMode,
                "elena",
                StringComparison.OrdinalIgnoreCase);
            _settings.WallpaperMode = "manual";

            StopSeasonCarousel();
            _settings.AppearanceMode = "theme";
            _settings.CustomBackgroundPath = copied;
            _settings.BackgroundMode = "custom";
            _settings.UseSeasonalBackground = false;

            if (_settings.BackgroundOpacity < 0.45)
                _settings.BackgroundOpacity = 0.72;

            _backgroundOpacitySlider.Value =
                Math.Round(Math.Clamp(_settings.BackgroundOpacity, 0, 0.95) * 100);
            _backgroundOpacityValue.Text =
                $"{Math.Round(_backgroundOpacitySlider.Value):0}%";

            _settingsService.Save(_settings);

            if (wasElena)
            {
                _theme = _themeService.ResolveAppearance(_settings, _month);
                ApplyAppearanceBrushesOnly();
                BuildCalendar();
                await LoadSelectedDayAsync();
                UpdateNavigationEntryLabels(true);
                if (_activeDesktopModule != "تقویم")
                    ShowDesktopModule(_activeDesktopModule);
                ApplyUserFont(Content);
                RefreshIconFonts(Content);
                ApplyCornerRadiusLive(Content);
            }

            await ApplyBackgroundAsync();

            if (_pictureLibraryPanel.Visibility == Visibility.Visible)
                await RefreshPictureLibraryAsync();

            StatusText.Text = "عکس زمینه دلخواه در Theme Mode اعمال شد.";
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Custom background picker failed: {ex}");
            StatusText.Text = $"انتخاب عکس زمینه انجام نشد: {ex.Message}";
        }
    }

    private string GetCurrentSeasonName()
        => GetSeasonName(_month);

    private static string GetSeasonName(int month)
        => month switch
        {
            <= 3 => "بهار",
            <= 6 => "تابستان",
            <= 9 => "پاییز",
            _ => "زمستان"
        };

    private void ResetSeasonCarouselPosition()
    {
        _seasonCarouselIndex = 0;
        _seasonCarouselSeasonKey = null;
    }

    private void StartSeasonCarousel()
    {
        if (_seasonCarouselTimer is null)
        {
            _seasonCarouselTimer = DispatcherQueue.CreateTimer();
            _seasonCarouselTimer.Interval = TimeSpan.FromSeconds(60);
            _seasonCarouselTimer.IsRepeating = true;
            _seasonCarouselTimer.Tick += async (_, _) =>
                await AdvanceSeasonCarouselAsync();
        }

        _seasonCarouselTimer.Start();
    }

    private void StopSeasonCarousel(bool resetPosition = true)
    {
        _seasonCarouselTimer?.Stop();

        if (resetPosition)
            ResetSeasonCarouselPosition();
    }

    private void QueueSeasonCarouselRefreshForDisplayedMonth()
    {
        var isElena = string.Equals(
            _settings.AppearanceMode,
            "elena",
            StringComparison.OrdinalIgnoreCase);

        if (!isElena ||
            !_settings.UseSeasonalBackground ||
            _backgroundImage.Source is null)
            return;

        ResetSeasonCarouselPosition();
        _ = ApplyBackgroundAsync();
    }

    private async Task AdvanceSeasonCarouselAsync()
    {
        if (_seasonCarouselBusy)
            return;

        var isElena = string.Equals(
            _settings.AppearanceMode,
            "elena",
            StringComparison.OrdinalIgnoreCase);

        if (!isElena || !_settings.UseSeasonalBackground)
        {
            StopSeasonCarousel();
            return;
        }

        var files = _themeService.GetSeasonalBackgroundPaths(_month);
        if (files.Count <= 1)
            return;

        _seasonCarouselBusy = true;
        try
        {
            var seasonKey = ThemeService.GetSeasonKey(_month);

            if (!string.Equals(
                    _seasonCarouselSeasonKey,
                    seasonKey,
                    StringComparison.OrdinalIgnoreCase))
            {
                _seasonCarouselSeasonKey = seasonKey;
                _seasonCarouselIndex = 0;
            }
            else
            {
                _seasonCarouselIndex =
                    (_seasonCarouselIndex + 1) % files.Count;
            }

            await ApplyBackgroundAsync();
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Season Carousel advance failed: {ex}");
        }
        finally
        {
            _seasonCarouselBusy = false;
        }
    }

    /// <summary>
    /// Keep wallpaper under the interactive panels rather than under an opaque
    /// full-window workspace fill. Restore the original color when no image is loaded.
    /// </summary>
    private void UpdateWallpaperBackdropVisibility(bool hasWallpaper)
    {
        if (_workspaceLayoutGrid is null) return;
        _workspaceLayoutGrid.Background = hasWallpaper
            ? new SolidColorBrush(Colors.Transparent)
            : BrushWithAlpha("#FFF9F5F2", 0xF3);
    }

    private async Task ApplyBackgroundAsync(bool forceRandom = false)
    {
        try
        {
            string? path = null;
            var label = "بدون تصویر زمینه";
            var isElena = string.Equals(
                _settings.AppearanceMode,
                "elena",
                StringComparison.OrdinalIgnoreCase);
            var isCustom = false;

            IReadOnlyList<string> seasonalFiles = [];
            var wallpaperMode = (_settings.WallpaperMode ?? "manual").Trim().ToLowerInvariant();

            if (wallpaperMode == "random")
            {
                var gallery = _wallpaperService.GetGalleryFiles();
                var previous = _settings.LastRandomWallpaperPath;
                if (!forceRandom && !string.IsNullOrWhiteSpace(previous) && File.Exists(previous))
                    path = previous;
                else if (gallery.Count > 0)
                {
                    var candidates = gallery.Where(x => !string.Equals(x, previous, StringComparison.OrdinalIgnoreCase)).ToArray();
                    if (candidates.Length == 0) candidates = gallery.ToArray();
                    path = candidates[Random.Shared.Next(candidates.Length)];
                    _settings.LastRandomWallpaperPath = path;
                    _settingsService.Save(_settings);
                }
                isCustom = path is not null;
                label = path is null ? "حالت تصادفی فعال است؛ ابتدا از Wallpaper Manager تصویر دریافت کنید." : $"تصویر تصادفی · {Path.GetFileName(path)}";
            }
            else if (wallpaperMode == "seasonal")
            {
                var wallpaperMonth = PersianDate.Today().Month;
                var seasonKey = ThemeService.GetSeasonKey(wallpaperMonth);
                if (_settings.SeasonalWallpaperPaths is not null &&
                    _settings.SeasonalWallpaperPaths.TryGetValue(seasonKey, out var mapped) && File.Exists(mapped))
                {
                    path = mapped;
                    isCustom = true;
                    label = $"پس‌زمینه فصلی · {GetSeasonName(wallpaperMonth)} · {Path.GetFileName(path)}";
                }
                else if (isElena && _settings.UseSeasonalBackground)
                {
                    seasonalFiles = _themeService.GetSeasonalBackgroundPaths(wallpaperMonth);
                    path = _themeService.GetSeasonalBackgroundPath(wallpaperMonth, _seasonCarouselIndex);
                    label = path is null ? $"برای فصل {GetSeasonName(wallpaperMonth)} تصویری تنظیم نشده است." : $"پس‌زمینه فصلی · {Path.GetFileName(path)}";
                }
                else
                {
                    seasonalFiles = _themeService.GetSeasonalBackgroundPaths(wallpaperMonth);
                    path = _themeService.GetSeasonalBackgroundPath(wallpaperMonth, _seasonCarouselIndex);
                    label = path is null ? $"برای فصل {GetSeasonName(wallpaperMonth)} تصویری تنظیم نشده است." : $"پس‌زمینه فصلی · {Path.GetFileName(path)}";
                }
                isCustom = path is not null;
            }
            else if (wallpaperMode == "monthly")
            {
                var wallpaperMonth = PersianDate.Today().Month;
                var monthKey = wallpaperMonth.ToString("00", CultureInfo.InvariantCulture);
                if (_settings.MonthlyWallpaperPaths is not null &&
                    _settings.MonthlyWallpaperPaths.TryGetValue(monthKey, out var mapped) && File.Exists(mapped))
                {
                    path = mapped;
                    isCustom = true;
                    label = $"پس‌زمینه ماهانه · {PersianDate.MonthNames[wallpaperMonth - 1]} · {Path.GetFileName(path)}";
                }
                else
                {
                    var seasonKey = ThemeService.GetSeasonKey(wallpaperMonth);
                    if (_settings.SeasonalWallpaperPaths is not null &&
                        _settings.SeasonalWallpaperPaths.TryGetValue(seasonKey, out var seasonal) && File.Exists(seasonal))
                        path = seasonal;
                    else
                        path = _themeService.GetSeasonalBackgroundPath(wallpaperMonth);
                    isCustom = path is not null;
                    label = path is null ? $"برای {PersianDate.MonthNames[wallpaperMonth - 1]} تصویری تنظیم نشده است." : $"پس‌زمینه جایگزین فصلی · {Path.GetFileName(path)}";
                }
            }
            else if (isElena && _settings.UseSeasonalBackground)
            {
                StartupDiagnostics.MarkPhase("manual-background-seasonal-resolve");

                seasonalFiles = _themeService.GetSeasonalBackgroundPaths(_month);
                var seasonKey = ThemeService.GetSeasonKey(_month);

                if (!string.Equals(
                        _seasonCarouselSeasonKey,
                        seasonKey,
                        StringComparison.OrdinalIgnoreCase))
                {
                    _seasonCarouselSeasonKey = seasonKey;
                    _seasonCarouselIndex = 0;
                }

                if (seasonalFiles.Count > 0)
                {
                    _seasonCarouselIndex = Math.Clamp(
                        _seasonCarouselIndex,
                        0,
                        seasonalFiles.Count - 1);

                    path = seasonalFiles[_seasonCarouselIndex];
                }

                var season = GetCurrentSeasonName();
                label = path is null
                    ? $"Elena Mode · {season} · Season Carousel · فایل Season_N پیدا نشد"
                    : $"Elena Mode · {season} · {ToPersianDigits((_seasonCarouselIndex + 1).ToString())}/{ToPersianDigits(seasonalFiles.Count.ToString())} · {Path.GetFileName(path)}";
            }
            else if (wallpaperMode == "manual" &&
                     string.Equals(_settings.BackgroundMode, "theme-default", StringComparison.OrdinalIgnoreCase) &&
                     !string.IsNullOrWhiteSpace(_theme.DefaultWallpaperFile))
            {
                var bundled = Path.Combine(_themeService.ThemeRoot(_theme), _theme.DefaultWallpaperFile);
                if (File.Exists(bundled))
                {
                    path = bundled;
                    isCustom = true;
                    label = $"پس‌زمینه گل‌گلی · {Path.GetFileName(path)}";
                }
            }
            else if (wallpaperMode == "manual" &&
                     string.Equals(_settings.BackgroundMode, "custom", StringComparison.OrdinalIgnoreCase) &&
                     !string.IsNullOrWhiteSpace(_settings.CustomBackgroundPath) &&
                     File.Exists(_settings.CustomBackgroundPath))
            {
                path = _settings.CustomBackgroundPath;
                isCustom = true;
                StopSeasonCarousel();
                label = $"تصویر شخصی · {Path.GetFileName(path)}";
            }

            StartupDiagnostics.Log(
                $"Background image load requested: mode={_settings.BackgroundMode}; elena={isElena}; carouselIndex={_seasonCarouselIndex}; path={(path is null ? "<none>" : Path.GetFileName(path))}.");
            StartupDiagnostics.MarkPhase("manual-background-decode-start");
            var source = await PictureService.LoadImageAsync(path, decodePixelWidth: 1920);
            StartupDiagnostics.MarkPhase("manual-background-decode-complete");

            // Theme Mode must never silently jump into Elena Mode.
            if (!isElena &&
                string.Equals(_settings.BackgroundMode, "custom", StringComparison.OrdinalIgnoreCase) &&
                source is null)
            {
                _settings.BackgroundMode = "none";
                _settings.CustomBackgroundPath = null;
                _settingsService.Save(_settings);
                label = "تصویر شخصی پیدا نشد؛ پس‌زمینه Theme استفاده می‌شود.";
            }

            _backgroundImage.Source = source;
            var isBloomPastel = string.Equals(_theme.Id, "bloom-pastel", StringComparison.OrdinalIgnoreCase);
            _backgroundImage.Opacity = isBloomPastel && source is not null
                ? Math.Max(0.42, Math.Clamp(_settings.BackgroundOpacity, 0, 0.95))
                : Math.Clamp(_settings.BackgroundOpacity, 0, 0.95);
            UpdateWallpaperBackdropVisibility(source is not null);
            CrashDiagnostics.Record("WALLPAPER_APPLY",
                "mode=" + wallpaperMode + " loaded=" + (source is not null) +
                " opacity=" + _backgroundImage.Opacity.ToString("0.00", CultureInfo.InvariantCulture));

            _backgroundWash.Opacity = source is null
                ? 0
                : isBloomPastel
                    ? 0.06
                    : IsLiquidGlassActive()
                    ? 0.08
                    : IsZaraPastelActive()
                        ? 0.12
                        : isCustom
                            ? 0.16
                            : 0.24;

            _backgroundPathText.Text = label;

            if (wallpaperMode == "random" || wallpaperMode == "monthly" || wallpaperMode == "seasonal")
                StartWallpaperRotationTimer();
            else
                StopWallpaperRotationTimer();

            if (isElena && _settings.UseSeasonalBackground && source is not null && seasonalFiles.Count > 1)
                StartSeasonCarousel();
            else if (!isElena || isCustom || seasonalFiles.Count <= 1)
                StopSeasonCarousel(resetPosition: false);

            StartupDiagnostics.MarkPhase("manual-background-apply-complete");
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"ApplyBackgroundAsync failed: {ex}");
            _backgroundImage.Source = null;
            _backgroundWash.Opacity = 0;
            UpdateWallpaperBackdropVisibility(false);
            CrashDiagnostics.Record("WALLPAPER_ERROR", ex.GetType().Name);
            _backgroundPathText.Text = "بارگذاری تصویر زمینه انجام نشد.";
        }
    }

    private void StartWallpaperRotationTimer()
    {
        StopWallpaperRotationTimer();
        var mode = (_settings.WallpaperMode ?? "manual").ToLowerInvariant();
        if (mode == "manual") return;

        _wallpaperRotationTimer = DispatcherQueue.CreateTimer();
        _wallpaperRotationTimer.Interval = mode == "random"
            ? TimeSpan.FromHours(Math.Clamp(_settings.WallpaperChangeIntervalHours, 1, 168))
            : TimeSpan.FromHours(1);
        _wallpaperRotationTimer.IsRepeating = true;
        _wallpaperRotationTimer.Tick += async (_, _) =>
        {
            if (_wallpaperRotationBusy) return;
            _wallpaperRotationBusy = true;
            try
            {
                await ApplyBackgroundAsync(forceRandom: mode == "random");
            }
            finally { _wallpaperRotationBusy = false; }
        };
        _wallpaperRotationTimer.Start();
    }

    private void StopWallpaperRotationTimer()
    {
        _wallpaperRotationTimer?.Stop();
        _wallpaperRotationTimer = null;
    }

    private async Task ShowWallpaperModeDialogAsync()
    {
        var modePicker = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        var options = new (string Id, string Label, string Detail)[]
        {
            ("random", "تصادفی", "انتخاب تصادفی از گالری و تعویض دوره‌ای"),
            ("seasonal", "فصلی", "تصویر اختصاصی برای بهار، تابستان، پاییز و زمستان"),
            ("monthly", "ماهانه", "تصویر اختصاصی برای هر یک از ۱۲ ماه"),
            ("manual", "دستی", "یک تصویر ثابت که خودتان انتخاب می‌کنید")
        };
        foreach (var option in options)
            modePicker.Items.Add(new ComboBoxItem { Content = option.Label, Tag = option.Id });
        var current = (_settings.WallpaperMode ?? "manual").ToLowerInvariant();
        modePicker.SelectedItem = modePicker.Items.OfType<ComboBoxItem>()
            .FirstOrDefault(x => string.Equals((string?)x.Tag, current, StringComparison.OrdinalIgnoreCase))
            ?? modePicker.Items.OfType<ComboBoxItem>().Last();
        var details = new TextBlock
        {
            Text = options.FirstOrDefault(x => x.Id == current).Detail,
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        };
        modePicker.SelectionChanged += (_, _) =>
        {
            var id = (modePicker.SelectedItem as ComboBoxItem)?.Tag as string;
            details.Text = options.FirstOrDefault(x => x.Id == id).Detail;
        };
        var interval = new ComboBox { Header = "فاصله تعویض در حالت تصادفی" };
        foreach (var hours in new[] { 1, 6, 12, 24, 48, 72 })
            interval.Items.Add(new ComboBoxItem { Content = hours == 1 ? "هر ساعت" : $"هر {hours} ساعت", Tag = hours });
        interval.SelectedItem = interval.Items.OfType<ComboBoxItem>()
            .FirstOrDefault(x => (int)x.Tag == Math.Clamp(_settings.WallpaperChangeIntervalHours, 1, 168))
            ?? interval.Items.OfType<ComboBoxItem>().First(x => (int)x.Tag == 24);
        var content = new StackPanel { Spacing = 10, Width = 420 };
        content.Children.Add(new TextBlock { Text = "روش مدیریت و زمان‌بندی تصویر زمینه را انتخاب کنید.", TextWrapping = TextWrapping.Wrap });
        content.Children.Add(modePicker);
        content.Children.Add(details);
        content.Children.Add(interval);
        var dialog = new ContentDialog
        {
            Title = "Background Manager",
            Content = content,
            PrimaryButtonText = "تأیید و اعمال",
            CloseButtonText = "انصراف",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = (Content as FrameworkElement)?.XamlRoot
        };
        if (dialog.XamlRoot is null || await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        var selectedMode = (modePicker.SelectedItem as ComboBoxItem)?.Tag as string ?? "manual";
        _settings.WallpaperMode = selectedMode;
        _settings.WallpaperChangeIntervalHours = (int?)((interval.SelectedItem as ComboBoxItem)?.Tag) ?? 24;
        if (selectedMode == "manual")
        {
            _settings.AppearanceMode = "theme";
            _settings.UseSeasonalBackground = false;
            if (!string.IsNullOrWhiteSpace(_settings.CustomBackgroundPath) && File.Exists(_settings.CustomBackgroundPath))
                _settings.BackgroundMode = "custom";
            else
            {
                _settings.BackgroundMode = "none";
                _settingsService.Save(_settings);
                await SelectCustomBackgroundAsync();
                return;
            }
        }
        else
        {
            _settings.BackgroundMode = "managed";
            _settings.AppearanceMode = "theme";
            _settings.UseSeasonalBackground = false;
        }
        _settingsService.Save(_settings);
        await ApplyBackgroundAsync(forceRandom: selectedMode == "random");
        StatusText.Text = $"روش مدیریت تصویر زمینه: {options.First(x => x.Id == selectedMode).Label}";
    }

    private async Task SelectCustomBackgroundAsync()
    {
        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.PicturesLibrary };
        foreach (var extension in new[] { ".jpg", ".jpeg", ".png", ".webp" })
            picker.FileTypeFilter.Add(extension);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var file = await picker.PickSingleFileAsync();
        if (file is null) return;
        var copied = await _settingsService.CopyCustomBackgroundAsync(file);
        if (copied is null) { StatusText.Text = "کپی تصویر زمینه انجام نشد."; return; }
        _settings.CustomBackgroundPath = copied;
        _settings.BackgroundMode = "custom";
        _settings.WallpaperMode = "manual";
        _settings.AppearanceMode = "theme";
        _settingsService.Save(_settings);
        await ApplyBackgroundAsync();
        StatusText.Text = _backgroundImage.Source is not null
            ? "تصویر زمینه انتخاب و اعمال شد."
            : "تصویر انتخاب شد ولی نمایش آن ناموفق بود؛ گزارش Diagnostics را بررسی کنید.";
    }

    private async Task PickWallpaperMappingAsync(bool seasonal, string key)
    {
        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.PicturesLibrary };
        foreach (var extension in new[] { ".jpg", ".jpeg", ".png", ".webp" })
            picker.FileTypeFilter.Add(extension);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var file = await picker.PickSingleFileAsync();
        if (file is null) return;
        var copied = await _settingsService.CopyCustomBackgroundAsync(file);
        if (copied is null) { StatusText.Text = "ذخیره تصویر انجام نشد."; return; }
        if (seasonal)
        {
            _settings.SeasonalWallpaperPaths ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _settings.SeasonalWallpaperPaths[key] = copied;
        }
        else
        {
            _settings.MonthlyWallpaperPaths ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _settings.MonthlyWallpaperPaths[key] = copied;
        }
        _settingsService.Save(_settings);
        StatusText.Text = $"تصویر برای {(seasonal ? "فصل" : "ماه")} انتخاب‌شده ذخیره شد.";
        var currentWallpaperMonth = PersianDate.Today().Month;
        if ((seasonal && _settings.WallpaperMode == "seasonal" && key == ThemeService.GetSeasonKey(currentWallpaperMonth)) ||
            (!seasonal && _settings.WallpaperMode == "monthly" && key == currentWallpaperMonth.ToString("00", CultureInfo.InvariantCulture)))
            await ApplyBackgroundAsync();
    }

    private void UpdateMonthDecorations()
    {
        var isZaraPastel = string.Equals(
            _theme.Id,
            "zara-pastel",
            StringComparison.OrdinalIgnoreCase);

        var isElena = string.Equals(
            _settings.AppearanceMode,
            "elena",
            StringComparison.OrdinalIgnoreCase);

        if (!isZaraPastel && !isElena)
        {
            MonthLeftDecoration.Text = "";
            MonthRightDecoration.Text = "";
            return;
        }

        var pair = _month switch
        {
            1 => ("🌱", "🌸"),
            2 => ("🌷", "🌿"),
            3 => ("🌼", "🪻"),
            4 => ("☀️", "🌿"),
            5 => ("🌻", "☀️"),
            6 => ("🍉", "🌾"),
            7 => ("🍁", "🍂"),
            8 => ("🍂", "🌰"),
            9 => ("🌾", "🍁"),
            10 => ("❄️", "✦"),
            11 => ("☁️", "❄️"),
            12 => ("🌨️", "🌱"),
            _ => ("✦", "✦")
        };

        MonthLeftDecoration.Text = pair.Item1;
        MonthRightDecoration.Text = pair.Item2;

        // Zara keeps its softer secondary color; Elena follows its active
        // seasonal/manual accent so month decorations match the current mode.
        var decorationColor = isElena
            ? _theme.Accent
            : _theme.SecondaryText;

        MonthLeftDecoration.Foreground = ThemeService.Brush(decorationColor);
        MonthRightDecoration.Foreground = ThemeService.Brush(decorationColor);
    }

    private void RefreshElenaSeasonalPalette()
    {
        var isElena = string.Equals(
            _settings.AppearanceMode,
            "elena",
            StringComparison.OrdinalIgnoreCase);

        var generalIsSeasonal = string.Equals(
            _settings.ElenaAccentId,
            "seasonal",
            StringComparison.OrdinalIgnoreCase);

        var dayIsSeasonal = string.Equals(
            _settings.ElenaDayAccentId,
            "seasonal",
            StringComparison.OrdinalIgnoreCase);

        if (!isElena || (!generalIsSeasonal && !dayIsSeasonal))
            return;

        var updatedTheme = _themeService.ResolveAppearance(_settings, _month);
        if (string.Equals(updatedTheme.Accent, _theme.Accent, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(updatedTheme.SelectedDay, _theme.SelectedDay, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(updatedTheme.WindowBackground, _theme.WindowBackground, StringComparison.OrdinalIgnoreCase))
            return;

        _theme = updatedTheme;
        ApplyAppearanceBrushesOnly();

        StartupDiagnostics.Log(
            $"Elena seasonal palette changed for Persian month {_month}: accent={_theme.Accent}, selectedDay={_theme.SelectedDay}");
    }

    private void BuildCalendar()
    {
        CrashDiagnostics.Record("CALENDAR_RENDER_BEGIN", "year=" + _year + " month=" + _month);
        ReportMonthAchievement();
        RefreshElenaSeasonalPalette();
        MonthTitle.Text = $"{PersianDate.MonthNames[_month - 1]} {_year}";
        UpdateMonthDecorations();
        CalendarGrid.Children.Clear();
        CalendarGrid.RowDefinitions.Clear();
        CalendarGrid.ColumnDefinitions.Clear();
        _calendarOccasionPanels.Clear();
        _calendarDayNumberLabels.Clear();
        _calendarGregorianDayLabels.Clear();
        _calendarHijriDayLabels.Clear();
        _calendarPrimaryDayLabels.Clear();
        _calendarMourningRibbons.Clear();
        _calendarCellButtons.Clear();
        _calendarHolidayDates.Clear();
        _calendarHolidayOccasionLabels.Clear();

        for (var i = 0; i < 7; i++)
            CalendarGrid.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < 6; i++)
            CalendarGrid.RowDefinitions.Add(new RowDefinition());

        var cells = MonthGridBuilder.Build(_year, _month);
        for (var i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            var dayNumber = new TextBlock
            {
                Text = ToPersianDigits(cell.Date.Day.ToString())
            };

            var gregorianDate = cell.Date.ToDateOnly();
            var gregorianDayNumber = new TextBlock
            {
                Text = gregorianDate.Day.ToString(CultureInfo.InvariantCulture)
            };

            var gregorianDateTime = gregorianDate.ToDateTime(TimeOnly.MinValue);
            var hijriCalendar = new HijriCalendar();
            var hijriDay = hijriCalendar.GetDayOfMonth(gregorianDateTime);
            var hijriMonth = hijriCalendar.GetMonth(gregorianDateTime);
            var hijriYear = hijriCalendar.GetYear(gregorianDateTime);

            var hijriDayNumber = new TextBlock
            {
                Text = ToArabicIndicDigits(hijriDay.ToString(CultureInfo.InvariantCulture))
            };

            ToolTipService.SetToolTip(
                dayNumber,
                $"شمسی: {ToPersianDigits(cell.Date.Year.ToString())}/" +
                $"{ToPersianDigits(cell.Date.Month.ToString("00"))}/" +
                $"{ToPersianDigits(cell.Date.Day.ToString("00"))}");
            ToolTipService.SetToolTip(
                gregorianDayNumber,
                $"میلادی: {gregorianDate:yyyy-MM-dd}");
            ToolTipService.SetToolTip(
                hijriDayNumber,
                $"قمری: {ToArabicIndicDigits(hijriYear.ToString(CultureInfo.InvariantCulture))}/" +
                $"{ToArabicIndicDigits(hijriMonth.ToString("00", CultureInfo.InvariantCulture))}/" +
                $"{ToArabicIndicDigits(hijriDay.ToString("00", CultureInfo.InvariantCulture))}");

            TextBlock LabelForCalendar(string key)
                => NormalizeCalendarKey(key) switch
                {
                    "gregorian" => gregorianDayNumber,
                    "hijri" => hijriDayNumber,
                    _ => dayNumber
                };

            var order = GetCalendarOrderKeys();
            var primaryLabel = LabelForCalendar(order[0]);
            var secondaryLabel = LabelForCalendar(order[1]);
            var tertiaryLabel = LabelForCalendar(order[2]);

            ConfigureCalendarDateLabel(
                primaryLabel,
                order[0],
                slot: 0,
                isHoliday: cell.Date.DayOfWeek == DayOfWeek.Friday);
            ConfigureCalendarDateLabel(
                secondaryLabel,
                order[1],
                slot: 1,
                isHoliday: false);
            ConfigureCalendarDateLabel(
                tertiaryLabel,
                order[2],
                slot: 2,
                isHoliday: false);

            var dateHeader = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                FlowDirection = FlowDirection.LeftToRight
            };
            dateHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            dateHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dateHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });

            Grid.SetColumn(primaryLabel, 1);
            dateHeader.Children.Add(primaryLabel);
            Grid.SetColumn(secondaryLabel, 2);
            secondaryLabel.Visibility = _settings.ShowSecondaryCalendar ? Visibility.Visible : Visibility.Collapsed;
            dateHeader.Children.Add(secondaryLabel);

            var occasionPanel = new StackPanel
            {
                Spacing = 2,
                Margin = new Thickness(2, 4, 2, 0)
            };

            var content = new StackPanel
            {
                Spacing = 2,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            content.Children.Add(dateHeader);
            content.Children.Add(occasionPanel);

            // Diagonal black mourning ribbon anchored to the top-left corner.
            var mourningRibbon = new Border
            {
                Width = 38,
                Height = 8,
                Background = new SolidColorBrush(Colors.Black),
                CornerRadius = new CornerRadius(2),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(-6, 7, 0, 0),
                FlowDirection = FlowDirection.LeftToRight,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5),
                RenderTransform = new RotateTransform { Angle = -45 }
            };
            ToolTipService.SetToolTip(
                mourningRibbon,
                "تعطیل رسمی سوگواری");

            var cellLayer = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                MinHeight = 0
            };
            cellLayer.Children.Add(content);

            var physicalOverlay = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                FlowDirection = FlowDirection.LeftToRight,
                IsHitTestVisible = false
            };
            tertiaryLabel.Visibility = _settings.ShowTertiaryCalendar ? Visibility.Visible : Visibility.Collapsed;
            physicalOverlay.Children.Add(tertiaryLabel);
            physicalOverlay.Children.Add(mourningRibbon);
            cellLayer.Children.Add(physicalOverlay);

            var button = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                Margin = new Thickness(1),
                MinWidth = 0,
                MinHeight = 0,
                Padding = new Thickness(3),
                Opacity = cell.IsCurrentMonth ? 1 : 0.48,
                Background = CreateCalendarCellBrush(
                    cell.Date == _selected
                        ? _theme.SelectedDay
                        : GetWeekdayColor(i % 7),
                    cell.Date == _selected),
                BorderBrush = cell.Date == _selected
                    ? BrushWithAlpha(
                        _theme.PrimaryText,
                        IsLiquidGlassActive() ? (byte)0xB8 : (byte)0x9A)
                    : BrushWithAlpha(
                        "#FFFFFFFF",
                        IsLiquidGlassActive() ? (byte)0xD8 : (byte)0xB8),
                BorderThickness = cell.Date == _selected
                    ? new Thickness(IsLiquidGlassActive() ? 2.0 : 1.6)
                    : new Thickness(1),
                CornerRadius = new CornerRadius(IsLiquidGlassActive() ? 22 : 18),
                Content = cellLayer
            };

            var captured = cell.Date;
            AttachDayCardContextMenu(button, captured);
            button.Click += async (_, _) =>
            {
                _selected = captured;
                BuildCalendar();
                await LoadSelectedDayAsync();
            };

            _calendarOccasionPanels[captured] = occasionPanel;
            _calendarDayNumberLabels[captured] = dayNumber;
            _calendarGregorianDayLabels[captured] = gregorianDayNumber;
            _calendarHijriDayLabels[captured] = hijriDayNumber;
            _calendarPrimaryDayLabels[captured] = primaryLabel;
            _calendarMourningRibbons[captured] = mourningRibbon;
            _calendarCellButtons[captured] = button;

            Grid.SetRow(button, i / 7);
            Grid.SetColumn(button, i % 7);
            CalendarGrid.Children.Add(button);
        }

        ApplyUserFont(CalendarGrid);
        ApplyCalendarOrderTypography();
        ApplyCornerRadiusLive(CalendarGrid);
        ApplyResponsiveCalendarSizing();

        if (_postActivationInitializationStarted)
        {
            _ = LoadCalendarCellOccasionsAsync(_year, _month);
            _ = EnsureYearOccasionsAsync(_year);
            _ = ApplyBackgroundAsync();
        }
        else
        {
            StartupDiagnostics.Log("BuildCalendar: async refresh deferred until post-activation.");
        }
        CrashDiagnostics.Record("CALENDAR_RENDER_END", "year=" + _year + " month=" + _month);
    }

    // WinUI reports ActualWidth/ActualHeight in effective pixels (DIPs), after
    // display scaling. Recalculate on launch, resize and month navigation.
    private void ApplyResponsiveCalendarSizing()
    {
        if (_responsiveCalendarSizingBusy || _calendarViewport is null ||
            _calendarViewportBody is null || _calendarWeekdayGrid is null)
            return;

        var viewportWidth = _calendarViewport.ActualWidth;
        var viewportHeight = _calendarViewport.ActualHeight;
        if (viewportWidth < 1 || viewportHeight < 1 ||
            CalendarGrid.ColumnDefinitions.Count != 7 ||
            CalendarGrid.RowDefinitions.Count != 6)
            return;

        _responsiveCalendarSizingBusy = true;
        try
        {
            // Reserve room for the vertical scrollbar and DPI rounding.
            var width = Math.Max(392, viewportWidth - 18);
            var cardWidth = width / 7.0;
            var compact = cardWidth < 108;
            var veryCompact = cardWidth < 78;
            var rowHeight = Math.Max(52, (viewportHeight - 47) / 6.0);
            var dayHeight = Math.Max(48, rowHeight - 2);

            _calendarViewportBody.Width = width;
            _calendarViewportBody.MinWidth = 0;
            _calendarWeekdayGrid.Width = width;
            CalendarGrid.Width = width;

            for (var i = 0; i < 7; i++)
            {
                CalendarGrid.ColumnDefinitions[i].Width =
                    new GridLength(1, GridUnitType.Star);
                _calendarWeekdayGrid.ColumnDefinitions[i].Width =
                    new GridLength(1, GridUnitType.Star);
            }

            for (var i = 0; i < 6; i++)
                CalendarGrid.RowDefinitions[i].Height = new GridLength(rowHeight);

            for (var i = 0; i < _weekdayHeaderLabels.Count; i++)
            {
                _weekdayHeaderLabels[i].FontSize = veryCompact ? 9 : compact ? 10 : 12;
                _weekdayHeaderLabels[i].Text = veryCompact
                    ? new[] { "ش", "ی", "د", "س", "چ", "پ", "ج" }[i]
                    : new[] { "شنبه", "یکشنبه", "دوشنبه", "سه‌شنبه",
                              "چهارشنبه", "پنجشنبه", "جمعه" }[i];
            }

            foreach (var (date, button) in _calendarCellButtons)
            {
                button.Width = Math.Max(48, cardWidth - 3);
                button.Height = dayHeight;
                button.Padding = new Thickness(veryCompact ? 1 : compact ? 2 : 4);
                button.Margin = new Thickness(1);
                button.CornerRadius = new CornerRadius(compact ? 9 : 15);

                if (_calendarPrimaryDayLabels.TryGetValue(date, out var primary))
                    primary.FontSize = veryCompact ? 12 : compact ? 15 : 19;
                if (_calendarGregorianDayLabels.TryGetValue(date, out var gregorian) &&
                    gregorian != primary)
                    gregorian.FontSize = veryCompact ? 8 : compact ? 9 : 10;
                if (_calendarHijriDayLabels.TryGetValue(date, out var hijri) &&
                    hijri != primary)
                    hijri.FontSize = veryCompact ? 8 : compact ? 9 : 10;
                if (_calendarDayNumberLabels.TryGetValue(date, out var persian) &&
                    persian != primary)
                    persian.FontSize = veryCompact ? 8 : compact ? 9 : 10;

                if (_calendarOccasionPanels.TryGetValue(date, out var occasions))
                {
                    occasions.MaxHeight = Math.Max(0, dayHeight - 28);
                    foreach (var label in occasions.Children.OfType<TextBlock>())
                    {
                        label.MaxLines = rowHeight < 75 ? 1 : 2;
                        label.FontSize = veryCompact ? 8 : compact ? 9 : 10.5;
                    }
                }
            }
        }
        finally
        {
            _responsiveCalendarSizingBusy = false;
        }
    }

    private bool IsCalendarOccasionVisible(Occasion occasion)
        => _pictureService.ResolveOccasionCalendar(occasion) switch
        {
            CalendarSystemKind.Persian => _settings.ShowPersianOccasions,
            CalendarSystemKind.Hijri => _settings.ShowHijriOccasions,
            CalendarSystemKind.Gregorian => _settings.ShowGregorianOccasions,
            _ => true
        };

    private int _occasionRenderGeneration;

    private async Task LoadCalendarCellOccasionsAsync(int year, int month)
    {
        var generation = ++_occasionRenderGeneration;
        try
        {
            var days = PersianDate.DaysInMonth(year, month);

            for (var day = 1; day <= days; day++)
            {
                var date = new PersianDate(year, month, day);
                var snapshot = await _repository.GetDayAsync(date);

                if (generation != _occasionRenderGeneration || year != _year || month != _month ||
                    !_calendarOccasionPanels.TryGetValue(date, out var panel))
                    return;

                panel.Children.Clear();

                var filteredOccasions = snapshot.Occasions.Where(IsCalendarOccasionVisible).ToArray();
                var visible = filteredOccasions
                    .OrderByDescending(x => x.IsHoliday)
                    .ThenBy(x => x.Source == "personal" ? 0 : 1)
                    .ThenBy(x => x.Title)
                    .Take(3)
                    .ToArray();

                foreach (var occasion in visible)
                {
                    var effectiveHoliday = IsOfficialHolidayOccasion(date, occasion);
                    var mourning = IsMourningHolidayTitle(occasion.Title);
                    var badge = GetOccasionBadge(occasion.Title, effectiveHoliday, mourning);

                    var occasionLabel = new TextBlock
                    {
                        Text = string.IsNullOrWhiteSpace(badge)
                            ? occasion.Title
                            : $"{badge} {occasion.Title}",
                        FontSize = 10.5,
                        TextWrapping = TextWrapping.Wrap,
                        MaxLines = 2,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Foreground = effectiveHoliday
                            ? ThemeService.Brush(_theme.HolidayText)
                            : ThemeService.Brush(_theme.PrimaryText)
                    };

                    if (_settings.ShowOccasionPictures)
                    {
                        var picturePath = _pictureService.ResolveOccasionPicture(occasion);
                        var pictureSource = await PictureService.LoadImageAsync(
                            picturePath,
                            decodePixelWidth: 64);
                        if (generation != _occasionRenderGeneration || year != _year || month != _month) return;

                        if (pictureSource is not null)
                        {
                            var occasionRow = new Grid
                            {
                                ColumnSpacing = 4,
                                HorizontalAlignment = HorizontalAlignment.Stretch,
                                FlowDirection = FlowDirection.LeftToRight
                            };
                            occasionRow.ColumnDefinitions.Add(
                                new ColumnDefinition { Width = new GridLength(20) });
                            occasionRow.ColumnDefinitions.Add(
                                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                            var picture = new Image
                            {
                                Width = 18,
                                Height = 18,
                                Stretch = Stretch.UniformToFill,
                                VerticalAlignment = VerticalAlignment.Top
                            };
                            picture.Source = pictureSource;

                            Grid.SetColumn(picture, 0);
                            occasionRow.Children.Add(picture);
                            Grid.SetColumn(occasionLabel, 1);
                            occasionRow.Children.Add(occasionLabel);
                            panel.Children.Add(occasionRow);
                        }
                        else
                        {
                            panel.Children.Add(occasionLabel);
                        }
                    }
                    else
                    {
                        panel.Children.Add(occasionLabel);
                    }

                    if (effectiveHoliday)
                        _calendarHolidayOccasionLabels.Add(occasionLabel);
                }

                // Event icons match the Android calendar's at-a-glance badges.
                var eventIcons = snapshot.Events
                    .Select(x => string.IsNullOrWhiteSpace(x.Category) ? "📌" : x.Category!)
                    .Distinct()
                    .Take(3)
                    .ToArray();
                if (eventIcons.Length > 0)
                {
                    panel.Children.Add(new TextBlock
                    {
                        Text = string.Join(" ", eventIcons.Take(2)) +
                            (eventIcons.Length > 2 ? " +" : ""),
                        FontSize = 11,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                }

                if (filteredOccasions.Length > visible.Length)
                {
                    panel.Children.Add(new TextBlock
                    {
                        Text = $"+{ToPersianDigits((filteredOccasions.Length - visible.Length).ToString())}",
                        FontSize = 10,
                        Opacity = 0.55,
                        HorizontalAlignment = HorizontalAlignment.Center
                    });
                }

                var hasOfficialHoliday = snapshot.Occasions.Any(
                    x => IsOfficialHolidayOccasion(date, x));

                if (hasOfficialHoliday)
                    _calendarHolidayDates.Add(date);
                else
                    _calendarHolidayDates.Remove(date);

                if ((date.DayOfWeek == DayOfWeek.Friday || hasOfficialHoliday) &&
                    _calendarPrimaryDayLabels.TryGetValue(date, out var dayLabel))
                {
                    dayLabel.Foreground = ThemeService.Brush(_theme.HolidayText);
                    dayLabel.FontWeight = Microsoft.UI.Text.FontWeights.Bold;
                }

                var hasMourningHoliday = snapshot.Occasions.Any(
                    x => IsMourningHolidayTitle(x.Title));

                if (_calendarMourningRibbons.TryGetValue(date, out var ribbon))
                {
                    ribbon.Visibility = hasMourningHoliday
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                }

                ApplyUserFont(panel);
            }
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"LoadCalendarCellOccasionsAsync failed: {ex}");
        }
    }

    private async Task EnsureYearOccasionsAsync(int year)
    {
        if (!_yearSyncInFlight.Add(year))
            return;

        try
        {
            var last = await _repository.GetLastOccasionSyncAsync(_occasionSource.Name, year);
            var needsRefresh = last is null ||
                               DateTimeOffset.UtcNow - last.Value >= TimeSpan.FromDays(7);

            if (needsRefresh)
            {
                DispatcherQueue.TryEnqueue(() =>
                    SyncProgress.Text = $"در حال به‌روزرسانی مناسبت‌های {ToPersianDigits(year.ToString())} از time.ir...");

                var count = await _planner.SyncOccasionsAsync(_occasionSource, year);

                DispatcherQueue.TryEnqueue(() =>
                {
                    StatusText.Text = $"{ToPersianDigits(count.ToString())} مناسبت سال {ToPersianDigits(year.ToString())} از time.ir به‌روزرسانی شد.";
                    SyncProgress.Text = "";
                });
            }

            _yearSyncedThisSession.Add(year);

            if (needsRefresh && year == _year)
                await LoadCalendarCellOccasionsAsync(_year, _month);
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Automatic time.ir sync for {year} failed: {ex}");

            DispatcherQueue.TryEnqueue(() =>
            {
                SyncProgress.Text = "";
                StatusText.Text =
                    $"به‌روزرسانی time.ir انجام نشد؛ آخرین اطلاعات محلی حفظ شد. {ex.Message}";
            });
        }
        finally
        {
            _yearSyncInFlight.Remove(year);
        }
    }

    private async Task LoadSelectedDayAsync()
    {
        try
        {
            CrashDiagnostics.Record("DAY_READ_BEGIN", "day=" + _selected);
            var snapshot = await _repository.GetDayAsync(_selected);
            CrashDiagnostics.Record("DAY_READ_END", "has_note=" + (snapshot.Note != null));
            ApplySelectedDateCalendarOrder();
            NoteBox.Text = snapshot.Note?.Text ?? string.Empty;
            NotePinnedCheck.IsChecked = snapshot.Note?.Pinned == true;
            RefreshDayMediaPanel();

            OccasionsPanel.Children.Clear();
            _selectedHolidayOccasionLabels.Clear();
            _selectedOccasionCards.Clear();
            var personalOccasionLookup = (await _repository.GetSpecialOccasionsAsync())
                .ToDictionary(x => x.Id, StringComparer.Ordinal);
            foreach (var item in snapshot.Occasions)
            {
                if (item.Source == "personal" && personalOccasionLookup.TryGetValue(item.Id, out var personalItem))
                {
                    var personalRow = new StackPanel { Spacing = 5, Padding = new Thickness(8) };
                    personalRow.Children.Add(new TextBlock
                    {
                        Text = "✦ " + personalItem.Title + " · مناسبت شخصی",
                        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                        Foreground = ThemeService.Brush("#FF9A6700"),
                        TextWrapping = TextWrapping.Wrap
                    });
                    var personalActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                    var editPersonal = MakeButton("ویرایش");
                    editPersonal.Click += async (_, _) => await EditSpecialOccasionAsync(personalItem);
                    var deletePersonal = MakeButton("حذف");
                    deletePersonal.Click += async (_, _) => await DeleteSpecialOccasionAsync(personalItem);
                    personalActions.Children.Add(editPersonal);
                    personalActions.Children.Add(deletePersonal);
                    personalRow.Children.Add(personalActions);
                    OccasionsPanel.Children.Add(ApplyPersonalOccasionRing(new Border
                    {
                        BorderThickness = new Thickness(1.5),
                        Background = BrushWithAlpha("#FFFFD76A", 0x0C),
                        CornerRadius = new CornerRadius(10),
                        Child = personalRow
                    }, personalItem.Id));
                    continue;
                }

                var effectiveHoliday = IsOfficialHolidayOccasion(_selected, item);
                var mourning = IsMourningHolidayTitle(item.Title);
                var badge = GetOccasionBadge(item.Title, effectiveHoliday, mourning);

                var text = new TextBlock
                {
                    Text = $"{(effectiveHoliday ? "●" : "•")} {(string.IsNullOrWhiteSpace(badge) ? "" : badge + " ")}{item.Title}",
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = effectiveHoliday
                        ? ThemeService.Brush(_theme.HolidayText)
                        : ThemeService.Brush(_theme.PrimaryText)
                };

                if (effectiveHoliday)
                    _selectedHolidayOccasionLabels.Add(text);

                if (!_settings.ShowOccasionPictures)
                {
                    OccasionsPanel.Children.Add(text);
                    continue;
                }

                var row = new Grid
                {
                    ColumnSpacing = 8,
                    Padding = new Thickness(6)
                };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var image = new Image
                {
                    Width = 44,
                    Height = 44,
                    Stretch = Stretch.UniformToFill
                };

                var picturePath = _pictureService.ResolveOccasionPicture(item);
                image.Source = await PictureService.LoadImageAsync(picturePath);

                Grid.SetColumn(image, 0);
                row.Children.Add(image);
                Grid.SetColumn(text, 1);
                row.Children.Add(text);

                var occasionCard = new Border
                {
                    Background = ThemeService.Brush(_theme.CardBackground),
                    CornerRadius = new CornerRadius(10),
                    BorderBrush = effectiveHoliday
                        ? ThemeService.Brush(_theme.HolidayText)
                        : ThemeService.Brush(_theme.Accent),
                    BorderThickness = new Thickness(1),
                    Child = row
                };
                _selectedOccasionCards.Add((occasionCard, effectiveHoliday));
                OccasionsPanel.Children.Add(occasionCard);
            }
            if (snapshot.Occasions.Count == 0)
                OccasionsPanel.Children.Add(new TextBlock
                {
                    Text = "مناسبتی ثبت نشده",
                    Opacity = 0.55,
                    Foreground = ThemeService.Brush(_theme.SecondaryText)
                });

            EventsPanel.Children.Clear();
            foreach (var item in snapshot.Events)
            {
                var row = new StackPanel { Spacing = 5 };
                row.Children.Add(new TextBlock
                {
                    Text = $"{(item.Privacy == PrivacyLevel.Private ? "🔒 " : "")}{(string.IsNullOrWhiteSpace(item.Category) ? "📌" : item.Category)} {(item.StartTime is null ? "تمام‌روز" : item.StartTime.Value.ToString("HH:mm"))}  {item.Title}",
                    TextWrapping = TextWrapping.Wrap
                });
                var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                var edit = MakeButton("ویرایش");
                edit.Click += async (_, _) => await EditEventAsync(item);
                var delete = MakeButton("حذف");
                delete.Click += async (_, _) => await DeleteEventAsync(item);
                actions.Children.Add(edit); actions.Children.Add(delete);
                row.Children.Add(actions);
                EventsPanel.Children.Add(row);
            }
            if (snapshot.Events.Count == 0)
                EventsPanel.Children.Add(new TextBlock { Text = "رویدادی ندارید", Opacity = 0.55 });

            TasksPanel.Children.Clear();
            foreach (var item in snapshot.Tasks)
            {
                var checkbox = new CheckBox
                {
                    Content = $"{(item.DueTime is null ? "" : item.DueTime.Value.ToString("HH:mm") + "  ")}{item.Title}",
                    IsChecked = item.Completed,
                    Tag = item.Id
                };

                checkbox.Click += async (sender, _) =>
                {
                    if (sender is CheckBox cb && cb.Tag is string id)
                    {
                        var completed = cb.IsChecked == true;
                        await _repository.SetTaskCompletedAsync(id, completed);
                        await _repository.AddActivityAsync(new ActivityLogEntry(
                            Guid.NewGuid().ToString("N"),
                            DateTimeOffset.UtcNow,
                            completed ? "task-completed" : "task-reopened",
                            CalendarItemKind.Task,
                            id,
                            item.Title));
                        await LoadSelectedDayAsync();
                        await LoadActivitiesAsync();
                    }
                };

                var row = new StackPanel { Spacing = 4 };
                row.Children.Add(checkbox);
                var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                var edit = MakeButton("ویرایش");
                edit.Click += async (_, _) => await EditTaskAsync(item);
                var delete = MakeButton("حذف");
                delete.Click += async (_, _) => await DeleteTaskAsync(item);
                actions.Children.Add(edit); actions.Children.Add(delete);
                row.Children.Add(actions);
                TasksPanel.Children.Add(row);
            }
            if (snapshot.Tasks.Count == 0)
                TasksPanel.Children.Add(new TextBlock { Text = "کاری ندارید", Opacity = 0.55 });

            ApplyUserFont(OccasionsPanel);
            ApplyUserFont(EventsPanel);
            ApplyUserFont(TasksPanel);
            ApplyCornerRadiusLive(OccasionsPanel);
            ApplyCornerRadiusLive(EventsPanel);
            ApplyCornerRadiusLive(TasksPanel);
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"LoadSelectedDayAsync failed: {ex}");
            CrashDiagnostics.Fatal("LoadSelectedDayAsync", ex, false);
            StatusText.Text = ex.Message;
        }
    }

    private async void JumpToDate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var typeBox = BuildCalendarSystemComboBox();
            var yearBox = CreateDatePartBox("سال", "مثلاً 1405");
            var monthBox = CreateDatePartBox("ماه", "1 تا 12");
            var dayBox = CreateDatePartBox("روز", "1 تا 31");

            void RefreshInput()
            {
                var conversion = CalendarDateConverter.Convert(_selected.ToDateOnly());
                SetDatePartBoxes(
                    conversion,
                    CalendarSystemFromSelection(typeBox),
                    yearBox,
                    monthBox,
                    dayBox);
            }

            typeBox.SelectionChanged += (_, _) => RefreshInput();
            RefreshInput();

            var form = new StackPanel
            {
                Spacing = 10,
                Width = 380
            };
            form.Children.Add(new TextBlock
            {
                Text = "نوع تقویم را انتخاب کنید؛ سال، ماه و روز هرکدام در یک فیلد مستقل هستند.",
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.68
            });
            form.Children.Add(typeBox);
            form.Children.Add(yearBox);
            form.Children.Add(monthBox);
            form.Children.Add(dayBox);

            var dialog = new ContentDialog
            {
                Title = "پرش به تاریخ",
                Content = form,
                PrimaryButtonText = "پرش",
                CloseButtonText = "انصراف",
                DefaultButton = ContentDialogButton.Primary
            };

            if (Content is FrameworkElement root && root.XamlRoot is not null)
                dialog.XamlRoot = root.XamlRoot;

            var result = await dialog.ShowAsync();
            if (result != ContentDialogResult.Primary)
                return;

            if (!TryReadSeparatedDate(
                    yearBox,
                    monthBox,
                    dayBox,
                    CalendarSystemFromSelection(typeBox),
                    out var conversionResult,
                    out var error))
            {
                StatusText.Text = error;
                return;
            }

            _selected = conversionResult.Persian;
            _year = _selected.Year;
            _month = _selected.Month;

            BuildCalendar();
            await LoadSelectedDayAsync();
            await LoadCalendarCellOccasionsAsync(_year, _month);
            QueueSeasonCarouselRefreshForDisplayedMonth();

            StatusText.Text =
                $"پرش انجام شد: {ToPersianDigits(_selected.Year.ToString())}/" +
                $"{ToPersianDigits(_selected.Month.ToString("00"))}/" +
                $"{ToPersianDigits(_selected.Day.ToString("00"))}";
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Jump-to-date failed: {ex}");
            StatusText.Text = $"پرش به تاریخ انجام نشد: {ex.Message}";
        }
    }

    private async void DateConverter_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var typeBox = BuildCalendarSystemComboBox();
            var yearBox = CreateDatePartBox("سال", "مثلاً 1405");
            var monthBox = CreateDatePartBox("ماه", "1 تا 12");
            var dayBox = CreateDatePartBox("روز", "1 تا 31");

            var resultText = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 26,
                FontSize = 14,
                Foreground = ThemeService.Brush(_theme.PrimaryText)
            };

            var resultCard = new Border
            {
                Padding = new Thickness(12),
                CornerRadius = new CornerRadius(CurrentUiCornerRadius),
                BorderBrush = BrushWithAlpha(_theme.Accent, 0xA0),
                BorderThickness = new Thickness(1),
                Background = BrushWithAlpha(_theme.CardBackground, 0xD8),
                Child = resultText
            };

            var suppressLiveRender = false;

            void RenderConversion()
            {
                if (suppressLiveRender)
                    return;

                if (!TryReadSeparatedDate(
                        yearBox,
                        monthBox,
                        dayBox,
                        CalendarSystemFromSelection(typeBox),
                        out var converted,
                        out var error))
                {
                    resultText.Text = error;
                    return;
                }

                resultText.Text = FormatConversionResult(converted);
            }

            void RefreshInput()
            {
                suppressLiveRender = true;
                var conversion = CalendarDateConverter.Convert(_selected.ToDateOnly());
                SetDatePartBoxes(
                    conversion,
                    CalendarSystemFromSelection(typeBox),
                    yearBox,
                    monthBox,
                    dayBox);
                suppressLiveRender = false;
                RenderConversion();
            }

            typeBox.SelectionChanged += (_, _) => RefreshInput();
            yearBox.TextChanged += (_, _) => RenderConversion();
            monthBox.TextChanged += (_, _) => RenderConversion();
            dayBox.TextChanged += (_, _) => RenderConversion();

            var convertButton = MakeButton("تبدیل");
            convertButton.HorizontalAlignment = HorizontalAlignment.Stretch;
            convertButton.Click += (_, _) => RenderConversion();

            var form = new StackPanel
            {
                Spacing = 10,
                Width = 430
            };
            form.Children.Add(new TextBlock
            {
                Text = "تقویم مبدأ را انتخاب کنید؛ سال، ماه و روز جداگانه وارد می‌شوند.",
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.68
            });
            form.Children.Add(typeBox);
            form.Children.Add(yearBox);
            form.Children.Add(monthBox);
            form.Children.Add(dayBox);
            form.Children.Add(convertButton);
            form.Children.Add(resultCard);

            RefreshInput();

            var dialog = new ContentDialog
            {
                Title = "مبدل تاریخ",
                Content = form,
                CloseButtonText = "بستن"
            };

            if (Content is FrameworkElement root && root.XamlRoot is not null)
                dialog.XamlRoot = root.XamlRoot;

            await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Date converter failed: {ex}");
            StatusText.Text = $"مبدل تاریخ اجرا نشد: {ex.Message}";
        }
    }

    private static TextBox CreateDatePartBox(
        string header,
        string placeholder)
        => new()
        {
            Header = header,
            PlaceholderText = placeholder,
            FlowDirection = FlowDirection.LeftToRight,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

    private static TextBox CreateTimePartBox(
        string header,
        string placeholder)
        => new()
        {
            Header = header,
            PlaceholderText = placeholder,
            FlowDirection = FlowDirection.LeftToRight,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

    private static void SetDatePartBoxes(
        CalendarDateConversionResult conversion,
        CalendarSystemKind calendar,
        TextBox yearBox,
        TextBox monthBox,
        TextBox dayBox)
    {
        switch (calendar)
        {
            case CalendarSystemKind.Gregorian:
                yearBox.Text = conversion.Gregorian.Year.ToString(CultureInfo.InvariantCulture);
                monthBox.Text = conversion.Gregorian.Month.ToString(CultureInfo.InvariantCulture);
                dayBox.Text = conversion.Gregorian.Day.ToString(CultureInfo.InvariantCulture);
                break;

            case CalendarSystemKind.Hijri:
                yearBox.Text = conversion.Hijri.Year.ToString(CultureInfo.InvariantCulture);
                monthBox.Text = conversion.Hijri.Month.ToString(CultureInfo.InvariantCulture);
                dayBox.Text = conversion.Hijri.Day.ToString(CultureInfo.InvariantCulture);
                break;

            default:
                yearBox.Text = conversion.Persian.Year.ToString(CultureInfo.InvariantCulture);
                monthBox.Text = conversion.Persian.Month.ToString(CultureInfo.InvariantCulture);
                dayBox.Text = conversion.Persian.Day.ToString(CultureInfo.InvariantCulture);
                break;
        }
    }

    private static bool TryReadSeparatedDate(
        TextBox yearBox,
        TextBox monthBox,
        TextBox dayBox,
        CalendarSystemKind calendar,
        out CalendarDateConversionResult result,
        out string error)
    {
        result = default;
        error = string.Empty;

        if (!int.TryParse(
                PersianQuickAddParser.NormalizeDigits(yearBox.Text ?? string.Empty),
                out var year))
        {
            error = "سال معتبر نیست.";
            return false;
        }

        if (!int.TryParse(
                PersianQuickAddParser.NormalizeDigits(monthBox.Text ?? string.Empty),
                out var month))
        {
            error = "ماه معتبر نیست.";
            return false;
        }

        if (!int.TryParse(
                PersianQuickAddParser.NormalizeDigits(dayBox.Text ?? string.Empty),
                out var day))
        {
            error = "روز معتبر نیست.";
            return false;
        }

        try
        {
            result = CalendarDateConverter.Convert(calendar, year, month, day);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            error = "ترکیب سال، ماه و روز در تقویم انتخاب‌شده معتبر نیست.";
            return false;
        }
        catch (Exception ex)
        {
            error = $"تاریخ معتبر نیست: {ex.Message}";
            return false;
        }
    }

    private static bool TryReadSeparatedTime(
        TextBox hourBox,
        TextBox minuteBox,
        out TimeOnly time,
        out string error)
    {
        time = default;
        error = string.Empty;

        if (!int.TryParse(
                PersianQuickAddParser.NormalizeDigits(hourBox.Text ?? string.Empty),
                out var hour) ||
            hour is < 0 or > 23)
        {
            error = "ساعت باید بین 0 تا 23 باشد.";
            return false;
        }

        if (!int.TryParse(
                PersianQuickAddParser.NormalizeDigits(minuteBox.Text ?? string.Empty),
                out var minute) ||
            minute is < 0 or > 59)
        {
            error = "دقیقه باید بین 0 تا 59 باشد.";
            return false;
        }

        time = new TimeOnly(hour, minute);
        return true;
    }

    private ComboBox BuildCalendarSystemComboBox()
    {
        var box = new ComboBox
        {
            Header = "نوع تقویم",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            SelectedIndex = 0
        };

        box.Items.Add("شمسی");
        box.Items.Add("میلادی");
        box.Items.Add("قمری");
        return box;
    }

    private static CalendarSystemKind CalendarSystemFromSelection(ComboBox box)
        => box.SelectedIndex switch
        {
            1 => CalendarSystemKind.Gregorian,
            2 => CalendarSystemKind.Hijri,
            _ => CalendarSystemKind.Persian
        };

    private static string FormatConversionInput(
        CalendarDateConversionResult conversion,
        CalendarSystemKind calendar)
        => calendar switch
        {
            CalendarSystemKind.Persian =>
                $"{conversion.Persian.Year:0000}/{conversion.Persian.Month:00}/{conversion.Persian.Day:00}",

            CalendarSystemKind.Gregorian =>
                conversion.Gregorian.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture),

            CalendarSystemKind.Hijri =>
                $"{conversion.Hijri.Year:0000}/{conversion.Hijri.Month:00}/{conversion.Hijri.Day:00}",

            _ => conversion.Persian.ToString()
        };

    private static string FormatConversionResult(
        CalendarDateConversionResult conversion)
    {
        var persianNumeric =
            $"{ToPersianDigits(conversion.Persian.Year.ToString())}/" +
            $"{ToPersianDigits(conversion.Persian.Month.ToString("00"))}/" +
            $"{ToPersianDigits(conversion.Persian.Day.ToString("00"))}";

        var gregorian =
            conversion.Gregorian.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);

        var hijri =
            $"{ToArabicIndicDigits(conversion.Hijri.Year.ToString())}/" +
            $"{ToArabicIndicDigits(conversion.Hijri.Month.ToString("00"))}/" +
            $"{ToArabicIndicDigits(conversion.Hijri.Day.ToString("00"))} هـ";

        return
            $"شمسی:  {persianNumeric}\n" +
            $"{conversion.Persian.ToLongPersianString()}\n\n" +
            $"میلادی:  {gregorian}\n\n" +
            $"قمری:  {hijri}";
    }

    private async void Today_Click(object sender, RoutedEventArgs e)
    {
        _selected = PersianDate.Today();
        _year = _selected.Year;
        _month = _selected.Month;
        BuildCalendar();
        await LoadSelectedDayAsync();
        QueueSeasonCarouselRefreshForDisplayedMonth();
    }

    private void PreviousMonth_Click(object sender, RoutedEventArgs e)
    {
        _month--;
        if (_month == 0) { _month = 12; _year--; }
        BuildCalendar();
        QueueSeasonCarouselRefreshForDisplayedMonth();
    }

    private void NextMonth_Click(object sender, RoutedEventArgs e)
    {
        _month++;
        if (_month == 13) { _month = 1; _year++; }
        BuildCalendar();
        QueueSeasonCarouselRefreshForDisplayedMonth();
    }


    private void SetDayMediaEnabled(bool enabled)
    {
        _settings.DayMediaEnabled = enabled;
        _settingsService.Save(_settings);
        RefreshDayMediaPanel();
        StatusText.Text = enabled
            ? "پیوند رسانه به کارت روز فعال شد."
            : "پیوند رسانه به کارت روز غیرفعال شد.";
    }

    private void RefreshDayMediaPanel()
    {
        _dayMediaPanel.Children.Clear();
        if (!_settings.DayMediaEnabled)
            return;

        _dayMediaPanel.Children.Add(SectionTitle("رسانه‌ها و خاطرات این روز"));
        _dayMediaPanel.Children.Add(new TextBlock
        {
            Text = "فایل‌های انتخابی فقط به تاریخ " + _selected + " پیوند داده می‌شوند؛ فایل اصلی جابه‌جا یا کپی نمی‌شود.",
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.7,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });

        var add = MakeButton("＋ پیوند عکس، ویدیو یا فایل");
        add.Click += AddDayMedia_Click;
        _dayMediaPanel.Children.Add(add);

        if (!_settings.DayMediaLinks.TryGetValue(_selected.ToString(), out var links) || links.Count == 0)
        {
            _dayMediaPanel.Children.Add(new TextBlock
            {
                Text = "هنوز فایلی برای این روز پیوند نشده است.",
                Opacity = 0.65,
                Foreground = ThemeService.Brush(_theme.SecondaryText)
            });
            return;
        }

        foreach (var link in links.ToList())
        {
            var row = new Grid { ColumnSpacing = 6 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var open = MakeButton("📎 " + link.DisplayName + (link.Tags.Count == 0 ? "" : "  #" + string.Join(" #", link.Tags)));
            open.HorizontalAlignment = HorizontalAlignment.Stretch;
            open.Click += (_, _) =>
            {
                try
                {
                    if (File.Exists(link.Path))
                        Process.Start(new ProcessStartInfo(link.Path) { UseShellExecute = true });
                    else
                        StatusText.Text = "فایل اصلی پیدا نشد؛ ممکن است جابه‌جا یا حذف شده باشد.";
                }
                catch (Exception ex) { StatusText.Text = "باز کردن فایل ناموفق بود: " + ex.Message; }
            };
            Grid.SetColumn(open, 0);
            row.Children.Add(open);
            var remove = MakeButton("حذف");
            remove.Click += (_, _) =>
            {
                links.Remove(link);
                if (links.Count == 0) _settings.DayMediaLinks.Remove(_selected.ToString());
                _settingsService.Save(_settings);
                RefreshDayMediaPanel();
            };
            Grid.SetColumn(remove, 1);
            row.Children.Add(remove);
            _dayMediaPanel.Children.Add(row);
        }
    }

    private async void AddDayMedia_Click(object sender, RoutedEventArgs e)
    {
        if (!_settings.DayMediaEnabled)
            return;

        try
        {
            var picker = new FileOpenPicker
            {
                SuggestedStartLocation = PickerLocationId.PicturesLibrary,
                ViewMode = PickerViewMode.List
            };
            picker.FileTypeFilter.Add("*");
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
            var files = await picker.PickMultipleFilesAsync();
            if (files is null || files.Count == 0)
                return;

            var tagBox = new TextBox
            {
                PlaceholderText = "تگ‌ها را با ویرگول جدا کن؛ مثل سفر، خانواده، خاطره",
                AcceptsReturn = false
            };
            var dialog = new ContentDialog
            {
                Title = "برچسب‌گذاری فایل‌های این روز",
                Content = tagBox,
                PrimaryButtonText = "پیوند به این روز",
                CloseButtonText = "انصراف",
                XamlRoot = Content.XamlRoot
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                return;

            var tags = (tagBox.Text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Take(20).ToList();
            if (!_settings.DayMediaLinks.TryGetValue(_selected.ToString(), out var links))
            {
                links = new List<DayMediaLink>();
                _settings.DayMediaLinks[_selected.ToString()] = links;
            }

            foreach (var file in files)
            {
                links.Add(new DayMediaLink
                {
                    Path = file.Path,
                    DisplayName = file.Name,
                    MimeType = file.ContentType,
                    Tags = tags
                });
            }
            _settingsService.Save(_settings);
            RefreshDayMediaPanel();
            StatusText.Text = files.Count + " فایل به " + _selected + " پیوند داده شد.";
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log("Add day media failed: " + ex);
            StatusText.Text = "افزودن فایل به روز ناموفق بود: " + ex.Message;
        }
    }

    private async void SaveNote_Click(object sender, RoutedEventArgs e)
    {
        var saved = false;
        var operation = CrashDiagnostics.BeginAction("note.save");
        try
        {
            var text = NoteBox.Text ?? string.Empty;
            var pinned = NotePinnedCheck.IsChecked == true;
            var date = _selected;
            CrashDiagnostics.Step(operation, "sqlite.upsert.begin; nonempty=" + (!string.IsNullOrWhiteSpace(text)));
            await _repository.UpsertNoteAsync(date, text, pinned);
            saved = true;
            CrashDiagnostics.Step(operation, "sqlite.upsert.complete");

            // Achievement delivery is queued off-thread, never awaited by note storage.
            if (!string.IsNullOrWhiteSpace(text))
            {
                CrashDiagnostics.Step(operation, "achievement.enqueue.begin");
                ReportAchievementSafely("content_saved");
                CrashDiagnostics.Step(operation, "achievement.enqueue.complete");
            }
            try
            {
                await _repository.AddActivityAsync(new ActivityLogEntry(
                    Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow,
                    "note-saved", CalendarItemKind.Note, null,
                    $"یادداشت {date} ذخیره شد"));
            }
            catch (Exception logError)
            {
                StartupDiagnostics.Log("Note saved; activity history unavailable: " + logError);
            }

            StatusText.Text = "یادداشت ذخیره شد.";
            CrashDiagnostics.Step(operation, "selected_day.reload.begin");
            await LoadSelectedDayAsync();
            CrashDiagnostics.Step(operation, "selected_day.reload.complete");
            await LoadActivitiesAsync();
            CrashDiagnostics.Step(operation, "activity_panel.reload.complete");
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log("SaveNote_Click failed (saved=" + saved + "): " + ex);
            CrashDiagnostics.Failure(operation, "note.save; saved=" + saved, ex);
            try
            {
                StatusText.Text = saved
                    ? "یادداشت ذخیره شد، اما به‌روزرسانی نمایش با خطا مواجه شد."
                    : "ذخیره یادداشت ناموفق بود؛ اطلاعات قبلی تغییر نکرد.";
            }
            catch { /* Rendering errors must not terminate the process. */ }
        }
        finally { CrashDiagnostics.EndAction(operation, "note.save; saved=" + saved); }
    }

    private async Task<bool> ConfirmDeleteAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            PrimaryButtonText = "حذف",
            CloseButtonText = "انصراف",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = (Content as FrameworkElement)?.XamlRoot
        };
        if (dialog.XamlRoot is null) return false;
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private async void DeleteNote_Click(object sender, RoutedEventArgs e)
    {
        var snapshot = await _repository.GetDayAsync(_selected);
        if (snapshot.Note is null)
        {
            StatusText.Text = "برای این روز یادداشتی ثبت نشده است.";
            return;
        }
        if (!await ConfirmDeleteAsync("حذف یادداشت", $"یادداشت روز {_selected} حذف شود؟")) return;
        await _repository.DeleteNoteAsync(_selected);
        await _repository.AddActivityAsync(new ActivityLogEntry(
            Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow, "note-deleted",
            CalendarItemKind.Note, snapshot.Note.Id, $"یادداشت روز {_selected} حذف شد"));
        NoteBox.Text = "";
        NotePinnedCheck.IsChecked = false;
        StatusText.Text = "یادداشت حذف شد.";
        await LoadSelectedDayAsync();
        await LoadActivitiesAsync();
    }

    private async Task EditEventAsync(CalendarEvent item)
    {
        var title = new TextBox { Header = "عنوان رویداد", Text = item.Title };
        var year = CreateDatePartBox("سال شمسی", "مثلاً 1405");
        var month = CreateDatePartBox("ماه", "1 تا 12");
        var day = CreateDatePartBox("روز", "1 تا 31");
        year.Text = item.Date.Year.ToString(CultureInfo.InvariantCulture);
        month.Text = item.Date.Month.ToString(CultureInfo.InvariantCulture);
        day.Text = item.Date.Day.ToString(CultureInfo.InvariantCulture);
        var hour = CreateTimePartBox("ساعت", "0 تا 23");
        var minute = CreateTimePartBox("دقیقه", "0 تا 59");
        hour.Text = (item.StartTime ?? new TimeOnly(9, 0)).Hour.ToString("00");
        minute.Text = (item.StartTime ?? new TimeOnly(9, 0)).Minute.ToString("00");
        var allDay = new CheckBox { Content = "تمام‌روز", IsChecked = item.AllDay };
        var isPrivate = new CheckBox { Content = "رویداد خصوصی", IsChecked = item.Privacy == PrivacyLevel.Private };
        var form = new StackPanel { Spacing = 8, Width = 400 };
        foreach (var control in new FrameworkElement[] { title, year, month, day, allDay, hour, minute, isPrivate }) form.Children.Add(control);
        var dialog = new ContentDialog
        {
            Title = "ویرایش رویداد",
            Content = new ScrollViewer { Content = form, MaxHeight = 540, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            PrimaryButtonText = "ذخیره تغییرات", CloseButtonText = "انصراف",
            DefaultButton = ContentDialogButton.Primary, XamlRoot = (Content as FrameworkElement)?.XamlRoot
        };
        if (dialog.XamlRoot is null || await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        if (string.IsNullOrWhiteSpace(title.Text)) { StatusText.Text = "عنوان رویداد الزامی است."; return; }
        if (!TryReadSeparatedDate(year, month, day, CalendarSystemKind.Persian, out var date, out var dateError))
        { StatusText.Text = dateError; return; }
        if (!TryReadSeparatedTime(hour, minute, out var start, out var timeError))
        { StatusText.Text = timeError; return; }
        TimeOnly? newStart = allDay.IsChecked == true ? null : start;
        var duration = item.StartTime is not null && item.EndTime is not null
            ? Math.Max(1, (int)(item.EndTime.Value - item.StartTime.Value).TotalMinutes) : 60;
        var updated = item with
        {
            Title = title.Text.Trim(), Date = date.Persian, StartTime = newStart,
            EndTime = newStart is null ? null : newStart.Value.AddMinutes(duration),
            AllDay = allDay.IsChecked == true,
            Privacy = isPrivate.IsChecked == true ? PrivacyLevel.Private : PrivacyLevel.Public
        };
        await _planner.UpdateEventAsync(updated, reminderMinutes: [10], reminderRepeatCount: 3, reminderRepeatIntervalMinutes: 5);
        _selected = updated.Date; _year = _selected.Year; _month = _selected.Month;
        BuildCalendar();
        await LoadSelectedDayAsync(); await LoadActivitiesAsync();
        StatusText.Text = "رویداد ویرایش شد و یادآورهای آن با زمان جدید بازتنظیم شدند.";
    }

    private async Task DeleteEventAsync(CalendarEvent item)
    {
        if (!await ConfirmDeleteAsync("حذف رویداد", $"«{item.Title}» و یادآورهای وابسته حذف شوند؟")) return;
        await _repository.DeleteEventAsync(item.Id);
        await _repository.AddActivityAsync(new ActivityLogEntry(
            Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow, "event-deleted",
            CalendarItemKind.Event, item.Id, item.Title));
        await LoadSelectedDayAsync(); await LoadActivitiesAsync();
        StatusText.Text = "رویداد و یادآورهای وابسته حذف شدند.";
    }

    private async Task EditTaskAsync(CalendarTask item)
    {
        var title = new TextBox { Header = "عنوان کار", Text = item.Title };
        var year = CreateDatePartBox("سال شمسی", "مثلاً 1405");
        var month = CreateDatePartBox("ماه", "1 تا 12");
        var day = CreateDatePartBox("روز", "1 تا 31");
        year.Text = item.Date.Year.ToString(CultureInfo.InvariantCulture);
        month.Text = item.Date.Month.ToString(CultureInfo.InvariantCulture);
        day.Text = item.Date.Day.ToString(CultureInfo.InvariantCulture);
        var time = new TextBox { Header = "زمان انجام (اختیاری)", Text = item.DueTime?.ToString("HH:mm") ?? "", PlaceholderText = "09:30" };
        var priority = new TextBox { Header = "اولویت (۰ تا ۳)", Text = item.Priority.ToString(CultureInfo.InvariantCulture) };
        var form = new StackPanel { Spacing = 8, Width = 400 };
        foreach (var control in new FrameworkElement[] { title, year, month, day, time, priority }) form.Children.Add(control);
        var dialog = new ContentDialog
        {
            Title = "ویرایش کار", Content = new ScrollViewer { Content = form, MaxHeight = 520 },
            PrimaryButtonText = "ذخیره تغییرات", CloseButtonText = "انصراف",
            DefaultButton = ContentDialogButton.Primary, XamlRoot = (Content as FrameworkElement)?.XamlRoot
        };
        if (dialog.XamlRoot is null || await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        if (string.IsNullOrWhiteSpace(title.Text)) { StatusText.Text = "عنوان کار الزامی است."; return; }
        if (!TryReadSeparatedDate(year, month, day, CalendarSystemKind.Persian, out var date, out var dateError))
        { StatusText.Text = dateError; return; }
        TimeOnly? due = null;
        if (!string.IsNullOrWhiteSpace(time.Text))
        {
            if (!TimeOnly.TryParse(PersianQuickAddParser.NormalizeDigits(time.Text), out var parsed))
            { StatusText.Text = "زمان واردشده معتبر نیست."; return; }
            due = parsed;
        }
        var p = int.TryParse(PersianQuickAddParser.NormalizeDigits(priority.Text), out var parsedPriority)
            ? Math.Clamp(parsedPriority, 0, 3) : item.Priority;
        var updated = item with { Title = title.Text.Trim(), Date = date.Persian, DueTime = due, Priority = p };
        await _planner.UpdateTaskAsync(updated);
        _selected = updated.Date; _year = _selected.Year; _month = _selected.Month;
        BuildCalendar(); await LoadSelectedDayAsync(); await LoadActivitiesAsync();
        StatusText.Text = "کار ویرایش شد.";
    }

    private async Task DeleteTaskAsync(CalendarTask item)
    {
        if (!await ConfirmDeleteAsync("حذف کار", $"کار «{item.Title}» و یادآورهای وابسته حذف شوند؟")) return;
        await _repository.DeleteTaskAsync(item.Id);
        await _repository.AddActivityAsync(new ActivityLogEntry(
            Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow, "task-deleted",
            CalendarItemKind.Task, item.Id, item.Title));
        await LoadSelectedDayAsync(); await LoadActivitiesAsync();
        StatusText.Text = "کار حذف شد.";
    }

    private static ComboBox CreateOccasionRingPicker(string selected)
    {
        var picker = new ComboBox { Header = "رنگ حلقه مناسبت", HorizontalAlignment = HorizontalAlignment.Stretch };
        var colors = new (string Key, string Title)[]
        {
            ("gold", "طلایی"), ("rainbow", "رنگین‌کمانی چرخشی"),
            ("#FFE53935", "قرمز"), ("#FFEC4899", "صورتی"),
            ("#FF8B5CF6", "بنفش"), ("#FF2563EB", "آبی"),
            ("#FF06B6D4", "فیروزه‌ای"), ("#FF16A34A", "سبز"),
            ("#FFF97316", "نارنجی"), ("#FF64748B", "خاکستری")
        };
        foreach (var color in colors)
            picker.Items.Add(new ComboBoxItem { Content = color.Title, Tag = color.Key });
        picker.SelectedIndex = Math.Max(0, Array.FindIndex(colors, x => x.Key == selected));
        return picker;
    }

    private string OccasionRingColor(string id)
        => _settings.PersonalOccasionRingColors.TryGetValue(id, out var color) ? color : "gold";

    private static string SelectedOccasionRingColor(ComboBox picker)
        => (picker.SelectedItem as ComboBoxItem)?.Tag as string ?? "gold";

    // One timer for all attached rainbow rings; no timer per card.
    private readonly HashSet<LinearGradientBrush> _animatedOccasionRings = new();
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _occasionRingTimer;

    private Border ApplyPersonalOccasionRing(Border border, string id)
    {
        var color = OccasionRingColor(id);
        if (color != "rainbow")
        {
            border.BorderBrush = ThemeService.Brush(color == "gold" ? "#FFD6A63B" : color);
            return border;
        }
        var brush = new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(1, 1)
        };
        var colors = new uint[] { 0xFFE53935, 0xFFF97316, 0xFFFACC15, 0xFF16A34A, 0xFF2563EB, 0xFF8B5CF6, 0xFFE53935 };
        for (var i = 0; i < colors.Length; i++)
        {
            var rgb = colors[i];
            brush.GradientStops.Add(new GradientStop
            {
                Color = Windows.UI.Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb),
                Offset = (double)i / (colors.Length - 1)
            });
        }
        border.BorderBrush = brush;
        border.Loaded += (_, _) =>
        {
            _animatedOccasionRings.Add(brush);
            if (_occasionRingTimer is null)
            {
                _occasionRingTimer = DispatcherQueue.CreateTimer();
                _occasionRingTimer.Interval = TimeSpan.FromMilliseconds(50);
                _occasionRingTimer.Tick += (_, _) =>
                {
                    var angle = (System.Diagnostics.Stopwatch.GetTimestamp() /
                        (double)System.Diagnostics.Stopwatch.Frequency % 6.0) * Math.PI / 3.0;
                    var x = Math.Cos(angle) * .5;
                    var y = Math.Sin(angle) * .5;
                    var start = new Windows.Foundation.Point(.5 - x, .5 - y);
                    var end = new Windows.Foundation.Point(.5 + x, .5 + y);
                    foreach (var ring in _animatedOccasionRings)
                    {
                        ring.StartPoint = start;
                        ring.EndPoint = end;
                    }
                };
            }
            _occasionRingTimer.Start();
        };
        border.Unloaded += (_, _) =>
        {
            _animatedOccasionRings.Remove(brush);
            if (_animatedOccasionRings.Count == 0) _occasionRingTimer?.Stop();
        };
        return border;
    }

    private async Task EditSpecialOccasionAsync(SpecialOccasion item)
    {
        var title = new TextBox { Header = "عنوان مناسبت", Text = item.Title };
        var calendar = new ComboBox { Header = "نوع تقویم", HorizontalAlignment = HorizontalAlignment.Stretch };
        calendar.Items.Add("شمسی"); calendar.Items.Add("میلادی"); calendar.Items.Add("قمری");
        calendar.SelectedIndex = item.CalendarSystem switch { CalendarSystemKind.Gregorian => 1, CalendarSystemKind.Hijri => 2, _ => 0 };
        var month = CreateDatePartBox("ماه", "1 تا 12"); month.Text = item.Month.ToString(CultureInfo.InvariantCulture);
        var day = CreateDatePartBox("روز", "1 تا 31"); day.Text = item.Day.ToString(CultureInfo.InvariantCulture);
        var reminders = new TextBox { Header = "روزهای یادآوری قبل از مناسبت", Text = string.Join(",", item.ReminderDaysBefore) };
        var form = new StackPanel { Spacing = 8, Width = 400 };
        var ringColor = CreateOccasionRingPicker(OccasionRingColor(item.Id));
        foreach (var control in new FrameworkElement[] { title, calendar, month, day, reminders, ringColor }) form.Children.Add(control);
        var dialog = new ContentDialog
        {
            Title = "ویرایش مناسبت شخصی", Content = new ScrollViewer { Content = form, MaxHeight = 500 },
            PrimaryButtonText = "ذخیره تغییرات", CloseButtonText = "انصراف",
            DefaultButton = ContentDialogButton.Primary, XamlRoot = (Content as FrameworkElement)?.XamlRoot
        };
        if (dialog.XamlRoot is null || await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        if (string.IsNullOrWhiteSpace(title.Text)) { StatusText.Text = "عنوان مناسبت الزامی است."; return; }
        if (!int.TryParse(PersianQuickAddParser.NormalizeDigits(month.Text), out var m) ||
            !int.TryParse(PersianQuickAddParser.NormalizeDigits(day.Text), out var d))
        { StatusText.Text = "ماه یا روز معتبر نیست."; return; }
        var system = calendar.SelectedIndex switch { 1 => CalendarSystemKind.Gregorian, 2 => CalendarSystemKind.Hijri, _ => CalendarSystemKind.Persian };
        var maxDay = system switch
        {
            CalendarSystemKind.Persian => m is >= 1 and <= 6 ? 31 : 30,
            CalendarSystemKind.Gregorian when m is >= 1 and <= 12 => DateTime.DaysInMonth(2024, m),
            CalendarSystemKind.Hijri => 30,
            _ => 0
        };
        if (m is < 1 or > 12 || d < 1 || d > maxDay) { StatusText.Text = "تاریخ مناسبت معتبر نیست."; return; }
        var days = reminders.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => int.TryParse(PersianQuickAddParser.NormalizeDigits(x), out var n) ? n : -1)
            .Where(x => x >= 0).Distinct().OrderByDescending(x => x).ToArray();
        var updated = item with { Title = title.Text.Trim(), CalendarSystem = system, Month = m, Day = d, ReminderDaysBefore = days.Length == 0 ? [0] : days };
        await _repository.UpdateSpecialOccasionAsync(updated);
        _settings.PersonalOccasionRingColors[item.Id] = SelectedOccasionRingColor(ringColor);
        _settingsService.Save(_settings);
        await _repository.DeleteRemindersForItemAsync(CalendarItemKind.SpecialOccasion, item.Id);
        await _specialOccasions.EnsureUpcomingRemindersAsync(new TimeOnly(9, 0));
        await _repository.AddActivityAsync(new ActivityLogEntry(
            Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow, "special-occasion-updated",
            CalendarItemKind.SpecialOccasion, item.Id, updated.Title));
        await LoadActivitiesAsync();
        if (_activeDesktopModule == "مناسبت‌ها") ShowDesktopModule("مناسبت‌ها");
        StatusText.Text = "مناسبت شخصی و یادآورهای آن ویرایش شد.";
    }

    private async Task DeleteSpecialOccasionAsync(SpecialOccasion item)
    {
        if (!await ConfirmDeleteAsync("حذف مناسبت شخصی", $"مناسبت «{item.Title}» و یادآورهای وابسته حذف شوند؟")) return;
        await _repository.DeleteSpecialOccasionAsync(item.Id);
        _settings.PersonalOccasionRingColors.Remove(item.Id);
        _settingsService.Save(_settings);
        await _repository.AddActivityAsync(new ActivityLogEntry(
            Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow, "special-occasion-deleted",
            CalendarItemKind.SpecialOccasion, item.Id, item.Title));
        await LoadActivitiesAsync();
        if (_activeDesktopModule == "مناسبت‌ها") ShowDesktopModule("مناسبت‌ها");
        await LoadSelectedDayAsync();
        StatusText.Text = "مناسبت شخصی حذف شد.";
    }

    private async void AddEvent_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var titleBox = new TextBox
            {
                Header = "عنوان رویداد",
                PlaceholderText = "مثلاً جلسه تیم"
            };

            var yearBox = CreateDatePartBox("سال شمسی", "مثلاً 1405");
            var monthBox = CreateDatePartBox("ماه", "1 تا 12");
            var dayBox = CreateDatePartBox("روز", "1 تا 31");
            yearBox.Text = _selected.Year.ToString(CultureInfo.InvariantCulture);
            monthBox.Text = _selected.Month.ToString(CultureInfo.InvariantCulture);
            dayBox.Text = _selected.Day.ToString(CultureInfo.InvariantCulture);

            var hourBox = CreateTimePartBox("ساعت", "0 تا 23");
            var minuteBox = CreateTimePartBox("دقیقه", "0 تا 59");
            hourBox.Text = "09";
            minuteBox.Text = "00";

            var iconPicker = new ComboBox
            {
                Header = "نماد کارت روز",
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            foreach (var icon in new[] { "📌", "📚", "🎓", "💼", "🏥", "🏃", "🎨", "🎵", "🎉", "📝", "💻", "🏠", "✈️", "⚽", "🛒", "💊" })
                iconPicker.Items.Add(icon);
            iconPicker.SelectedIndex = 0;

            var privateCheck = new CheckBox
            {
                Content = "خصوصی — جزئیات در اعلان ویندوز نمایش داده نشود",
                IsChecked = false
            };

            var reminderBeforeBox = new TextBox
            {
                Header = "چند دقیقه قبل یادآوری شود؟",
                Text = "10",
                FlowDirection = FlowDirection.LeftToRight
            };

            var repeatCountBox = new TextBox
            {
                Header = "تعداد دفعات هشدار در صورت تأیید نشدن",
                Text = "3",
                FlowDirection = FlowDirection.LeftToRight
            };

            var repeatIntervalBox = new TextBox
            {
                Header = "فاصله بین هشدارها (دقیقه)",
                Text = "5",
                FlowDirection = FlowDirection.LeftToRight
            };

            var form = new StackPanel
            {
                Spacing = 10,
                Width = 420
            };
            form.Children.Add(new TextBlock
            {
                Text = "تاریخ و زمان رویداد را جزءبه‌جزء وارد کنید.",
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            });
            form.Children.Add(titleBox);
            form.Children.Add(yearBox);
            form.Children.Add(monthBox);
            form.Children.Add(dayBox);
            form.Children.Add(hourBox);
            form.Children.Add(minuteBox);
            form.Children.Add(privateCheck);
            form.Children.Add(iconPicker);
            form.Children.Add(reminderBeforeBox);
            form.Children.Add(repeatCountBox);
            form.Children.Add(repeatIntervalBox);
            form.Children.Add(new TextBlock
            {
                Text = "یادآور تا زمانی که «متوجه شدم» را بزنید روی صفحه می‌ماند و در صورت بی‌توجهی طبق تعداد و فاصله انتخاب‌شده دوباره هشدار می‌دهد.",
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.68
            });

            var dialog = new ContentDialog
            {
                Title = "ثبت رویداد و یادآور",
                Content = new ScrollViewer
                {
                    Content = form,
                    MaxHeight = 560,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto
                },
                PrimaryButtonText = "ثبت",
                CloseButtonText = "انصراف",
                DefaultButton = ContentDialogButton.Primary
            };

            if (Content is FrameworkElement root && root.XamlRoot is not null)
                dialog.XamlRoot = root.XamlRoot;

            var result = await dialog.ShowAsync();
            if (result != ContentDialogResult.Primary)
                return;

            if (string.IsNullOrWhiteSpace(titleBox.Text))
            {
                StatusText.Text = "عنوان رویداد را وارد کنید.";
                return;
            }

            if (!TryReadSeparatedDate(
                    yearBox,
                    monthBox,
                    dayBox,
                    CalendarSystemKind.Persian,
                    out var eventDate,
                    out var dateError))
            {
                StatusText.Text = dateError;
                return;
            }

            if (!TryReadSeparatedTime(
                    hourBox,
                    minuteBox,
                    out var time,
                    out var timeError))
            {
                StatusText.Text = timeError;
                return;
            }

            var reminderBefore = int.TryParse(
                PersianQuickAddParser.NormalizeDigits(reminderBeforeBox.Text ?? "10"),
                out var reminderValue)
                ? Math.Clamp(reminderValue, 0, 10080)
                : 10;

            var repeatCount = int.TryParse(
                PersianQuickAddParser.NormalizeDigits(repeatCountBox.Text ?? "3"),
                out var repeatValue)
                ? Math.Clamp(repeatValue, 1, 20)
                : 3;

            var repeatInterval = int.TryParse(
                PersianQuickAddParser.NormalizeDigits(repeatIntervalBox.Text ?? "5"),
                out var intervalValue)
                ? Math.Clamp(intervalValue, 1, 1440)
                : 5;

            var privacy = privateCheck.IsChecked == true
                ? PrivacyLevel.Private
                : PrivacyLevel.Public;

            await _planner.AddEventAsync(
                titleBox.Text.Trim(),
                eventDate.Persian,
                time,
                reminderMinutes: [reminderBefore],
                privacy: privacy,
                reminderRepeatCount: repeatCount,
                reminderRepeatIntervalMinutes: repeatInterval,
                icon: iconPicker.SelectedItem?.ToString());
            ReportAchievementSafely("content_saved");

            _selected = eventDate.Persian;
            _year = _selected.Year;
            _month = _selected.Month;
            BuildCalendar();

            StatusText.Text =
                $"رویداد {(privacy == PrivacyLevel.Private ? "خصوصی" : "عمومی")} ثبت شد · {repeatCount} بار هشدار با فاصله {repeatInterval} دقیقه.";

            await LoadSelectedDayAsync();
            await LoadActivitiesAsync();
            await PollInAppRemindersAsync();
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Event/reminder dialog failed: {ex}");
            StatusText.Text = $"ثبت رویداد انجام نشد: {ex.Message}";
        }
    }

    private async void AddTask_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TaskTitleBox.Text))
        {
            StatusText.Text = "عنوان کار را وارد کنید.";
            return;
        }

        TimeOnly? due = null;
        if (!string.IsNullOrWhiteSpace(TaskTimeBox.Text))
        {
            if (!TimeOnly.TryParse(TaskTimeBox.Text, out var parsed))
            {
                StatusText.Text = "فرمت زمان کار معتبر نیست.";
                return;
            }
            due = parsed;
        }

        await _planner.AddTaskAsync(TaskTitleBox.Text, _selected, due);
        TaskTitleBox.Text = "";
        TaskTimeBox.Text = "";
        StatusText.Text = "کار ثبت شد.";

        await LoadSelectedDayAsync();
        await LoadActivitiesAsync();
    }

    private async void QuickAdd_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var parsed = _quickAdd.Parse(QuickAddBox.Text);

            if (parsed.Time is not null)
            {
                await _planner.AddEventAsync(
                    parsed.Title,
                    parsed.Date,
                    parsed.Time.Value,
                    reminderMinutes: [parsed.ReminderMinutesBefore],
                    recurrence: parsed.Recurrence);
            }
            else
            {
                await _planner.AddTaskAsync(parsed.Title, parsed.Date);
            }

            _selected = parsed.Date;
            _year = _selected.Year;
            _month = _selected.Month;
            QuickAddBox.Text = "";

            BuildCalendar();
            await LoadSelectedDayAsync();
            StatusText.Text = "فعالیت با افزودن سریع ثبت شد.";
            await LoadActivitiesAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
        }
    }

    private void RefreshSpecialOccasionMonthChoices()
    {
        var selected = SpecialMonthBox.SelectedIndex;
        var names = SpecialCalendarBox.SelectedItem?.ToString() switch
        {
            "میلادی" => new[] { "ژانویه", "فوریه", "مارس", "آوریل", "مه", "ژوئن", "ژوئیه", "اوت", "سپتامبر", "اکتبر", "نوامبر", "دسامبر" },
            "قمری" => new[] { "محرم", "صفر", "ربیع‌الاول", "ربیع‌الثانی", "جمادی‌الاول", "جمادی‌الثانی", "رجب", "شعبان", "رمضان", "شوال", "ذیقعده", "ذیحجه" },
            _ => PersianDate.MonthNames.ToArray()
        };
        SpecialMonthBox.Items.Clear();
        foreach (var name in names) SpecialMonthBox.Items.Add(name);
        SpecialMonthBox.SelectedIndex = selected >= 0 && selected < names.Length ? selected : 0;
        RefreshSpecialOccasionDayChoices();
    }

    private void RefreshSpecialOccasionDayChoices()
    {
        var month = Math.Max(1, SpecialMonthBox.SelectedIndex + 1);
        var system = SpecialCalendarBox.SelectedItem?.ToString() switch
        {
            "میلادی" => CalendarSystemKind.Gregorian,
            "قمری" => CalendarSystemKind.Hijri,
            _ => CalendarSystemKind.Persian
        };
        var maxDay = system switch
        {
            CalendarSystemKind.Persian => month <= 6 ? 31 : 30,
            CalendarSystemKind.Gregorian => DateTime.DaysInMonth(2024, month),
            _ => 30
        };
        var current = int.TryParse(PersianQuickAddParser.NormalizeDigits(SpecialDayBox.Text ?? ""), out var d) ? d : 1;
        SpecialDayBox.Text = Math.Clamp(current, 1, maxDay).ToString(CultureInfo.InvariantCulture);
        SpecialDayBox.PlaceholderText = $"۱ تا {maxDay}";
    }

    private async void AddSpecialOccasion_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SpecialTitleBox.Text))
        {
            StatusText.Text = "عنوان مناسبت را وارد کنید.";
            return;
        }

        if (SpecialMonthBox.SelectedIndex < 0 ||
            !int.TryParse(PersianQuickAddParser.NormalizeDigits(SpecialDayBox.Text ?? ""), out var day) ||
            day is < 1 or > 31)
        {
            StatusText.Text = "ماه یا روز مناسبت معتبر نیست.";
            return;
        }

        if (!TryReadSeparatedTime(
                SpecialHourBox,
                SpecialMinuteBox,
                out var notificationTime,
                out var timeError))
        {
            StatusText.Text = timeError;
            return;
        }

        var month = SpecialMonthBox.SelectedIndex + 1;
        var reminderDays = int.TryParse(SpecialReminderDaysBox.SelectedItem?.ToString(), out var selectedReminderDay)
            ? new[] { selectedReminderDay } : new[] { 7 };

        try
        {
            var calendarSystem = SpecialCalendarBox.SelectedItem?.ToString() switch
            {
                "میلادی" => CalendarSystemKind.Gregorian,
                "قمری" => CalendarSystemKind.Hijri,
                _ => CalendarSystemKind.Persian
            };

            var ringColor = SelectedOccasionRingColor(SpecialRingColorBox);
            var created = await _specialOccasions.AddAnnualAsync(
                SpecialTitleBox.Text.Trim(),
                calendarSystem,
                month,
                day,
                reminderDays,
                notificationTime);
            _settings.PersonalOccasionRingColors[created.Id] = ringColor;
            _settingsService.Save(_settings);
            SpecialRingColorBox.SelectedIndex = 0;

            SpecialTitleBox.Text = "";
            StatusText.Text = "مناسبت شخصی و یادآورهای سالانه ثبت شد.";
            await LoadActivitiesAsync();
            // Refresh the open occasions module immediately so the new personal
            // occasion appears in both the monthly timeline and personal list.
            if (_activeDesktopModule == "مناسبت‌ها")
                ShowDesktopModule("مناسبت‌ها");
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
        }
    }

    private void StartInAppReminderPolling()
    {
        if (_inAppReminderTimer is not null)
            return;

        _inAppReminderTimer = DispatcherQueue.CreateTimer();
        _inAppReminderTimer.Interval = TimeSpan.FromSeconds(12);
        _inAppReminderTimer.IsRepeating = true;
        _inAppReminderTimer.Tick += async (_, _) => await PollInAppRemindersAsync();
        _inAppReminderTimer.Start();

        _ = PollInAppRemindersAsync();
        StartupDiagnostics.Log("Safe in-app reminder polling started.");
    }

    private async Task PollInAppRemindersAsync()
    {
        if (_inAppReminderPollRunning || _safeShellMode)
            return;

        _inAppReminderPollRunning = true;
        try
        {
            var awaiting =
                await _repository.GetAwaitingAcknowledgementRemindersAsync();

            foreach (var reminder in awaiting)
            {
                if (!_visibleReminderCards.ContainsKey(reminder.Id))
                    await ShowInAppReminderAsync(
                        reminder,
                        Math.Max(1, reminder.Attempt),
                        playSound: false);
            }

            var due = await _repository.GetDueRemindersAsync(DateTimeOffset.UtcNow);
            foreach (var reminder in due)
            {
                var attempt = Math.Clamp(
                    reminder.Attempt + 1,
                    1,
                    Math.Max(1, reminder.RepeatCount));

                await ShowInAppReminderAsync(
                    reminder,
                    attempt,
                    playSound: true);

                if (attempt < Math.Max(1, reminder.RepeatCount))
                {
                    var next = DateTimeOffset.UtcNow.AddMinutes(
                        Math.Clamp(reminder.RepeatIntervalMinutes, 1, 1440));

                    await _repository.UpdateReminderDeliveryAsync(
                        reminder.Id,
                        ReminderState.Pending,
                        attempt,
                        next);
                }
                else
                {
                    await _repository.UpdateReminderDeliveryAsync(
                        reminder.Id,
                        ReminderState.Fired,
                        attempt);
                }

                await _repository.AddActivityAsync(new ActivityLogEntry(
                    Guid.NewGuid().ToString("N"),
                    DateTimeOffset.UtcNow,
                    "notification-fired",
                    reminder.ItemKind,
                    reminder.ItemId,
                    reminder.Privacy == PrivacyLevel.Private
                        ? "یادآور خصوصی نمایش داده شد"
                        : reminder.Title));
            }
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"In-app reminder poll failed: {ex}");
        }
        finally
        {
            _inAppReminderPollRunning = false;
        }
    }

    private async Task ShowInAppReminderAsync(
        ReminderSchedule reminder,
        int attempt,
        bool playSound)
    {
        if (_inAppReminderHost is null)
            return;

        if (_visibleReminderCards.TryGetValue(reminder.Id, out var previous))
        {
            _inAppReminderHost.Children.Remove(previous);
            _visibleReminderCards.Remove(reminder.Id);
        }

        var header = new Grid { ColumnSpacing = 8 };
        header.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(
            new ColumnDefinition { Width = GridLength.Auto });

        var title = new TextBlock
        {
            Text = $"{(reminder.Privacy == PrivacyLevel.Private ? "🔒" : "🔔")} {reminder.Title}",
            FontSize = 17,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        };
        Grid.SetColumn(title, 0);
        header.Children.Add(title);

        var privacyBadge = new Border
        {
            Padding = new Thickness(7, 3, 7, 3),
            CornerRadius = new CornerRadius(8),
            Background = BrushWithAlpha(_theme.Accent, 0x34),
            Child = new TextBlock
            {
                Text = reminder.Privacy == PrivacyLevel.Private
                    ? "خصوصی"
                    : "عمومی",
                FontSize = 10.5
            }
        };
        Grid.SetColumn(privacyBadge, 1);
        header.Children.Add(privacyBadge);

        var acknowledge = MakeButton("۱. دیدم");
        var snooze = MakeButton("۲. بعداً یادآوری شود");
        var cancelReminder = MakeButton("۳. لغو");
        var snoozePanel = new StackPanel { Spacing = 6, Visibility = Visibility.Collapsed };
        var snoozeAmount = new NumberBox
        {
            Header = "زمان یادآوری مجدد",
            Value = 10,
            Minimum = 1,
            Maximum = 1440,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline
        };
        var snoozeUnit = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        snoozeUnit.Items.Add("دقیقه");
        snoozeUnit.Items.Add("ساعت");
        snoozeUnit.SelectedIndex = 0;
        var confirmSnooze = MakeButton("ثبت زمان یادآوری");
        snoozePanel.Children.Add(snoozeAmount);
        snoozePanel.Children.Add(snoozeUnit);
        snoozePanel.Children.Add(confirmSnooze);
        var actionRow = new StackPanel { Spacing = 6 };
        actionRow.Children.Add(acknowledge);
        actionRow.Children.Add(snooze);
        actionRow.Children.Add(cancelReminder);

        var body = new StackPanel
        {
            Spacing = 7
        };
        body.Children.Add(header);
        body.Children.Add(new TextBlock
        {
            Text = reminder.Body,
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });
        body.Children.Add(new TextBlock
        {
            Text = $"هشدار {ToPersianDigits(attempt.ToString())} از {ToPersianDigits(Math.Max(1, reminder.RepeatCount).ToString())}" +
                   (attempt < reminder.RepeatCount
                       ? $" · اگر تأیید نشود، {ToPersianDigits(reminder.RepeatIntervalMinutes.ToString())} دقیقه بعد دوباره هشدار می‌دهد."
                       : " · آخرین هشدار؛ تا تأیید شما روی صفحه می‌ماند."),
            TextWrapping = TextWrapping.Wrap,
            FontSize = 11,
            Opacity = 0.7
        });
        body.Children.Add(actionRow);
        body.Children.Add(snoozePanel);

        var card = new Border
        {
            Width = 500,
            MaxWidth = 500,
            Padding = new Thickness(14),
            CornerRadius = new CornerRadius(CurrentUiCornerRadius),
            Background = BrushWithAlpha(_theme.PanelBackground, 0xF2),
            BorderBrush = ThemeService.Brush(_theme.Accent),
            BorderThickness = new Thickness(2),
            Child = body
        };

        acknowledge.Click += async (_, _) =>
        {
            try
            {
                await _repository.UpdateReminderDeliveryAsync(
                    reminder.Id,
                    ReminderState.Acknowledged,
                    attempt);

                if (_inAppReminderHost is not null)
                    _inAppReminderHost.Children.Remove(card);
                _visibleReminderCards.Remove(reminder.Id);

                await _repository.AddActivityAsync(new ActivityLogEntry(
                    Guid.NewGuid().ToString("N"),
                    DateTimeOffset.UtcNow,
                    "reminder-acknowledged",
                    reminder.ItemKind,
                    reminder.ItemId,
                    reminder.Privacy == PrivacyLevel.Private
                        ? "یادآور خصوصی تأیید شد"
                        : $"{reminder.Title} — تأیید شد"));

                StatusText.Text = "یادآور تأیید و بسته شد.";
                await LoadActivitiesAsync();
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Log($"Reminder acknowledgement failed: {ex}");
            }
        };

        snooze.Click += (_, _) =>
        {
            snoozePanel.Visibility = Visibility.Visible;
            snoozeAmount.Focus(FocusState.Programmatic);
        };

        confirmSnooze.Click += async (_, _) =>
        {
            var amount = (int)Math.Clamp(snoozeAmount.Value, 1, 1440);
            var multiplier = snoozeUnit.SelectedIndex == 1 ? 60 : 1;
            var delayMinutes = Math.Clamp(amount * multiplier, 1, 10080);
            var next = DateTimeOffset.UtcNow.AddMinutes(delayMinutes);
            await _repository.UpdateReminderDeliveryAsync(
                reminder.Id, ReminderState.Pending, attempt, next);
            _inAppReminderHost?.Children.Remove(card);
            _visibleReminderCards.Remove(reminder.Id);
            await _repository.AddActivityAsync(new ActivityLogEntry(
                Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow,
                "reminder-snoozed", reminder.ItemKind, reminder.ItemId,
                reminder.Title + " — " + delayMinutes + " دقیقه بعد"));
            StatusText.Text = "یادآوری برای " + ToPersianDigits(amount.ToString()) +
                (multiplier == 60 ? " ساعت بعد تنظیم شد." : " دقیقه بعد تنظیم شد.");
            await LoadActivitiesAsync();
        };

        cancelReminder.Click += async (_, _) =>
        {
            await _repository.UpdateReminderDeliveryAsync(
                reminder.Id, ReminderState.Dismissed, attempt);
            _inAppReminderHost?.Children.Remove(card);
            _visibleReminderCards.Remove(reminder.Id);
            await _repository.AddActivityAsync(new ActivityLogEntry(
                Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow,
                "reminder-dismissed", reminder.ItemKind, reminder.ItemId,
                reminder.Title + " — لغو شد"));
            StatusText.Text = "یادآور لغو شد.";
            await LoadActivitiesAsync();
        };

        _visibleReminderCards[reminder.Id] = card;
        _inAppReminderHost.Children.Insert(0, card);

        if (playSound)
        {
            try
            {
                ElementSoundPlayer.Play(ElementSoundKind.Invoke);
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Log($"In-app reminder sound skipped: {ex.Message}");
            }
        }
    }

    private async void Sync_Click(object sender, RoutedEventArgs e)
    {
        SyncProgress.Text = "در حال دریافت مناسبت‌ها...";
        StatusText.Text = "در حال دریافت مناسبت‌ها...";

        try
        {
            await EnsureYearOccasionsAsync(_year);
            StatusText.Text = "مناسبت‌ها از حافظه محلی یا همگام‌سازی هفتگی خوانده شدند.";

            await LoadSelectedDayAsync();
            await LoadCalendarCellOccasionsAsync(_year, _month);
            await LoadActivitiesAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = $"همگام‌سازی ناموفق بود؛ داده محلی حذف نشد. {ex.Message}";
        }
        finally
        {
            SyncProgress.Text = "";
        }
    }

    private async void RefreshActivities_Click(object sender, RoutedEventArgs e)
        => await LoadActivitiesAsync();

    private async void ClearActivities_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new ContentDialog
            {
                Title = "پاکسازی مرکز فعالیت",
                Content = "فقط تاریخچه فعالیت‌ها پاک می‌شود. یادداشت‌ها، رویدادها، کارها، مناسبت‌ها و یادآورها دست‌نخورده می‌مانند.",
                PrimaryButtonText = "پاکسازی",
                CloseButtonText = "انصراف",
                DefaultButton = ContentDialogButton.Close
            };

            if (Content is FrameworkElement root && root.XamlRoot is not null)
                dialog.XamlRoot = root.XamlRoot;

            var result = await dialog.ShowAsync();
            if (result != ContentDialogResult.Primary)
                return;

            await _repository.ClearActivitiesAsync();
            await LoadActivitiesAsync();
            StatusText.Text = "تاریخچه مرکز فعالیت پاک شد.";
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Clear activities failed: {ex}");
            StatusText.Text = "پاکسازی فعالیت‌ها انجام نشد.";
        }
    }

    private async Task LoadActivitiesAsync()
    {
        try
        {
            var items = await _repository.GetRecentActivitiesAsync(8);
            var specialOccasions = (await _repository.GetSpecialOccasionsAsync())
                .ToDictionary(x => x.Id, StringComparer.Ordinal);
            ActivityPanel.Children.Clear();

            if (items.Count == 0)
            {
                ActivityPanel.Children.Add(new TextBlock
                {
                    Text = "هنوز فعالیتی ثبت نشده است.",
                    Opacity = 0.55,
                    TextWrapping = TextWrapping.Wrap
                });
                return;
            }

            foreach (var item in items)
            {
                var action = item.Action switch
                {
                    "event-created" => "رویداد",
                    "event-updated" => "ویرایش رویداد",
                    "event-deleted" => "حذف رویداد",
                    "task-created" => "کار جدید",
                    "task-updated" => "ویرایش کار",
                    "task-deleted" => "حذف کار",
                    "task-completed" => "کار انجام شد",
                    "task-reopened" => "کار باز شد",
                    "note-saved" => "یادداشت",
                    "note-deleted" => "حذف یادداشت",
                    "occasion-sync" => "همگام‌سازی مناسبت‌ها",
                    "special-occasion-created" => "مناسبت شخصی",
                    "notification-fired" => "اعلان",
                    "reminder-completed" => "یادآور انجام شد",
                    "reminder-snoozed" => "یادآور به تعویق افتاد",
                    "reminder-dismissed" => "یادآور رد شد",
                    "reminder-acknowledged" => "یادآور تأیید شد",
                    "occasion-sync-failed" => "خطای همگام‌سازی",
                    _ => item.Action
                };

                var localCreatedAt = item.CreatedAt.ToLocalTime();
                var activityPersianDate = PersianDate.FromDateOnly(
                    DateOnly.FromDateTime(localCreatedAt.DateTime));

                var message = item.Message;
                if (item.Action == "special-occasion-created" &&
                    item.ItemId is not null &&
                    specialOccasions.TryGetValue(item.ItemId, out var special))
                {
                    message = $"{special.Title} — {FormatSpecialOccasionDate(special)}";
                }

                ActivityPanel.Children.Add(new TextBlock
                {
                    Text = $"{action} · {FormatPersianActivityTimestamp(activityPersianDate, localCreatedAt.TimeOfDay)}\n{message}",
                    TextWrapping = TextWrapping.Wrap,
                    Opacity = 0.82
                });
            }

            ApplyUserFont(ActivityPanel);
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"LoadActivitiesAsync failed: {ex}");
        }
    }

    public async Task PromptReminderSnoozeAsync(string reminderId)
    {
        var reminder = await _repository.GetReminderAsync(reminderId);
        if (reminder is null)
        {
            StatusText.Text = "یادآور پیدا نشد.";
            return;
        }

        var amount = new NumberBox
        {
            Header = "مدت یادآوری مجدد",
            Value = 10,
            Minimum = 1,
            Maximum = 1440,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline
        };
        var unit = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        unit.Items.Add("دقیقه");
        unit.Items.Add("ساعت");
        unit.SelectedIndex = 0;
        var content = new StackPanel { Spacing = 8, Width = 280 };
        content.Children.Add(new TextBlock { Text = "زمانی را که می‌خواهید دوباره یادآوری شود مشخص کنید." });
        content.Children.Add(amount);
        content.Children.Add(unit);
        var dialog = new ContentDialog
        {
            Title = "بعداً یادآوری شود",
            Content = content,
            PrimaryButtonText = "ثبت",
            CloseButtonText = "انصراف",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = Content is FrameworkElement element ? element.XamlRoot : null
        };
        dialog.XamlRoot ??= (this.Content as FrameworkElement)?.XamlRoot;
        if (dialog.XamlRoot is null || await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;

        var value = (int)Math.Clamp(amount.Value, 1, 1440);
        var minutes = Math.Clamp(value * (unit.SelectedIndex == 1 ? 60 : 1), 1, 10080);
        var next = DateTimeOffset.UtcNow.AddMinutes(minutes);
        await _repository.UpdateReminderDeliveryAsync(
            reminder.Id, ReminderState.Pending, reminder.Attempt, next);
        await _repository.AddActivityAsync(new ActivityLogEntry(
            Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow,
            "reminder-snoozed", reminder.ItemKind, reminder.ItemId,
            reminder.Title + " — " + minutes + " دقیقه بعد"));
        StatusText.Text = "یادآوری برای " + ToPersianDigits(value.ToString()) +
            (unit.SelectedIndex == 1 ? " ساعت بعد تنظیم شد." : " دقیقه بعد تنظیم شد.");
        await LoadActivitiesAsync();
    }

    public void NotifyExternalChange(string message)
    {
        StatusText.Text = message;
        _ = LoadSelectedDayAsync();
        _ = LoadActivitiesAsync();
    }
    private static string FormatSpecialOccasionDate(SpecialOccasion occasion)
        => occasion.CalendarSystem switch
        {
            CalendarSystemKind.Persian =>
                $"{ToPersianDigits(occasion.Day.ToString())} {PersianDate.MonthNames[occasion.Month - 1]} (سالانه)",
            CalendarSystemKind.Gregorian =>
                $"روز {ToPersianDigits(occasion.Day.ToString())} ماه {ToPersianDigits(occasion.Month.ToString())} میلادی (سالانه)",
            CalendarSystemKind.Hijri =>
                $"روز {ToPersianDigits(occasion.Day.ToString())} ماه {ToPersianDigits(occasion.Month.ToString())} قمری (سالانه)",
            _ => $"{occasion.Month}/{occasion.Day}"
        };

    private void NormalizeCalendarOrderSettings()
    {
        var requested = new[]
        {
            NormalizeCalendarKey(_settings.PrimaryCalendar),
            NormalizeCalendarKey(_settings.SecondaryCalendar),
            NormalizeCalendarKey(_settings.TertiaryCalendar)
        };

        var normalized = new List<string>(3);
        foreach (var key in requested)
        {
            if (!normalized.Contains(key, StringComparer.OrdinalIgnoreCase))
                normalized.Add(key);
        }

        foreach (var fallback in new[] { "persian", "hijri", "gregorian" })
        {
            if (!normalized.Contains(fallback, StringComparer.OrdinalIgnoreCase))
                normalized.Add(fallback);
        }

        _settings.PrimaryCalendar = normalized[0];
        _settings.SecondaryCalendar = normalized[1];
        _settings.TertiaryCalendar = normalized[2];
    }

    private IReadOnlyList<string> GetCalendarOrderKeys()
    {
        NormalizeCalendarOrderSettings();
        return
        [
            _settings.PrimaryCalendar,
            _settings.SecondaryCalendar,
            _settings.TertiaryCalendar
        ];
    }

    private void SaveCalendarOrder(IReadOnlyList<string> order)
    {
        if (order.Count < 3)
            return;

        _settings.PrimaryCalendar = NormalizeCalendarKey(order[0]);
        _settings.SecondaryCalendar = NormalizeCalendarKey(order[1]);
        _settings.TertiaryCalendar = NormalizeCalendarKey(order[2]);
        NormalizeCalendarOrderSettings();
        _settingsService.Save(_settings);
    }

    private static string NormalizeCalendarKey(string? key)
        => (key ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "gregorian" or "میلادی" => "gregorian",
            "hijri" or "قمری" => "hijri",
            _ => "persian"
        };

    private static string CalendarDisplayName(string? key)
        => NormalizeCalendarKey(key) switch
        {
            "gregorian" => "میلادی",
            "hijri" => "قمری",
            _ => "شمسی"
        };

    private void ConfigureCalendarDateLabel(
        TextBlock label,
        string calendarKey,
        int slot,
        bool isHoliday)
    {
        var key = NormalizeCalendarKey(calendarKey);
        var scale = Math.Clamp(_settings.FontSize / 14.0, 0.72, 1.72);

        label.FontFamily = key switch
        {
            "gregorian" => new FontFamily("Segoe UI Variable"),
            "hijri" => new FontFamily("Traditional Arabic"),
            _ => ResolveUserFont()
        };

        label.FlowDirection = key == "gregorian"
            ? FlowDirection.LeftToRight
            : FlowDirection.RightToLeft;

        label.FontSize = slot switch
        {
            0 => Math.Clamp(17.0 * scale, 13.0, 29.0),
            1 => Math.Clamp(11.5 * scale, 9.0, 19.0),
            _ => Math.Clamp(10.5 * scale, 8.5, 18.0)
        };

        label.FontWeight = slot == 0
            ? Microsoft.UI.Text.FontWeights.Bold
            : Microsoft.UI.Text.FontWeights.Normal;

        label.Opacity = slot == 0 ? 1.0 : 0.82;
        label.Foreground = slot == 0
            ? ThemeService.Brush(
                isHoliday ? _theme.HolidayText : _theme.PrimaryText)
            : ThemeService.Brush(_theme.SecondaryText);

        label.HorizontalAlignment = slot switch
        {
            0 => HorizontalAlignment.Center,
            1 => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Left
        };

        label.VerticalAlignment = slot == 2
            ? VerticalAlignment.Bottom
            : VerticalAlignment.Center;

        label.Margin = slot == 2
            ? new Thickness(2, 0, 0, 1)
            : new Thickness(0);
    }

    private void ApplyCalendarOrderTypography()
    {
        var order = GetCalendarOrderKeys();

        foreach (var date in _calendarDayNumberLabels.Keys)
        {
            var holiday =
                date.DayOfWeek == DayOfWeek.Friday ||
                _calendarHolidayDates.Contains(date);

            TextBlock? ResolveLabel(string key)
                => NormalizeCalendarKey(key) switch
                {
                    "gregorian" => _calendarGregorianDayLabels.GetValueOrDefault(date),
                    "hijri" => _calendarHijriDayLabels.GetValueOrDefault(date),
                    _ => _calendarDayNumberLabels.GetValueOrDefault(date)
                };

            var primary = ResolveLabel(order[0]);
            var secondary = ResolveLabel(order[1]);
            var tertiary = ResolveLabel(order[2]);

            if (primary is not null)
            {
                ConfigureCalendarDateLabel(primary, order[0], 0, holiday);
                _calendarPrimaryDayLabels[date] = primary;
            }

            if (secondary is not null)
            {
                ConfigureCalendarDateLabel(secondary, order[1], 1, false);
                secondary.Visibility = _settings.ShowSecondaryCalendar ? Visibility.Visible : Visibility.Collapsed;
            }

            if (tertiary is not null)
            {
                ConfigureCalendarDateLabel(tertiary, order[2], 2, false);
                tertiary.Visibility = _settings.ShowTertiaryCalendar ? Visibility.Visible : Visibility.Collapsed;
            }
        }
    }

    private void ApplySelectedDateCalendarOrder()
    {
        var conversion = CalendarDateConverter.Convert(_selected.ToDateOnly());
        var order = GetCalendarOrderKeys();
        var slots = new[] { SelectedDateTitle, GregorianDateText, HijriDateText };

        for (var index = 0; index < slots.Length; index++)
        {
            var key = NormalizeCalendarKey(order[index]);
            var block = slots[index];

            block.Text = key switch
            {
                "gregorian" =>
                    $"میلادی · {conversion.Gregorian:yyyy-MM-dd}",
                "hijri" =>
                    $"هجری قمری · {FormatHijriDate(conversion.Gregorian)}",
                _ =>
                    conversion.Persian.ToLongPersianString()
            };

            block.Visibility = index switch
            {
                1 => _settings.ShowSecondaryCalendar ? Visibility.Visible : Visibility.Collapsed,
                2 => _settings.ShowTertiaryCalendar ? Visibility.Visible : Visibility.Collapsed,
                _ => Visibility.Visible
            };

            block.FontFamily = key switch
            {
                "gregorian" => new FontFamily("Segoe UI Variable"),
                "hijri" => new FontFamily("Traditional Arabic"),
                _ => ResolveUserFont()
            };

            block.FlowDirection = key == "gregorian"
                ? FlowDirection.LeftToRight
                : FlowDirection.RightToLeft;

            block.FontSize = index switch
            {
                0 => 24,
                1 => 13.5,
                _ => 12.5
            };

            block.FontWeight = index == 0
                ? Microsoft.UI.Text.FontWeights.SemiBold
                : Microsoft.UI.Text.FontWeights.Normal;

            block.Opacity = index == 0 ? 1.0 : 0.65;
            block.Foreground = index == 0
                ? ThemeService.Brush(_theme.PrimaryText)
                : ThemeService.Brush(_theme.SecondaryText);
        }
    }

    private static string FormatHijriDate(DateOnly gregorianDate)
    {
        var dateTime = gregorianDate.ToDateTime(TimeOnly.MinValue);
        var calendar = new HijriCalendar();

        var year = ToArabicIndicDigits(calendar.GetYear(dateTime).ToString(CultureInfo.InvariantCulture));
        var month = ToArabicIndicDigits(calendar.GetMonth(dateTime).ToString("00", CultureInfo.InvariantCulture));
        var day = ToArabicIndicDigits(calendar.GetDayOfMonth(dateTime).ToString("00", CultureInfo.InvariantCulture));

        return $"{year}/{month}/{day} هـ";
    }

    private static string ToArabicIndicDigits(string value)
        => value
            .Replace('0', '٠')
            .Replace('1', '١')
            .Replace('2', '٢')
            .Replace('3', '٣')
            .Replace('4', '٤')
            .Replace('5', '٥')
            .Replace('6', '٦')
            .Replace('7', '٧')
            .Replace('8', '٨')
            .Replace('9', '٩');

    private static string FormatPersianActivityTimestamp(PersianDate date, TimeSpan time)
        => $"{date.PersianDayOfWeek} {ToPersianDigits(date.Day.ToString())} {date.MonthName} {ToPersianDigits(date.Year.ToString())} · " +
           $"{ToPersianDigits(((int)time.TotalHours).ToString("00"))}:{ToPersianDigits(time.Minutes.ToString("00"))}";

    private static string ToPersianDigits(string value)
        => value
            .Replace('0', '۰')
            .Replace('1', '۱')
            .Replace('2', '۲')
            .Replace('3', '۳')
            .Replace('4', '۴')
            .Replace('5', '۵')
            .Replace('6', '۶')
            .Replace('7', '۷')
            .Replace('8', '۸')
            .Replace('9', '۹');

}
