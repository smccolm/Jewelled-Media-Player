using System.Runtime.InteropServices;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Screen=System.Windows.Forms.Screen;

namespace Emerald;

public partial class MainWindow
{
    [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr hwnd);
    NativeRect previousFrame;
    uint previousDpi;
    bool restorePanelSize;

    void WatchWindowSize()
    {
        var source=(HwndSource)PresentationSource.FromVisual(this);
        TrackFrame(source.Handle);
        source.AddHook(WindowSizeMessage);
        Closed+=(_,_)=>source.RemoveHook(WindowSizeMessage);
    }

    IntPtr WindowSizeMessage(IntPtr hwnd,int message,IntPtr edge,IntPtr data,ref bool handled)
    {
        const int positionChanged=0x47,sizing=0x214;
        if(message==positionChanged)TrackFrame(hwnd);
        if(message==sizing && previousDpi>0 && Divider.IsVisible)
        {
            // Stop the edge under the pointer at its own panel's minimum.
            double scale=previousDpi/96d;
            var box=Marshal.PtrToStructure<NativeRect>(data);
            int minWidth=(int)Math.Ceiling(scale*(Layout.Margins+Layout.Gap+
                (edge.ToInt32() is 1 or 4 or 7?Deck.ActualWidth+Layout.MinPlaylist:Editor.ActualWidth+Layout.MinMain)));
            if(edge.ToInt32() is 1 or 4 or 7)box.Left=Math.Min(box.Left,box.Right-minWidth);
            else if(edge.ToInt32() is 2 or 5 or 8)box.Right=Math.Max(box.Right,box.Left+minWidth);
            Marshal.StructureToPtr(box,data,false);
        }
        return IntPtr.Zero;
    }

    void TrackFrame(IntPtr hwnd)
    {
        if(IsZoomed(hwnd) || IsIconic(hwnd) || !GetWindowRect(hwnd,out var next))
        {
            previousDpi=0;
            return;
        }
        var dpi=GetDpiForWindow(hwnd);
        int before=previousFrame.Right-previousFrame.Left,after=next.Right-next.Left;
        // Include native border drags and accessibility resizes. Ignore moves,
        // automatic layout changes, DPI transitions and maximize/restore.
        if(!arranging && !restorePanelSize && dpi>0 && previousDpi==dpi && before!=after && WindowState==WindowState.Normal)
        {
            bool fromLeft=Math.Abs(next.Right-previousFrame.Right)<Math.Abs(next.Left-previousFrame.Left);
            s.Layout.ResizeWindow(before*96d/dpi,after*96d/dpi,fromLeft);
        }
        previousFrame=next;
        previousDpi=dpi;
    }

    void RestorePanelSize()
    {
        if(!restorePanelSize || WindowState!=WindowState.Normal)return;
        Dispatcher.InvokeAsync(()=>{
            if(!restorePanelSize || WindowState!=WindowState.Normal || closing)return;
            restorePanelSize=false;
            ApplyLayoutSize(false);
        });
    }

    internal void ResizePlaylists(double requested)
    {
        if(!Divider.IsVisible || !double.IsFinite(requested))return;
        var handle=new WindowInteropHelper(this).Handle;
        if(!GetWindowRect(handle,out var rect))return;
        var area=AreaFor(Screen.FromHandle(handle));
        var layout=s.Layout;
        double maxWidth=area.Work.Width/area.Scale-layout.MainWidth-Layout.Margins-Layout.Gap;
        layout.PlaylistWidth=Math.Clamp(requested,Layout.MinPlaylist,Math.Max(Layout.MinPlaylist,maxWidth));
        if(WindowState==WindowState.Normal)
        {
            arranging=true;
            try
            {
                // The divider follows the pointer. The whole window grows at
                // the right edge and shifts left only when it hits the work area.
                ApplyBounds(area,area.Fit(rect.Left,rect.Top,layout.WindowWidth(),
                    (rect.Bottom-rect.Top)/area.Scale,MinWidth,MinHeight,false));
            }
            finally{arranging=false;}
        }
        else restorePanelSize=true;
        ArrangeModules();
    }
}

// Unlike a GridSplitter, this grip changes the outer window width, so the
// adjacent deck never has to give up space to the playlist.
public sealed class PanelDivider : Thumb
{
    MainWindow Player=>(MainWindow)Window.GetWindow(this);
    double startX,startWidth;
    double PointerX=>PointToScreen(Mouse.GetPosition(this)).X;
    public PanelDivider()
    {
        DragStarted+=(_,_)=>{startX=PointerX;startWidth=Player.Editor.ActualWidth;};
        DragDelta+=(_,_)=>Player.ResizePlaylists(startWidth+(PointerX-startX)/VisualTreeHelper.GetDpi(this).DpiScaleX);
        DragCompleted+=(_,e)=>{if(e.Canceled)Player.ResizePlaylists(startWidth);};
        MouseDoubleClick+=(_,e)=>{Player.ResizePlaylists(Layout.DefaultPlaylist);e.Handled=true;};
    }
    void Move(double delta)=>Player.ResizePlaylists(Player.Editor.ActualWidth+delta);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if(e.Key is Key.Left or Key.Right){Move(e.Key==Key.Left?-8:8);e.Handled=true;}
        else if(e.Key==Key.Escape && IsDragging){CancelDrag();e.Handled=true;}
        else base.OnKeyDown(e);
    }
    protected override AutomationPeer OnCreateAutomationPeer()=>new DividerPeer(this);
    sealed class DividerPeer(PanelDivider grip):ThumbAutomationPeer(grip),ITransformProvider
    {
        public override object? GetPattern(PatternInterface pattern)=>pattern==PatternInterface.Transform?this:base.GetPattern(pattern);
        public bool CanMove=>true;
        public bool CanResize=>false;
        public bool CanRotate=>false;
        public void Move(double x,double y)=>grip.Move(x);
        public void Resize(double width,double height)=>throw new InvalidOperationException();
        public void Rotate(double degrees)=>throw new InvalidOperationException();
    }
}
