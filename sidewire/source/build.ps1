param([switch]$Test,[switch]$Msi,[switch]$PublishFeed)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$env:CARGO_TARGET_DIR=[IO.Path]::GetFullPath("$PSScriptRoot\..\target")
New-Item -ItemType Directory -Force -Path ../outputs | Out-Null
& npm.cmd ci --no-audit --no-fund
if($LASTEXITCODE){throw 'npm ci failed'}
& node build.mjs
if($LASTEXITCODE){throw 'HTML failed'}
if($Test){
    & cargo test --locked --release
    if($LASTEXITCODE){throw 'Rust tests failed'}
    & cargo build --locked --release --features qa
    if($LASTEXITCODE){throw 'QA build failed'}
    foreach ($mode in 'vpn','rate','loss','sealonly','empty','noextra','mixed','thin'){
        & python -X utf8 tests/native.py $mode
        if($LASTEXITCODE){throw "Native test failed, $mode"}
    }
    & python -X utf8 tests/receipt.py
    if($LASTEXITCODE){throw 'Receipt tests failed'}
    & python -X utf8 tests/views.py
    if($LASTEXITCODE){throw 'UI tests failed'}
}
& cargo build --locked --release
if($LASTEXITCODE){throw 'Rust build failed'}
Copy-Item -LiteralPath "$env:CARGO_TARGET_DIR\release\sidewire.exe" -Destination ../outputs/Sidewire.exe
if($Msi -or $PublishFeed){& ./installer.ps1 -PublishFeed:$PublishFeed}
