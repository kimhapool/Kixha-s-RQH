param([string]$Python = 'py')

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$source = Join-Path $root 'source'
if (Test-Path -LiteralPath (Join-Path $root 'app.py')) {
    $source = $root
    if ((Split-Path -Leaf $root) -eq 'source') {
        $root = Split-Path -Parent $root
    }
}
$runtimeTools = Join-Path $root '_internal\tools'
if (-not (Test-Path -LiteralPath $runtimeTools)) {
    $runtimeTools = Join-Path $root 'tools'
}
$venv = Join-Path $root '.build-venv'
& $Python -3.12 -m venv $venv
$pythonExe = Join-Path $venv 'Scripts\python.exe'
& $pythonExe -m pip install --upgrade pip
& $pythonExe -m pip install -e (Join-Path $source 'tbcml') 'PySide6==6.12.1' 'PyInstaller==6.22.3'
& $pythonExe -m PyInstaller --noconfirm --clean --windowed --onedir `
    --name BattleCatsUnitStudio --icon (Join-Path $source 'icon.ico') `
    --add-data "${runtimeTools};tools" --add-data "$(Join-Path $source 'assets');assets" --paths $source `
    (Join-Path $source 'app.py') --distpath (Join-Path $root 'rebuild')
