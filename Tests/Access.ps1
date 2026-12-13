param([string]$Executable)
$ErrorActionPreference='Stop'
$program=(Resolve-Path $Executable).Path
$cli=Join-Path (Split-Path $program) 'Emerald.Cli.exe'
$work=New-Item -ItemType Directory -Path "artifacts/results/deny-$([Guid]::NewGuid().ToString('N').Substring(0,8))"
$app=Start-Process -FilePath $program -ArgumentList '--test-profile','--minimized','--no-grant' -WorkingDirectory $work.FullName -PassThru -WindowStyle Hidden
try{
 $timer=[Diagnostics.Stopwatch]::StartNew()
 do {
  if($app.HasExited -or $timer.ElapsedMilliseconds -gt 12000){throw 'No isolated player'}
  $reply=& $cli access status --test-profile --json | ConvertFrom-Json
 }while($reply.status -ne 'completed')
 if($reply.result.level -ne 0){throw 'Unexpected grant'}
 $results=@()
 foreach($op in 'state.get','queue.clear','playlist.create','playback.play','layout.set','media.list','window.exit'){
  $words=$op.Split('.')
  $reply=& $cli @words --test-profile --json | ConvertFrom-Json
  if($reply.error -ne 'permission_denied' -or $reply.result.revision -ne 0){throw "Access policy mismatch for $op"}
  $results+=$reply
 }
 $results|ConvertTo-Json -Depth 5|Set-Content artifacts/results/denied.json
 Write-Output 'Denied all seven unapproved requests without changing the revision.'
}finally{
 if(!$app.HasExited){[void]$app.CloseMainWindow();if(!$app.WaitForExit(3000)){$app.Kill()}}
}
