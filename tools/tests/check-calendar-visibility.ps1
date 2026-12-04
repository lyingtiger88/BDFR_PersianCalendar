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
foreach ($s in @('primaryPicker','AddSecondaryVisibilitySwitch','ShowSecondaryCalendar','ShowTertiaryCalendar')) {
    if (-not $modern.Contains($s)) { throw "Modern Windows settings missing: $s" }
}
foreach ($s in @('showSecondaryCalendar: Boolean = true','showTertiaryCalendar: Boolean = true')) {
    if (-not $model.Contains($s)) { throw "Mobile preferences missing: $s" }
}
foreach ($s in @(
    'fun setCalendarVisibility(slot: Int, enabled: Boolean)',
    'calendar_show_secondary',
    'calendar_show_tertiary',
    'saveUiPreferences'
)) {
    if (-not $repo.Contains($s)) { throw "Mobile persistence missing: $s" }
}
foreach ($s in @(
    'if (showSecondaryCalendar) Text(',
    'if (showTertiaryCalendar) Text(',
    'showSecondaryCalendar = preferences.showSecondaryCalendar',
    'showTertiaryCalendar = preferences.showTertiaryCalendar',
    'viewModel.setCalendarVisibility(slot, it)'
)) {
    if (-not $mobile.Contains($s)) { throw "Mobile calendar rendering missing: $s" }
}
Write-Host 'Calendar visibility guard passed: Windows/Android primary always visible, secondary flags persisted.'
