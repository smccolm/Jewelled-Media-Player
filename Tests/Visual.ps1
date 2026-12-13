param([string]$Reference)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/../Env.ps1"
$process=Start-Process -FilePath "$PlayerRelease/Emerald.exe" -ArgumentList '--capture' -WindowStyle Hidden -PassThru
if(!$process.WaitForExit(20000) -or $process.ExitCode){throw 'Visual capture failed'}
Add-Type -AssemblyName System.Drawing
foreach($i in 0..3){
 $bitmap=[Drawing.Bitmap]::FromFile((Resolve-Path "artifacts/preview/mode-$i.png").Path)
 try{
  # Walk one pixel inside the frame's five-pixel preview margin. Count
  # continuous clear spans around the whole perimeter, including corners.
  $right=$bitmap.Width-7
  $bottom=$bitmap.Height-7
  $clear=@(
   for($x=6;$x -lt $right;$x++){$bitmap.GetPixel($x,6).A -eq 0}
   for($y=6;$y -lt $bottom;$y++){$bitmap.GetPixel($right,$y).A -eq 0}
   for($x=$right;$x -gt 6;$x--){$bitmap.GetPixel($x,$bottom).A -eq 0}
   for($y=$bottom;$y -gt 6;$y--){$bitmap.GetPixel(6,$y).A -eq 0}
  )
  $cuts=0
  for($n=0;$n -lt $clear.Count;$n++){if($clear[$n] -and !$clear[$n-1]){$cuts++}}
  if($cuts -ne @(4,6,6,7)[$i]){throw "Unexpected transparent regions in layout $i ($cuts)"}
  Write-Output "Layout $i rendered $cuts transparent cutouts"
 }finally{$bitmap.Dispose()}
}
& .\Tests\Compare.ps1 -Reference $Reference
