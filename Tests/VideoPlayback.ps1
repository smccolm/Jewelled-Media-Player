param([string]$Player)
. "$PSScriptRoot/../Env.ps1"
if(!$Player){$Player=$PlayerRelease}
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class VideoCapture {
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h,IntPtr target,uint flags);
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
}
'@
$worker=[Diagnostics.Process]::new()
$worker.StartInfo.FileName=(Resolve-Path -LiteralPath "$Player/Emerald.exe").Path
$worker.StartInfo.Arguments='--worker --measure'
$worker.StartInfo.UseShellExecute=$false
$worker.StartInfo.CreateNoWindow=$true
$worker.StartInfo.RedirectStandardInput=$true
$worker.StartInfo.RedirectStandardOutput=$true
$worker.StartInfo.RedirectStandardError=$true
$null=$worker.Start()
$errors=$worker.StandardError.ReadToEndAsync()
$clip=(Resolve-Path -LiteralPath 'artifacts/fixtures/motion.mp4').Path
function Send-VideoCommand([string]$op){
 $worker.StandardInput.WriteLine((@{Op=$op;Path=$clip;Generation=$generation;Volume=0}|ConvertTo-Json -Compress))
}
function Wait-VideoState([string]$state,[switch]$AudioOnly){
 $watch=[Diagnostics.Stopwatch]::StartNew()
 while($watch.ElapsedMilliseconds -lt 8000){
  $line=$worker.StandardOutput.ReadLineAsync()
  if(!$line.Wait(5000) -or !$line.Result){throw "No worker output waiting for $state"}
  $event=$line.Result|ConvertFrom-Json
  if($event.Generation -ne $generation){continue}
  if($event.State -eq 'failed' -or ($event.State -eq 'ended' -and $state -ne 'ended')){throw $line.Result}
  if($event.State -eq $state -and ($state -in 'closed','ended' -or $event.Video -eq (!$AudioOnly))){
   Write-Output "$generation  $state  $($event.Position) ms"
   return
  }
 }
 throw "Timed out waiting for $state"
}
function Invoke-VideoControl([string]$name){
 $condition=[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$name)
 $button=$window.FindFirst([Windows.Automation.TreeScope]::Descendants,$condition)
 if(!$button -or $button.Current.ProcessId -ne $worker.Id){throw "Missing $name on test window"}
 $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}
try{
 $generation=1
 Send-VideoCommand open
 Wait-VideoState playing
 $owner=[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ProcessIdProperty,$worker.Id)
 $window=[Windows.Automation.AutomationElement]::RootElement.FindAll([Windows.Automation.TreeScope]::Children,$owner) |
  Where-Object { $_.Current.AutomationId -eq 'VideoWindow' } | Select-Object -First 1
 if(!$window){throw 'No video window in the test process'}
 Invoke-VideoControl Pause
 Wait-VideoState paused
 # Hardware-accelerated WPF can skip composition wholly outside the
 # desktop. Put only the paused fixture at the back without activating it.
 $handle=[IntPtr]$window.Current.NativeWindowHandle
 if(![VideoCapture]::SetWindowPos($handle,[IntPtr]1,100,100,0,0,0x11)){throw 'Cannot position the test video'}
 Start-Sleep -Milliseconds 600
 $bounds=$window.Current.BoundingRectangle
 $bitmap=[Drawing.Bitmap]::new([int]$bounds.Width,[int]$bounds.Height)
 $graphics=[Drawing.Graphics]::FromImage($bitmap)
 try{
  $target=$graphics.GetHdc()
  try{
   if(![VideoCapture]::PrintWindow($handle,$target,2)){throw 'Could not capture the test video window'}
  }finally{$graphics.ReleaseHdc($target)}
  $folder=New-Item -ItemType Directory -Force -Path artifacts/preview
  $bitmap.Save((Join-Path $folder.FullName 'video-playback.png'),[Drawing.Imaging.ImageFormat]::Png)
 }finally{$graphics.Dispose();$bitmap.Dispose()}
 $null=[VideoCapture]::SetWindowPos($handle,[IntPtr]1,-10000,0,0,0,0x11)
 Invoke-VideoControl Play
 Wait-VideoState playing
 Invoke-VideoControl 'Close video'
 Wait-VideoState closed
 $generation++
 Send-VideoCommand open
 Wait-VideoState playing
 # Keep the test window behind other applications. Fullscreen preserves
 # Z order and activation while changing the picture bounds.
 if(![VideoCapture]::SetWindowPos($handle,[IntPtr]1,100,100,0,0,0x11)){throw 'Cannot position the video'}
 Send-VideoCommand fullscreen
 Start-Sleep -Milliseconds 400
 $full=$window.Current.BoundingRectangle
 if($full.Width -eq $bounds.Width -and $full.Height -eq $bounds.Height){throw 'Failed to enter fullscreen'}
 Wait-VideoState ended
 if(![VideoCapture]::IsWindowVisible($handle) -or $window.Current.BoundingRectangle -ne $full){
  throw 'Left fullscreen at end of first video'
 }
 $generation++
 $clip=(Resolve-Path -LiteralPath 'artifacts/fixtures/motion.mkv').Path
 Send-VideoCommand open
 Wait-VideoState playing
 if(![VideoCapture]::IsWindowVisible($handle) -or $window.Current.BoundingRectangle -ne $full){
  throw 'Second video did not keep the same fullscreen window'
 }
 Write-Output "Kept fullscreen across MP4 to MKV at $full"
 Send-VideoCommand fullscreen
 Start-Sleep -Milliseconds 350
 if($window.Current.BoundingRectangle -ne $bounds){throw 'Exiting fullscreen lost the original window bounds'}
 Send-VideoCommand fullscreen
 Start-Sleep -Milliseconds 350
 if($window.Current.BoundingRectangle -ne $full){throw 'Failed to re-enter fullscreen'}
 Send-VideoCommand stop
 Start-Sleep -Milliseconds 400
 if([VideoCapture]::IsWindowVisible($handle)){throw 'Stop left the window open'}
 $generation++
 $clip=(Resolve-Path -LiteralPath 'artifacts/fixtures/motion.webm').Path
 Send-VideoCommand open
 Wait-VideoState playing
 if($window.Current.BoundingRectangle -ne $bounds){throw 'Stop did not reset fullscreen'}
 Send-VideoCommand fullscreen
 Start-Sleep -Milliseconds 350
 $generation++
 $clip=(Resolve-Path -LiteralPath 'artifacts/fixtures/tone.flac').Path
 Send-VideoCommand open
 Wait-VideoState playing -AudioOnly
 if([VideoCapture]::IsWindowVisible($handle)){throw 'Audio-only track left a blank video window'}
 Send-VideoCommand stop
 Send-VideoCommand exit
 if(!$worker.WaitForExit(5000) -or $worker.ExitCode){throw 'Unclean decoder shutdown'}
}finally{
 if(!$worker.HasExited){$worker.Kill()}
 $errors.Result
 $worker.Dispose()
}
