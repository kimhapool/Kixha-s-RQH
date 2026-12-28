param([string]$Folder=(Join-Path $PSScriptRoot '..\dist'))
$ErrorActionPreference='Stop'
$info=Get-Content -LiteralPath (Join-Path $Folder 'update.json') -Raw | ConvertFrom-Json
$hash=(Get-FileHash -LiteralPath (Join-Path $Folder 'Pixmellow.msi') -Algorithm SHA256).Hash
if($info.sha256 -cne $hash){throw "Installer digest mismatch"}
$rsa=[Security.Cryptography.RSA]::Create()
$rsa.ImportFromPem((Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\src\ui\update.pem') -Raw))
function Test-ManifestSignature([string]$Version,[string]$Digest){
 $body=[Text.Encoding]::UTF8.GetBytes('Pixmellow'+[char]10+$Version+[char]10+$Digest)
 return $rsa.VerifyData($body,[Convert]::FromBase64String($info.signature),[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
}
try{
 if(!(Test-ManifestSignature $info.version $hash)){throw "Invalid signature"}
 if(Test-ManifestSignature ($info.version+'.1') $hash){throw "Modified version accepted"}
 if(Test-ManifestSignature $info.version ('0'*64)){throw "Modified hash accepted"}
 "PASS $($info.version) $hash (version and hash tampering rejected)"
}finally{$rsa.Dispose()}
