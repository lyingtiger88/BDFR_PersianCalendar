# Regression guard for the low-resolution desktop calendar layout.
# This is a source-level check, not a substitute for an actual Windows build
# or testing with 100%, 125%, and 150% display scaling.
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..\..'
$main = Get-Content (Join-Path $root 'src/BDFR.PersianCalendar.Desktop/MainWindow.xaml.cs') -Raw
$nav = Get-Content (Join-Path $root 'src/BDFR.PersianCalendar.Desktop/MainWindow.Navigation.cs') -Raw
$modules = Get-Content (Join-Path $root 'src/BDFR.PersianCalendar.Desktop/MainWindow.Modules.cs') -Raw

foreach ($required in @(
    'root.SizeChanged += (_, _) => ApplyWorkspaceLayoutSettingsLive();',
    'var calendarBody = new Grid { MinWidth = 630 };',
    'calendarBody.Children.Add(weekdays);',
    'calendarBody.Children.Add(CalendarGrid);',
    'HorizontalScrollBarVisibility = ScrollBarVisibility.Auto',
    'VerticalScrollBarVisibility = ScrollBarVisibility.Auto',
    'Grid.SetRowSpan(calendarViewport, 2);',
    '_compactCalendarDetailsButton = MakeButton("جزئیات روز");',
    '_compactCalendarBackButton = MakeButton("بازگشت به تقویم");',
    'calendarViewport.SizeChanged += (_, _) => ApplyResponsiveCalendarSizing();',
    'private void ApplyResponsiveCalendarSizing()',
    'var viewportWidth = _calendarViewport.ActualWidth;',
    'var viewportHeight = _calendarViewport.ActualHeight;',
    'var cardWidth = width / 7.0;',
    'var rowHeight = Math.Max(52, (viewportHeight - 47) / 6.0);',
    'button.Width = Math.Max(48, cardWidth - 3);',
    'button.Height = dayHeight;',
    'ApplyResponsiveCalendarSizing();'
)) {
    if (-not $main.Contains($required)) {
        throw "Calendar responsive layout invariant missing: $required"
    }
}
foreach ($required in @(
    '_workspaceLayoutGrid.ActualWidth < 1050',
    'Grid.SetColumn(_desktopSelectedDayPanel, compactCalendar ? 2 : 1);',
    'isCalendar && (!compactCalendar || _compactCalendarDetailsOpen)',
    'isCalendar && (!compactCalendar || !_compactCalendarDetailsOpen)',
    'windowWidth < 850 ? 150.0',
    'windowWidth < 1100 ? 190.0',
    '_navigationClockViewbox.Width = clockSize;'
)) {
    if (-not $nav.Contains($required)) {
        throw "Compact adaptive workspace invariant missing: $required"
    }
}
if (-not $modules.Contains('ApplyWorkspaceLayoutSettingsLive();')) {
    throw 'Module navigation must reapply compact workspace layout.'
}
Write-Host 'Desktop calendar responsive source guard passed.'
