param([string]$Runtime='win-x64',[switch]$NoPublish)
. "$PSScriptRoot/Env.ps1"
if(!$NoPublish){ & .\Publish.ps1 -Runtime $Runtime }
$compiler='.tools/inno/tools/ISCC.exe'
if(!(Test-Path $compiler)){
 $null=New-Item -ItemType Directory -Path .tools -Force
 Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/tools.innosetup/6.7.3/tools.innosetup.6.7.3.nupkg' -OutFile .tools/inno.zip
 if((Get-FileHash .tools/inno.zip).Hash -ne 'F780898E402FF80612CC8D9FCB8C6E02932BD1CB4C900FFDAA31F9341CFB49F4'){throw 'Compiler checksum mismatch'}
 Expand-Archive .tools/inno.zip .tools/inno
}
& $compiler /Q "/DPlayerVersion=$PlayerVersion" Installer.iss
if($LASTEXITCODE){throw 'Installer compilation failed'}
Get-FileHash "artifacts/Jewelled-Setup-$PlayerVersion-x64.exe","$PlayerRelease/Emerald.exe",artifacts/inventory.csv | ForEach-Object { "$($_.Hash)  $($_.Path.Substring($PSScriptRoot.Length+1))" } | Set-Content -Encoding ascii artifacts/SHA256SUMS.txt
Get-Content artifacts/SHA256SUMS.txt
