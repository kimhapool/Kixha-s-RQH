$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$p=Start-Process -FilePath (Resolve-Path '../outputs/Sidewire.exe').Path -WindowStyle Hidden -ArgumentList '--extract-only' -PassThru -Wait
if ($p.ExitCode) {throw 'Extraction failed'}
$sha=(Get-FileHash '../outputs/Sidewire.html').Hash
$folder=Join-Path $env:LOCALAPPDATA "Sidewire/$($sha.Substring(0,16))"
if ((Get-FileHash (Join-Path $folder 'web/Sidewire.html')).Hash -ne $sha) {throw 'Embedded content mismatch'}
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /out:NativeCheck.exe /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /win32manifest:Sidewire.manifest NativeCheck.cs
if($LASTEXITCODE){throw 'NativeCheck compilation failed'}
& .\NativeCheck.exe $folder
if($LASTEXITCODE){throw 'NativeCheck failed'}
