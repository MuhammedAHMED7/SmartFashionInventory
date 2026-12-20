#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Install', 'SelectVersion', 'Uninstall')][string]$Action,
    [string]$PublishedDirectory,
    [string]$Version,
    [switch]$LocalEvaluation,
    [string]$VerificationDirectory
)

$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'Bu araç Windows içindir.' }
if ($Action -ne 'Uninstall' -and $Version -notmatch '^\d{1,5}\.\d{1,5}\.\d{1,5}$') {
    throw 'Sürüm üç sayısal bölüm içermelidir.'
}

$local = [Environment]::GetFolderPath('LocalApplicationData')
$display = 'SmartFashionInventory Pro'
$install = Join-Path $local 'SmartFashionInventory/DesktopInstall'
$desktop = [Environment]::GetFolderPath('DesktopDirectory')
if ($VerificationDirectory) {
    if (!$LocalEvaluation) { throw 'Doğrulama dizini yalnızca yerel değerlendirme içindir.' }
    $verification = [IO.Path]::GetFullPath($VerificationDirectory)
    $verificationParent = [IO.Path]::GetFullPath((Join-Path $local 'SmartFashionInventory/Verification'))
    if (![string]::Equals([IO.Path]::GetDirectoryName($verification), $verificationParent, 'OrdinalIgnoreCase')) {
        throw 'Doğrulama dizini SmartFashionInventory/Verification altında olmalıdır.'
    }
    $install = Join-Path $verification 'Install'
    $desktop = Join-Path $verification 'Desktop'
}
$packages = [IO.Path]::GetFullPath((Join-Path $install 'packages'))
$shortcutPath = Join-Path $desktop "$display.lnk"
$exeName = 'SmartFashionInventory.exe'

function Assert-PlainPath([string]$Path) {
    $node = [IO.Path]::GetFullPath($Path)
    while ($node) {
        if ((Test-Path -LiteralPath $node) -and (Get-Item -LiteralPath $node -Force).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {
            throw 'Kurulum yolu yönlendirilmiş bir dosya sistemi girdisi içeriyor.'
        }
        $node = [IO.Path]::GetDirectoryName($node)
    }
}

function Assert-PackageTarget([string]$Path) {
    Assert-PlainPath $Path
    $full = [IO.Path]::GetFullPath($Path)
    if (![string]::Equals([IO.Path]::GetDirectoryName($full), $packages, 'OrdinalIgnoreCase')) {
        throw 'Beklenmeyen paket yolu.'
    }
    $full
}

function Get-FinalFilePath([string]$Path) {
    if (!('SmartFashionInventory.WindowsPaths' -as [type])) {
        Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace SmartFashionInventory;

public static class WindowsPaths
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder path, uint capacity, uint flags);

    public static string Resolve(SafeFileHandle file)
    {
        var path = new StringBuilder(32768);
        var length = GetFinalPathNameByHandle(file, path, (uint)path.Capacity, 0);
        if (length == 0 || length >= path.Capacity)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        return path.ToString();
    }
}
"@
    }
    $handle = [IO.File]::OpenHandle($Path, 'Open', 'Read', 'ReadWrite,Delete')
    try { [SmartFashionInventory.WindowsPaths]::Resolve($handle) }
    finally { $handle.Dispose() }
}

function Validate-Publication([string]$Path) {
    Assert-PlainPath $Path
    foreach ($name in $exeName,'SmartFashionInventory.dll','SmartFashionInventory.runtimeconfig.json','SmartFashionInventory.deps.json') {
        if (!(Test-Path -LiteralPath (Join-Path $Path $name) -PathType Leaf)) { throw "Windows yayımlama dosyası eksik: $name" }
    }
    $files = @(Get-ChildItem -LiteralPath $Path -Force -Recurse)
    foreach ($entry in $files) {
        if ($entry.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw 'Yayımlama bağlantı içeriyor.' }
        if (!$entry.PSIsContainer -and $entry.Extension -notin '.dll','.pdb' -and
            $entry.Name -notin $exeName,'SmartFashionInventory.runtimeconfig.json','SmartFashionInventory.deps.json','SmartFashionInventory.dll.config') {
            throw "Beklenmeyen yayımlama girdisi: $($entry.Name)"
        }
    }
    $runtime = Get-Content -Raw -LiteralPath (Join-Path $Path 'SmartFashionInventory.runtimeconfig.json') | ConvertFrom-Json
    if ($runtime.runtimeOptions.tfm -ne 'net10.0') { throw '.NET 10 masaüstü yayımlaması gerekli.' }
}

Assert-PlainPath $packages
if ($VerificationDirectory) {
    Assert-PlainPath $shortcutPath
} elseif ((Test-Path -LiteralPath $shortcutPath) -and
    (Get-Item -LiteralPath $shortcutPath -Force).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {
    throw 'Masaüstü kısayolu yönlendirilmiş bir dosya sistemi girdisi.'
}
[void][IO.Directory]::CreateDirectory($install)
$guardPath = Join-Path $install 'operation.lock'
Assert-PlainPath $guardPath
$guard = [IO.File]::Open($guardPath, 'OpenOrCreate', 'ReadWrite', 'None')
try {
    $shell = New-Object -ComObject WScript.Shell
    if (Test-Path -LiteralPath $shortcutPath) {
        $installedTarget = $shell.CreateShortcut($shortcutPath).TargetPath
        if (!$installedTarget -or [IO.Path]::GetFileName($installedTarget) -ne $exeName) {
            throw 'Masaüstünde başka bir kısayol aynı adı kullanıyor.'
        }
        $versionFolder = [IO.Path]::GetFileName([IO.Path]::GetDirectoryName($installedTarget))
        if ($versionFolder -notmatch '^\d{1,5}\.\d{1,5}\.\d{1,5}$') { throw 'Kısayol hedefi geçersiz.' }
        $expected = Join-Path (Assert-PackageTarget (Join-Path $packages $versionFolder)) $exeName
        Assert-PlainPath $expected
        if (![string]::Equals($installedTarget, $expected, 'OrdinalIgnoreCase')) {
            # The Windows shell can store the physical path for a virtualized LocalAppData location.
            if (!(Test-Path -LiteralPath $installedTarget -PathType Leaf) -or !(Test-Path -LiteralPath $expected -PathType Leaf) -or
                ![string]::Equals((Get-FinalFilePath $installedTarget), (Get-FinalFilePath $expected), 'OrdinalIgnoreCase')) {
                throw 'Masaüstünde başka bir kısayol aynı adı kullanıyor.'
            }
        }
    }

    if ($Action -eq 'Uninstall') {
        if (Test-Path -LiteralPath $packages) {
            foreach ($entry in Get-ChildItem -LiteralPath $packages -Force) {
                if (!$entry.PSIsContainer -or $entry.Name -notmatch '^\d{1,5}\.\d{1,5}\.\d{1,5}$') {
                    throw 'Paket dizininde beklenmeyen bir girdi var.'
                }
                $path = Assert-PackageTarget $entry.FullName
                Assert-PlainPath $path
                if (Get-ChildItem -LiteralPath $path -Recurse -Force | Where-Object { $_.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) }) {
                    throw 'Paket dizininde yönlendirilmiş bir girdi var.'
                }
                if (Get-Process SmartFashionInventory -ErrorAction SilentlyContinue |
                    Where-Object { $_.Path -eq (Join-Path $path $exeName) }) { throw 'Önce masaüstü uygulamasını kapatın.' }
            }
            foreach ($entry in Get-ChildItem -LiteralPath $packages -Directory) {
                $path = Assert-PackageTarget $entry.FullName
                Remove-Item -LiteralPath $path -Recurse -Force
            }
        }
        if (Test-Path -LiteralPath $shortcutPath) { Remove-Item -LiteralPath $shortcutPath }
        'Masaüstü uygulaması kaldırıldı. Mağaza ve kullanıcı ayarları korundu.'
        return
    }

    $target = Assert-PackageTarget (Join-Path $packages $Version)
    if ($Action -eq 'Install') {
        if (!$PublishedDirectory) { throw 'Yayımlama dizini gerekli.' }
        $source = (Resolve-Path -LiteralPath $PublishedDirectory).Path
        Validate-Publication $source
        if (Test-Path -LiteralPath $target) { throw 'Bu sürüm kurulu. Kısayolu yeniden seçmek için SelectVersion kullanın.' }
        [void][IO.Directory]::CreateDirectory($packages)
        $stage = Assert-PackageTarget (Join-Path $packages ([guid]::NewGuid().ToString('N')))
        [void][IO.Directory]::CreateDirectory($stage)
        try {
            foreach ($entry in Get-ChildItem -LiteralPath $source -Force) {
                Copy-Item -LiteralPath $entry.FullName -Destination $stage -Recurse
            }
            Validate-Publication $stage
            [IO.Directory]::Move($stage, $target)
        }
        finally {
            if (Test-Path -LiteralPath $stage) {
                $stage = Assert-PackageTarget $stage
                Remove-Item -LiteralPath $stage -Recurse -Force
            }
        }
    }
    Validate-Publication $target
    [void][IO.Directory]::CreateDirectory($desktop)
    $exe = Join-Path $target $exeName
    $temp = Join-Path $desktop ("." + [guid]::NewGuid().ToString('N') + ".lnk")
    try {
        $shortcut = $shell.CreateShortcut($temp)
        # A packaged installer and Explorer can have different LocalAppData views.
        # Resolve once, before assigning either the target or the icon.
        $resolved = Get-FinalFilePath $exe
        if ($resolved.StartsWith('\\?\') -and $resolved.Substring(4) -match '^[A-Za-z]:\\') {
            $resolved = $resolved.Substring(4)
        }
        if (!(Test-Path -LiteralPath $resolved -PathType Leaf) -or
            (Get-FileHash -LiteralPath $resolved).Hash -ne (Get-FileHash -LiteralPath $exe).Hash) {
            throw 'Kısayol hedefi doğrulanamadı.'
        }
        $shortcut.TargetPath = $resolved
        $shortcut.Arguments = if ($LocalEvaluation) { '' } else { '--managed' }
        $shortcut.WorkingDirectory = Split-Path $resolved -Parent
        $shortcut.IconLocation = "$resolved,0"
        $shortcut.Description = 'SmartFashionInventory Pro'
        $shortcut.Save()
        $check = $shell.CreateShortcut($temp)
        if ($check.IconLocation -ne "$($check.TargetPath),0") { throw 'Uygulama simgesi doğrulanamadı.' }
        [IO.File]::Move($temp, $shortcutPath, $true)
    }
    finally { if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp } }
    "Etkin sürüm $Version | $shortcutPath"
}
finally { $guard.Dispose() }
