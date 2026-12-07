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
    '_compactCalendarBackButton = MakeButton("بازگشت به تقویم");'
)) {
    if (-not $main.Contains($required)) {
        throw "Calendar responsive layout invariant missing: $required"
    }
}
foreach ($required in @(
    '_workspaceLayoutGrid.ActualWidth < 1050',
    'Grid.SetColumn(_desktopSelectedDayPanel, compactCalendar ? 2 : 1);',
    'isCalendar && (!compactCalendar || _compactCalendarDetailsOpen)',
    'isCalendar && (!compactCalendar || !_compactCalendarDetailsOpen)'
)) {
    if (-not $nav.Contains($required)) {
        throw "Compact adaptive workspace invariant missing: $required"
    }
}
if (-not $modules.Contains('ApplyWorkspaceLayoutSettingsLive();')) {
    throw 'Module navigation must reapply compact workspace layout.'
}
Write-Host 'Desktop calendar responsive source guard passed.'
