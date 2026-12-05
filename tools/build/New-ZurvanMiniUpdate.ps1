param(
    [Parameter(Mandatory)][string]$PublishDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][string]$Repository,
    [Parameter(Mandatory)][int]$BuildNumber
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path $PublishDirectory).Path
$out = (Resolve-Path $OutputDirectory).Path
function Get-Manifest([string]$Folder) {
    @(Get-ChildItem -LiteralPath $Folder -File -Recurse -Force | ForEach-Object {
        [pscustomobject]@{
            path = [IO.Path]::GetRelativePath($Folder, $_.FullName).Replace('\','/')
            sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
        }
    } | Sort-Object path)
}
$current = Get-Manifest $root
$manifest = [ordered]@{ build = $BuildNumber; files = $current }
$manifest | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $out 'Zurvan-win-x64-manifest.json') -Encoding utf8
$releases = gh api "repos/$Repository/releases?per_page=100"
if ($LASTEXITCODE -ne 0) { throw 'Unable to list previous releases.' }
$prior = @($releases | ConvertFrom-Json | Where-Object {
    $_.tag_name -match '^test-(\d+)$' -and [int]$Matches[1] -lt $BuildNumber -and
    @($_.assets | Where-Object name -eq 'Zurvan-win-x64.zip').Count -gt 0
} | Sort-Object { [int]($_.tag_name -replace '^test-','') } -Descending | Select-Object -First 1)
if ($prior.Count -eq 0) { Write-Host 'No previous full release; manifest published as baseline.'; return }
$base = [int]($prior[0].tag_name -replace '^test-','')
$work = Join-Path $env:RUNNER_TEMP ("zurvan-mini-" + [guid]::NewGuid())
New-Item -ItemType Directory -Path $work | Out-Null
try {
    if (@($prior[0].assets | Where-Object name -eq 'Zurvan-win-x64-manifest.json').Count) {
        gh release download $prior[0].tag_name --repo $Repository --pattern 'Zurvan-win-x64-manifest.json' --dir $work
        if ($LASTEXITCODE -ne 0) { throw 'Baseline manifest download failed.' }
        $old = Get-Content (Join-Path $work 'Zurvan-win-x64-manifest.json') -Raw | ConvertFrom-Json
    } else {
        gh release download $prior[0].tag_name --repo $Repository --pattern 'Zurvan-win-x64.zip' --dir $work
        if ($LASTEXITCODE -ne 0) { throw 'Baseline full ZIP download failed.' }
        $expanded = Join-Path $work 'baseline'
        Expand-Archive -LiteralPath (Join-Path $work 'Zurvan-win-x64.zip') -DestinationPath $expanded
        $old = @{ build = $base; files = (Get-Manifest $expanded) }
    }
    if ($old.build -ne $base) { throw 'Baseline build mismatch.' }
    $oldByPath = @{}; foreach ($f in $old.files) { $oldByPath[$f.path] = $f.sha256 }
    $newByPath = @{}; foreach ($f in $current) { $newByPath[$f.path] = $f.sha256 }
    $changed = @($current | Where-Object { $oldByPath[$_.path] -ne $_.sha256 })
    $removed = @($old.files | Where-Object { -not $newByPath.ContainsKey($_.path) })
    $stage = Join-Path $work 'patch'
    $payload = Join-Path $stage 'payload'
    New-Item -ItemType Directory -Path $payload -Force | Out-Null
    foreach ($f in $changed) {
        $dest = Join-Path $payload $f.path
        New-Item -ItemType Directory -Path (Split-Path $dest) -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $root $f.path) -Destination $dest
    }
    @{ baseBuild=$base; targetBuild=$BuildNumber; baseline=@($old.files); changed=$changed; removed=$removed } |
        ConvertTo-Json -Depth 6 | Set-Content (Join-Path $stage 'patch.json') -Encoding utf8
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Apply-ZurvanMiniUpdate.ps1') -Destination $stage
    $zip = Join-Path $out "Zurvan-MiniUpdate-$base-to-$BuildNumber-win-x64.zip"
    Compress-Archive -Path "$stage/*" -DestinationPath $zip -Force
    (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash | Set-Content "$zip.sha256" -Encoding ascii
    Write-Host "Mini update: $base -> $BuildNumber; changed=$($changed.Count); removed=$($removed.Count)"
} finally { Remove-Item -LiteralPath $work -Recurse -Force }
