param([switch]$Online,[switch]$SimulateOlder)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$v=(Get-Item ../outputs/Sidewire.exe).VersionInfo.FileVersion
if($SimulateOlder){$v='1.2.99.0'}
('[assembly:System.Reflection.AssemblyVersion("'+$v+'")]')|Set-Content -Encoding ascii ProbeVersion.cs
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /r:System.Web.Extensions.dll /resource:UpdatePublic.xml,UpdatePublic.xml /out:UpdateCheck.exe Updater.cs ProbeVersion.cs UpdateCheck.cs
if($LASTEXITCODE){throw 'compile'}
if($Online){& .\UpdateCheck.exe --online}else{& .\UpdateCheck.exe}
if($LASTEXITCODE){throw 'feed check failed'}
