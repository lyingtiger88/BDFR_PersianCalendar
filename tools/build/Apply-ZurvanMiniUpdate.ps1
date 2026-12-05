param([Parameter(Mandatory)][string]$InstallDirectory)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $InstallDirectory).Path
if (-not (Test-Path -LiteralPath (Join-Path $root 'BDFR.PersianCalendar.Desktop.exe') -PathType Leaf)) {
    throw 'Select the folder containing the existing Zurvan desktop EXE.'
}
if (Get-Process -Name 'BDFR.PersianCalendar.Desktop' -ErrorAction SilentlyContinue) {
    throw 'Close Zurvan completely, including its tray process, before updating.'
}
$patch = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'patch.json') -Raw | ConvertFrom-Json
function SafePath([string]$Base, [string]$Relative) {
    if ([string]::IsNullOrWhiteSpace($Relative) -or [IO.Path]::IsPathRooted($Relative) -or
        $Relative.Contains(':') -or $Relative -match '(^|[/\\])\.\.?($|[/\\])') {
        throw "Unsafe patch path: $Relative"
    }
    $baseFull = [IO.Path]::GetFullPath($Base).TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
    $full = [IO.Path]::GetFullPath((Join-Path $Base $Relative))
    if (-not $full.StartsWith($baseFull, [StringComparison]::OrdinalIgnoreCase)) { throw "Path outside package: $Relative" }
    $cursor = $full
    while ($cursor.StartsWith($baseFull,[StringComparison]::OrdinalIgnoreCase)) {
        if (Test-Path -LiteralPath $cursor) {
            if ((Get-Item -LiteralPath $cursor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
                throw "Reparse point not supported: $cursor"
            }
        }
        $cursor = Split-Path -Parent $cursor
    }
    $full
}
$baseline = @{}
foreach ($f in $patch.baseline) {
    $baseline[$f.path] = $f.sha256
    $file = SafePath $root $f.path
    if (-not (Test-Path -LiteralPath $file -PathType Leaf) -or
        (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $f.sha256) {
        throw "Base build $($patch.baseBuild) mismatch: $($f.path). Install the matching full package."
    }
}
foreach ($f in $patch.changed) {
    $source = SafePath (Join-Path $PSScriptRoot 'payload') $f.path
    $dest = SafePath $root $f.path
    if (-not (Test-Path -LiteralPath $source -PathType Leaf) -or
        (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $f.sha256) {
        throw "Payload hash mismatch: $($f.path)"
    }
    if (-not $baseline.ContainsKey($f.path) -and (Test-Path -LiteralPath $dest)) {
        throw "New package file would overwrite an untracked local file: $($f.path)"
    }
}
foreach ($f in $patch.removed) {
    if (-not $baseline.ContainsKey($f.path) -or $baseline[$f.path] -ne $f.sha256) {
        throw "Invalid removal: $($f.path)"
    }
}
$backup = Join-Path ([IO.Path]::GetTempPath()) ("Zurvan-update-backup-" + [guid]::NewGuid())
New-Item -ItemType Directory -Path $backup | Out-Null
$affected = @($patch.changed) + @($patch.removed)
$modified = [System.Collections.Generic.List[string]]::new()
try {
    foreach ($f in $affected) {
        $dest = SafePath $root $f.path
        if (Test-Path -LiteralPath $dest -PathType Leaf) {
            $copy = SafePath $backup $f.path
            New-Item -ItemType Directory -Path (Split-Path $copy) -Force | Out-Null
            Copy-Item -LiteralPath $dest -Destination $copy
        }
    }
    foreach ($f in $patch.changed) {
        $dest = SafePath $root $f.path
        $source = SafePath (Join-Path $PSScriptRoot 'payload') $f.path
        New-Item -ItemType Directory -Path (Split-Path $dest) -Force | Out-Null
        $modified.Add($f.path)
        Copy-Item -LiteralPath $source -Destination $dest -Force
        if ((Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash -ne $f.sha256) { throw "Copy verification failed: $($f.path)" }
    }
    foreach ($f in $patch.removed) {
        $modified.Add($f.path)
        Remove-Item -LiteralPath (SafePath $root $f.path) -Force
    }
    Write-Host "Updated $($patch.baseBuild) -> $($patch.targetBuild). Backup: $backup"
} catch {
    $failure = $_
    foreach ($relative in $modified) {
        try {
            $dest = SafePath $root $relative
            $copy = SafePath $backup $relative
            if (Test-Path -LiteralPath $copy -PathType Leaf) {
                Copy-Item -LiteralPath $copy -Destination $dest -Force
            } elseif (-not $baseline.ContainsKey($relative) -and (Test-Path -LiteralPath $dest -PathType Leaf)) {
                Remove-Item -LiteralPath $dest -Force
            }
        } catch { Write-Warning "Rollback failed for $relative : $_" }
    }
    throw "Update failed; backup retained at $backup. $failure"
}
