param([string]$Runtime='win-x64')
. "$PSScriptRoot/Env.ps1"
if($Runtime -ne 'win-x64'){throw 'Requires Windows x64'}
foreach($project in 'Cli','Mcp','Player'){
 Invoke-PlayerDotnet publish $project --configuration Release --runtime $Runtime --no-restore --self-contained true --output $PlayerRelease '-m:1' '-p:DebugType=None'
}
Copy-Item -LiteralPath .\docs\NOTICE.md -Destination $PlayerRelease
$licenses="$PlayerRelease/licenses"
$null=New-Item -ItemType Directory -Force $licenses
Copy-Item .packages/microsoft.netcore.app.runtime.win-x64/10.0.16/*.txt $licenses
Copy-Item .packages/microsoft.windowsdesktop.app.runtime.win-x64/10.0.16/LICENSE "$licenses/Desktop.txt"
Copy-Item .packages/communitytoolkit.mvvm/8.4.2/License.md "$licenses/Toolkit.md"
Copy-Item .packages/nvorbis/0.10.5/LICENSE "$licenses/NVorbis.txt"
if(!(Test-Path "$PlayerRelease/libvlc/win-x64/libvlc.dll")){throw 'Native engine missing'}
if(!(Test-Path "$PlayerRelease/coreclr.dll")){throw 'Runtime missing'}
$base=(Resolve-Path $PlayerRelease).Path
Get-ChildItem -LiteralPath $base -Recurse -File | Sort-Object FullName | ForEach-Object {
 [PSCustomObject]@{Path=$_.FullName.Substring($base.Length+1);SHA256=(Get-FileHash -LiteralPath $_.FullName).Hash;Bytes=$_.Length}
} | Export-Csv -Path artifacts/inventory.csv
& "$PSScriptRoot/SyncPortable.ps1"
