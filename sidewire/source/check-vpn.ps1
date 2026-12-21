param([switch]$ReadLocalList)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$sdk="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs=@("/reference:$sdk\WPF\UIAutomationClient.dll","/reference:$sdk\WPF\UIAutomationTypes.dll","/reference:$sdk\WPF\WindowsBase.dll")
& "$sdk\csc.exe" /nologo /codepage:65001 @refs /reference:System.Web.Extensions.dll VpnCheck.cs Roster.cs Radmin.cs
if ($LASTEXITCODE) {throw 'Cannot compile VPN tests'}
& .\VpnCheck.exe
if ($LASTEXITCODE) {throw 'VPN test failed'}
if ($ReadLocalList) {
    & "$sdk\csc.exe" /nologo /codepage:65001 @refs RosterCheck.cs Roster.cs
    if ($LASTEXITCODE) {throw 'Cannot compile roster test'}
    & .\RosterCheck.exe
    if ($LASTEXITCODE) {throw 'Roster test failed'}
}
