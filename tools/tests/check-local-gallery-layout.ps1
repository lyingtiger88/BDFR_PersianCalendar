# Regression guard for the local wallpaper gallery grid.
# Catches the old bug where every thumbnail overlapped in row=1,column=0.
$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '..\..\src\BDFR.PersianCalendar.Desktop\MainWindow.Modules.cs') -Raw
$start = $source.IndexOf('async Task LoadGalleryAsync()')
$end = $source.IndexOf('root.Children.Add(Card("گالری محلی"', $start)
if ($start -lt 0 -or $end -le $start) { throw "Local gallery implementation not found." }
$gallery = $source.Substring($start, $end - $start)
foreach ($fragment in @(
    'for (var index = galleryRendered; index < end; index++)',
    'await Task.Run(() => _wallpaperService.GetGalleryFiles(selectedCategory))',
    'generation != galleryGeneration',
    'Math.Min(files.Count, galleryRendered + galleryPageSize)',
    'galleryRendered = index + 1;',
    'request != previewGeneration',
    'var path = files[index];',
    'var row = (index / 4) + 1;',
    'var column = index % 4;',
    'Grid.SetRow(tile, row);',
    'Grid.SetColumn(tile, column);',
    'gallery.Children.Add(tile);'
)) {
    if (-not $gallery.Contains($fragment)) { throw "Gallery layout invariant missing: $fragment" }
}
$positions = @(0..7 | ForEach-Object { "$([math]::Floor($_ / 4) + 1):$($_ % 4)" })
if (@($positions | Select-Object -Unique).Count -ne 8) {
    throw 'Gallery grid must allocate eight unique cells to eight thumbnails.'
}
Write-Host 'Local gallery layout guard passed: 8 thumbnails map to 8 distinct cells in 4 columns.'


# Regression guard: Wallhaven's category field must control gallery grouping;
# tags are not source categories, and historic tag folders must stay visible.
$service = Get-Content (Join-Path $PSScriptRoot '..\..\src\BDFR.PersianCalendar.Desktop\WallpaperProviderService.cs') -Raw
foreach ($required in @(
    'var category = NormalizeSiteCategory(item.Category);',
    'GetStoredSiteCategory(path) == requested',
    'GetStoredSiteCategory(path) == "legacy"',
    '"general", "anime", "people"',
    'Path.ChangeExtension(imagePath, ".json")'
)) {
    if (-not $service.Contains($required)) { throw "Gallery category invariant missing: $required" }
}
if ($service.Contains('SanitizeCategory(item.Tags.FirstOrDefault() ?? item.Category)')) {
    throw 'Regression: Wallhaven tags are being misused as gallery categories.'
}
foreach ($required in @('عمومی (General)', 'انیمه (Anime)', 'افراد (People)', 'Tag = "legacy"')) {
    if (-not $source.Contains($required)) { throw "Gallery category picker missing: $required" }
}
Write-Host 'Wallhaven gallery category guard passed: General, Anime, People and legacy downloads.'
