param([switch]$PublishFeed,[switch]$Fixture,[string]$FixtureVersion='1.6.0',[string]$FixtureExe)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$env:DOTNET_ROLL_FORWARD='Major'
$wix=Join-Path $PSScriptRoot '.tools/wix.exe'
if($env:SIDEWIRE_WIX){$wix=$env:SIDEWIRE_WIX}
if(!(Test-Path -LiteralPath $wix)){
    dotnet tool install wix --tool-path .tools --version 5.0.2 --source https://api.nuget.org/v3/index.json
    if($LASTEXITCODE){throw 'WiX install failed'}
}
$exe=if($Fixture -and $FixtureExe){(Resolve-Path -LiteralPath $FixtureExe).Path}else{(Resolve-Path '../outputs/Sidewire.exe').Path}
$v=[version](Get-Item $exe).VersionInfo.FileVersion
$version=$v.ToString(3)
$app='Sidewire'
$upgrade='DB14EAEB-1F26-41A8-86D7-2535218F6EAD'
$component='8248B55F-A32C-43DF-AA3F-77E5533B7233'
$menu='BA63E692-A0FC-464C-B06A-C178BA5EE407'
$out="../outputs/Sidewire-$version.msi"
if($Fixture){
    if ($PublishFeed){throw 'Only sign a production package'}
    $app='SidewireInstallerQA'
    $upgrade='A587E485-6953-4C30-8E7F-006D1D167931'
    $component='CEE12B0B-859F-41D6-8C60-814CA32B60A3'
    $menu='BE011A5C-FF50-444E-AC74-73DA2E40B186'
    $version=$FixtureVersion
    $out="Fixture-$version.msi"
}
$product=if($Fixture){$app}else{'Sunken NAS'}
& $wix build Sidewire.wxs -d "Product=$product"  -arch x86 -d "App=$app" -d "Version=$version" -d "UpgradeCode=$upgrade" -d "Component=$component" -d "Menu=$menu" -d "Exe=$exe" -pdbtype none -out $out
if($LASTEXITCODE){throw 'MSI build failed'}
if($PublishFeed){
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /r:System.Web.Extensions.dll SignFeed.cs
    if($LASTEXITCODE){throw 'Signer compile failed'}
    & .\SignFeed.exe $version $out update.json
    if($LASTEXITCODE){throw 'Signing failed'}
    & .\SignFeed.exe $version $exe portable.json portable
    if($LASTEXITCODE){throw 'Portable signing failed'}
}
Get-FileHash $out | Format-List Hash,Path

