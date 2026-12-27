param([string]$Version='1.0.0',[switch]$Test,[switch]$Sign)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
if ($Test) {
 dotnet run -c Release --project tests
 if($LASTEXITCODE){throw "Transfer tests failed"}
}
if (!(Test-Path tools\wix.exe)) {
 dotnet tool install wix --tool-path .\tools --version 4.0.6
 if($LASTEXITCODE){throw "WiX installation failed"}
}
dotnet publish src -c Release -p:PublishDir=..\stage\ "-p:Version=$Version" --nologo
if($LASTEXITCODE){throw "Publish failed"}
New-Item -ItemType Directory -Force dist | Out-Null
$rows=[System.Text.StringBuilder]::new()
$refs=[System.Text.StringBuilder]::new()
foreach($group in 'stage','stage\ko','licenses'){
 $label=switch($group){'stage'{'Main'} 'stage\ko'{'Korean'} 'licenses'{'Licenses'}}
 $id='Component'+$label
 $guid=switch($label){'Main'{'442E36AA-B065-4FFA-B66C-7E8749B52026'} 'Korean'{'15FF137B-A87B-4E4B-B4C6-C7131C220A72'} 'Licenses'{'AFCBDBF4-FC23-4787-8BCE-CBCEF7CBBAC4'}}
 $folder=switch($label){'Main'{'INSTALLFOLDER'} 'Korean'{'KOFOLDER'} 'Licenses'{'LICENSEFOLDER'}}
 [void]$refs.AppendLine("<ComponentRef Id=""$id""/>")
 [void]$rows.AppendLine("<Component Id=""$id"" Guid=""$guid"" Directory=""$folder"">")
 [void]$rows.AppendLine("<RegistryValue Root=""HKCU"" Key=""Software\Kixha\Copycat"" Name=""$label"" Type=""string"" Value=""[ProductVersion]"" KeyPath=""yes""/>")
 foreach($f in Get-ChildItem -LiteralPath $group -File | Where-Object Extension -NotIn '.pdb','.xml'){
  $name=[System.Security.SecurityElement]::Escape($f.Name)
  [void]$rows.AppendLine("<File Source=""$group\$name""/>")
 }
 [void]$rows.AppendLine("</Component>")
}
@"
<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs">
<Package Name="Copycat" Manufacturer="Kixha" Language="1033" Version="$Version" UpgradeCode="B75EB8A5-2340-466F-B990-4438FDFA8B95" Scope="perUser" InstallerVersion="500" Compressed="yes">
<MajorUpgrade DowngradeErrorMessage="A newer Copycat version is already installed." Schedule="afterInstallInitialize"/>
<MediaTemplate EmbedCab="yes" CompressionLevel="high"/>
<Icon Id="Copycat.ico" SourceFile="src\Copycat.ico"/>
<Property Id="ARPPRODUCTICON" Value="Copycat.ico"/>
<Property Id="ARPURLINFOABOUT" Value="https://github.com/kimhapool/Kixha-s-RQH/tree/main/copycat"/>
<StandardDirectory Id="LocalAppDataFolder"><Directory Id="Programs" Name="Programs"><Directory Id="INSTALLFOLDER" Name="Copycat">
<Directory Id="KOFOLDER" Name="ko"/><Directory Id="LICENSEFOLDER" Name="Licenses"/>
</Directory></Directory></StandardDirectory>
<StandardDirectory Id="ProgramMenuFolder">
<Component Id="StartMenu" Guid="*">
<Shortcut Id="CopycatShortcut" Name="Copycat" Target="[INSTALLFOLDER]Copycat.exe" WorkingDirectory="INSTALLFOLDER" Icon="Copycat.ico"/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Copycat" Name="StartMenu" Type="integer" Value="1" KeyPath="yes"/>
</Component>
</StandardDirectory>
$rows
<Feature Id="App" Title="Copycat" Level="1">
$refs <ComponentRef Id="StartMenu"/>
</Feature>
</Package>
</Wix>
"@ | Set-Content dist\Installer.wxs -Encoding utf8
& .\tools\wix.exe build -arch x64 dist\Installer.wxs -o dist\Copycat.msi
if($LASTEXITCODE){throw "MSI build failed"}
$sha=(Get-FileHash dist\Copycat.msi -Algorithm SHA256).Hash
Write-Output $sha
if($Sign){
 $key=[System.Security.Cryptography.CngKey]::Open('Copycat.Release.Manifest.v1')
 $rsa=[System.Security.Cryptography.RSACng]::new($key)
 try{
  if($rsa.ExportSubjectPublicKeyInfoPem().Trim() -ne (Get-Content src\ui\update.pem -Raw).Trim()){throw "Update key mismatch"}
  $bytes=[Text.Encoding]::UTF8.GetBytes("Copycat"+[char]10+$Version+[char]10+$sha)
  $signature=$rsa.SignData($bytes,[System.Security.Cryptography.HashAlgorithmName]::SHA256,[System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
  [ordered]@{version=$Version;sha256=$sha;signature=[Convert]::ToBase64String($signature)} | ConvertTo-Json | Set-Content dist\update.json -Encoding utf8
 }finally{$rsa.Dispose();$key.Dispose()}
}

