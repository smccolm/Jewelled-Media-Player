param([string]$Executable,[double]$Hours=0,[int]$Runs=30)
$ErrorActionPreference='Stop'
$program=(Resolve-Path $Executable).Path
$cli=Join-Path (Split-Path $program) 'Emerald.Cli.exe'
$work=New-Item -ItemType Directory -Path "artifacts/results/benchmark-$([Guid]::NewGuid().ToString('N').Substring(0,8))"
function Invoke-FixtureAction([string]$Action,[hashtable]$Fields=@{}){
 $snapshot=& $cli state get --json --test-profile | ConvertFrom-Json
 if($snapshot.status -ne 'completed'){throw 'Cannot read state'}
 $id=[guid]::NewGuid().ToString('N')
 $response=@{version=1;requestId=$id;action=$Action;args=$Fields;expectedRevision=$snapshot.result.revision;idempotencyKey=$id}|ConvertTo-Json -Compress|& $cli invoke --stdin --test-profile --json|ConvertFrom-Json
 if($response.status -ne 'completed'){throw "Failure $Action $($response.error)"}
}
if($Hours -gt 0){
 $Runs=1
 $null=New-Item -ItemType Directory "$($work.FullName)/artifacts/fixtures" -Force
 Copy-Item artifacts/fixtures/tone.flac "$($work.FullName)/artifacts/fixtures"
}
$stats=@()
for($i=0;$i -lt $Runs;$i++){
 $clock=[Diagnostics.Stopwatch]::StartNew()
 $app=Start-Process -FilePath $program -ArgumentList '--test-profile','--minimized' -WorkingDirectory $work.FullName -PassThru -WindowStyle Hidden
 try{
  do{
   if($app.HasExited -or $clock.ElapsedMilliseconds -gt 15000){throw 'Startup failed'}
   $reply=& $cli state get --json --test-profile | ConvertFrom-Json
  }while($reply.status -ne 'completed')
  $ready=$clock.ElapsedMilliseconds
  $app.Refresh()
  $stats+=@{LaunchToCliMs=$ready;PlayerPrivateMb=[Math]::Round($app.PrivateMemorySize64/1MB,2);Handles=$app.HandleCount}
  if($Hours -gt 0){
   $media=(& $cli media list --test-profile --json|ConvertFrom-Json).result
   Invoke-FixtureAction 'media.add' @{mediaIds=@($media[0].mediaId,$media[0].mediaId)}
   Invoke-FixtureAction 'playback.repeat' @{mode='all'}
   Invoke-FixtureAction 'playback.play'
   $deadline=[DateTime]::UtcNow.AddHours($Hours)
   $previous=0
   $lastChange=[DateTime]::UtcNow
   do{
    Start-Sleep -Seconds 4
    $state=(& $cli state get --test-profile --json|ConvertFrom-Json).result
    if($app.HasExited -or $state.state -eq 'failed'){throw 'Playback failure'}
    if($state.playbackGeneration -gt $previous){$previous=$state.playbackGeneration;$lastChange=[DateTime]::UtcNow}
    if(([DateTime]::UtcNow-$lastChange).TotalSeconds -gt 30){throw 'Stalled generation'}
    $app.Refresh()
    @{utc=[DateTime]::UtcNow;generation=$previous;handles=$app.HandleCount;privateBytes=$app.PrivateMemorySize64}|ConvertTo-Json -Compress|Add-Content "$($work.FullName)/soak.jsonl"
   }until([DateTime]::UtcNow -gt $deadline)
   if($Hours -ge 8 -and $previous -lt 1001){throw 'Fewer than 1000 transitions'}
  }
  Invoke-FixtureAction 'window.exit'
  if(!$app.WaitForExit(6000)){throw 'Exit timed out'}
 }finally{if(!$app.HasExited){$app.Kill()}}
}
$sorted=$stats.LaunchToCliMs|Sort-Object
$p95=@($sorted)[[Math]::Ceiling($Runs*0.95)-1]
$resultPath=if($Hours -gt 0){"$($work.FullName)/startup.json"}else{'artifacts/results/benchmark.json'}
@{Observations=$stats;P95LaunchToCliMs=$p95}|ConvertTo-Json -Depth 4|Set-Content $resultPath
Write-Output "$Runs runs. Launch to first CLI response p95 $p95 ms."
