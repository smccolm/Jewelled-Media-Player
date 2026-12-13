param([string]$Executable,[switch]$PhysicalDrag)
if(!$Executable){. "$PSScriptRoot/../Env.ps1";$Executable="$PlayerRelease/Emerald.exe"}
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing
# Restrict native messages to the test player's HWND. WPF checks the pointer
# during capture, so temporarily position it and restore it unless the user moves it.
if(!('QueueInput' -as [type])){
 Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class QueueInput
{
    [StructLayout(LayoutKind.Sequential)] struct Point { public int x,y; }
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h,ref Point pt);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point pt);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point pt);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr extra);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int msg,IntPtr key,IntPtr data);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h,IntPtr target,uint flags);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
    public static void Drag(IntPtr h,int owner,int x,int y,int endY)
    {
        int pid;
        Point old,now;
        if(GetWindowThreadProcessId(h,out pid)==0||owner!=pid||h!=GetForegroundWindow()||
           GetAsyncKeyState(1)<0||!GetCursorPos(out old))throw new Exception("Requires idle foreground test window");
        bool down=false;
        try{
            for(int step=0;step<=10;step++){
                var pt=new Point{x=x,y=y+(endY-y)*step/10};
                if(WindowFromPoint(pt)!=h||GetForegroundWindow()!=h||!SetCursorPos(x,pt.y))
                    throw new Exception("Player obscured during drag");
                System.Threading.Thread.Sleep(55);
                if(!GetCursorPos(out now)||now.x!=x||now.y!=pt.y||WindowFromPoint(now)!=h)
                    throw new Exception("Pointer moved during test");
                if(step==0){
                    mouse_event(2,0,0,0,UIntPtr.Zero);
                    down=true;
                    System.Threading.Thread.Sleep(100);
                }
            }
        }finally{
            if(down)mouse_event(4,0,0,0,UIntPtr.Zero);
            System.Threading.Thread.Sleep(120);
            if(GetCursorPos(out now)&&now.x==x)SetCursorPos(old.x,old.y);
        }
    }
    public static void Click(IntPtr h,int owner,int x,int y)
    {
        var location=new Point{x=x,y=y};
        var pt=location;
        int pid;
        if(GetWindowThreadProcessId(h,out pid)==0||owner!=pid||!ScreenToClient(h,ref pt)||WindowFromPoint(location)!=h)throw new Exception("Invalid or obscured fixture window");
        IntPtr pos=(IntPtr)(pt.x | pt.y << 16);
        Point old,now;
        if(!GetCursorPos(out old)||!SetCursorPos(x,y))throw new Exception("Cannot position pointer");
        try{
            System.Threading.Thread.Sleep(70);
            if(!PostMessage(h,0x201,(IntPtr)1,pos))throw new Exception("Cannot press");
            System.Threading.Thread.Sleep(50);
            if(!PostMessage(h,0x202,IntPtr.Zero,pos))throw new Exception("Cannot release");
            System.Threading.Thread.Sleep(120);
        }finally{
            if(GetCursorPos(out now)&&now.x==x&&now.y==y)SetCursorPos(old.x,old.y);
        }
    }
}
'@
}
$program=(Resolve-Path -LiteralPath $Executable).Path
$cli=Join-Path (Split-Path $program) 'Emerald.Cli.exe'
$work=New-Item -ItemType Directory -Path "artifacts/results/click-$([Guid]::NewGuid().ToString('N').Substring(0,8))"
$fixtures=New-Item -ItemType Directory -Path "$($work.FullName)/artifacts/fixtures" -Force
foreach($name in 'First Light','Nightfall','Bluebird'){Copy-Item -LiteralPath artifacts/fixtures/tone.flac -Destination "$($fixtures.FullName)/$name.flac"}
$app=Start-Process -FilePath $program -ArgumentList '--test-profile' -WorkingDirectory $work.FullName -WindowStyle Normal -PassThru
function Read-PlayerState {(& $cli state get --json --test-profile | ConvertFrom-Json).result}
function Invoke-Edit([string]$command,[hashtable]$fields){
 $snapshot=Read-PlayerState
 $key=[Guid]::NewGuid().ToString('N')
 $reply=@{version=1;requestId=$key;action=$command;idempotencyKey=$key;expectedRevision=$snapshot.revision;args=$fields}|ConvertTo-Json -Compress -Depth 6|& $cli invoke --stdin --test-profile --json|ConvertFrom-Json
 if($reply.status -ne 'completed'){throw "$command failed $($reply.error)"}
}
function Find-Peer([string]$id){
 $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty,$id)
 $element=$window.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$condition)
 if(!$element -or $element.Current.IsOffscreen){throw "Expected visible element $id"}
 $element
}
function Invoke-Click([string]$id){
 $rect=(Find-Peer $id).Current.BoundingRectangle
 [QueueInput]::Click($app.MainWindowHandle,$app.Id,($rect.Left+$rect.Width/2),($rect.Top+$rect.Height/2))
}
function Invoke-Button([string]$id){
 $peer=Find-Peer $id
 $peer.SetFocus()
 $peer.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Save-PlayerView([string]$name){
 $app.Refresh()
 if($app.HasExited -or $window.Current.ProcessId -ne $app.Id){throw 'Player window closed'}
 $bounds=$window.Current.BoundingRectangle
 $image=[System.Drawing.Bitmap]::new([int]$bounds.Width,[int]$bounds.Height)
 $graphics=[System.Drawing.Graphics]::FromImage($image)
 try{
  $target=$graphics.GetHdc()
  try{
   if(![QueueInput]::PrintWindow($app.MainWindowHandle,$target,2)){throw 'Could not render test window'}
  }finally{$graphics.ReleaseHdc($target)}
  $image.Save((Join-Path (Resolve-Path artifacts/preview).Path "$name.png"),[System.Drawing.Imaging.ImageFormat]::Png)
 }finally{$graphics.Dispose();$image.Dispose()}
}
function Wait-Playback([string]$id,[string]$status){
 $watch=[Diagnostics.Stopwatch]::StartNew()
 do{
  $r=Read-PlayerState
  if($r.currentOccurrenceId -eq $id -and $r.state -eq $status){return $r}
  Start-Sleep -Milliseconds 70
 }while($watch.ElapsedMilliseconds -lt 5000)
 $selection=(& $cli ui tree --json --test-profile|ConvertFrom-Json).result.queueSelection
 throw "Expected $status on $id, got $($r.state) on $($r.currentOccurrenceId), selected $selection"
}
function Assert-Selected([string]$id){
 $ui=(& $cli ui tree --json --test-profile|ConvertFrom-Json).result
 if($ui.queueSelection.Count -ne 1 -or $ui.queueSelection[0] -ne $id){throw "Selection differs from clicked occurrence $id"}
}
try{
 $clock=[Diagnostics.Stopwatch]::StartNew()
 do{
  if($clock.ElapsedMilliseconds -gt 12000 -or $app.HasExited){throw 'Startup failed'}
  $app.Refresh()
  $initial=Read-PlayerState
 }while(!$initial.epoch -or $app.MainWindowHandle -eq [IntPtr]::Zero)
 if($initial.volume -ne 0){throw 'Test player must be muted'}
 $window=[System.Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
 $media=(& $cli media list --json --test-profile|ConvertFrom-Json).result
 $a,$b,$c=$media.mediaId
 Invoke-Edit 'layout.set' @{editorVisible=$false;queueVisible=$true}
 Invoke-Edit 'media.add' @{mediaIds=@($a,$b,$a,$c)}
 $ids=(Read-PlayerState).queue.rows.occurrenceId
 $gen=0
 $evidence=@()
 foreach($i in 0,1,2){
  Invoke-Click $ids[$i]
  $current=Wait-Playback $ids[$i] playing
  Assert-Selected $ids[$i]
  if($i -eq 1){Save-PlayerView 'clicked-row'}
  if($current.playbackGeneration -ne $gen+1){throw 'Expected one decoder open per new row'}
  $gen=$current.playbackGeneration
  $evidence+=@{clicked=$i;generation=$gen;state=$current.state;selection='single'}
 }
 Invoke-Click $ids[2]
 $current=Wait-Playback $ids[2] playing
 if($current.playbackGeneration -ne $gen){throw 'Repeated click restarted the current track'}
 Invoke-Button 'playback.toggle'
 $null=Wait-Playback $ids[2] paused
 Save-PlayerView 'focused-play'
 Invoke-Click $ids[2]
 $current=Wait-Playback $ids[2] playing
 if($current.playbackGeneration -ne $gen){throw 'Resume restarted the track'}
 Invoke-Button 'playback.next'
 $current=Wait-Playback $ids[3] playing
 Assert-Selected $ids[3]
 $gen=$current.playbackGeneration
 $selectionPattern=[System.Windows.Automation.SelectionItemPattern]::Pattern
 (Find-Peer $ids[0]).GetCurrentPattern($selectionPattern).Select()
 (Find-Peer $ids[1]).GetCurrentPattern($selectionPattern).AddToSelection()
 $ui=(& $cli ui tree --json --test-profile|ConvertFrom-Json).result
 if($ui.queueSelection.Count -ne 2){throw 'Could not select multiple rows for editing'}
 Save-PlayerView 'editing-rows'
 Invoke-Edit 'queue.move' @{occurrenceIds=@($ids[0],$ids[1]);beforeOccurrenceId=$ids[3]}
 $current=Wait-Playback $ids[3] playing
 if($current.playbackGeneration -ne $gen){throw 'Editing rows interrupted playback'}
 Invoke-Click $ids[1]
 $current=Wait-Playback $ids[1] playing
 Assert-Selected $ids[1]
 $dragResult='not run'
 if($PhysicalDrag){
  # Move a nonplaying occurrence up to the first row. Playback must stay on the same ID.
  $origin=(Find-Peer $ids[0]).Current.BoundingRectangle
  $destination=(Find-Peer $ids[2]).Current.BoundingRectangle
  [QueueInput]::Drag($app.MainWindowHandle,$app.Id,($origin.Left+$origin.Width/2),($origin.Top+$origin.Height/2),($destination.Top+$destination.Height/2))
  $state=Read-PlayerState
  if($state.queue.rows[0].occurrenceId -ne $ids[0]){throw 'Drag did not reorder the queue'}
  if($state.currentOccurrenceId -ne $ids[1] -or $state.playbackGeneration -ne $current.playbackGeneration -or $state.state -ne 'playing'){throw 'Drag interrupted playback'}
  $dragResult='reordered without changing playback'
 }
 Invoke-Edit 'window.exit' @{}
 if(!$app.WaitForExit(5000)){throw 'Exit timed out'}
 @{clicks=$evidence;duplicateOccurrence=$true;repeatClick='unchanged';resume='same generation';next='followed';multiEdit='uninterrupted';singleAfterMulti=$true;drag=$dragResult}|ConvertTo-Json -Depth 4|Set-Content artifacts/results/queue-click.json
 Get-Content artifacts/results/queue-click.json
}finally{
 if(!$app.HasExited){[void]$app.CloseMainWindow();if(!$app.WaitForExit(5000)){$app.Kill()}}
}
