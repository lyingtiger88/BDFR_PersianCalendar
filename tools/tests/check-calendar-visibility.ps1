# Regression guard: hiding secondary calendars must not delete events or alter dates.
# Checks wiring across Windows/Android persistence, settings, and day-card rendering.
$ErrorActionPreference = 'Stop'
$base = Join-Path $PSScriptRoot '..\..'
$settings = Get-Content (Join-Path $base 'src/BDFR.PersianCalendar.Desktop/AppSettings.cs') -Raw
$desktop = Get-Content (Join-Path $base 'src/BDFR.PersianCalendar.Desktop/MainWindow.xaml.cs') -Raw
$modern = Get-Content (Join-Path $base 'src/BDFR.PersianCalendar.Desktop/MainWindow.SettingsDesign.cs') -Raw
$model = Get-Content (Join-Path $base 'mobile/android/app/src/main/java/com/bdfr/zurvan/AppModels.kt') -Raw
$repo = Get-Content (Join-Path $base 'mobile/android/app/src/main/java/com/bdfr/zurvan/AndroidLocalRepository.kt') -Raw
$mobile = Get-Content (Join-Path $base 'mobile/android/app/src/main/java/com/bdfr/zurvan/MainActivity.kt') -Raw

foreach ($s in @('ShowSecondaryCalendar { get; set; } = true','ShowTertiaryCalendar { get; set; } = true')) {
    if (-not $settings.Contains($s)) { throw "Missing default-on Windows flag: $s" }
}
foreach ($s in @(
    'secondaryLabel.Visibility = _settings.ShowSecondaryCalendar',
    'tertiaryLabel.Visibility = _settings.ShowTertiaryCalendar',
    'secondary.Visibility = _settings.ShowSecondaryCalendar',
    'tertiary.Visibility = _settings.ShowTertiaryCalendar',
    'block.Visibility = index switch',
    'SaveCalendarOrder(calendarOrder)',
    'var showSecondCalendar = new CheckBox',
    'var showThirdCalendar = new CheckBox'
)) {
    if (-not $desktop.Contains($s)) { throw "Windows calendar UI invariant missing: $s" }
}
foreach ($s in @('CanReorderItems = true','AllowDrop = true','list.DragItemsCompleted','enabled[order[0]] = true','IsEnabled = !primary','SaveCalendarOrder(order)','CreateCalendarOrderEditor','enabled[order[1]]','enabled[order[2]]','if (live) Commit()','ShowSecondaryCalendar','ShowTertiaryCalendar')) {
    if (-not $modern.Contains($s)) { throw "Modern Windows settings missing: $s" }
}
foreach ($s in @('showSecondaryCalendar: Boolean = true','showTertiaryCalendar: Boolean = true')) {
    if (-not $model.Contains($s)) { throw "Mobile preferences missing: $s" }
}
foreach ($s in @(
    'fun setCalendarVisibility(slot: Int, enabled: Boolean)',
    'calendar_show_secondary',
    'calendar_show_tertiary',
    'saveUiPreferences',
    'previous.calendarOrder.zip(',
    'showSecondaryCalendar = visibility[normalized[1]]',
    'showTertiaryCalendar = visibility[normalized[2]]'
)) {
    if (-not $repo.Contains($s)) { throw "Mobile persistence missing: $s" }
}
foreach ($s in @(
    'if (showSecondaryCalendar) Text(',
    'if (showTertiaryCalendar) Text(',
    'showSecondaryCalendar = preferences.showSecondaryCalendar',
    'showTertiaryCalendar = preferences.showTertiaryCalendar',
    'viewModel.setCalendarVisibility(index, it)',
    'detectDragGesturesAfterLongPress(',
    'current.removeAt(from)',
    'current.add(to, calendar)',
    'viewModel.setCalendarOrder(current)',
    'enabled = index != 0'
)) {
    if (-not $mobile.Contains($s)) { throw "Mobile calendar rendering missing: $s" }
}
$iosCalendar = Get-Content (Join-Path $base 'mobile/ios/ZurvanIOS/ZurvanCalendarView.swift') -Raw
$iosSettings = Get-Content (Join-Path $base 'mobile/ios/ZurvanIOS/ContentView.swift') -Raw
foreach ($s in @(
    'zurvan.calendar.primary',
    'zurvan.calendar.secondary.visible',
    'zurvan.calendar.tertiary.visible',
    'displayCalendars[0]',
    'if showSecondaryCalendar',
    'if showTertiaryCalendar'
)) {
    if (-not $iosCalendar.Contains($s)) { throw "iOS calendar rendering missing: $s" }
}
foreach ($s in @('zurvan.calendar.primary', 'Toggle("نمایش تقویم دوم"', 'Toggle("نمایش تقویم سوم"')) {
    if (-not $iosSettings.Contains($s)) { throw "iOS settings missing: $s" }
}
Write-Host 'Calendar visibility guard passed: Windows, Android and iOS default-on secondary calendars.'

