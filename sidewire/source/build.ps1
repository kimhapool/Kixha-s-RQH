$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$outputDir = Join-Path $PSScriptRoot '../outputs'
New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
if (-not (Test-Path -LiteralPath 'node_modules/esbuild')) {
    npm.cmd ci --no-audit --no-fund --ignore-scripts
    if ($LASTEXITCODE) {throw 'npm ci failed'}
}
$version='1.0.4402.50'
$hash='CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B'
if (-not (Test-Path -LiteralPath 'webview2.zip')) {
    Invoke-WebRequest -UseBasicParsing -Uri "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" -OutFile webview2.zip
}
if ((Get-FileHash webview2.zip).Hash -ne $hash) {throw 'Unexpected WebView2 SDK checksum'}
if (-not (Test-Path -LiteralPath 'sdk/lib/net462/Microsoft.Web.WebView2.Core.dll')) {
    Expand-Archive -LiteralPath webview2.zip -DestinationPath sdk
}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'}
& $compiler /nologo /target:exe /out:Icon.exe /reference:System.Drawing.dll Icon.cs
if ($LASTEXITCODE) {throw 'Icon build failed'}
& .\Icon.exe
if ($LASTEXITCODE) {throw 'Icon generation failed'}
node build.mjs
if ($LASTEXITCODE) {throw 'Web bundle failed'}
$wpf=Join-Path (Split-Path $compiler -Parent) 'WPF'
$refs=@("/reference:$wpf\UIAutomationClient.dll","/reference:$wpf\UIAutomationTypes.dll","/reference:$wpf\WindowsBase.dll","/reference:System.Web.Extensions.dll")
& $compiler /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /win32icon:sidewire.ico /win32manifest:Sidewire.manifest /out:..\outputs\Sidewire.exe /resource:..\outputs\Sidewire.html,Sidewire.html /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:sdk\lib\net462\Microsoft.Web.WebView2.Core.dll /reference:sdk\lib\net462\Microsoft.Web.WebView2.WinForms.dll /resource:sdk\lib\net462\Microsoft.Web.WebView2.Core.dll,Microsoft.Web.WebView2.Core.dll /resource:sdk\lib\net462\Microsoft.Web.WebView2.WinForms.dll,Microsoft.Web.WebView2.WinForms.dll /resource:sdk\runtimes\win-x64\native\WebView2Loader.dll,x64.dll /resource:sdk\runtimes\win-x86\native\WebView2Loader.dll,x86.dll /resource:sdk\LICENSE.txt,LICENSE.txt /resource:sdk\NOTICE.txt,NOTICE.txt /resource:UpdatePublic.xml,UpdatePublic.xml @refs Updater.cs Launcher.cs Desktop.cs Radmin.cs Roster.cs
if ($LASTEXITCODE) {throw 'Launcher build failed'}
