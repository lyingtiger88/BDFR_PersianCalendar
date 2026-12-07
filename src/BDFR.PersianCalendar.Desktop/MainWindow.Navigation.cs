using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace BDFR.PersianCalendar.Desktop;

public sealed partial class MainWindow
{
    private readonly List<(Button Button, string Icon, string Label)> _navigationEntries = new();
    private bool _navigationExpanded = true;
    private const double ZurvanDesignNavigationWidth = 290;
    private Viewbox? _navigationClockViewbox;

    private Border BuildNavigationRail()
    {
        // A fresh rail must never retain entries from an older visual tree.
        _navigationEntries.Clear();
        var shell = new Grid
        {
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Thickness(12, 12, 12, 18),
            RowSpacing = 10
        };
        shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // The Zurvan clock replaces the former brand/easter-egg mark in the
        // navigation rail, rather than consuming height in the calendar header.
        // The dial itself uses physical LTR coordinates, independently of this RTL rail.
        var clockInRail = new Viewbox
        {
            Width = 232,
            Height = 232,
            Stretch = Stretch.Uniform,
            FlowDirection = FlowDirection.LeftToRight,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Child = BuildZurvanClockPanel()
        };
        _navigationClockViewbox = clockInRail;
        Grid.SetRow(clockInRail, 0);
        shell.Children.Add(clockInRail);

        var navItems = new StackPanel { Spacing = 5, HorizontalAlignment = HorizontalAlignment.Stretch };
        AddNavigationEntry(navItems, "⌂", "تقویم", () =>
        {
            ShowDesktopModule("تقویم");
            StatusText.Text = "نمای تقویم فعال است.";
        });
        AddNavigationEntry(navItems, "▣", "زروان دسک", () =>
        {
            ShowDesktopModule("زروان دسک");
            StatusText.Text = "بخش زروان دسک باز شد.";
        });
        AddNavigationEntry(navItems, "▦", "برنامه‌ها", () =>
        {
            ShowDesktopModule("برنامه‌ها");
            StatusText.Text = "بخش برنامه‌ها باز شد.";
        });
        AddNavigationEntry(navItems, "▦", "مناسبت‌ها", () =>
        {
            ShowDesktopModule("مناسبت‌ها");
            StatusText.Text = "بخش مناسبت‌ها باز شد.";
        });
        AddNavigationEntry(navItems, "♟", "یادآورها", () =>
        {
            ShowDesktopModule("یادآورها");
            StatusText.Text = "مرکز یادآورها باز شد.";
        });
        AddNavigationEntry(navItems, "▯", "همراه", () => ShowDesktopModule("همراه"));
        AddNavigationEntry(navItems, "◷", "فعالیت‌ها", () =>
        {
            ShowDesktopModule("فعالیت‌ها");
            StatusText.Text = "مرکز فعالیت باز شد.";
        });
        AddNavigationEntry(navItems, "▧", "مدیریت تصویر زمینه", () =>
        {
            ShowDesktopModule("Wallpaper Manager");
            StatusText.Text = "مدیریت تصویر زمینه باز شد.";
        });

        var scroller = new ScrollViewer
        {
            Content = navItems,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        Grid.SetRow(scroller, 1);
        shell.Children.Add(scroller);

        var settingsHost = new StackPanel { Spacing = 0 };
        AddNavigationEntry(settingsHost, "⚙", "تنظیمات", () =>
        {
            ShowDesktopModule("تنظیمات");
            StatusText.Text = "تنظیمات باز شد.";
        });
        Grid.SetRow(settingsHost, 2);
        shell.Children.Add(settingsHost);

        var border = new Border
        {
            Width = ZurvanDesignNavigationWidth,
            Background = BrushWithAlpha("#FFF7F0EB", 0xD8),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            Child = shell,
            FlowDirection = FlowDirection.RightToLeft,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        UpdateNavigationEntryLabels(true);
        return border;
    }

    private void AddNavigationEntry(Panel host, string icon, string label, Action action)
    {
        // Navigation is always available, including Zurvan Desk.
        // Desk credentials and the license service are independent. Never
        // redirect navigation to an obsolete license panel: a missing local
        // activation must not make tabs appear inert.
        var button = CreateNavigationRailButton(icon, label, action);
        _navigationEntries.Add((button, icon, label));
        host.Children.Add(button);
        button.Visibility = IsNavigationTabVisible(label) ? Visibility.Visible : Visibility.Collapsed;
    }

    private string NavigationIconColor(string label) => label switch
    {
        "تقویم" => "#FF9E56EB",
        "زروان دسک" => "#FF2389F8",
        "برنامه‌ها" => "#FF248AEE",
        "مناسبت‌ها" => "#FFF06388",
        "یادآورها" => "#FFF4AC20",
        "همراه" => "#FF1BAFB7",
        "فعالیت‌ها" => "#FFA069E4",
        "Wallpaper Manager" => "#FF16A6B5",
        "تنظیمات" => "#FFB17BEB",
        _ => "#FF7A7484"
    };

    private static string NavigationIconGlyph(string label) => label switch
    {
        "تقویم" => "\uE80F",
        "زروان دسک" => "\uE753",
        "برنامه‌ها" => "\uE80A",
        "مناسبت‌ها" => "\uE787",
        "یادآورها" => "\uE823",
        "همراه" => "\uE8CC",
        "فعالیت‌ها" => "\uE81C",
        "Wallpaper Manager" => "\uE91B",
        "تنظیمات" => "\uE713",
        _ => "\uE10F"
    };

    private static readonly string[] OptionalNavigationTabs =
    [
        "زروان دسک", "برنامه‌ها", "مناسبت‌ها",
        "یادآورها", "همراه", "فعالیت‌ها", "Wallpaper Manager"
    ];

    private bool IsNavigationTabVisible(string label)
        => label == "تقویم" || label == "تنظیمات" ||
           !(_settings.HiddenNavigationTabs?.Contains(label) ?? false);

    private void SetNavigationTabVisibility(string label, bool visible)
    {
        if (!OptionalNavigationTabs.Contains(label)) return;
        _settings.HiddenNavigationTabs ??= new List<string>();
        _settings.HiddenNavigationTabs.RemoveAll(x => x == label);
        if (!visible) _settings.HiddenNavigationTabs.Add(label);
        _settingsService.Save(_settings);
        RefreshNavigationTabVisibility();
        if (!visible && _activeDesktopModule == label)
            ShowDesktopModule("تقویم");
    }

    private void RefreshNavigationTabVisibility()
    {
        foreach (var entry in _navigationEntries)
            entry.Button.Visibility = IsNavigationTabVisible(entry.Label)
                ? Visibility.Visible : Visibility.Collapsed;
        SelectNavigationEntry(_activeDesktopModule);
    }

    private void SelectNavigationEntry(string module)
    {
        foreach (var (button, _, label) in _navigationEntries)
        {
            var selected = label == module;
            button.Background = selected
                ? BrushWithAlpha("#FFECD7CC", 0xA8)
                : BrushWithAlpha("#00FFFFFF", 0);
            button.FontWeight = selected
                ? Microsoft.UI.Text.FontWeights.SemiBold
                : Microsoft.UI.Text.FontWeights.Normal;
        }
    }

    private Button CreateNavigationRailButton(string icon, string label, Action action)
    {
        var button = new Button
        {
            Tag = label,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            MinHeight = 54,
            Padding = new Thickness(16, 10, 16, 10),
            Background = BrushWithAlpha("#00FFFFFF", 0),
            Foreground = ThemeService.Brush("#FF211C26"),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(15)
        };
        ToolTipService.SetToolTip(button, label);
        button.Click += (_, _) => { action(); SelectNavigationEntry(label); };
        return button;
    }

    private void SetNavigationExpanded(bool expanded)
    {
        // The Windows-settings-like sidebar is intentionally always readable.
        _navigationExpanded = true;
        UpdateNavigationEntryLabels(true);
        if (_navigationRailSurface is not null)
            _navigationRailSurface.Width = ZurvanDesignNavigationWidth;
        if (_navigationRailLeftColumn is not null)
            _navigationRailLeftColumn.Width = new GridLength(
                IsNavigationRailOnLeft() ? ZurvanDesignNavigationWidth : 0);
        if (_navigationRailRightColumn is not null)
            _navigationRailRightColumn.Width = new GridLength(
                IsNavigationRailOnLeft() ? 0 : ZurvanDesignNavigationWidth);
    }

    private void UpdateNavigationEntryLabels(bool expanded)
    {
        foreach (var entry in _navigationEntries)
        {
            var content = new Grid { ColumnSpacing = 16, FlowDirection = FlowDirection.RightToLeft };
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var symbol = new FontIcon
            {
                Glyph = NavigationIconGlyph(entry.Label),
                FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Segoe MDL2 Assets"),
                FontSize = 26,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = ThemeService.Brush(NavigationIconColor(entry.Label))
            };
            Grid.SetColumn(symbol, 0);
            var label = new TextBlock
            {
                Text = entry.Label,
                FontSize = 16,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = ThemeService.Brush("#FF25202B")
            };
            Grid.SetColumn(label, 1);
            content.Children.Add(symbol);
            content.Children.Add(label);
            entry.Button.Content = content;
            entry.Button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        }
        SelectNavigationEntry(_activeDesktopModule);
    }

    // Navigation side is a persistent user preference. Default to the left
    // only when the saved value is missing or invalid.
    private bool IsNavigationRailOnLeft()
    {
        var side = _settings.NavigationRailSide?.Trim();
        if (string.Equals(side, "right", StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.Equals(side, "left", StringComparison.OrdinalIgnoreCase))
        {
            _settings.NavigationRailSide = "left";
            _settingsService.Save(_settings);
        }
        return true;
    }

    private void ApplyWorkspaceLayoutSettingsLive()
    {
        var leftWidth = Math.Clamp(_settings.LeftSidebarWidth, 220, 560);
        var rightWidth = Math.Clamp(_settings.RightSidebarWidth, 220, 560);
        // Use the effective WinUI viewport width (DIPs), not raw screen pixels.
        // Narrow screens should prioritize seven visible calendar columns.
        var windowWidth = _workspaceLayoutGrid?.ActualWidth ?? 0;
        var collapsedRailWidth = windowWidth > 0 && windowWidth < 850 ? 150.0
            : windowWidth > 0 && windowWidth < 1100 ? 190.0
            : ZurvanDesignNavigationWidth;
        _settings.NavigationRailWidth = Math.Clamp(_settings.NavigationRailWidth, 150, 240);
        _settings.NavigationRailSide = IsNavigationRailOnLeft() ? "left" : "right";

        // At narrow effective widths (including high-DPI displays), the fixed
        // details sidebar must not squeeze the seven-column calendar.
        // Show either the calendar or the selected-day details in the center.
        var compactCalendar = _workspaceLayoutGrid is not null
            && _workspaceLayoutGrid.ActualWidth > 0
            && _workspaceLayoutGrid.ActualWidth < 1050;
        var isCalendar = _activeDesktopModule == "تقویم";
        if (!compactCalendar || !isCalendar)
            _compactCalendarDetailsOpen = false;
        if (_physicalLeftSidebarColumn is not null)
            _physicalLeftSidebarColumn.Width = new GridLength(
                isCalendar && !compactCalendar ? leftWidth : 0);
        if (_desktopSelectedDayPanel is not null)
        {
            Grid.SetColumn(_desktopSelectedDayPanel, compactCalendar ? 2 : 1);
            _desktopSelectedDayPanel.Visibility =
                isCalendar && (!compactCalendar || _compactCalendarDetailsOpen)
                    ? Visibility.Visible : Visibility.Collapsed;
        }
        if (_desktopCalendarPage is not null)
            _desktopCalendarPage.Visibility =
                isCalendar && (!compactCalendar || !_compactCalendarDetailsOpen)
                    ? Visibility.Visible : Visibility.Collapsed;
        if (_compactCalendarDetailsButton is not null)
            _compactCalendarDetailsButton.Visibility =
                compactCalendar && isCalendar ? Visibility.Visible : Visibility.Collapsed;
        if (_compactCalendarBackButton is not null)
            _compactCalendarBackButton.Visibility =
                compactCalendar && isCalendar ? Visibility.Visible : Visibility.Collapsed;
        if (_physicalRightSidebarColumn is not null) _physicalRightSidebarColumn.Width = new GridLength(0);
        if (_navigationRailLeftColumn is not null)
            _navigationRailLeftColumn.Width = new GridLength(IsNavigationRailOnLeft() ? collapsedRailWidth : 0);
        if (_navigationRailRightColumn is not null)
            _navigationRailRightColumn.Width = new GridLength(IsNavigationRailOnLeft() ? 0 : collapsedRailWidth);
        if (_navigationRailSurface is not null)
        {
            Grid.SetColumn(_navigationRailSurface, IsNavigationRailOnLeft() ? 0 : 4);
            _navigationRailSurface.Width = collapsedRailWidth;
            _navigationRailSurface.HorizontalAlignment = HorizontalAlignment.Stretch;
        }
        if (_navigationClockViewbox is not null)
        {
            var clockSize = Math.Min(232, collapsedRailWidth - 28);
            _navigationClockViewbox.Width = clockSize;
            _navigationClockViewbox.Height = clockSize;
        }
        StartupDiagnostics.Log($"Workspace layout applied: left={leftWidth:0}; right={rightWidth:0}; rail={collapsedRailWidth:0}; railSide={_settings.NavigationRailSide}.");
    }

    private void OpenSettingsForNavigation(FrameworkElement? target)
    {
        _settingsPanel.Visibility = Visibility.Visible;
        DispatcherQueue.TryEnqueue(() => QueueBringIntoView(target ?? _settingsSurface));
    }

    private void HideSettingsForNavigation()
        => _settingsPanel.Visibility = Visibility.Collapsed;

    private void QueueBringIntoView(FrameworkElement? target)
    {
        if (target is null) return;
        DispatcherQueue.TryEnqueue(() =>
        {
            try
            {
                target.StartBringIntoView(new BringIntoViewOptions
                {
                    AnimationDesired = true,
                    VerticalAlignmentRatio = 0.0,
                    HorizontalAlignmentRatio = 0.5
                });
            }
            catch (Exception ex) { StartupDiagnostics.Log($"Navigation bring-into-view skipped: {ex.Message}"); }
        });
    }

    private async Task ShowCompanionOverviewAsync()
        => await ShowCompanionPairingAsync();
}
