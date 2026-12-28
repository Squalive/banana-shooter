# Restore only Git LFS pointers from a separate, complete checkout.
[CmdletBinding()]
param(
    [string]$Source = 'D:\CodingProjects\BananaShooter-Assets',
    [switch]$CheckOnly
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$CheckOnly) {
    $Source = (Resolve-Path -LiteralPath $Source).Path
    if ($Source -eq $root) { throw 'Please choose the separate Git LFS checkout as the source.' }
}

$count = 0
$bytes = 0L
$restored = 0
foreach ($folder in 'Assets', 'Packages', 'ProjectSettings') {
    $files = Get-ChildItem -LiteralPath (Join-Path $root $folder) -File -Recurse
    foreach ($file in $files) {
        if ($file.Length -gt 256 -or $file.Length -lt 100) { continue }
        $pointer = [IO.File]::ReadAllText($file.FullName)
        if ($pointer -notmatch '\Aversion https://git-lfs.github.com/spec/v1\r?\noid sha256:([a-f0-9]{64})\r?\nsize (\d+)\s*\z') { continue }
        $hash = $Matches[1]
        $size = [long]$Matches[2]
        $count++
        $bytes += $size
        if ($CheckOnly) { continue }
        $relative = $file.FullName.Substring($root.Length + 1)
        $candidate = Join-Path $Source $relative
        if (!(Test-Path -LiteralPath $candidate -PathType Leaf) -or
            (Get-Item -LiteralPath $candidate).Length -ne $size -or
            (Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash -ne $hash) {
            Write-Warning "Missing or mismatched source file skipped - $relative"
            continue
        }
        if ([IO.File]::ReadAllText($file.FullName) -ne $pointer) { throw "File changed during restore - $relative" }
        [IO.File]::Copy($candidate, $file.FullName, $true)
        $restored++
    }
}
Write-Output "Found $count LFS pointers ($bytes bytes). Restored $restored. Remaining $($count - $restored)."
if (!$CheckOnly -and $count -ne $restored) { throw 'Some files are still placeholders. Check the source checkout and warnings above.' }
