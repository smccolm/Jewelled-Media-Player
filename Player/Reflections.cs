using System.Runtime.InteropServices;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Emerald;

public enum LightSurface { Button, Volume, Scroll, Frame, Header, Inset }

public partial class MainWindow
{
    // Only fixed pieces of trim and instantiated thumbs register here. Queue
    // length and list virtualization never affect the number of animations.
    internal readonly HashSet<JewelLight> Reflections=[];
    internal bool ReflectionsEnabled {get;private set;}
    readonly DispatcherTimer glintTimer=new(DispatcherPriority.Background);
    JewelLight? lastGlint;
    readonly Queue<JewelButton> sparkOrder=new();
    readonly GlintSchedule glints=new(Random.Shared);
    int cyclesToButton;

    void EnableReflections(bool enabled)
    {
        ReflectionsEnabled=enabled;
        if(!enabled)
        {
            glintTimer.Stop();
            lastGlint=null;
            sparkOrder.Clear();
            foreach(var light in Reflections)light.Stop();
        }
        else if(!glintTimer.IsEnabled)
        {
            glints.Reset();
            cyclesToButton=1;
            glintTimer.Interval=TimeSpan.FromMilliseconds(glints.DelayMs);
            glintTimer.Start();
        }
    }
    void AmbientTick(object? sender,EventArgs e)=>AmbientStep(Exposed);
    void AmbientStep(Func<JewelLight,Point,bool> visible)
    {
        if(!ReflectionsEnabled || closing)return;
        var slot=glints.Advance();
        glintTimer.Interval=TimeSpan.FromMilliseconds(glints.DelayMs);
        if(Mouse.Captured!=null || scrubbing)return;
        if(slot==GlintSlot.Play){Play.TrySpark(visible);return;}
        if(slot==GlintSlot.Stop){StopButton.TrySpark(visible);return;}
        if(jewels.Any(b=>b.Reflecting) || Reflections.Any(l=>l.Phase>=0))return;
        if(--cyclesToButton==0)
        {
            cyclesToButton=Random.Shared.Next(2,4);
            if(SparkAnotherButton(visible))return;
        }
        IlluminateOne(visible);
    }
    bool SparkAnotherButton(Func<JewelLight,Point,bool> visible)
    {
        if(sparkOrder.Count==0)
        {
            var buttons=jewels.Where(b=>b!=Play && b!=StopButton).ToArray();
            Random.Shared.Shuffle(buttons);
            foreach(var b in buttons)sparkOrder.Enqueue(b);
        }
        while(sparkOrder.TryDequeue(out var button))
            if(button.TrySpark(visible))return true;
        return false;
    }
    void IlluminateOne(Func<JewelLight,Point,bool> visible)
    {
        if(!ReflectionsEnabled || Reflections.Any(l=>l.Phase>=0))return;
        var candidates=Reflections.Where(l=>l.Ready && l!=lastGlint).ToArray();
        Random.Shared.Shuffle(candidates);
        foreach(var light in candidates)
        {
            if(!light.TryGlint(visible))continue;
            lastGlint=light;
            return;
        }
    }

    // The player can be visible alongside another active window. Check the
    // actual highlight point so covered parts and other desktops stay quiet.
    [DllImport("user32.dll")]
    static extern IntPtr WindowFromPoint(System.Drawing.Point point);
    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromPoint(System.Drawing.Point point,uint flags);
    internal static bool Exposed(JewelLight light,Point local)
    {
        if(PresentationSource.FromVisual(light) is not HwndSource source)return false;
        Point p=light.PointToScreen(local);
        var pixel=new System.Drawing.Point((int)Math.Round(p.X),(int)Math.Round(p.Y));
        return source.Handle!=IntPtr.Zero && MonitorFromPoint(pixel,0)!=IntPtr.Zero &&
            WindowFromPoint(pixel)==source.Handle;
    }
}

public sealed partial class JewelLight
{
    public LightSurface Surface {get;set;}
    MainWindow? owner;
    RangeBase? rail;
    long nextResponse;
    bool reverse,lower;
    double anchor=.5;
    int variation;

    public JewelLight()
    {
        IsHitTestVisible=false;
        Loaded+=Attach;
        Unloaded+=Detach;
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)Stop();};
    }
    void Attach(object sender,RoutedEventArgs e)
    {
        if(Surface==LightSurface.Button || owner!=null || Window.GetWindow(this) is not MainWindow window)return;
        owner=window;
        owner.Reflections.Add(this);
        if(Surface is not (LightSurface.Volume or LightSurface.Scroll))return;
        // Subscribe to the actual slider or scrollbar, including clicks on its
        // track and changes from the keyboard, mouse wheel and touchpad.
        for(DependencyObject? p=VisualTreeHelper.GetParent(this);p!=null;p=VisualTreeHelper.GetParent(p))
        {
            if(p is not RangeBase range)continue;
            rail=range;
            rail.MouseEnter+=Interact;
            rail.GotKeyboardFocus+=Interact;
            rail.PreviewMouseLeftButtonDown+=Interact;
            rail.ValueChanged+=Move;
            break;
        }
    }
    void Detach(object sender,RoutedEventArgs e)
    {
        Stop();
        owner?.Reflections.Remove(this);
        owner=null;
        if(rail==null)return;
        rail.MouseEnter-=Interact;
        rail.GotKeyboardFocus-=Interact;
        rail.PreviewMouseLeftButtonDown-=Interact;
        rail.ValueChanged-=Move;
        rail=null;
    }
    internal bool Ready=>owner is {ReflectionsEnabled:true} && IsVisible && IsEnabled
        && ActualWidth>4 && ActualHeight>4 && Phase<0;
    void Interact(object sender,RoutedEventArgs e)=>Respond(false);
    void Move(object sender,RoutedPropertyChangedEventArgs<double> e)=>Respond(e.NewValue<e.OldValue);
    void Respond(bool backward)
    {
        if(owner?.ReflectionsEnabled!=true)return;
        // Keep a long drag or a burst of wheel events to a single glint.
        long now=Environment.TickCount64;
        bool quiet=now>=nextResponse;
        nextResponse=now+480;
        if(!quiet || !Ready)return;
        reverse=backward;
        Start(Surface==LightSurface.Scroll?670:540);
    }
    Point Anchor(double w,double h)
    {
        double lip=Surface==LightSurface.Header?4.5:1.65;
        return new(w*anchor,lower?h-lip:lip);
    }
    internal bool TryGlint(Func<JewelLight,Point,bool> visible)
    {
        if(!Ready || rail?.IsMouseOver==true || Environment.TickCount64<nextResponse)return false;
        bool thumb=Surface is LightSurface.Volume or LightSurface.Scroll;
        reverse=Random.Shared.Next(2)==0;
        lower=Random.Shared.Next(2)==0;
        variation=Random.Shared.Next(3);
        anchor=.16+.68*Random.Shared.NextDouble();
        var p=thumb?new Point(ActualWidth/2,ActualHeight/2):Anchor(ActualWidth,ActualHeight);
        if(!visible(this,p))return false;
        Start(thumb?810:Random.Shared.Next(880,1281));
        return true;
    }

    void DrawReflection(DrawingContext dc,double t,double w,double h)
    {
        if(Surface==LightSurface.Volume)DrawVolume(dc,t,w,h);
        else if(Surface==LightSurface.Scroll)DrawScroll(dc,t,w,h);
        else DrawEdge(dc,t,w,h);
    }

    void DrawVolume(DrawingContext dc,double t,double w,double h)
    {
        double x=(reverse?1-t:t)*w*1.8-w*.4;
        dc.PushClip(new RectangleGeometry(new Rect(.5,.5,w-1,h-1),3,3));
        dc.DrawRectangle(beam,null,new Rect(x-w*.42,0,w*.84,h));
        Point Pt(int i,int ring)=>Crystal.FacetPoint(w/2,h/2,Math.Min(w,h)*.46,7,i,ring);
        for(int i=0;i<7;i++)
        {
            var p=Pt(i,1);
            double hit=Pulse(x,p.X+(p.Y-h/2)*.36,w*.34);
            if(hit<=0)continue;
            dc.PushOpacity(hit*.67);
            dc.DrawGeometry(i%2==0?Brushes.Aquamarine:Brushes.MintCream,null,Crystal.Poly(Pt(i,0),Pt(i+1,0),p));
            dc.Pop();
        }
        dc.Pop();
        Spark(dc,new(reverse?2.5:w-2.5,2.6),6.3,Pulse(t,.65,.29));
    }

    void DrawScroll(DrawingContext dc,double t,double w,double h)
    {
        double span=Math.Clamp(h*.46,13,72);
        double y=(h+span)*t-span/2;
        if(reverse)y=h-y;
        dc.PushClip(new RectangleGeometry(new Rect(.5,.5,w-1,h-1),3,3));
        dc.PushTransform(new RotateTransform(90));
        dc.DrawRectangle(beam,null,new Rect(y-span/2,-w,span,w));
        dc.Pop();
        dc.DrawEllipse(glow,null,new(w*.46,y),w*.78,span*.31);
        dc.DrawEllipse(glow,null,new(w*.16,y),1.55,span*.64);
        dc.Pop();
        double peak=(h-3+span/2)/(h+span);
        Spark(dc,new(reverse?2.6:w-2.6,reverse?3:h-3),5.8,Pulse(t,Math.Min(.82,peak),.18));
    }

    // Keep the reflection on the bevel. A narrow streak, a single star or
    // two offset pinpoints can catch the light without washing over the text.
    void DrawEdge(DrawingContext dc,double t,double w,double h)
    {
        var p=Anchor(w,h);
        double room=Math.Max(0,Math.Min(p.X,w-p.X)-5);
        double reach=Math.Min(room,variation==0?100:67);
        double direction=reverse?-1:1;
        double x=p.X+direction*(t-.5)*reach*1.36;
        double strength=Pulse(t,.5,.5);
        double span=reach*(variation==0?.84:.58);
        dc.PushOpacity(strength*.82);
        dc.DrawEllipse(glow,null,new(x,p.Y),span,4.6);
        dc.DrawEllipse(glow,null,new(x,p.Y),span*1.2,1.55);
        dc.DrawEllipse(Brushes.MintCream,null,new(x,p.Y),span*.34*strength,.67);
        dc.Pop();
        if(variation==0)return;
        Spark(dc,p,variation==1?8.6:7.2,Pulse(t,.48,.27));
        if(variation==2)
            Spark(dc,new(p.X+direction*reach*.35,p.Y),4.8,Pulse(t,.7,.17));
    }
}
