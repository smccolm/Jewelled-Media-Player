param([string]$Executable,[switch]$Shortcut)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$program=(Resolve-Path $Executable).Path
$work=New-Item -ItemType Directory -Path "artifacts/results/desktop-$([Guid]::NewGuid().ToString('N').Substring(0,8))"
$app=Start-Process -FilePath $program -ArgumentList '--test-profile' -WorkingDirectory $work.FullName -PassThru -WindowStyle Normal
$deadline=[DateTime]::UtcNow.AddSeconds(12)
try{
 do{
  Start-Sleep -Milliseconds 100
  $app.Refresh()
  if($app.HasExited){throw 'Player exited during startup'}
  if([DateTime]::UtcNow -gt $deadline){throw 'No interactive window'}
 }while($app.MainWindowHandle -eq [IntPtr]::Zero)
 $window=[System.Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
 function Get-PlayerElement([string]$Id){
  $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty,$Id)
  $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$condition)
 }
 function Wait-PlayerElement([string]$Id){
  $timer=[Diagnostics.Stopwatch]::StartNew()
  do{
   $item=Get-PlayerElement $Id
   if($null -ne $item -and !$item.Current.IsOffscreen){return $item}
   Start-Sleep -Milliseconds 90
  }while($timer.ElapsedMilliseconds -lt 5000)
  throw "No visible control $Id"
 }
 function Invoke-PlayerElement([string]$Id){
  $control=Wait-PlayerElement $Id
  $control.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
  Start-Sleep -Milliseconds 280
 }
 $null=Wait-PlayerElement 'playback.toggle'
 if($Shortcut){
  if($window.Current.ProcessId -ne $app.Id){throw 'Unexpected test window'}
  (Wait-PlayerElement 'playback.toggle').SetFocus()
  Start-Sleep -Milliseconds 250
  Add-Type -AssemblyName System.Windows.Forms
  if(!('PlayerKeyTest' -as [type])){
   Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class PlayerKeyTest {
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int code);
}
'@
  }
  $cli=Join-Path (Split-Path $program) 'Emerald.Cli.exe'
  function Confirm-PlayerShortcut([bool]$expected){
   $before=(& $cli state get --json --test-profile | ConvertFrom-Json).result
   if($null -eq $before.bling -or $before.bling -eq $expected){throw 'Unexpected initial effects preference'}
   foreach($key in 16,17,18,66,91,92){
    if([PlayerKeyTest]::GetAsyncKeyState($key) -lt 0){throw 'Keyboard in use'}
   }
   $app.Refresh()
   if($app.HasExited -or $app.MainWindowHandle -eq [IntPtr]::Zero -or [PlayerKeyTest]::GetForegroundWindow() -ne $app.MainWindowHandle){throw 'Test player must be in front'}
   [System.Windows.Forms.SendKeys]::SendWait('^%b')
   Start-Sleep -Milliseconds 150
   $after=(& $cli state get --json --test-profile | ConvertFrom-Json).result
   if($after.bling -ne $expected -or $after.revision -ne ($before.revision+1)){throw 'Expected exactly one change from Ctrl+Alt+B'}
   Write-Output "Ctrl+Alt+B passed, bling=$expected"
  }
  Confirm-PlayerShortcut $false
 }
 $divider=Wait-PlayerElement 'LengthDivider'
 $oldX=$divider.Current.BoundingRectangle.Left
 $divider.GetCurrentPattern([System.Windows.Automation.TransformPattern]::Pattern).Move(-20,0)
 $clock=[Diagnostics.Stopwatch]::StartNew()
 while($divider.Current.BoundingRectangle.Left -ge $oldX){
  if($clock.ElapsedMilliseconds -gt 2000){throw 'Length divider did not move left'}
  Start-Sleep -Milliseconds 40
 }
 $peers=$window.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
 $inventory=foreach($peer in $peers){
   [PSCustomObject]@{Id=$peer.Current.AutomationId;Name=$peer.Current.Name;Type=$peer.Current.ControlType.ProgrammaticName;Patterns=@($peer.GetSupportedPatterns().ProgrammaticName)}
 }
 $inventory|ConvertTo-Json -Depth 5|Set-Content artifacts/results/UIA.json
 $vol=(Wait-PlayerElement 'Volume').GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern)
 $vol.SetValue(26)
 if($vol.Current.Value -ne 26){throw 'Volume mismatch'}
 Invoke-PlayerElement 'playlist.new'
 $name=Wait-PlayerElement 'NewPlaylistName'
 $name.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('UIA Playlist')
 if($Shortcut){
  $name.SetFocus()
  Confirm-PlayerShortcut $true
 }
 if($name.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value -ne 'UIA Playlist'){throw 'Name mismatch'}
 Invoke-PlayerElement 'editor.toggle'
 $null=Wait-PlayerElement 'QueueRows'
 Invoke-PlayerElement 'queue.toggle'
 if($window.Current.BoundingRectangle.Width/$window.Current.BoundingRectangle.Height -lt 2){throw 'Deck aspect ratio'}
 Invoke-PlayerElement 'editor.toggle'
 $null=Wait-PlayerElement 'PlaylistRows'
 Invoke-PlayerElement 'queue.toggle'
 $null=Wait-PlayerElement 'PlaylistRows'
 $null=Wait-PlayerElement 'QueueRows'
 Invoke-PlayerElement 'window.exit'
 if(!$app.WaitForExit(5000)){throw 'Exit timed out'}
 Write-Output "Passed. Captured $($inventory.Count) automation peers."
}finally{
 if(!$app.HasExited){[void]$app.CloseMainWindow();if(!$app.WaitForExit(4000)){$app.Kill()}}
}
