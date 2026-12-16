param([string]$Player,[string]$Frame,[string]$Viewbox)
. "$PSScriptRoot/../Env.ps1"
if(!$Player){$Player=$PlayerRelease}
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsFormsIntegration,System.Windows.Forms
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class VideoTest {
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
 public static void KeepOffDesktop(IntPtr h) {
  int on=1;
  Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(h,13,ref on,4));
 }
 public static int Hit(IntPtr h,int x,int y) => (int)SendMessage(h,0x84,IntPtr.Zero,(IntPtr)((x&65535)|(y<<16)));
}
'@
$dir=(Resolve-Path -LiteralPath $Player).Path
foreach($dll in 'Emerald.Core','CommunityToolkit.Mvvm','Emerald'){
 $null=[Reflection.Assembly]::LoadFrom("$dir/$dll.dll")
}
$flags=[Reflection.BindingFlags]'Instance,Public,NonPublic'
$surface=[Windows.Forms.Panel]::new()
$original=$surface.Handle
$window=[Activator]::CreateInstance([Emerald.VideoWindow],$flags,$null,@($surface),$null)
$window.ShowInTaskbar=$false
$window.ShowActivated=$false
$window.WindowStartupLocation='Manual'
$window.Left=-10000
$window.Top=0
$picture=$window.FindName('Picture')
$trim=$window.FindName('Trim')
$folder=New-Item -ItemType Directory -Force -Path artifacts/preview
function Update-VideoLayout {
 $window.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)
 $window.UpdateLayout()
 if($surface.Handle -ne $original){throw 'Native video handle changed'}
}
function Save-VideoFrame([string]$name){
 Update-VideoLayout
 $root=$window.Content
 $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new($root.ActualWidth,$root.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32)
 $bitmap.Render($root)
 $png=[Windows.Media.Imaging.PngBitmapEncoder]::new()
 $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
 $file=[IO.File]::Create((Join-Path $folder.FullName "$name.png"))
 try{$png.Save($file)}finally{$file.Dispose()}
 $close=$window.FindName('Quit')
 $at=$close.TranslatePoint([Windows.Point]::new(0,0),$root)
 if($at.X+$close.ActualWidth -gt $root.ActualWidth-7){throw "Clipped close button at $at"}
 Write-Output "$name  $($root.RenderSize)  picture $($picture.RenderSize)  close $at"
}
function Test-VideoHit($control,$x,$y,$expected){
 $pt=$control.PointToScreen([Windows.Point]::new($x,$y))
 $hit=[VideoTest]::Hit($handle,$pt.X,$pt.Y)
 if($hit -ne $expected){throw "Hit test at $pt returned $hit instead of $expected"}
}
function Invoke-VideoButton([string]$name){
 $window.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
 Update-VideoLayout
}
try{
 # RenderTargetBitmap sees WPF visuals only. Fill the host's rectangle
 # with an optional sample frame for checking the composition.
 $placeholder=[Windows.Controls.Border]::new()
 $placeholder.Margin=$picture.Margin
 $placeholder.Background=[Windows.Media.Brushes]::Black
 if($Frame){
  $brush=[Windows.Media.ImageBrush]::new([Windows.Media.Imaging.BitmapImage]::new([uri](Resolve-Path -LiteralPath $Frame).Path))
  $brush.Stretch='Uniform'
  if($Viewbox){$brush.ViewboxUnits='Absolute';$brush.Viewbox=[Windows.Rect]::Parse($Viewbox)}
  $placeholder.Background=$brush
 }
 $window.Content.Children.Insert(1,$placeholder)
 $window.Show()
 Save-VideoFrame 'video-window'
 if($picture.ActualWidth -ne 800 -or $picture.ActualHeight -ne 450){throw 'Unexpected picture dimensions'}
 if($Frame -and $Viewbox){
  $window.Width=$brush.Viewbox.Width+24
  $window.Height=$brush.Viewbox.Height+68
  Save-VideoFrame 'video-preview'
 }
 $handle=[Windows.Interop.WindowInteropHelper]::new($window).Handle
 Test-VideoHit $trim 1 92 10
 Test-VideoHit $trim 100 26 2
 foreach($key in 'Emblem','Expand','Minimize','Maximize','Quit'){Test-VideoHit $window.FindName($key) 16 15 1}
 $transport=[Emerald.VideoWindow].GetMethod('ShowPlayback',$flags)
 $transport.Invoke($window,@($true))
 if($window.FindName('Emblem').Mark -ne 'pause'){throw 'Play glyph missed playback'}
 $transport.Invoke($window,@($false))
 $bling=[Emerald.VideoWindow].GetMethod('SetBling',$flags)
 $timer=[Emerald.VideoWindow].GetField('sparkle',$flags).GetValue($window)
 $bling.Invoke($window,@($true))
 if($timer.IsEnabled -ne ([Windows.SystemParameters]::ClientAreaAnimation -and ![Windows.SystemParameters]::HighContrast)){throw 'Animation settings ignored'}
 $bling.Invoke($window,@($false))
 if($timer.IsEnabled){throw 'Bling disabled with sparkle timer still running'}
 $window.Width=$window.MinWidth
 $window.Height=$window.MinHeight
 Save-VideoFrame 'video-small'
 $window.Width=1184
 $window.Height=720
 Save-VideoFrame 'video-wide'
 $window.Hide()
 $window.Show()
 Update-VideoLayout
 # Exercise the real display dimensions without putting the test window
 # over the user's desktop or sending input to any other application.
 [VideoTest]::KeepOffDesktop($handle)
 $screen=[Windows.Forms.Screen]::FromHandle($handle)
 $size=$surface.Size
 Invoke-VideoButton Expand
 Write-Output "Fullscreen $($surface.Size) display $($screen.Bounds.Size)"
 if($trim.IsVisible -or $surface.Size -ne $screen.Bounds.Size){throw 'Fullscreen picture missed a screen edge'}
 $toggle=[Emerald.VideoWindow].GetMethod('Fullscreen',$flags)
 $source=[Windows.PresentationSource]::FromVisual($window)
 $escape=[Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,$source,0,[Windows.Input.Key]::Escape)
 $escape.RoutedEvent=[Windows.Input.Keyboard]::PreviewKeyDownEvent
 $window.RaiseEvent($escape)
 if(!$escape.Handled){throw 'Escape did not exit fullscreen'}
 Update-VideoLayout
 if(!$trim.IsVisible -or $surface.Size -ne $size){throw 'Window size not restored'}
 Invoke-VideoButton Maximize
 $top=$trim.PointToScreen([Windows.Point]::new(0,0))
 $bottom=$trim.PointToScreen([Windows.Point]::new($trim.ActualWidth,$trim.ActualHeight))
 Write-Output "Maximized $($window.RenderSize), trim $top to $bottom, area $($screen.WorkingArea)"
 $area=$screen.WorkingArea
 if($top.X -lt $area.Left-1 -or $top.Y -lt $area.Top-1 -or $bottom.X -gt $area.Right+1 -or $bottom.Y -gt $area.Bottom+1){throw 'Maximized trim is clipped'}
 if($window.WindowState -ne 'Maximized' -or $window.FindName('Maximize').Mark -ne 'restore'){throw 'Maximize failed'}
 Invoke-VideoButton Expand
 $toggle.Invoke($window,$null)
 Update-VideoLayout
 if($window.WindowState -ne 'Maximized' -or !$trim.IsVisible){throw 'Maximized state lost after fullscreen'}
 Invoke-VideoButton Maximize
 if($surface.Size -ne $size){throw 'Restore bounds changed after fullscreen'}
 Write-Output 'Video handle, resizing, title drag, buttons, maximize and fullscreen passed.'
}finally{$window.Close()}
