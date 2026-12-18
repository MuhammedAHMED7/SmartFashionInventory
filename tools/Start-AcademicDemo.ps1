#Requires -Version 7.0
[CmdletBinding()]
param([string]$Dotnet = 'dotnet', [int]$HttpsPort = 7247, [switch]$UseFreeGemini)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$store = Join-Path $env:LOCALAPPDATA 'SmartFashionInventory/academic-demo'
$tag = (Get-Content -Raw -LiteralPath (Join-Path $store 'latest.local')).Trim()
if ($tag -notmatch '^[a-f0-9]{10}$') { throw 'Invalid academic fixture label.' }
$state = Get-Content -Raw -LiteralPath (Join-Path $store "$tag.dpapi.json") | ConvertFrom-Json
if (-not $state.verified -or $state.container -ne "sfi-v3-academic-$tag" -or $state.database -ne "sfi_v3_test_academic_$tag") {
    throw 'A verified academic fixture is required.'
}
$identity = docker inspect $state.container --format '{{index .Config.Labels "sfi.academic.demo"}} {{range .Mounts}}{{.Name}} {{end}}'
if ($LASTEXITCODE -ne 0 -or $identity.Trim() -ne "$tag $($state.container)-data") { throw 'Refusing to start an unrelated PostgreSQL container.' }
docker start $state.container | Out-Null
if ($LASTEXITCODE -ne 0 -or (docker port $state.container 5432/tcp) -ne "127.0.0.1:$($state.port)") {
    throw 'Academic PostgreSQL could not bind to its verified loopback port.'
}
if ($HttpsPort -lt 1024 -or $HttpsPort -gt 65535 -or (Get-NetTCPConnection -State Listen -LocalPort $HttpsPort -ErrorAction SilentlyContinue)) {
    throw 'Choose an available HTTPS port.'
}

$api = Join-Path $root 'SmartFashionInventory.Api/bin/Debug/net10.0/SmartFashionInventory.Api.dll'
$client = Join-Path $root 'SmartFashionInventory/bin/Debug/net10.0-windows/SmartFashionInventory.dll'
if (-not (Test-Path -LiteralPath $api) -or -not (Test-Path -LiteralPath $client)) { throw 'Build locally before starting the demo.' }
$password = [Net.NetworkCredential]::new('', (ConvertTo-SecureString $state.runtime)).Password
$address = "https://localhost:$HttpsPort"
$apiStart = [Diagnostics.ProcessStartInfo]::new($Dotnet)
$apiStart.UseShellExecute = $false
$apiStart.WorkingDirectory = Split-Path $api -Parent
$apiStart.ArgumentList.Add($api)
$apiStart.Environment['DOTNET_ENVIRONMENT'] = 'Development'
$apiStart.Environment['ASPNETCORE_ENVIRONMENT'] = 'Development'
if ($UseFreeGemini) {
    $apiStart.Environment['Gemini__EnableRetailProvider'] = 'true'
}
else {
    $apiStart.Environment['Gemini__ApiKey'] = ''
    $apiStart.Environment['Gemini__EnableRetailProvider'] = 'false'
}
$apiStart.Environment['Kestrel__Endpoints__Https__Url'] = $address
$apiStart.Environment['ConnectionStrings__InventoryV3'] = "Host=127.0.0.1;Port=$($state.port);Database=$($state.database);Username=sfi_v3_runtime;SSL Mode=Disable;Password=$password"
$apiProc = [Diagnostics.Process]::Start($apiStart)
try {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $ready = $null
    do {
        try { $ready = Invoke-RestMethod "$address/health/ready" -TimeoutSec 2 } catch {}
        if ($ready.status -ne 'healthy') { Start-Sleep -Milliseconds 250 }
    } while ($ready.status -ne 'healthy' -and -not $apiProc.HasExited -and $clock.Elapsed.TotalSeconds -lt 20)
    if ($ready.status -ne 'healthy') { throw 'The academic API did not become ready over trusted HTTPS.' }

    $clientStart = [Diagnostics.ProcessStartInfo]::new($Dotnet)
    $clientStart.UseShellExecute = $false
    $clientStart.WorkingDirectory = Split-Path $client -Parent
    $clientStart.ArgumentList.Add($client)
    $clientStart.Environment['SFI_API_BASE_URL'] = $address
    $desktop = [Diagnostics.Process]::Start($clientStart)
    try { $desktop.WaitForExit() } finally { $desktop.Dispose() }
}
finally {
    if (-not $apiProc.HasExited) { $apiProc.Kill() }
    $apiProc.Dispose()
}
