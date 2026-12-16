param([string]$Executable,[switch]$InFront)
if(!$Executable){. "$PSScriptRoot/../Env.ps1";$Executable="$PlayerRelease/Emerald.exe"}
# Observe only the isolated player's own HWND. No mouse or keyboard injection.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
if(!('JewelSampling' -as [type])){
 Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class JewelSampling {
 [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h,IntPtr target,uint flags);
 [StructLayout(LayoutKind.Sequential)] struct Point { public int x,y; }
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
 public static bool IsExposed(IntPtr h,int x,int y){
   return WindowFromPoint(new Point{x=x,y=y})==h;
 }
 public static int Difference(byte[] a,byte[] b){
   if(a.Length!=b.Length)throw new Exception("Size changed during the test");
   int count=0;
   for(int i=0;i<a.Length;i+=4)
      if(Math.Abs(a[i+1]-b[i+1])>18 || Math.Abs(a[i+2]-b[i+2])>18)count++;
   return count;
 }
 public static int PlayDifference(byte[] a,byte[] b,int width,int x,int y,int radius){
   int count=0;
   for(int row=y-radius;row<=y+radius;row++)
    for(int col=x-radius;col<=x+radius;col++){
     int distance=(col-x)*(col-x)+(row-y)*(row-y);
     if(distance<radius*radius*.40 || distance>radius*radius)continue;
     int i=4*(row*width+col);
     if(Math.Abs(a[i+1]-b[i+1])>18 || Math.Abs(a[i+2]-b[i+2])>18)count++;
    }
   return count;
 }
}
'@
}
$program=(Resolve-Path $Executable).Path
$cli=Join-Path (Split-Path $program) 'Emerald.Cli.exe'
$work=New-Item -ItemType Directory -Path "artifacts/results/ambient-$([Guid]::NewGuid().ToString('N').Substring(0,8))"
$app=Start-Process -FilePath $program -ArgumentList '--test-profile' -WorkingDirectory $work.FullName -PassThru -WindowStyle Normal
$clock=[Diagnostics.Stopwatch]::StartNew()
try{
 do{
  Start-Sleep -Milliseconds 100
  $app.Refresh()
  if($app.HasExited -or $clock.ElapsedMilliseconds -gt 12000){throw 'No test window'}
 }while($app.MainWindowHandle -eq [IntPtr]::Zero)
 $handle=$app.MainWindowHandle
 Start-Sleep -Milliseconds 1600
 Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
 $window=[System.Windows.Automation.AutomationElement]::FromHandle($handle)
 $bounds=$window.Current.BoundingRectangle
 $x=[int]($bounds.Left+$bounds.Width/2)
 $y=[int]($bounds.Top+$bounds.Height/2)
 $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty,'playback.toggle')
 $play=$window.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$condition)
 if($InFront -and ![JewelSampling]::IsExposed($handle,$x,$y)){
  if($window.Current.ProcessId -ne $app.Id){throw 'Unexpected test window'}
  $play.SetFocus()
  Start-Sleep -Milliseconds 1050
  $bounds=$window.Current.BoundingRectangle
  $x=[int]($bounds.Left+$bounds.Width/2)
  $y=[int]($bounds.Top+$bounds.Height/2)
 }
 if(![JewelSampling]::IsExposed($handle,$x,$y)){throw 'Test window is covered or the desktop is unavailable for lighting tests'}
 $button=$play.Current.BoundingRectangle
 $px=[int]($button.Left+$button.Width/2)
 $py=[int]($button.Top+$button.Height/2)
 if(![JewelSampling]::IsExposed($handle,$px,$py)){throw 'Play button is covered'}
 $radius=[int]($button.Width*.49)
 Write-Output 'Test window exposed'
 $bitmap=[System.Drawing.Bitmap]::new([int]$bounds.Width,[int]$bounds.Height)
 $rect=[System.Drawing.Rectangle]::new(0,0,$bitmap.Width,$bitmap.Height)
 $pixels=[byte[]]::new($bitmap.Width*$bitmap.Height*4)
 function Read-TestFrame {
  $app.Refresh()
  if($app.HasExited -or $app.MainWindowHandle -ne $handle){throw 'Test window changed'}
  $graphics=[System.Drawing.Graphics]::FromImage($bitmap)
  try{
   $hdc=$graphics.GetHdc()
   try{if(![JewelSampling]::PrintWindow($handle,$hdc,2)){throw 'Could not sample the test player'}}
   finally{$graphics.ReleaseHdc($hdc)}
  }finally{$graphics.Dispose()}
  $data=$bitmap.LockBits($rect,[System.Drawing.Imaging.ImageLockMode]::ReadOnly,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  try{[Runtime.InteropServices.Marshal]::Copy($data.Scan0,$pixels,0,$pixels.Length)}
  finally{$bitmap.UnlockBits($data)}
 }
 Read-TestFrame
 $baseline=$pixels.Clone()
 $clock.Restart()
 $peaks=@()
 $peak=0
 $start=0
 $secondary=0
 while($clock.Elapsed.TotalSeconds -lt 35 -and $peaks.Count -lt 2){
  Start-Sleep -Milliseconds 65
  Read-TestFrame
  $diff=[JewelSampling]::PlayDifference($baseline,$pixels,$bitmap.Width,($px-$bounds.Left),($py-$bounds.Top),$radius)
  if($diff -ge 4){
   if(!$peak){$start=$clock.ElapsedMilliseconds}
   if($diff -gt $peak){
    $peak=$diff
    $bitmap.Save((Join-Path $work.FullName "glint-$($peaks.Count).png"),[System.Drawing.Imaging.ImageFormat]::Png)
   }
  }elseif($peak){
   $peaks+=@{startMs=$start;durationMs=$clock.ElapsedMilliseconds-$start;maxChangedPixels=$peak}
   $peak=0
  }elseif($peaks.Count -eq 1){
   $secondary=[Math]::Max($secondary,[JewelSampling]::Difference($baseline,$pixels))
  }
 }
 if($peaks.Count -ne 2){throw 'Expected two idle sparkles around the Play rim'}
 $interval=$peaks[1].startMs-$peaks[0].startMs
 # Allow for sample cadence and dispatcher latency.
 if($interval -lt 6750 -or $interval -gt 16250){throw "Unexpected Play interval of $interval ms"}
 if($secondary -lt 4){throw 'No secondary button sparkled between Play pulses'}
 $state=(& $cli state get --json --test-profile | ConvertFrom-Json).result
 if(!$state.bling -or $state.reducedMotion){throw 'Expected lighting on'}
 $id=[Guid]::NewGuid().ToString('N')
 $reply=@{version=1;requestId=$id;action='settings.bling';idempotencyKey=$id;expectedRevision=$state.revision;args=@{enabled=$false}} | ConvertTo-Json -Depth 4 -Compress | & $cli invoke --stdin --test-profile --json | ConvertFrom-Json
 if($reply.status -ne 'completed'){throw 'Could not switch off'}
 Start-Sleep -Milliseconds 3500
 Read-TestFrame
 $baseline=$pixels.Clone()
 $clock.Restart()
 while($clock.Elapsed.TotalSeconds -lt 17){
  Start-Sleep -Milliseconds 140
  Read-TestFrame
  if([JewelSampling]::Difference($baseline,$pixels) -ge 4){throw 'Unexpected movement with effects off'}
 }
 @{idle=$peaks;playIntervalMs=$interval;secondaryPixels=$secondary;quietWithEffectsOffMs=$clock.ElapsedMilliseconds} | ConvertTo-Json -Depth 5 | Set-Content artifacts/results/ambient.json
 Get-Content artifacts/results/ambient.json
}finally{
 if($bitmap){$bitmap.Dispose()}
 if(!$app.HasExited){[void]$app.CloseMainWindow();if(!$app.WaitForExit(5000)){$app.Kill()}}
}
