#Requires -Version 7.0
#Requires -RunAsAdministrator
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Initialize','Install','Start','Stop','Restart','Status','Remove')][string]$Action,
    [string]$PublishedDirectory,
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$name = 'SmartFashionInventory.Api'
$program = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'SmartFashionInventory/Server'
$data = Join-Path ([Environment]::GetFolderPath('CommonApplicationData')) 'SmartFashionInventory/Server'
$exeName = 'SmartFashionInventory.Api.exe'

function Assert-PlainPath([string]$Path) {
    $node = [IO.Path]::GetFullPath($Path)
    while ($node) {
        if ((Test-Path -LiteralPath $node) -and (Get-Item -LiteralPath $node -Force).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {
            throw 'Sunucu yolu yönlendirilmiş bir dosya sistemi girdisi içeriyor.'
        }
        $node = [IO.Path]::GetDirectoryName($node)
    }
}

function ScCommand([string[]]$Arguments) {
    & (Join-Path $env:SystemRoot 'System32/sc.exe') @Arguments
    if ($LASTEXITCODE -ne 0) { throw 'Windows hizmeti işlemi başarısız.' }
}

Assert-PlainPath $data
Assert-PlainPath $program
if ($Action -eq 'Initialize') {
    [void][IO.Directory]::CreateDirectory($data)
    $acl = [Security.AccessControl.DirectorySecurity]::new()
    $acl.SetAccessRuleProtection($true, $false)
    foreach ($sid in 'S-1-5-32-544','S-1-5-18','S-1-5-19') {
        $rights = if ($sid -eq 'S-1-5-19') {'ReadAndExecute'} else {'FullControl'}
        $rule = [Security.AccessControl.FileSystemAccessRule]::new(
            [Security.Principal.SecurityIdentifier]::new($sid), $rights, 'ContainerInherit,ObjectInherit', 'None', 'Allow')
        $acl.AddAccessRule($rule)
    }
    Set-Acl -LiteralPath $data -AclObject $acl
    "Sunucu ayar dizini hazır: $data"
    return
}

$existing = Get-CimInstance Win32_Service -Filter "Name='$name'"
if ($existing -and !$existing.PathName.StartsWith(('"' + $program.TrimEnd('\','/') + '\'), 'OrdinalIgnoreCase')) {
    throw 'Aynı hizmet adı farklı bir kurulum tarafından kullanılıyor.'
}
switch ($Action) {
    'Status' { Get-Service -Name $name }
    'Start' { Start-Service -Name $name; Get-Service -Name $name }
    'Stop' { Stop-Service -Name $name; Get-Service -Name $name }
    'Restart' { Restart-Service -Name $name; Get-Service -Name $name }
    'Remove' {
        if ($existing) {
            if ($existing.State -ne 'Stopped') { throw 'Kaldırmadan önce hizmeti durdurun.' }
            ScCommand @('delete',$name)
        }
        'Hizmet kaydı kaldırıldı. Sunucu ayarları ve veriler korundu.'
    }
    'Install' {
        if ($existing -and $existing.State -ne 'Stopped') { throw 'Güncellemeden önce hizmeti durdurun.' }
        if ($Version -notmatch '^\d{1,5}\.\d{1,5}\.\d{1,5}$' -or !$PublishedDirectory) {
            throw 'Geçerli bir sürüm ve sunucu yayımlama dizini gerekli.'
        }
        Assert-PlainPath (Join-Path $data 'appsettings.json')
        if (!(Test-Path -LiteralPath (Join-Path $data 'appsettings.json') -PathType Leaf) -or !(Get-Acl -LiteralPath $data).AreAccessRulesProtected) {
            throw 'Initialize çalıştırın ve korumalı sunucu ayarını hazırlayın.'
        }

        $source = (Resolve-Path -LiteralPath $PublishedDirectory).Path
        Assert-PlainPath $source
        foreach ($file in $exeName,'SmartFashionInventory.Api.dll','SmartFashionInventory.Api.deps.json','SmartFashionInventory.Api.runtimeconfig.json') {
            if (!(Test-Path -LiteralPath (Join-Path $source $file) -PathType Leaf)) { throw "Sunucu yayımlaması eksik: $file" }
        }
        $files = @(Get-ChildItem -LiteralPath $source -Recurse -Force)
        foreach ($entry in $files) {
            if ($entry.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or
                (!$entry.PSIsContainer -and $entry.Extension -notin '.dll','.pdb' -and
                $entry.Name -notin $exeName,'SmartFashionInventory.Api.deps.json','SmartFashionInventory.Api.runtimeconfig.json','SmartFashionInventory.Api.staticwebassets.endpoints.json','web.config','appsettings.json')) {
                throw "Beklenmeyen sunucu yayımlama girdisi: $($entry.Name)"
            }
        }
        $target = [IO.Path]::GetFullPath((Join-Path $program $Version))
        if (![string]::Equals([IO.Path]::GetDirectoryName($target), [IO.Path]::GetFullPath($program), 'OrdinalIgnoreCase')) {
            throw 'Beklenmeyen sunucu paket yolu.'
        }
        Assert-PlainPath $target
        [void][IO.Directory]::CreateDirectory($program)
        if (!(Test-Path -LiteralPath $target)) {
            $stage = [IO.Path]::GetFullPath((Join-Path $program ([guid]::NewGuid().ToString('N'))))
            if ([IO.Path]::GetDirectoryName($stage) -ne [IO.Path]::GetFullPath($program)) { throw 'Beklenmeyen hazırlama dizini.' }
            [void][IO.Directory]::CreateDirectory($stage)
            try {
                foreach ($entry in Get-ChildItem -LiteralPath $source -Force | Where-Object { $_.Name -ne 'appsettings.json' -and $_.Name -ne 'web.config' }) {
                    Copy-Item -LiteralPath $entry.FullName -Destination $stage -Recurse
                }
                [IO.Directory]::Move($stage, $target)
            } finally {
                if (Test-Path -LiteralPath $stage) {
                    Assert-PlainPath $stage
                    Remove-Item -LiteralPath $stage -Recurse -Force
                }
            }
        }
        Assert-PlainPath (Join-Path $target $exeName)
        if (!(Test-Path -LiteralPath (Join-Path $target $exeName) -PathType Leaf)) { throw 'Kurulu sunucu sürümü eksik.' }
        $command = '"{0}" --contentRoot "{1}" --environment Production' -f (Join-Path $target $exeName),$data
        if ($existing) {
            ScCommand @('config',$name,'binPath=',$command)
        } else {
            ScCommand @('create',$name,'binPath=',$command,'start=','delayed-auto','obj=','NT AUTHORITY\LocalService','DisplayName=','SmartFashionInventory Pro API')
        }
        ScCommand @('failure',$name,'reset=','86400','actions=','restart/5000/restart/15000/restart/60000')
        'Hizmet yapılandırıldı. Start ile başlatıp sağlık durumunu denetleyin.'
    }
}
