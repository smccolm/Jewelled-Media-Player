$ErrorActionPreference='Stop'
$setup=(Resolve-Path '.\artifacts\Jewelled-Setup-0.1.20-x64.exe').Path
$folder=(New-Item -ItemType Directory "artifacts/results/extract-$([guid]::NewGuid().ToString('N').Substring(0,8))").FullName
$process=Start-Process -FilePath $setup -ArgumentList ('/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOICONS /ExtractOnly=1 /DIR="'+$folder+'"') -WindowStyle Hidden -PassThru -Wait
if($process.ExitCode){throw "Setup failed $($process.ExitCode)"}
$rows=Import-Csv artifacts/inventory.csv
foreach($file in $rows){
 if((Get-FileHash -LiteralPath (Join-Path $folder $file.Path)).Hash -ne $file.SHA256){throw "Mismatch $($file.Path)"}
}
$catalogue=& "$folder/Emerald.Cli.exe" actions list --json|ConvertFrom-Json
if($catalogue.status -ne 'completed'){throw 'CLI discovery failed'}
@{FilesVerified=$rows.Count;Catalogue=$catalogue.result.Count;Installer=(Get-FileHash $setup).Hash}|ConvertTo-Json|Set-Content artifacts/results/extraction.json
& .\Tests\Worker.ps1 "$folder/Emerald.exe" 'tone.flac' -Measure
