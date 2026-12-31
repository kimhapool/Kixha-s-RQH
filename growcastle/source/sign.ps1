param([Parameter(Mandatory=$true)][string]$BuildTools)
$ErrorActionPreference='Stop'
$gcTools=$BuildTools
$env:GC_SIGN_PASSWORD=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'private\signing-password.txt'))
try {
    & "$gcTools\zipalign.exe" -f -p 4 "$PSScriptRoot\unsigned.apk" "$PSScriptRoot\aligned.apk"
    if($LASTEXITCODE){throw 'Alignment failed'}
    & java -jar "$gcTools\lib\apksigner.jar" sign --ks "$PSScriptRoot\private\growcastle-offline.jks" --ks-key-alias growcastle-offline --ks-pass env:GC_SIGN_PASSWORD --key-pass env:GC_SIGN_PASSWORD --v4-signing-enabled false --out "$PSScriptRoot\GrowCastle-1.51.12-Offline-v0.2.0.apk" "$PSScriptRoot\aligned.apk"
    if($LASTEXITCODE){throw 'Signing failed'}
    & java -jar "$gcTools\lib\apksigner.jar" verify --verbose "$PSScriptRoot\GrowCastle-1.51.12-Offline-v0.2.0.apk"
    if($LASTEXITCODE){throw 'Signature verification failed'}
} finally {Remove-Item Env:\GC_SIGN_PASSWORD -ErrorAction SilentlyContinue}
