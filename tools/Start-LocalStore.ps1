#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$ApiDirectory = (Join-Path (Split-Path $PSScriptRoot -Parent) 'SmartFashionInventory.Api/bin/Debug/net10.0'),
    [string]$ApiProjectDirectory = (Join-Path (Split-Path $PSScriptRoot -Parent) 'SmartFashionInventory.Api'),
    [string]$ClientExecutable,
    [switch]$Interactive
)

$ErrorActionPreference = 'Stop'
$address = 'https://localhost:7147'
$mutex = [Threading.Mutex]::new($false, 'Local\SmartFashionInventory.AcademicLaunch')
$locked = $false

function Wait-Ready([int]$seconds) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do {
        try {
            $health = Invoke-RestMethod "$address/health/ready" -TimeoutSec 2
            $store = Invoke-RestMethod "$address/api/v1/store/status" -TimeoutSec 2
            if ($health.status -eq 'healthy' -and $store.state -in 'ready','setup-required','recovery-required') { return $true }
        } catch { }
        Start-Sleep -Milliseconds 350
    } while ($clock.Elapsed.TotalSeconds -lt $seconds)
    return $false
}

try {
    try { $locked = $mutex.WaitOne([TimeSpan]::FromSeconds(30)) }
    catch [Threading.AbandonedMutexException] { $locked = $true }
    if (!$locked) { throw 'Mağaza başlatılıyor. Biraz bekleyip tekrar deneyin.' }

    $api = Join-Path (Resolve-Path -LiteralPath $ApiDirectory).Path 'SmartFashionInventory.Api.exe'
    $project = (Resolve-Path -LiteralPath $ApiProjectDirectory).Path
    if (!(Test-Path -LiteralPath $api -PathType Leaf)) { throw 'API derleme dosyası bulunamadı.' }
    if ($ClientExecutable) {
        $ClientExecutable = (Resolve-Path -LiteralPath $ClientExecutable).Path
        if ([IO.Path]::GetFileName($ClientExecutable) -ne 'SmartFashionInventory.exe') {
            throw 'Masaüstü uygulama dosyası geçersiz.'
        }
    }

    $listeners = @(Get-NetTCPConnection -LocalPort 7147 -State Listen -ErrorAction SilentlyContinue)
    if ($listeners.Count) {
        foreach ($listener in $listeners) {
            $process = Get-Process -Id $listener.OwningProcess -ErrorAction SilentlyContinue
            if ($process.ProcessName -ne 'SmartFashionInventory.Api' -or $listener.LocalAddress -notin '127.0.0.1','::1') {
                throw '7147 bağlantı noktası başka bir hizmet tarafından kullanılıyor.'
            }
        }
        if (!(Wait-Ready 8)) { throw 'Mağaza sunucusu hazır değil. Bağlantı ayarını kontrol edin.' }
    }
    else {
        $container = 'sfi-v3-dev'
        $identity = docker inspect $container --format '{{range .Mounts}}{{.Name}}{{end}} {{(index (index .HostConfig.PortBindings "5432/tcp") 0).HostIp}}:{{(index (index .HostConfig.PortBindings "5432/tcp") 0).HostPort}}' 2>$null
        if ($LASTEXITCODE -ne 0 -or $identity.Trim() -ne 'sfi-v3-dev-data 127.0.0.1:15432') {
            throw 'Docker Desktop ve mevcut yerel PostgreSQL konteynerini kontrol edin.'
        }
        if ((docker inspect $container --format '{{.State.Status}}') -ne 'running') {
            docker start $container 2>$null | Out-Null
            if ($LASTEXITCODE -ne 0) { throw 'Yerel PostgreSQL başlatılamadı.' }
        }

        $local = Join-Path $env:LOCALAPPDATA 'SmartFashionInventory/academic-launch'
        [void][IO.Directory]::CreateDirectory($local)
        $tag = [Guid]::NewGuid().ToString('N').Substring(0,10)
        $serverEnvironment = @{
            ASPNETCORE_ENVIRONMENT = 'Development'
            DOTNET_ENVIRONMENT = 'Development'
            Kestrel__Endpoints__Https__Url = $address
        }
        $previousEnvironment = @{}
        try {
            foreach ($name in $serverEnvironment.Keys) {
                $previousEnvironment[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
                [Environment]::SetEnvironmentVariable($name, $serverEnvironment[$name], 'Process')
            }
            $process = Start-Process -FilePath $api -ArgumentList '--AcademicLocalOnly=true' -WorkingDirectory $project `
                -WindowStyle Hidden -PassThru `
                -RedirectStandardOutput (Join-Path $local "api-$tag.out") -RedirectStandardError (Join-Path $local "api-$tag.err")
        }
        finally {
            foreach ($name in $previousEnvironment.Keys) {
                [Environment]::SetEnvironmentVariable($name, $previousEnvironment[$name], 'Process')
            }
        }
        try {
            if (!(Wait-Ready 25)) { throw 'Mağaza sunucusu güvenli bağlantıda hazır duruma gelemedi.' }
        }
        catch {
            if (!$process.HasExited) { $process.Kill(); $process.WaitForExit() }
            throw
        }
        finally { $process.Dispose() }
    }

    if ($ClientExecutable) {
        Start-Process -FilePath $ClientExecutable -WorkingDirectory (Split-Path $ClientExecutable -Parent)
    }
    'Mağaza sunucusu hazır.'
}
catch {
    $message = 'Mağaza başlatılamadı. ' + $_.Exception.Message
    if ($Interactive) {
        Add-Type -AssemblyName System.Windows.Forms
        [void][Windows.Forms.MessageBox]::Show($message, 'SmartFashionInventory Pro', 'OK', 'Warning')
    }
    else { Write-Error $message -ErrorAction Continue }
    exit 1
}
finally {
    if ($locked) { $mutex.ReleaseMutex() }
    $mutex.Dispose()
}
