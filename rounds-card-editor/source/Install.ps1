param([string]$Game)
$ErrorActionPreference = 'Stop'
$payload = Join-Path $PSScriptRoot 'BepInEx\plugins\Kixha.CardEditor.dll'
if (!(Test-Path -LiteralPath $payload)) { throw 'Extract the complete release ZIP first.' }
if (!$Game) {
    $steam = (Get-ItemProperty -Path HKCU:\Software\Valve\Steam -ErrorAction SilentlyContinue).SteamPath
    $paths = @($steam, "${env:ProgramFiles(x86)}\Steam")
    if ($steam -and (Test-Path "$steam\steamapps\libraryfolders.vdf")) {
        foreach ($line in Get-Content "$steam\steamapps\libraryfolders.vdf") {
            if ($line -match '"path"\s+"([^"]+)"') { $paths += $Matches[1].Replace('\\','\') }
        }
    }
    foreach ($folder in $paths) {
        if ($folder -and (Test-Path -LiteralPath "$folder\steamapps\common\ROUNDS\Rounds.exe")) {
            $Game = "$folder\steamapps\common\ROUNDS"
            break
        }
    }
}
if (!$Game) { $Game = (Read-Host 'ROUNDS folder').Trim('"') }
if (!(Test-Path -LiteralPath "$Game\Rounds.exe") -or !(Test-Path -LiteralPath "$Game\Rounds_Data\Managed\Assembly-CSharp.dll")) { throw 'ROUNDS installation not found.' }
if (Test-Path -LiteralPath "$Game\ROUNDS_Data\Managed\UnityEngine.InputLegacyModule.dll") { throw 'Select old-rounds-for-mods in Steam > ROUNDS > Properties > Betas before installing.' }
if (Get-Process -Name Rounds -ErrorAction SilentlyContinue) { throw 'Close ROUNDS before installing.' }
$core = "$Game\BepInEx\core\BepInEx.dll"
if (!(Test-Path -LiteralPath $core)) {
    if ((Test-Path -LiteralPath "$Game\winhttp.dll") -or (Test-Path -LiteralPath "$Game\doorstop_config.ini") -or (Test-Path -LiteralPath "$Game\BepInEx")) { throw 'An existing mod loader was found. Install BepInEx 5 manually.' }
    $cache = Join-Path ([IO.Path]::GetTempPath()) ("KixhaRounds-" + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $cache | Out-Null
    $archive = Join-Path $cache 'BepInEx.zip'
    Write-Host 'Downloading BepInExPack_ROUNDS 5.4.1901 from Thunderstore...'
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -UseBasicParsing 'https://thunderstore.io/package/download/BepInEx/BepInExPack_ROUNDS/5.4.1901/' -OutFile $archive
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $archive).Hash -ne '789C9CB21801EDD7CECB3768F8563216397BFF175661FE80F6696CCF584EDA7D') { throw 'Unexpected BepInEx package hash.' }
    Expand-Archive -LiteralPath $archive -DestinationPath $cache
    $items = Get-ChildItem -LiteralPath "$cache\BepInExPack_ROUNDS"
    foreach ($item in $items) {
        if (Test-Path -LiteralPath (Join-Path $Game $item.Name)) { throw "File conflict: $($item.Name)" }
    }
    foreach ($item in $items) { Copy-Item -LiteralPath $item.FullName -Destination $Game -Recurse }
}
if ([Reflection.AssemblyName]::GetAssemblyName($core).Version.Major -ne 5) { throw 'BepInEx 5 is required.' }
$plugins = Join-Path $Game 'BepInEx\plugins'
New-Item -Path $plugins -ItemType Directory -Force | Out-Null
$target = Join-Path $plugins 'Kixha.CardEditor.dll'
if (Test-Path -LiteralPath $target) {
    if ((Get-FileHash -LiteralPath $target).Hash -eq (Get-FileHash -LiteralPath $payload).Hash) { Write-Host 'Already installed.'; return }
    Copy-Item -LiteralPath $target -Destination ($target + '.' + (Get-Date -Format yyyyMMddHHmmss) + '.bak')
}
Copy-Item -LiteralPath $payload -Destination $target -Force
if ((Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath $payload).Hash) { throw 'Copy failed.' }
Write-Host "Card Editor installed in $Game"
