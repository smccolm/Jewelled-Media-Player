param([ValidateSet('Fast','Integration','Desktop','AgentParity','Security','Performance','Soak','Installed')][string]$Suite='Fast',[int]$Hours=8)
. "$PSScriptRoot/Env.ps1"
$null=New-Item -ItemType Directory -Force artifacts/results
$report=[ordered]@{Suite=$Suite;Started=[DateTime]::UtcNow;Status='failed';Details=''}
$exe="$PlayerRelease/Emerald.exe"
function Set-Blocked([string]$Reason){$report.Status='blocked';throw $Reason}
try{
 if($Suite -notin 'Fast','Security','Installed' -and !(Test-Path $exe)){Set-Blocked 'Run Publish.ps1 first'}
 switch($Suite){
  'Fast' { Invoke-PlayerDotnet test Tests --configuration Release --no-restore --logger 'trx;LogFileName=fast.trx' --results-directory artifacts/results }
  'Integration' {
    if(!(Get-Command ffmpeg -ErrorAction SilentlyContinue)){Set-Blocked 'ffmpeg is needed for deterministic fixtures'}
    & .\Tests\Fixtures.ps1
    $checks=@()
    foreach($file in 'tone.flac','pcm16.wav','pcm24.wav','tone.mp3','tone.ogg','tone.opus','tone.m4a','tone.aac','lossless.m4a','motion.mp4','motion.mkv','motion.webm'){
     try{
      $observations=& .\Tests\Worker.ps1 $exe $file
      $observations+=& .\Tests\Worker.ps1 $exe $file -Measure
      $checks+=@{File=$file;Engine='passed';Observations=@($observations | Where-Object {$_} | ConvertFrom-Json);Loopback='untested'}
     }catch{$checks+=@{File=$file;Engine='failed';Error=$_.Exception.Message}}
     $checks|ConvertTo-Json -Depth 8 | Set-Content artifacts/results/codecs.json
     Write-Output "$file $($checks[-1].Engine)"
    }
    if($checks.Engine -contains 'failed'){throw 'One or more transport checks failed'}
  }
  'AgentParity' {
    if(!(Test-Path artifacts/fixtures/tone.flac)){& .\Tests\Fixtures.ps1}
    & python Tests/agent.py $PlayerRelease
    if($LASTEXITCODE){throw 'Packaged workflow failed'}
  }
  'Security' {
    & .\Tests\Access.ps1 $exe
    Invoke-PlayerDotnet test Tests --configuration Release --no-restore --filter 'FullyQualifiedName~RejectOversizedFrame|FullyQualifiedName~UnknownAnchor|FullyQualifiedName~RejectStale' --logger 'trx;LogFileName=security.trx' --results-directory artifacts/results
  }
  'Desktop' { & .\Tests\Desktop.ps1 $exe }
  'Installed' {
    $path=Join-Path $env:LOCALAPPDATA 'Programs/Jewelled Media Player/Emerald.exe'
    if(!(Test-Path $path)){Set-Blocked 'No per-user installation at default path'}
    & .\Tests\Desktop.ps1 $path
  }
  'Performance' {& .\Tests\Benchmark.ps1 $exe}
  'Soak' {& .\Tests\Benchmark.ps1 $exe -Hours $Hours}
 }
 $report.Status='passed'
} catch {
 $report.Details=$_.Exception.Message
 Write-Warning $report.Details
} finally {
 $report.Ended=[DateTime]::UtcNow
 $report|ConvertTo-Json|Set-Content "artifacts/results/$Suite.json"
}
if($report.Status -eq 'blocked'){exit 2}
if($report.Status -ne 'passed'){exit 1}
