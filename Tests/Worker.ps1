param([string]$Exe,[string]$File='tone.flac',[int]$Generation=1,[switch]$Measure)
$ErrorActionPreference='Stop'
$p=New-Object Diagnostics.Process
$p.StartInfo.FileName=(Resolve-Path $Exe).Path
$p.StartInfo.Arguments=if($Measure){'--worker --measure'}else{'--worker'}
$p.StartInfo.UseShellExecute=$false
$p.StartInfo.CreateNoWindow=$true
$p.StartInfo.RedirectStandardInput=$true
$p.StartInfo.RedirectStandardOutput=$true
$p.StartInfo.RedirectStandardError=$true
[void]$p.Start()
$err=$p.StandardError.ReadToEndAsync()
function Send-Transport([string]$op,[long]$at=0){
 $p.StandardInput.WriteLine((@{Op=$op;Path=(Resolve-Path "artifacts/fixtures/$File").Path;Generation=$Generation;Volume=$(if($Measure){100}else{0});Position=$at}|ConvertTo-Json -Compress))
}
function Wait-ForEngine([string]$state,[int]$ms=0){
 $clock=[Diagnostics.Stopwatch]::StartNew()
 while($clock.ElapsedMilliseconds -lt 12000){
  $line=$p.StandardOutput.ReadLineAsync()
  if(!$line.Wait(6000) -or !$line.Result){throw 'Worker not responding'}
  $event=$line.Result|ConvertFrom-Json
  Write-Verbose "$($event.State) $($event.Position)"
  if($event.State -eq 'ended'){throw "Reached end while waiting for $state"}
  if($event.State -eq 'failed'){throw $event.Error}
  if($event.State -eq 'signal'){
   if($event.Samples -lt 48000 -or ($File.StartsWith('motion') -and $event.Frames.Count -lt 2)){
    Start-Sleep -Milliseconds 200
    Send-Transport signal
    continue
   }
   $target=if($File.StartsWith('motion')){480}else{400}
   Write-Output $line.Result
   if($event.Rms -lt 50 -or $event.Samples -lt 40000 -or [Math]::Abs($event.Frequency-$target) -gt 2){throw "Incorrect tone in $File"}
   if($target -eq 480 -and ($event.Frames.Count -lt 2 -or $event.Frames[0] -eq $event.Frames[1])){throw 'No changing frames'}
   return
  }
  if($event.State -eq $state -and $event.Position -ge $ms){
   if($File.StartsWith('motion') -and $ms -gt 0 -and !$event.Video){throw 'No video surface'}
   Write-Output $line.Result
   return
  }
 }
 throw "Timed out waiting for $state"
}
try{
 Send-Transport open
 if($Measure){
  # The amem output clock can stay at a single PTS even while PCM arrives.
  # Require real samples and distinct frame digests here. Normal playback above uses its own clock check.
  Wait-ForEngine playing 0
  Send-Transport signal
  Wait-ForEngine signal
 }else{
 Wait-ForEngine playing 250
 Send-Transport pause
 Wait-ForEngine paused
 Send-Transport seek 3000
 Wait-ForEngine paused 2600
 Send-Transport resume
 Wait-ForEngine playing 3200
 }
 Send-Transport stop
 Send-Transport exit
 if(!$p.WaitForExit(5000) -or $p.ExitCode -ne 0){throw 'Unclean shutdown'}
}finally{
 if(!$p.HasExited){$p.Kill()}
 $err.Result
 $p.Dispose()
}
