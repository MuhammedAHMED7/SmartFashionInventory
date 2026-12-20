#Requires -Version 7.0
[CmdletBinding()]
param([string]$Dotnet = 'dotnet', [switch]$Showcase, [switch]$Fashion, [switch]$NoBuild)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$localRoot = Join-Path $env:LOCALAPPDATA 'SmartFashionInventory/academic-demo'
[void][IO.Directory]::CreateDirectory($localRoot)
if ($Fashion) { $Showcase = $true }
$pointer = Join-Path $localRoot $(if ($Fashion) { 'fashion.local' } elseif ($Showcase) { 'showcase.local' } else { 'latest.local' })
if ($Showcase -and (Test-Path -LiteralPath $pointer)) {
    $existing = (Get-Content -LiteralPath $pointer -Raw).Trim()
    if ($existing -notmatch '^[a-f0-9]{10}$') { throw 'Invalid showcase label.' }
    $known = Get-Content -Raw -LiteralPath (Join-Path $localRoot "$existing.dpapi.json") | ConvertFrom-Json
    if (!$known.verified -or $known.container -ne "sfi-v3-academic-$existing" -or
        (docker inspect $known.container --format '{{index .Config.Labels "sfi.academic.demo"}}') -ne $existing) {
        throw 'The existing showcase must be verified. It has not been replaced.'
    }
    'Akademik mağaza zaten hazır. Yeni kayıt oluşturulmadı.'
    return
}
$build = if ($Showcase) { 'Release' } else { 'Debug' }
$tag = [Guid]::NewGuid().ToString('N').Substring(0, 10)
$container = "sfi-v3-academic-$tag"
$database = "sfi_v3_test_academic_$tag"
$volume = "$container-data"
$record = Join-Path $localRoot "$tag.dpapi.json"
$log = Join-Path $localRoot "$tag-test.log"
$instance = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$instance.Start()
$dbPort = $instance.LocalEndpoint.Port
$instance.Stop()

function New-Password {
    [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(28))
}

function Protect([string]$Value) {
    ConvertFrom-SecureString (ConvertTo-SecureString $Value -AsPlainText -Force)
}

function Invoke-LocalSql([string]$Statement, [string]$Target) {
    $Statement | docker exec -i $container psql -X -q -v ON_ERROR_STOP=1 -U postgres -d $Target 2>&1 |
        ForEach-Object { "$_".Replace($ownerPassword, '[protected]').Replace($runtimePassword, '[protected]') }
    if ($LASTEXITCODE -ne 0) { throw 'Academic fixture SQL failed.' }
}

$ownerPassword = New-Password
$runtimePassword = New-Password
$staffPasswords = @(1..7 | ForEach-Object { New-Password })
$processKeys = @('POSTGRES_PASSWORD', 'ASPNETCORE_ENVIRONMENT', 'SFI_V3_ADMIN_CONNECTION',
    'SFI_ACADEMIC_DEMO_OWNER', 'SFI_ACADEMIC_DEMO_RUNTIME', 'SFI_SHOWCASE_DATABASE','SFI_FASHION_FIXTURE') + @(1..7 | ForEach-Object {"SFI_ACADEMIC_DEMO_PASSWORD_$_"})
$original = @{}
foreach ($key in $processKeys) { $original[$key] = [Environment]::GetEnvironmentVariable($key, 'Process') }

Push-Location $root
try {
    if (!$NoBuild) {
        & $Dotnet build SmartFashionInventory.slnx -c $build --no-restore --nologo 2>&1 |
            ForEach-Object {
                if ("$_" -match 'DX1000') {
                    if (-not $trialShown) { 'DevExpress DX1000 (evaluation).'; $trialShown = $true }
                }
                elseif ("$_" -notmatch 'License (ID|Source)') { "$_" }
            }
        if ($LASTEXITCODE -ne 0) { throw 'Build failed. Restore the solution, then retry.' }
    }
    $env:POSTGRES_PASSWORD = New-Password
    $dockerArgs = @('run','--detach','--pull','never','--name',$container,'--label',"sfi.academic.demo=$tag",
        '--publish',"127.0.0.1:${dbPort}:5432",'--mount',"type=volume,source=$volume,destination=/var/lib/postgresql/data",
        '--env','POSTGRES_PASSWORD','postgres:16')
    docker @dockerArgs | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'The separate PostgreSQL container could not be created.' }
    $env:POSTGRES_PASSWORD = $null
    for ($attempt = 0; $attempt -lt 40; $attempt++) {
        docker exec $container pg_isready -h 127.0.0.1 -U postgres -q
        if ($LASTEXITCODE -eq 0) { break }
        Start-Sleep -Milliseconds 500
    }
    $identity = docker inspect $container --format '{{index .Config.Labels "sfi.academic.demo"}} {{.State.Status}} {{range .Mounts}}{{.Name}} {{end}}'
    if ($LASTEXITCODE -ne 0 -or $identity.Trim() -ne "$tag running $volume") { throw 'Unexpected PostgreSQL target.' }
    if ((docker port $container 5432/tcp) -ne "127.0.0.1:$dbPort") { throw 'The fixture PostgreSQL port must be loopback-only.' }

    Invoke-LocalSql "CREATE ROLE sfi_v3_migrator NOINHERIT LOGIN PASSWORD '$ownerPassword'; CREATE ROLE sfi_v3_runtime NOINHERIT LOGIN PASSWORD '$runtimePassword';" postgres
    docker exec $container createdb -U postgres -O sfi_v3_migrator $database
    if ($LASTEXITCODE -ne 0) { throw 'Could not create the academic database.' }
    Invoke-LocalSql "REVOKE CONNECT,TEMPORARY ON DATABASE $database FROM PUBLIC; GRANT CONNECT ON DATABASE $database TO sfi_v3_runtime;" postgres
    $connection = "Host=127.0.0.1;Port=$dbPort;Database=$database;SSL Mode=Disable;Pooling=false;"
    $env:SFI_ACADEMIC_DEMO_OWNER = $connection + "Username=sfi_v3_migrator;Password=$ownerPassword"
    $env:SFI_ACADEMIC_DEMO_RUNTIME = $connection + "Username=sfi_v3_runtime;Password=$runtimePassword"
    $env:SFI_V3_ADMIN_CONNECTION = $env:SFI_ACADEMIC_DEMO_OWNER
    # Preserve access to this isolated fixture even if migration or verification fails.
    @{ tag = $tag; container = $container; database = $database; port = $dbPort
       owner = Protect $ownerPassword; runtime = Protect $runtimePassword; verified = $false
    } | ConvertTo-Json | Set-Content -LiteralPath $record -Encoding utf8
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $api = "SmartFashionInventory.Api/bin/$build/net10.0/SmartFashionInventory.Api.dll"
    $verbs = if ($Showcase) { 'migrate' } else { 'migrate', 'seed' }
    foreach ($verb in $verbs) {
        & $Dotnet $api db $verb
        if ($LASTEXITCODE -ne 0) { throw "The academic database could not complete $verb." }
    }
    $guide = Get-Content -Raw -LiteralPath 'docs/POSTGRESQL_SETUP.md'
    $grants = [regex]::Matches($guide, '(?ms)^~~~sql\r?\n(.*?)^~~~\s*$') | ForEach-Object { $_.Groups[1].Value }
    if (@($grants).Count -ne 6) { throw 'Review the current documented PostgreSQL grants before running this fixture.' }
    Invoke-LocalSql ("GRANT USAGE ON SCHEMA sfi_v3 TO sfi_v3_runtime;"+[Environment]::NewLine+($grants -join [Environment]::NewLine)) $database

    for ($index = 0; $index -lt 7; $index++) {
        [Environment]::SetEnvironmentVariable("SFI_ACADEMIC_DEMO_PASSWORD_$($index + 1)", $staffPasswords[$index], 'Process')
    }
    $staffNames = 'Demo.Yonetici','Demo.Yardimci','Demo.Reyon','Demo.Satici','Demo.Kasiyer','Demo.Depo','Demo.SatinAlma'
    $accounts = for ($index = 0; $index -lt $staffNames.Length; $index++) {
        @{ username = $staffNames[$index]; secret = Protect $staffPasswords[$index] }
    }
    @{ tag = $tag; container = $container; database = $database; port = $dbPort
       owner = Protect $ownerPassword; runtime = Protect $runtimePassword; staff = @($accounts)
       verified = $false } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $record -Encoding utf8

    if ($Showcase) { $env:SFI_SHOWCASE_DATABASE = $database }
    if ($Fashion) { $env:SFI_FASHION_FIXTURE = '1' }
    $filter = if ($Showcase) { 'FullyQualifiedName~PrepareUniversityStore' } else { 'Phase=12' }
    $proof = if ($Fashion) { 'Fashion verified: 36 styles' } elseif ($Showcase) { 'Showcase verified: 60 styles' } else { 'V3-T28: actual HTTPS, seven role dashboards' }
    & $Dotnet test SmartFashionInventory.Tests/SmartFashionInventory.Tests.csproj -c $build --no-build --no-restore --filter $filter --logger 'console;verbosity=detailed' 2>&1 |
        ForEach-Object {
            $line = "$_".Replace($ownerPassword, '[protected]').Replace($runtimePassword, '[protected]')
            foreach ($value in $staffPasswords) { $line = $line.Replace($value, '[protected]') }
            $line
        } | Set-Content -LiteralPath $log -Encoding utf8
    if ($LASTEXITCODE -ne 0) { throw "Academic demonstration did not pass. Inspect the private test log with fixture ID $tag." }
    if (-not (Select-String -LiteralPath $log -SimpleMatch $proof -Quiet)) {
        throw 'The academic acceptance case did not execute.'
    }
    $state = Get-Content -Raw -LiteralPath $record | ConvertFrom-Json
    $state.verified = $true
    $state | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $record -Encoding utf8
    Set-Content -LiteralPath $pointer -Value $tag
    'Academic fixture verified. Demo credentials are protected with Windows DPAPI.'
}
finally {
    Pop-Location
    foreach ($key in $processKeys) { [Environment]::SetEnvironmentVariable($key, $original[$key], 'Process') }
}
