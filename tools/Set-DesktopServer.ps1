#Requires -Version 7.0
#Requires -RunAsAdministrator
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Address)

$ErrorActionPreference = 'Stop'
$server = $null
if (![uri]::TryCreate($Address.Trim(), [UriKind]::Absolute, [ref]$server) -or
    $server.Scheme -ne 'https' -or !$server.Host -or $server.UserInfo -or $server.Query -or
    $server.Fragment -or $server.AbsolutePath -ne '/') {
    throw 'Geçerli bir HTTPS mağaza adresi girin.'
}

$machine = [Microsoft.Win32.RegistryKey]::OpenBaseKey('LocalMachine', 'Registry64')
try {
    $key = $machine.CreateSubKey('SOFTWARE\SmartFashionInventory\Desktop')
    try { $key.SetValue('ApiBaseUrl', $server.AbsoluteUri, 'String') } finally { $key.Dispose() }
}
finally { $machine.Dispose() }

'Mağaza adresi bu bilgisayar için kaydedildi.'
