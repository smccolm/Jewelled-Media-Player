param([string]$Executable,[switch]$WidthsOnly,[switch]$EdgesOnly)
$ErrorActionPreference='Stop'
if(!$Executable){. "$PSScriptRoot/../Env.ps1";$Executable="$PlayerRelease/Emerald.exe"}
Add-Type -AssemblyName System.Windows.Forms,UIAutomationClient,UIAutomationTypes
if(!('PlayerMonitorTest' -as [type])){
 Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class PlayerMonitorTest {
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
 [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr hwnd);
 [StructLayout(LayoutKind.Sequential)] struct Point { public int X,Y; }
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam);
 public static int Hit(IntPtr hwnd,int x,int y){
   if(WindowFromPoint(new Point{X=x,Y=y})!=hwnd)return -1;
   return SendMessage(hwnd,0x84,IntPtr.Zero,(IntPtr)((x&65535)|(y<<16))).ToInt32();
 }
}
'@
}
$program=(Resolve-Path -LiteralPath $Executable).Path
$work=New-Item -ItemType Directory -Path "artifacts/results/screens-$([Guid]::NewGuid().ToString('N').Substring(0,8))"
$report=Join-Path $work.FullName 'monitors.json'
$results=[Collections.Generic.List[object]]::new()
$screens=@([System.Windows.Forms.Screen]::AllScreens | Sort-Object @{Expression='Primary';Descending=$true},DeviceName)
function Start-TestPlayer {
 $script:app=Start-Process -FilePath $program -ArgumentList '--test-profile' -WorkingDirectory $work.FullName -WindowStyle Normal -PassThru
 $clock=[Diagnostics.Stopwatch]::StartNew()
 do{
  Start-Sleep -Milliseconds 100
  $app.Refresh()
  if($app.HasExited -or $clock.ElapsedMilliseconds -gt 11000){throw 'Test player did not open'}
 }while(!$app.MainWindowHandle.ToInt64())
 $script:window=[System.Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
 $null=Find-TestButton 'playback.toggle'
 Start-Sleep -Milliseconds 230
}
function Stop-TestPlayer {
 if($app -and !$app.HasExited){
  [void]$app.CloseMainWindow()
  if(!$app.WaitForExit(5000)){$app.Kill();throw 'Test player did not close normally'}
 }
}
function Find-TestButton([string]$name){
 $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty,$name)
 $clock=[Diagnostics.Stopwatch]::StartNew()
 do{
  $matchesFound=$window.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)
  foreach($peer in $matchesFound){
   if(!$peer.Current.IsOffscreen -and $peer.Current.ProcessId -eq $app.Id){return $peer}
  }
  Start-Sleep -Milliseconds 80
 }while($clock.ElapsedMilliseconds -lt 3500)
 throw "Missing $name"
}
function Switch-TestPanel([string]$name){
 $list=if($name -eq 'editor.toggle'){'PlaylistRows'}else{'QueueRows'}
 $query=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty,$list)
 $beforeList=$window.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$query)
 $wasVisible=$null -ne $beforeList -and !$beforeList.Current.IsOffscreen
 $button=Find-TestButton $name
 $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
 Start-Sleep -Milliseconds 320
 $afterList=$window.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$query)
 $visible=$null -ne $afterList -and !$afterList.Current.IsOffscreen
 if($wasVisible -eq $visible){throw "The $name command did not change panel visibility"}
}
function Place-TestPlayer([int]$x,[int]$y){
 if($window.Current.ProcessId -ne $app.Id -or ![PlayerMonitorTest]::SetWindowPos($app.MainWindowHandle,[IntPtr]::Zero,$x,$y,0,0,0x15)){throw 'Could not position the test player'}
 Start-Sleep -Milliseconds 220
}
function Set-TestWidth([int]$delta,[switch]$FromLeft){
 $box=$window.Current.BoundingRectangle
 $offset=[int]($delta*[PlayerMonitorTest]::GetDpiForWindow($app.MainWindowHandle)/96)
 $x=$box.Left
 if($FromLeft){$x-=$offset}
 if($window.Current.ProcessId -ne $app.Id -or ![PlayerMonitorTest]::SetWindowPos($app.MainWindowHandle,[IntPtr]::Zero,$x,$box.Top,($box.Width+$offset),$box.Height,0x14)){throw 'Could not resize the test player'}
 Start-Sleep -Milliseconds 240
}
function Check-TestWidths([string]$step,[double]$main,[double]$side,[string]$position){
 $layout=(& $cli state get --json --test-profile | ConvertFrom-Json).result.layout
 $expected=if($position -eq 'left'){$side}elseif($position -eq 'below'){$main}else{0}
 $ok=$layout -and [Math]::Abs($layout.mainWidth-$main) -le 1 -and [Math]::Abs($layout.playlistWidth-$side) -le 1 -and
     [Math]::Abs($layout.deckWidth-$main) -le 1 -and [Math]::Abs($layout.editorWidth-$expected) -le 1 -and
     $layout.sideBySide -eq ($position -eq 'left') -and (!$layout.queueVisible -or [Math]::Abs($layout.queueWidth-$main) -le 1)
 $results.Add([ordered]@{step=$step;expectedMain=$main;expectedSide=$side;placement=$position;layout=$layout;passed=$ok})
 $results | ConvertTo-Json -Depth 5 | Set-Content $report
 if(!$ok){throw "$step expected $main / $side, $position. Got $($layout|ConvertTo-Json -Compress). See $report"}
}
function Test-Widths {
 $cli=Join-Path (Split-Path $program) 'Emerald.Cli.exe'
 if(!(Test-Path $cli)){throw 'Run the width checks against the published player and its adjacent CLI'}
 Check-TestWidths 'default' 472 455 left
 Switch-TestPanel 'editor.toggle'
 Set-TestWidth 140
 Check-TestWidths 'resize main alone' 612 455 hidden
 Switch-TestPanel 'editor.toggle'
 Check-TestWidths 'reopen playlists' 612 455 left
 Set-TestWidth 76 -FromLeft
 Check-TestWidths 'resize left edge' 612 531 left
 Set-TestWidth 48
 Check-TestWidths 'resize right edge' 660 531 left
 $grip=Find-TestButton 'Divider'
 $grip.GetCurrentPattern([System.Windows.Automation.TransformPattern]::Pattern).Move(-45,0)
 Start-Sleep -Milliseconds 250
 Check-TestWidths 'resize divider' 660 486 left
 Switch-TestPanel 'editor.toggle'
 Check-TestWidths 'hide playlists' 660 486 hidden
 Switch-TestPanel 'editor.toggle'
 Check-TestWidths 'restore left width' 660 486 left
 Switch-TestPanel 'queue.toggle'
 Check-TestWidths 'stack playlists' 660 486 below
 Set-TestWidth -64
 Check-TestWidths 'resize while stacked' 596 486 below
 Switch-TestPanel 'editor.toggle'
 Check-TestWidths 'compact player' 596 486 hidden
 Switch-TestPanel 'editor.toggle'
 Check-TestWidths 'restore stack' 596 486 below
 Stop-TestPlayer
 Start-TestPlayer
 Check-TestWidths 'reopen stacked' 596 486 below
 Switch-TestPanel 'queue.toggle'
 Check-TestWidths 'restore both widths' 596 486 left
 Stop-TestPlayer
 Start-TestPlayer
 Check-TestWidths 'reopen side by side' 596 486 left
 $toggleMax='window.maximize'
 (Find-TestButton $toggleMax).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
 Start-Sleep -Milliseconds 350
 Switch-TestPanel 'editor.toggle'
 (Find-TestButton $toggleMax).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
 Start-Sleep -Milliseconds 450
 Check-TestWidths 'restore after maximizing and hiding playlists' 596 486 hidden
 Switch-TestPanel 'editor.toggle'
 Check-TestWidths 'restore left width after maximize' 596 486 left
 Copy-Item -LiteralPath $report -Destination 'artifacts/results/widths.json'
 Write-Output "Verified $($results.Count) width checks, including two restarts"
}
function Check-Edges([string]$layout,[int]$cuts){
 $box=$window.Current.BoundingRectangle
 $scale=[PlayerMonitorTest]::GetDpiForWindow($app.MainWindowHandle)/96
 $width=$box.Width/$scale
 $height=$box.Height/$scale
 $points=[ordered]@{}
 function Test-Point([string]$name,[double]$x,[double]$y,[int]$expected) {
  $hit=[PlayerMonitorTest]::Hit($app.MainWindowHandle,[int]($box.Left+$scale*$x),[int]($box.Top+$scale*$y))
  if($hit -ne $expected){throw "$layout $name at $x,$y expected $expected but got $hit"}
  $points[$name]=$hit
 }
 # -1 means the player gives way to the window behind it. WM_NCHITTEST
 # returns 1 for client content and 10 through 17 for the resize grips.
 Test-Point 'deck' ($width-80) 70 1
 Test-Point 'top left' 5 5 -1
 Test-Point 'top right' ($width-6) 5 -1
 Test-Point 'bottom left' 5 ($height-6) -1
 Test-Point 'bottom right' ($width-6) ($height-6) -1
 if($cuts -gt 4){
  $join=if($layout -eq 'playlists'){201}else{199}
  Test-Point 'right join' ($width-6) $join -1
  if($cuts -eq 6){Test-Point 'left join' 5 $join -1}
  else{
   $divider=(Find-TestButton 'Divider').Current.BoundingRectangle
   $mid=($divider.Left+$divider.Width/2-$box.Left)/$scale
   Test-Point 'top join' $mid 5 -1
   Test-Point 'bottom join' $mid ($height-6) -1
   Test-Point 'divider' $mid 90 1
   Test-Point 'inside join' ($mid+4) $join 1
  }
 }
 Test-Point 'left grip' 6 80 10
 Test-Point 'right grip' ($width-7) 80 11
 Test-Point 'top grip' ($width-80) 6 12
 Test-Point 'bottom grip' ($width-80) ($height-7) 15
 Test-Point 'top left grip' 7 11 13
 Test-Point 'top right grip' ($width-8) 11 14
 Test-Point 'bottom left grip' 7 ($height-12) 16
 Test-Point 'bottom right grip' ($width-8) ($height-12) 17
 $results.Add([ordered]@{layout=$layout;transparent=$cuts;hits=$points})
 Write-Output "Verified $cuts transparent cutouts and resize grips in $layout"
}
function Check-Placement([string]$step,[double]$right,[double]$top){
 $rect=$window.Current.BoundingRectangle
 $actual=[System.Windows.Forms.Screen]::FromHandle($app.MainWindowHandle)
 $expectX=[Math]::Clamp([double]($right-$rect.Width),[double]$area.Left,[Math]::Max([double]$area.Left,$area.Right-$rect.Width))
 $expectY=[Math]::Clamp([double]$top,[double]$area.Top,[Math]::Max([double]$area.Top,$area.Bottom-$rect.Height))
 $ok=$actual.DeviceName -eq $screen.DeviceName -and [Math]::Abs($rect.Left-$expectX) -le 2 -and [Math]::Abs($rect.Top-$expectY) -le 2
 $results.Add([ordered]@{step=$step;target=$screen.DeviceName;actual=$actual.DeviceName;dpi=[PlayerMonitorTest]::GetDpiForWindow($app.MainWindowHandle);x=$rect.Left;y=$rect.Top;width=$rect.Width;height=$rect.Height;expectedX=$expectX;expectedY=$expectY;passed=$ok})
 $results | ConvertTo-Json | Set-Content $report
 if(!$ok){throw "$step on $($screen.DeviceName) expected $expectX,$expectY but got $($rect.Left),$($rect.Top) on $($actual.DeviceName). See $report"}
}
try{
 Start-TestPlayer
 if($EdgesOnly){
  # WindowFromPoint needs an uncovered test window.
  (Find-TestButton 'playback.toggle').SetFocus()
  Start-Sleep -Milliseconds 450
  Check-Edges 'full' 7
  Switch-TestPanel 'editor.toggle'
  Check-Edges 'queue' 6
  Switch-TestPanel 'queue.toggle'
  Check-Edges 'compact' 4
  Switch-TestPanel 'editor.toggle'
  Check-Edges 'playlists' 6
  Switch-TestPanel 'queue.toggle'
  Set-TestWidth 60 -FromLeft
  Check-Edges 'resized full' 7
  $results | ConvertTo-Json -Depth 4 | Set-Content 'artifacts/results/edges.json'
  return
 }
 if($WidthsOnly){Test-Widths;return}
 foreach($screen in $screens){
  $area=$screen.WorkingArea
  $r=$window.Current.BoundingRectangle
  Place-TestPlayer ($area.Left+[Math]::Max(0,($area.Width-$r.Width)/2)) ($area.Top+30)
  if([System.Windows.Forms.Screen]::FromHandle($app.MainWindowHandle).DeviceName -ne $screen.DeviceName){throw 'Monitor move failed'}
  foreach($panel in 'editor.toggle','queue.toggle','editor.toggle','queue.toggle'){
   $before=$window.Current.BoundingRectangle
   Switch-TestPanel $panel
   Check-Placement $panel $before.Right $before.Top
  }
  foreach($panel in 'queue.toggle','editor.toggle'){
   $before=$window.Current.BoundingRectangle
   Switch-TestPanel $panel
   Check-Placement "reverse $panel" $before.Right $before.Top
  }
  $compact=$window.Current.BoundingRectangle
  Place-TestPlayer ($area.Left+8) ($area.Bottom-$compact.Height-8)
  foreach($panel in 'queue.toggle','editor.toggle'){
   $before=$window.Current.BoundingRectangle
   Switch-TestPanel $panel
   Check-Placement "edge $panel" $before.Right $before.Top
  }
  $last=$window.Current.BoundingRectangle
  Stop-TestPlayer
  Start-TestPlayer
  Check-Placement 'restart' $last.Right $last.Top
  Write-Output "Passed panel and restart checks on $($screen.DeviceName)"
 }
 Stop-TestPlayer
 Copy-Item -LiteralPath $report -Destination 'artifacts/results/monitors.json'
 Write-Output "Verified $($results.Count) placements on $($screens.Count) monitor(s)"
}finally{Stop-TestPlayer}
