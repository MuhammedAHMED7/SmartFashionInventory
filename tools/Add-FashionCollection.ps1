#Requires -Version 7.4
# One-time local academic extension. Default target is the isolated rehearsal database.
[CmdletBinding()]
param([switch]$Apply)
$ErrorActionPreference = 'Stop'
$OutputEncoding = [Text.UTF8Encoding]::new($false)
$container = 'sfi-v3-dev'
$clone = 'sfi_v3_test_fashion_4176'
$db = if ($Apply) { 'sfi_v3_dev_local' } else { $clone }
if ((docker --context desktop-linux inspect $container --format '{{range .Mounts}}{{.Name}}{{end}}') -ne 'sfi-v3-dev-data') { throw 'Unexpected volume' }

function Invoke-FashionSql([string]$Target, [string]$Sql) {
    $result = $Sql | docker --context desktop-linux exec -i $container psql -XqAt -v ON_ERROR_STOP=1 -v VERBOSITY=terse -U postgres -d $Target
    if ($LASTEXITCODE) { throw 'Collection query failed.' }
    $result
}

function Invoke-DumpStream([string]$Mode, [byte[]]$Data) {
    $start = [Diagnostics.ProcessStartInfo]::new('docker')
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardInput = $Mode -eq 'Verify'
    $start.Arguments = if ($Mode -eq 'Save') { "--context desktop-linux exec $container pg_dump -U postgres -Fc -d $db" }
        else { "--context desktop-linux exec -i $container pg_restore --file=/dev/null" }
    $process = [Diagnostics.Process]::Start($start)
    $memory = [IO.MemoryStream]::new()
    try {
        if ($Mode -eq 'Save') { $process.StandardOutput.BaseStream.CopyTo($memory) }
        else {
            $process.StandardInput.BaseStream.Write($Data)
            $process.StandardInput.Close()
        }
        $process.WaitForExit()
        if ($process.ExitCode) { throw 'Backup stream failed' }
        if ($Mode -eq 'Save') { return ,$memory.ToArray() }
    } finally { $process.Dispose(); $memory.Dispose() }
}

$marker = @'
SELECT count(*) FROM sfi_v3."AuditLogs" WHERE "Action"='fashion-collection-v2';
'@
if ((Invoke-FashionSql $db $marker) -eq '1') { 'Collection already imported.'; return }
if ($Apply) {
    if ((Invoke-FashionSql $clone $marker) -ne '1') { throw 'Rehearsal required.' }
    # No unprotected dump is written to the filesystem.
    $directory = Join-Path $env:LOCALAPPDATA 'SmartFashionInventory/refinement/fashion-acceptance'
    $null = New-Item -ItemType Directory -Path $directory -Force
    $path = Join-Path $directory ("collection-" + [guid]::NewGuid().ToString('N') + '.dpapi')
    $bytes = Invoke-DumpStream -Mode Save
    if ($bytes.Length -lt 1000) { throw 'Backup failed' }
    $scope = [Security.Cryptography.DataProtectionScope]::CurrentUser
    [IO.File]::WriteAllBytes($path,[Security.Cryptography.ProtectedData]::Protect($bytes,$null,$scope))
    $restored = [Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($path),$null,$scope)
    if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)) -ne
        [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($restored))) { throw 'Backup mismatch' }
    Invoke-DumpStream -Mode Verify -Data $restored
    'DPAPI backup verified.'
}

Add-Type -AssemblyName System.Drawing
$tr = [Globalization.CultureInfo]::GetCultureInfo('tr-TR')
$colors = 'Bej','Lacivert','Bordo','Siyah','Bej','Siyah','Bordo','Lacivert','Bej','Siyah','Bordo','Lacivert'
$prices = 799,899,399,599,849,749,499,649,689,999,449,499
$rows = foreach ($dept in 'E','K','C') {
    $label = @{ E='Erkek'; K='Kadın'; C='Çocuk' }[$dept]
    $types = 'Bol Pantolon','Kot Pantolon','Şort','Eşofman Altı','Kargo Pantolon','Etek','Sweatshirt','Kapüşonlu Sweatshirt','Hırka','Yelek','Polo Yaka Tişört','Elbise'
    if ($dept -eq 'E') { $types[5]='Chino Pantolon'; $colors[5]='Lacivert'; $types[11]='Atlet'; $colors[11]='Siyah' }
    else { $colors[5]='Siyah'; $colors[11]='Lacivert' }
    if ($dept -eq 'K') { $types[10]='Bluz' }
    $sheet = [Drawing.Bitmap]::new((Join-Path $PSScriptRoot "collection/$dept.png"))
    try {
        $w = [int]($sheet.Width / 4)
        $h = [int]($sheet.Height / 3)
        for ($i=0; $i -lt 12; $i++) {
            $rect = [Drawing.Rectangle]::new(($i%4)*$w,[math]::Floor($i/4)*$h,$w,$h)
            $photo = $sheet.Clone($rect,[Drawing.Imaging.PixelFormat]::Format24bppRgb)
            $buffer = [IO.MemoryStream]::new()
            try {
                $photo.Save($buffer,[Drawing.Imaging.ImageFormat]::Png)
                if ($buffer.Length -gt 1MB) { throw 'PNG size' }
                $name = "$label $($colors[$i]) $($types[$i])"
                $style = 'AKD2-{0}-{1:00}' -f $dept,($i+1)
                ($style,$dept,$label,$name,$name.ToUpper($tr),$types[$i],$colors[$i],$prices[$i],[Convert]::ToBase64String($buffer.ToArray())) -join [char]9
            } finally { $photo.Dispose(); $buffer.Dispose() }
        }
    } finally { $sheet.Dispose() }
}
if ($rows.Count -ne 36) { throw 'Invalid collection' }
$template = Get-Content (Join-Path $PSScriptRoot 'collection/insert.psql') -Raw -Encoding utf8
Invoke-FashionSql $db ($template.Replace('{rows}',($rows -join [char]10)))
'Collection committed.'
