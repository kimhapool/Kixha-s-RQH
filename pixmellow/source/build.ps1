param([string]$Version='1.0.0',[switch]$Test,[switch]$Sign)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
if ($Test) {
 dotnet build src -c Debug
 if($LASTEXITCODE){throw "Build failed"}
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
 $guid=switch($label){'Main'{'5FC08760-DBB3-48CB-9B3D-5126633D9D86'} 'Korean'{'56D2FC61-921C-4442-A947-CB4D0BB42B1E'} 'Licenses'{'AA04F3C1-D5CD-4C63-9658-72FB251A9251'}}
 $folder=switch($label){'Main'{'INSTALLFOLDER'} 'Korean'{'KOFOLDER'} 'Licenses'{'LICENSEFOLDER'}}
 [void]$refs.AppendLine("<ComponentRef Id=""$id""/>")
 [void]$rows.AppendLine("<Component Id=""$id"" Guid=""$guid"" Directory=""$folder"">")
 [void]$rows.AppendLine("<RegistryValue Root=""HKCU"" Key=""Software\Kixha\Pixmellow"" Name=""$label"" Type=""string"" Value=""[ProductVersion]"" KeyPath=""yes""/>")
 foreach($f in Get-ChildItem -LiteralPath $group -File | Where-Object Extension -NotIn '.pdb','.xml'){
  $name=[System.Security.SecurityElement]::Escape($f.Name)
  [void]$rows.AppendLine("<File Source=""$group\$name""/>")
 }
 [void]$rows.AppendLine("</Component>")
}
@"
<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs">
<Package Name="Pixmellow" Manufacturer="Kixha" Language="1033" Version="$Version" UpgradeCode="843F8557-8EF6-469E-A722-7164D0F35372" Scope="perUser" InstallerVersion="500" Compressed="yes">
<MajorUpgrade DowngradeErrorMessage="A newer Pixmellow version is already installed." Schedule="afterInstallInitialize"/>
<MediaTemplate EmbedCab="yes" CompressionLevel="high"/>
<Icon Id="Pixmellow.ico" SourceFile="src\Pixmellow.ico"/>
<Property Id="ARPPRODUCTICON" Value="Pixmellow.ico"/>
<Property Id="ARPURLINFOABOUT" Value="https://github.com/kimhapool/Kixha-s-RQH/tree/main/pixmellow"/>
<StandardDirectory Id="LocalAppDataFolder"><Directory Id="Programs" Name="Programs"><Directory Id="INSTALLFOLDER" Name="Pixmellow">
<Directory Id="KOFOLDER" Name="ko"/><Directory Id="LICENSEFOLDER" Name="Licenses"/>
</Directory></Directory></StandardDirectory>
<StandardDirectory Id="ProgramMenuFolder">
<Component Id="StartMenu" Guid="*">
<RegistryValue Root="HKCU" Key="Software\Classes\Applications\Pixmellow.exe\shell\open\command" Type="string" Value="&quot;[INSTALLFOLDER]Pixmellow.exe&quot; &quot;%1&quot;"/>
<RegistryValue Root="HKCU" Key="Software\Classes\Pixmellow.Image\shell\open\command" Type="string" Value="&quot;[INSTALLFOLDER]Pixmellow.exe&quot; &quot;%1&quot;"/>
<RegistryValue Root="HKCU" Key="Software\Classes\Pixmellow.Image" Type="string" Value="Pixmellow Image"/>
<RegistryValue Root="HKCU" Key="Software\Classes\Pixmellow.Image\DefaultIcon" Type="string" Value="[INSTALLFOLDER]Pixmellow.exe,0"/>
<RegistryValue Root="HKCU" Key="Software\RegisteredApplications" Name="Pixmellow" Type="string" Value="Software\Kixha\Pixmellow\Capabilities"/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities" Name="ApplicationName" Type="string" Value="Pixmellow"/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities" Name="ApplicationDescription" Type="string" Value="Pixmellow Photo Viewer"/>
<RegistryValue Root="HKCU" Key="Software\Classes\.jpg\OpenWithProgids" Name="Pixmellow.Image" Type="string" Value=""/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities\FileAssociations" Name=".jpg" Type="string" Value="Pixmellow.Image"/>
<RegistryValue Root="HKCU" Key="Software\Classes\.jpeg\OpenWithProgids" Name="Pixmellow.Image" Type="string" Value=""/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities\FileAssociations" Name=".jpeg" Type="string" Value="Pixmellow.Image"/>
<RegistryValue Root="HKCU" Key="Software\Classes\.jfif\OpenWithProgids" Name="Pixmellow.Image" Type="string" Value=""/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities\FileAssociations" Name=".jfif" Type="string" Value="Pixmellow.Image"/>
<RegistryValue Root="HKCU" Key="Software\Classes\.png\OpenWithProgids" Name="Pixmellow.Image" Type="string" Value=""/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities\FileAssociations" Name=".png" Type="string" Value="Pixmellow.Image"/>
<RegistryValue Root="HKCU" Key="Software\Classes\.webp\OpenWithProgids" Name="Pixmellow.Image" Type="string" Value=""/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities\FileAssociations" Name=".webp" Type="string" Value="Pixmellow.Image"/>
<RegistryValue Root="HKCU" Key="Software\Classes\.gif\OpenWithProgids" Name="Pixmellow.Image" Type="string" Value=""/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities\FileAssociations" Name=".gif" Type="string" Value="Pixmellow.Image"/>
<RegistryValue Root="HKCU" Key="Software\Classes\.bmp\OpenWithProgids" Name="Pixmellow.Image" Type="string" Value=""/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities\FileAssociations" Name=".bmp" Type="string" Value="Pixmellow.Image"/>
<RegistryValue Root="HKCU" Key="Software\Classes\.tif\OpenWithProgids" Name="Pixmellow.Image" Type="string" Value=""/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities\FileAssociations" Name=".tif" Type="string" Value="Pixmellow.Image"/>
<RegistryValue Root="HKCU" Key="Software\Classes\.tiff\OpenWithProgids" Name="Pixmellow.Image" Type="string" Value=""/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities\FileAssociations" Name=".tiff" Type="string" Value="Pixmellow.Image"/>
<RegistryValue Root="HKCU" Key="Software\Classes\.avif\OpenWithProgids" Name="Pixmellow.Image" Type="string" Value=""/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities\FileAssociations" Name=".avif" Type="string" Value="Pixmellow.Image"/>
<RegistryValue Root="HKCU" Key="Software\Classes\.heic\OpenWithProgids" Name="Pixmellow.Image" Type="string" Value=""/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities\FileAssociations" Name=".heic" Type="string" Value="Pixmellow.Image"/>
<RegistryValue Root="HKCU" Key="Software\Classes\.heif\OpenWithProgids" Name="Pixmellow.Image" Type="string" Value=""/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities\FileAssociations" Name=".heif" Type="string" Value="Pixmellow.Image"/>
<RegistryValue Root="HKCU" Key="Software\Classes\.ico\OpenWithProgids" Name="Pixmellow.Image" Type="string" Value=""/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities\FileAssociations" Name=".ico" Type="string" Value="Pixmellow.Image"/>
<RegistryValue Root="HKCU" Key="Software\Classes\.jxl\OpenWithProgids" Name="Pixmellow.Image" Type="string" Value=""/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities\FileAssociations" Name=".jxl" Type="string" Value="Pixmellow.Image"/>
<RegistryValue Root="HKCU" Key="Software\Classes\.psd\OpenWithProgids" Name="Pixmellow.Image" Type="string" Value=""/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow\Capabilities\FileAssociations" Name=".psd" Type="string" Value="Pixmellow.Image"/>
<Shortcut Id="PixmellowShortcut" Name="Pixmellow" Target="[INSTALLFOLDER]Pixmellow.exe" WorkingDirectory="INSTALLFOLDER" Icon="Pixmellow.ico"/>
<RegistryValue Root="HKCU" Key="Software\Kixha\Pixmellow" Name="StartMenu" Type="integer" Value="1" KeyPath="yes"/>
</Component>
</StandardDirectory>
$rows
<Feature Id="App" Title="Pixmellow" Level="1">
$refs <ComponentRef Id="StartMenu"/>
</Feature>
</Package>
</Wix>
"@ | Set-Content dist\Installer.wxs -Encoding utf8
& .\tools\wix.exe build -arch x64 dist\Installer.wxs -o dist\Pixmellow.msi
if($LASTEXITCODE){throw "MSI build failed"}
$sha=(Get-FileHash dist\Pixmellow.msi -Algorithm SHA256).Hash
Write-Output $sha
if($Sign){
 $key=[System.Security.Cryptography.CngKey]::Open('Pixmellow.Release.Manifest.v1')
 $rsa=[System.Security.Cryptography.RSACng]::new($key)
 try{
  if($rsa.ExportSubjectPublicKeyInfoPem().Trim() -ne (Get-Content src\ui\update.pem -Raw).Trim()){throw "Update key mismatch"}
  $bytes=[Text.Encoding]::UTF8.GetBytes("Pixmellow"+[char]10+$Version+[char]10+$sha)
  $signature=$rsa.SignData($bytes,[System.Security.Cryptography.HashAlgorithmName]::SHA256,[System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
  [ordered]@{version=$Version;sha256=$sha;signature=[Convert]::ToBase64String($signature)} | ConvertTo-Json | Set-Content dist\update.json -Encoding utf8
 }finally{$rsa.Dispose();$key.Dispose()}
}


