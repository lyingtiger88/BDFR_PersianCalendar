# Regression checks for multi-source wallpaper discovery.
# No network access and no user data required.
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..\..\src\BDFR.PersianCalendar.Desktop'
$service = Get-Content (Join-Path $root 'WallpaperProviderService.cs') -Raw
$providers = Get-Content (Join-Path $root 'WallpaperAlternateProviders.cs') -Raw
$screen = Get-Content (Join-Path $root 'MainWindow.Modules.cs') -Raw

foreach ($required in @(
    'provider = "auto"',
    'var candidates = new[] { "wallhaven", "openverse", "wikimedia" };',
    'foreach (var candidate in candidates)',
    '_latestReachability',
    '_lastReachabilityProbeUtc',
    'timeout.CancelAfter(TimeSpan.FromSeconds(7))',
    'CheckSourceAccessAsync',
    'GetStoredSiteCategory',
    'item.Provider, item.Attribution, item.LicenseUrl',
    'MaxDownloadBytes = 40L * 1024 * 1024'
)) {
    if (-not $service.Contains($required)) { throw "Wallpaper provider invariant missing: $required" }
}
foreach ($required in @(
    'api.openverse.org/v1/images/',
    'commons.wikimedia.org/w/api.php',
    '"image/jpeg" or "image/png" or "image/webp"',
    'width < minWidth || height < minHeight',
    'PublicHttps',
    'OpenverseAsync',
    'WikimediaAsync'
)) {
    if (-not $providers.Contains($required)) { throw "Alternate image provider missing: $required" }
}
foreach ($required in @(
    'خودکار (پیشنهادی)',
    'Wallhaven',
    'Openverse',
    'Wikimedia Commons',
    'پیشنهاد فعلی:',
    'var searchProvider =',
    'autoSelectedProvider',
    'item.Provider',
    'item.Attribution'
)) {
    if (-not $screen.Contains($required)) { throw "Wallpaper source UI missing: $required" }
}
Write-Host 'Wallpaper source guard passed: auto failover, 3 providers, availability and attribution.'
