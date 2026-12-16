param([string]$Player)
. "$PSScriptRoot/../Env.ps1"
if(!$Player){$Player=$PlayerRelease}
# Use a fresh STA process. An in-memory player with no store starts no worker
# and reads no profile. WPF does its own hit testing without moving the pointer.
Add-Type -AssemblyName PresentationFramework,PresentationCore
$dir=(Resolve-Path -LiteralPath $Player).Path
foreach($dll in 'Emerald.Core','CommunityToolkit.Mvvm','TagLibSharp','Emerald'){
 $null=[Reflection.Assembly]::LoadFrom("$dir/$dll.dll")
}
$app=[Windows.Application]::new()
$skin=[Windows.ResourceDictionary]::new()
$skin.set_Source([uri]'pack://application:,,,/Emerald;component/Skin.xaml')
$app.Resources=$skin
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new())
$state=[Emerald.Core.Session]::new()
$state.ReducedMotion=$true
$mix=$state.Create('Mix',[Emerald.Core.Song[]]@([Emerald.Core.Song]::new('A','A'),[Emerald.Core.Song]::new('B','B')))
$other=$state.Create('Other',$null,$false)
$state.Load($mix)
$state.Position=1000
$current=$state.CurrentId
$queueRevision=$state.Queue.Revision
$flags=[Reflection.BindingFlags]'Instance,Public,NonPublic'
$window=[Activator]::CreateInstance([Emerald.MainWindow],$flags,$null,@($state,$null,$true),$null)
$window.ShowInTaskbar=$false
$window.ShowActivated=$false
$window.WindowStartupLocation='Manual'
$window.Left=-10000
$window.Top=0

function Send-MediaDrop($area,$data,[Windows.DragDropEffects]$expected='Copy',[double]$y=18){
 $window.UpdateLayout()
 $pos=$area.PointToScreen([Windows.Point]::new($area.ActualWidth/2,$y))
 $point=([long]$pos.Y -shl 32) -bor ([long]$pos.X -band 0xFFFFFFFFL)
 foreach($op in 'OleDragEnter','OleDragOver','OleDrop'){
  $values=if($op -eq 'OleDragOver'){@(1,$point,3)}else{@($data,1,$point,3)}
  $method=$targetType.GetMethod("MS.Win32.UnsafeNativeMethods.IOleDropTarget.$op",$flags)
  $null=$method.Invoke($target,$values)
  if($values[-1] -ne [int]$expected){throw "$op on $($area.Name) expected $expected, got $($values[-1])"}
 }
}
function Wait-MediaImport {
 $watch=[Diagnostics.Stopwatch]::StartNew()
 while([Emerald.MainWindow].GetField('scan',$flags).GetValue($window)){
  if($watch.ElapsedMilliseconds -gt 5000){throw 'Media scan did not complete'}
  $window.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)
  Start-Sleep -Milliseconds 10
 }
}
function New-RowDrag($listId,$song){
 $rowType=[Emerald.MainWindow].GetNestedType('DragRows',[Reflection.BindingFlags]::NonPublic)
 $rows=[Activator]::CreateInstance($rowType,$flags,$null,@($listId,[string[]]@($song.Id)),$null)
 [Windows.DataObject]::new('Emerald.Rows',$rows)
}
try{
 $window.Show()
 $window.UpdateLayout()
 $handle=[Windows.Interop.WindowInteropHelper]::new($window).Handle
 $targetType=[Windows.DragDrop].Assembly.GetType('System.Windows.OleDropTarget')
 $target=[Activator]::CreateInstance($targetType,$flags,$null,@($handle),$null)
 $names=$window.FindName('Names')
 $edits=$window.FindName('Edits')
 $tracks=$window.FindName('Tracks')
 $files=[string[]]@((Resolve-Path 'artifacts/fixtures/tone.flac').Path,(Resolve-Path 'artifacts/fixtures/pcm16.wav').Path)
 $import=[Windows.DataObject]::new([Windows.DataFormats]::FileDrop,$files)
 Send-MediaDrop $edits $import
 Wait-MediaImport
 if(($mix.Rows.Path -join ',') -ne "A,B,$($files -join ',')" -or !$mix.Dirty -or $mix.Saved.Count -ne 2){throw 'File drop did not append to the draft in order'}
 $mix.Undo($false)
 if($mix.Dirty -or $mix.Rows.Count -ne 2){throw 'One undo should remove the whole file drop'}
 $mix.Undo($true)
 $fromQueue=New-RowDrag $null $state.Queue.Rows[1]
 Send-MediaDrop $edits $fromQueue
 if($mix.Rows.Count -ne 5 -or $mix.Rows[-1].MediaId -ne $state.Queue.Rows[1].MediaId -or $mix.Rows[-1].Id -eq $state.Queue.Rows[1].Id){throw 'Queue row did not append a fresh copy'}
 Send-MediaDrop $edits $fromQueue -y ($edits.ActualHeight-20)
 Send-MediaDrop $window.FindName('EditorHeader') $fromQueue
 if($mix.Rows.Count -ne 7){throw 'Blank area or header missed the playlist'}
 $window.UpdateLayout()
 Send-MediaDrop $names.ItemContainerGenerator.ContainerFromIndex(1) $fromQueue
 if($other.Rows.Count -ne 1 -or $state.Editor -ne $mix){throw 'Drop on another name changed the selection or targeted the wrong list'}
 $window.UpdateLayout()
 Send-MediaDrop $names.ItemContainerGenerator.ContainerFromIndex(1) (New-RowDrag $mix.Id $mix.Rows[0])
 if(($other.Rows.Path -join ',') -ne 'B,A' -or $mix.Rows.Count -ne 7){throw 'Cross-playlist copy failed'}
 Send-MediaDrop $edits $import
 $names.SelectedItem=$other
 Wait-MediaImport
 if($mix.Rows.Count -ne 9 -or $other.Rows.Count -ne 2){throw 'Changing playlists redirected the scan'}
 Send-MediaDrop $edits (New-RowDrag $other.Id $other.Rows[1]) Move
 if(($other.Rows.Path -join ',') -ne 'A,B'){throw 'Playlist reorder failed'}
 $window.UpdateLayout()
 Send-MediaDrop $names.ItemContainerGenerator.ContainerFromIndex(0) $import
 Wait-MediaImport
 if($mix.Rows.Count -ne 11 -or $state.Editor -ne $other){throw 'File drop on a name missed its target'}
 $empty=$state.Create('Empty',$null,$false)
 $state.SelectedId=$empty.Id
 $null=[Emerald.MainWindow].GetMethod('Refresh',$flags).Invoke($window,$null)
 $window.UpdateLayout()
 Send-MediaDrop $window.FindName('AddToEditor') $import
 Wait-MediaImport
 if(($empty.Rows.Path -join ',') -ne ($files -join ',')){throw 'Empty playlist missed the drop'}
 $state.SelectedId=$null
 $null=[Emerald.MainWindow].GetMethod('Refresh',$flags).Invoke($window,$null)
 Send-MediaDrop $edits $import None
 if($state.Queue.Revision -ne $queueRevision -or $state.CurrentId -ne $current -or $state.Position -ne 1000){throw 'Drop changed the queue or playback'}
 Send-MediaDrop $tracks $fromQueue Move
 if(($state.Queue.Rows.Path -join ',') -ne 'B,A' -or $state.CurrentId -ne $current){throw 'Queue reorder failed'}
 Write-Output 'Playlist file and row drops, undo, target selection, playback position and reordering passed.'
}finally{$window.Close()}
