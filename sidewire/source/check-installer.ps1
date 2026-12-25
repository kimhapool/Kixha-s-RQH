$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$dir=Join-Path $env:LOCALAPPDATA 'Programs\SidewireInstallerQA'
$link=Join-Path ([Environment]::GetFolderPath('Programs')) 'SidewireInstallerQA.lnk'
$flag=Join-Path ([IO.Path]::GetTempPath()) ("SidewireInstallerQA-"+[Diagnostics.Process]::GetCurrentProcess().SessionId+".txt")
if((Test-Path $dir) -or (Test-Path $link) -or (Test-Path $flag) -or (Test-Path (Join-Path ([Environment]::GetFolderPath('Startup')) 'SidewireInstallerQA.lnk'))){throw 'QA path already exists'}
$cc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $cc /nologo /target:winexe /out:OldProbe.exe InstallerProbe.cs
& $cc /nologo /target:winexe /define:NEXT /out:NewProbe.exe InstallerProbe.cs
& .\installer.ps1 -Fixture -FixtureExe OldProbe.exe
& .\installer.ps1 -Fixture -FixtureExe NewProbe.exe -FixtureVersion 1.4.0
function Invoke-TestMsi($ver,$operation,$log,$extra=''){
    $file=Join-Path $PSScriptRoot "Fixture-$ver.msi"
    $arguments='/{0} "{1}" /qn /norestart {2} /L*v "{3}\{4}.log"' -f $operation,$file,$extra,$PSScriptRoot,$log
    $p=Start-Process -FilePath "$env:WINDIR\System32\msiexec.exe" -WindowStyle Hidden -ArgumentList $arguments -Wait -PassThru
    Write-Output "$operation $ver $($p.ExitCode)"
    if($p.ExitCode -ne 0){throw "$log failed $($p.ExitCode)"}
}
$installed=$null
try{
    Invoke-TestMsi '1.3.0' 'i' 'qa-old'
    $installed='1.3.0'
    if(!(Test-Path $link) -or (Get-FileHash "$dir\Sidewire.exe").Hash -ne (Get-FileHash OldProbe.exe).Hash){throw 'old file/shortcut mismatch'}
    Invoke-TestMsi '1.4.0' 'i' 'qa-new' 'SIDEWIRERESTART=2'
    $installed='1.4.0'
    if(!(Test-Path $link) -or (Get-FileHash "$dir\Sidewire.exe").Hash -ne (Get-FileHash NewProbe.exe).Hash){throw 'upgrade file/shortcut mismatch'}
    for($i=0;$i -lt 30 -and !(Test-Path $flag);$i++){Start-Sleep -Milliseconds 100}
    if((Get-Content $flag -Raw) -ne '--updated --background'){throw 'restart failed'}
    Write-Output 'PASS upgrade and tray restart'
}finally{
    if($installed){Invoke-TestMsi $installed 'x' 'qa-remove'}
    if(Test-Path -LiteralPath $flag){Remove-Item -LiteralPath $flag}
}
if((Test-Path $link) -or (Test-Path "$dir\Sidewire.exe")){throw 'cleanup failed'}
Write-Output 'PASS uninstall'
