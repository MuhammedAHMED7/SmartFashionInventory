#Requires -Version 7.0
# One-time local packaging only. The desktop shortcut launches the compiled client directly.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Package, [switch]$UseFreeGemini)

$ErrorActionPreference = 'Stop'
$store = Join-Path $env:LOCALAPPDATA 'SmartFashionInventory/academic-demo'
$tag = (Get-Content -LiteralPath (Join-Path $store 'showcase.local') -Raw).Trim()
if ($tag -notmatch '^[a-f0-9]{10}$') { throw 'Invalid demo label.' }
$record = Get-Content -LiteralPath (Join-Path $store "$tag.dpapi.json") -Raw | ConvertFrom-Json
if (!$record.verified -or $record.database -ne "sfi_v3_test_academic_$tag" -or
    $record.container -ne "sfi-v3-academic-$tag" -or $record.staff.Count -ne 7) { throw 'Verify the academic store first.' }
$packageRoot = [IO.Path]::GetFullPath($Package)
$allowed = [IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'SmartFashionInventory/refinement'))
if ([IO.Path]::GetDirectoryName($packageRoot) -ne $allowed -or
    [IO.Path]::GetFileName($packageRoot) -notmatch '^\d+\.\d+\.\d+$') { throw 'Select a local version under refinement.' }
$exe = Join-Path $packageRoot 'Desktop/SmartFashionInventory.exe'
$api = Join-Path $packageRoot 'Server/SmartFashionInventory.Api.exe'
foreach ($path in $packageRoot, (Split-Path $exe), (Split-Path $api), $exe, $api) {
    if ((Get-Item -LiteralPath $path).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw 'Unexpected link.' }
}
$clientFile = Join-Path $packageRoot 'Desktop/showcase.team.local.json'
$serverFile = Join-Path $packageRoot 'Server/showcase.host.local.json'
if ((Test-Path -LiteralPath $clientFile) -or (Test-Path -LiteralPath $serverFile)) { throw 'Use an unused version.' }

# Do not save these DPAPI records in the source tree or the standard package.
@{ Tag = $tag; Port = [int]$record.port; Runtime = $record.runtime; UseFreeGemini = [bool]$UseFreeGemini } |
    ConvertTo-Json | Set-Content -LiteralPath $serverFile -Encoding utf8NoBOM
$record.staff | ForEach-Object { @{ Username = $_.username; Secret = $_.secret } } |
    ConvertTo-Json | Set-Content -LiteralPath $clientFile -Encoding utf8NoBOM

$stream = [IO.File]::OpenRead($exe)
try {
    if (!('ShowcasePath' -as [type])) {
        Add-Type @"
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
public static class ShowcasePath {
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    public static extern uint GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder path, uint length, uint flags);
}
"@
    }
    $physical = [Text.StringBuilder]::new(32768)
    $length = [ShowcasePath]::GetFinalPathNameByHandle($stream.SafeFileHandle,$physical,32768,0)
    if (!$length -or $length -ge 32768 -or !$physical.ToString().StartsWith('\\?\')) { throw 'Unresolved executable.' }
    $target = $physical.ToString().Substring(4)
}
finally { $stream.Dispose() }
$shell = New-Object -ComObject WScript.Shell
$name = 'SmartFashionInventory Akademik Demo'
$link = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) "$name.lnk"
$shortcut = $shell.CreateShortcut($link)
if ((Test-Path -LiteralPath $link) -and ($shortcut.Description -ne $name -or $shortcut.Arguments -ne '--academic-demo')) {
    throw 'An unrelated shortcut already exists.'
}
$shortcut.TargetPath = $target
$shortcut.Arguments = '--academic-demo'
$shortcut.WorkingDirectory = Split-Path $target
$shortcut.Description = $name
$shortcut.IconLocation = "$target,0"
$shortcut.Save()
$verified = $shell.CreateShortcut($link)
if ($verified.TargetPath -ne $target -or $verified.IconLocation -ne "$target,0") { throw 'Shortcut validation failed.' }
'Akademik demo kısayolu hazır.'
