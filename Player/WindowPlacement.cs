using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using Screen=System.Windows.Forms.Screen;
using Pixels=System.Drawing.Rectangle;

namespace Emerald;

public partial class MainWindow
{
    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr window,out NativeRect rect);
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
    [DllImport("shcore.dll")]
    static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint dpiX,out uint dpiY);

    DisplayArea AreaFor(Screen display)
    {
        var b=display.Bounds;
        var monitor=MonitorFromPoint(new(b.Left+b.Width/2,b.Top+b.Height/2),0);
        double scale=monitor!=IntPtr.Zero && GetDpiForMonitor(monitor,0,out uint dpi,out _)==0 && dpi>0
            ?dpi/96d:VisualTreeHelper.GetDpi(this).DpiScaleX;
        return new(display.WorkingArea,scale);
    }

    void RememberDisplay()
    {
        var handle=new WindowInteropHelper(this).Handle;
        if(handle==IntPtr.Zero || !GetWindowRect(handle,out var rect))return;
        var display=Screen.FromHandle(handle);
        var area=AreaFor(display);
        s.Layout.Location=new(display.DeviceName,(rect.Left-area.Work.Left)/area.Scale,(rect.Top-area.Work.Top)/area.Scale);
    }

    void PlaceLayout(bool first,double height,double minHeight)
    {
        var layout=s.Layout;
        double width=layout.WindowWidth();
        double FitWidth(DisplayArea display)=>layout.WindowWidth(display.Work.Width/display.Scale);
        // Read both the monitor and the deck edge before adjusting constraints.
        // Even changing MinHeight can trigger a resize on the compact player.
        var handle=new WindowInteropHelper(this).Handle;
        NativeRect rect=default;
        bool current=!first && handle!=IntPtr.Zero && WindowState==WindowState.Normal && GetWindowRect(handle,out rect);
        MaxHeight=double.PositiveInfinity;
        MinHeight=minHeight;
        if(WindowState==WindowState.Maximized){restorePanelSize=true;return;}
        if(store==null){Width=width;Height=height;return;} // Offscreen fixture controls its own bounds.

        if(current)
        {
            var area=AreaFor(Screen.FromRectangle(Pixels.FromLTRB(rect.Left,rect.Top,rect.Right,rect.Bottom)));
            ApplyBounds(area,area.Fit(rect.Right,rect.Top,FitWidth(area),height,MinWidth,minHeight,true));
            return;
        }

        // A minimized window has a synthetic desktop position. Use the normal
        // restore rectangle instead. At startup prefer the last saved display.
        if(!first && WindowState==WindowState.Minimized && !RestoreBounds.IsEmpty && handle!=IntPtr.Zero)
        {
            var area=AreaFor(Screen.FromHandle(handle));
            ApplyBounds(area,area.Fit(area.Pixels(RestoreBounds.Right),area.Pixels(RestoreBounds.Top),
                FitWidth(area),height,MinWidth,minHeight,true));
            return;
        }
        if(layout.Location==null && layout.Left<=-90000)
        {
            var initial=AreaFor(Screen.FromPoint(System.Windows.Forms.Cursor.Position));
            Width=FitWidth(initial);
            Height=Math.Min(height,initial.Work.Height/initial.Scale);
            return;
        }
        var saved=layout.Location;
        var screen=Screen.AllScreens.FirstOrDefault(m=>m.DeviceName==saved?.Display);
        int x,y;
        DisplayArea target;
        if(saved!=null && screen!=null)
        {
            target=AreaFor(screen);
            x=target.Work.Left+target.Pixels(saved.X);
            y=target.Work.Top+target.Pixels(saved.Y);
        }
        else
        {
            // Older profiles only have global WPF coordinates. Screen selects
            // the nearest available display if the saved one was disconnected.
            double scale=VisualTreeHelper.GetDpi(this).DpiScaleX;
            x=(int)Math.Round(layout.Left*scale);y=(int)Math.Round(layout.Top*scale);
            target=AreaFor(Screen.FromRectangle(new(x,y,(int)(width*scale),(int)(height*scale))));
        }
        var restored=target.Fit(x,y,FitWidth(target),height,MinWidth,minHeight,false);
        WindowStartupLocation=WindowStartupLocation.Manual;
        ApplyBounds(target,restored);
        if(first)SourceInitialized+=(_,_)=>{
            if(WindowState==WindowState.Normal)ApplyBounds(target,restored);
        };
    }

    void ApplyBounds(DisplayArea area,Pixels bounds)
    {
        var handle=new WindowInteropHelper(this).Handle;
        // Move and size in one native operation. Separate changes to Width and
        // Left could temporarily cross a monitor boundary and change the DPI.
        const uint keepZOrderAndFocus=0x0004|0x0010;
        if(handle!=IntPtr.Zero && WindowState==WindowState.Normal &&
            SetWindowPos(handle,IntPtr.Zero,bounds.X,bounds.Y,bounds.Width,bounds.Height,keepZOrderAndFocus))return;
        Width=bounds.Width/area.Scale;Height=bounds.Height/area.Scale;
        Left=bounds.X/area.Scale;Top=bounds.Y/area.Scale;
    }

    void RestoreForDrag(Point pointer)
    {
        var screen=Screen.FromHandle(new WindowInteropHelper(this).Handle);
        var area=AreaFor(screen);
        var pixel=PointToScreen(pointer);
        double ratio=Math.Clamp(pointer.X/ActualWidth,0,1);
        WindowState=WindowState.Normal;
        int left=(int)Math.Round(pixel.X-ratio*area.Pixels(Width));
        ApplyBounds(area,area.Fit(left,area.Work.Top,Width,Height,MinWidth,MinHeight,false));
    }
}
