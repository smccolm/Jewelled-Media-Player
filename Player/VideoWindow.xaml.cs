using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Forms.Integration;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Pixels=System.Drawing.Rectangle;

namespace Emerald;

public partial class VideoWindow : Window
{
    readonly DispatcherTimer sparkle=new(DispatcherPriority.Background);
    readonly WindowChrome chrome;
    readonly Thickness trimWidth;
    readonly JewelButton[] buttons;
    bool full,wasMaximized,bling,alternate;
    Pixels restore;
    IntPtr Handle=>new WindowInteropHelper(this).Handle;

    internal VideoWindow(Forms.Panel surface)
    {
        InitializeComponent();
        Title=Program.Name;
        Caption.Text=Title;
        buttons=[Emblem,Expand,Minimize,Maximize,Quit];
        chrome=WindowChrome.GetWindowChrome(this);
        trimWidth=Picture.Margin;
        Picture.Child=surface;
        surface.DoubleClick+=(_,_)=>Fullscreen();
        ElementHost.EnableModelessKeyboardInterop(this);
        SizeChanged+=(_,_)=>FitFrame();
        StateChanged+=(_,_)=>{
            bool maximized=WindowState==WindowState.Maximized;
            Maximize.Mark=maximized?"restore":"max";
            string action=maximized?"Restore":"Maximize";
            Maximize.ToolTip=action;
            AutomationProperties.SetName(Maximize,action);
            FitFrame();
            UpdateLighting();
        };
        IsVisibleChanged+=(_,_)=>UpdateLighting();
        SystemParameters.StaticPropertyChanged+=PreferencesChanged;
        Closed+=(_,_)=>{sparkle.Stop();SystemParameters.StaticPropertyChanged-=PreferencesChanged;};
        sparkle.Tick+=(_,_)=>{
            sparkle.Interval=NextFlash();
            if(buttons.Any(b=>b.Reflecting))return;
            alternate=!alternate;
            if(alternate && CrownLight.Parent is FrameworkElement {ActualWidth:>=110})
                CrownLight.TrySpark("Key",MainWindow.Exposed);
            else Emblem.TrySpark(MainWindow.Exposed);
        };
    }

    static TimeSpan NextFlash()=>TimeSpan.FromMilliseconds(Random.Shared.Next(7000,16001));
    void PreferencesChanged(object? sender,PropertyChangedEventArgs e)
    {
        if(e.PropertyName is nameof(SystemParameters.ClientAreaAnimation) or nameof(SystemParameters.HighContrast) or null or "")
            Dispatcher.InvokeAsync(UpdateLighting);
    }
    internal void SetBling(bool enabled){bling=enabled;UpdateLighting();}
    void UpdateLighting()
    {
        Caption.SetResourceReference(ForegroundProperty,SystemParameters.HighContrast?SystemColors.WindowTextBrushKey:"Text");
        bool on=bling && !full && IsVisible && WindowState!=WindowState.Minimized &&
            SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
        foreach(var button in buttons)button.EffectsEnabled=on;
        if(!on){sparkle.Stop();CrownLight.Stop();}
        else if(!sparkle.IsEnabled){sparkle.Interval=NextFlash();sparkle.Start();}
    }

    void VideoKey(object sender,KeyEventArgs e)
    {
        if(e.Key!=Key.F11 && !(full && e.Key==Key.Escape))return;
        e.Handled=true;
        if(!e.IsRepeat)Fullscreen();
    }
    internal event Action? TogglePlay;
    void PlayClick(object sender,RoutedEventArgs e)=>TogglePlay?.Invoke();
    internal void ShowPlayback(bool playing)
    {
        if((Emblem.Mark=="pause")==playing)return;
        Emblem.ShowTransport(playing?"playing":"paused");
        string action=playing?"Pause":"Play";
        Emblem.ToolTip=action;
        AutomationProperties.SetName(Emblem,action);
    }
    void ExpandClick(object sender,RoutedEventArgs e)=>Fullscreen();
    void MinimizeClick(object sender,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
    void MaximizeClick(object sender,RoutedEventArgs e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
    void CloseClick(object sender,RoutedEventArgs e)=>Close();

    // Screen.Bounds and the restore rectangle must both be in physical
    // desktop pixels when a video moves between displays with different DPI.
    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect {public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out NativeRect rect);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
    void Place(Pixels bounds)=>SetWindowPos(Handle,IntPtr.Zero,bounds.X,bounds.Y,bounds.Width,bounds.Height,0x0004|0x0010);

    void FitFrame()
    {
        Caption.Text=ActualWidth<430?"Jewelled":Title;
        Caption.MaxWidth=Math.Clamp(ActualWidth-235,0,210);
        // Maximized windows extend their resize border beyond the work
        // area. Keep every facet inside the part that Windows displays.
        if(WindowState!=WindowState.Maximized || full || !GetWindowRect(Handle,out var rect))
        {
            Frame.Margin=new(0);
            return;
        }
        var area=Forms.Screen.FromHandle(Handle).WorkingArea;
        var dpi=VisualTreeHelper.GetDpi(this);
        Frame.Margin=new(Math.Max(0,area.Left-rect.Left)/dpi.DpiScaleX,Math.Max(0,area.Top-rect.Top)/dpi.DpiScaleY,
            Math.Max(0,rect.Right-area.Right)/dpi.DpiScaleX,Math.Max(0,rect.Bottom-area.Bottom)/dpi.DpiScaleY);
    }

    internal void MoveTo(Forms.Screen display)
    {
        if(!IsVisible)return;
        WindowState=WindowState.Normal;
        Place(full?display.Bounds:display.WorkingArea);
    }
    internal void Fullscreen()
    {
        if(!IsVisible)return;
        if(!full)
        {
            var display=Forms.Screen.FromHandle(Handle);
            wasMaximized=WindowState==WindowState.Maximized;
            WindowState=WindowState.Normal;
            if(!GetWindowRect(Handle,out var box))return;
            restore=Pixels.FromLTRB(box.Left,box.Top,box.Right,box.Bottom);
            full=true;
            Trim.Visibility=Visibility.Collapsed;
            Picture.Margin=new(0);
            WindowChrome.SetWindowChrome(this,null);
            ResizeMode=ResizeMode.NoResize;
            Place(display.Bounds);
        }
        else
        {
            full=false;
            ResizeMode=ResizeMode.CanResize;
            WindowChrome.SetWindowChrome(this,chrome);
            Picture.Margin=trimWidth;
            Trim.Visibility=Visibility.Visible;
            Place(restore);
            if(wasMaximized)WindowState=WindowState.Maximized;
        }
        UpdateLighting();
    }
    internal void Dismiss()
    {
        if(full)Fullscreen();
        if(IsVisible)Hide();
    }
}
