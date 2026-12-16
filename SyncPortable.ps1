# Keep the original launch path used by pinned shortcuts and earlier releases.
. "$PSScriptRoot/Env.ps1"
$source=(Resolve-Path -LiteralPath $PlayerRelease).Path
$portable=Join-Path $PSScriptRoot 'artifacts/Release'
# Builds from Git include the revision as +metadata after the release version.
$productVersion=(Get-Item -LiteralPath "$source/Emerald.exe").VersionInfo.ProductVersion
if(($productVersion -split '\+',2)[0] -ne $PlayerVersion){
 throw "Expected the published $PlayerVersion player in $source"
}
$null=New-Item -ItemType Directory -Path $portable -Force
foreach($dir in $source,$portable){
 if((Get-Item -LiteralPath $dir).LinkType -or (Get-ChildItem -LiteralPath $dir -Recurse -Attributes ReparsePoint -Force)){
  throw "Expected a regular release directory at $dir"
 }
}
$changes=@(foreach($file in Get-ChildItem -LiteralPath $source -File -Recurse){
 $destination=Join-Path $portable $file.FullName.Substring($source.Length+1)
 $hash=(Get-FileHash -LiteralPath $file.FullName).Hash
 if((Test-Path -LiteralPath $destination) -and (Get-FileHash -LiteralPath $destination).Hash -eq $hash){continue}
 [pscustomobject]@{Source=$file.FullName;Destination=$destination;Hash=$hash}
})
# Check every affected file before writing any of them. A running player
# should keep its entire existing build until it has been closed.
foreach($file in $changes){
 if(!(Test-Path -LiteralPath $file.Destination)){continue}
 try{
  $stream=[IO.File]::Open($file.Destination,'Open','ReadWrite','None')
  $stream.Dispose()
 }catch [IO.IOException]{
  Write-Warning "The portable folder is busy. The new build is in $PlayerRelease. Close the player and run .\SyncPortable.ps1 to refresh artifacts\Release."
  return
 }
}
foreach($file in $changes){
 $null=New-Item -ItemType Directory -Path (Split-Path $file.Destination) -Force
 Copy-Item -LiteralPath $file.Source -Destination $file.Destination
 if((Get-FileHash -LiteralPath $file.Destination).Hash -ne $file.Hash){throw "Failed copy to $($file.Destination)"}
}
Write-Output "Portable player $PlayerVersion at $portable\Emerald.exe. Updated $($changes.Count) files."
