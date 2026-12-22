param([switch]$Installer)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (-not $env:LIBCLANG_PATH -and (Test-Path 'C:\Program Files\LLVM\bin\libclang.dll')) {
        $env:LIBCLANG_PATH = 'C:\Program Files\LLVM\bin'
    }
    $env:CARGO_PROFILE_RELEASE_LTO='false'
    $env:CARGO_PROFILE_RELEASE_CODEGEN_UNITS='32'
    $env:CARGO_PROFILE_RELEASE_OPT_LEVEL='2'
    $env:CARGO_PROFILE_RELEASE_INCREMENTAL='true'
    cargo build --release --locked
    if ($LASTEXITCODE) { throw 'Rust compilation failed' }
    $dist = (New-Item -ItemType Directory -Force target\coda-dist).FullName
    $stage = (New-Item -ItemType Directory -Force "target\coda-stage-$([guid]::NewGuid())").FullName
    Copy-Item target\release\ytm-rs.exe "$stage\CODA.exe"
    Copy-Item LICENSE,PRIVACY.md,CODA.md -Destination $stage
    Set-Content -Encoding ascii "$stage\portable.txt" 'CODA stores this profile in the data directory beside CODA.exe.'
    Compress-Archive -Path "$stage\*" -DestinationPath "$dist\CODA-Windows.zip" -Force
    if ($Installer) {
        $iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe","C:\Program Files (x86)\Inno Setup 6\ISCC.exe") |
            Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
        if (-not $iscc) { $iscc = (Get-Command ISCC.exe).Source }
        & $iscc /Q "/O$dist" /FCODA-Setup-x64 installer\CODA.iss
        if ($LASTEXITCODE) { throw 'Installer compilation failed' }
    }
    Get-ChildItem -File $dist | Get-FileHash -Algorithm SHA256
} finally {
    Pop-Location
}
