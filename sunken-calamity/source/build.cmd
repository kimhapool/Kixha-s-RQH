@echo off
setlocal
cd /d "%~dp0"
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /optimize+ /platform:x64 /reference:System.IO.Compression.dll /resource:SunkenCalamity.scpatch,SC22 /out:SunkenCalamity-Patch.exe Apply.cs
exit /b %errorlevel%
