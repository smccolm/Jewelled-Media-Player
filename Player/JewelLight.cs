using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Emerald;

public sealed partial class JewelButton
{
    JewelLight? light;
    Glyph? previous,icon;
    readonly TranslateTransform travel=new();
    internal bool EffectsEnabled
    {
        get;
        set { field=value; if(!value)Settle(); }
    }

    public JewelButton()
    {
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)Settle();};
        IsEnabledChanged+=(_,_)=>{if(!IsEnabled)Settle();};
    }

    public override void OnApplyTemplate()
    {
        Settle();
        base.OnApplyTemplate();
        light=GetTemplateChild("Reflection") as JewelLight;
        previous=GetTemplateChild("PreviousIcon") as Glyph;
        icon=GetTemplateChild("Icon") as Glyph;
        if(GetTemplateChild("Face") is FrameworkElement face)face.RenderTransform=travel;
    }

    bool Animate=>EffectsEnabled && IsVisible && IsEnabled;
    internal JewelButton? SparkPartner {private get;set;}
    internal bool Reflecting=>light?.Running==true;
    internal bool TrySpark(Func<JewelLight,Point,bool> visible)=>
        Animate && !IsPressed && SparkPartner?.Reflecting!=true && light?.TrySpark(Gem,visible)==true;
    void Settle()
    {
        light?.Stop();
        previous?.BeginAnimation(OpacityProperty,null);
        icon?.BeginAnimation(OpacityProperty,null);
        travel.BeginAnimation(TranslateTransform.YProperty,null);
    }
    internal void CatchLight()
    {
        if(!Animate || Gem=="Plain" || light==null)return;
        // Direct input takes priority over a sparkle on the other stone.
        SparkPartner?.light?.Stop();
        light.Sweep(Gem);
    }
    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        CatchLight();
    }
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if(!IsMouseOver)CatchLight();
    }
    protected override void OnIsPressedChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnIsPressedChanged(e);
        double from=travel.Y;
        travel.Y=IsPressed?1:0;
        travel.BeginAnimation(TranslateTransform.YProperty,Animate?
            new DoubleAnimation(from,IsPressed?1:0,TimeSpan.FromMilliseconds(IsPressed?45:90))
            {FillBehavior=FillBehavior.Stop,EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}}:null);
        if(IsPressed)CatchLight();
    }
    internal void ShowTransport(string state)
    {
        string next=state=="playing"?"pause":"play";
        if(Mark==next)return;
        string old=Mark;
        Mark=next;
        if(!Animate || state is not ("playing" or "paused") || previous==null || icon==null)
        {
            previous?.BeginAnimation(OpacityProperty,null);
            icon?.BeginAnimation(OpacityProperty,null);
            return;
        }
        // When reversing mid-fade, the old glyph already has partial opacity.
        double from=icon.Opacity;
        previous.Shape=old;
        var duration=TimeSpan.FromMilliseconds(120);
        previous.BeginAnimation(OpacityProperty,new DoubleAnimation(from,0,duration){FillBehavior=FillBehavior.Stop});
        icon.BeginAnimation(OpacityProperty,new DoubleAnimation(1-from,1,duration){FillBehavior=FillBehavior.Stop});
        CatchLight();
    }
}

// A transient drawing behind the glyph. The expensive cut stone beneath it
// stays in WPF's retained scene, even while a reflection crosses its facets.
public sealed partial class JewelLight : FrameworkElement
{
    internal static readonly DependencyProperty PhaseProperty=DependencyProperty.Register(
        "Phase",typeof(double),typeof(JewelLight),new FrameworkPropertyMetadata(-1d,FrameworkPropertyMetadataOptions.AffectsRender));
    internal double Phase=>(double)GetValue(PhaseProperty);
    string cut="Key";
    bool idleSpark;
    Point sparkPoint;
    Vector rimDirection,previousDirection;
    double sparkRadius;
    static readonly Geometry star=Geometry.Parse("M -1,0 L -.16,-.10 0,-.84 .14,-.1 1,0 .14,.1 0,.84 -.16,.1 Z");
    static readonly RadialGradientBrush glow=new(Color.FromArgb(185,177,255,235),Color.FromArgb(0,28,255,166));
    static readonly LinearGradientBrush beam=MakeBeam();

    static JewelLight()
    {
        star.Freeze();glow.Freeze();beam.Freeze();
    }
    static LinearGradientBrush MakeBeam()
    {
        // A broader green bounce and a narrow cool highlight travel together.
        var b=new LinearGradientBrush{StartPoint=new(0,.39),EndPoint=new(1,.61)};
        void StopAt(double t,byte a,byte r,byte g,byte blue)=>b.GradientStops.Add(new(Color.FromArgb(a,r,g,blue),t));
        StopAt(0,0,0,255,156); StopAt(.25,55,0,255,140); StopAt(.38,8,6,198,132);
        StopAt(.48,83,165,255,215); StopAt(.52,114,235,255,251);
        StopAt(.56,28,95,239,255); StopAt(.69,42,21,255,168); StopAt(1,0,0,255,177);
        return b;
    }
    internal void Sweep(string kind)
    {
        // A real hover or press always takes over from an idle sparkle.
        if(!idleSpark && Running && cut==kind)return;
        idleSpark=false;
        cut=kind;
        if(kind is "Play" or "Stop")
        {
            // The sweep visits opposite points. Keep both clear of the
            // last flash, then remember both for the next idle sparkle.
            rimDirection=NextRimDirection(-rimDirection);
            previousDirection=-rimDirection;
        }
        Start(kind=="Play"?740:kind=="Stop"?560:440);
    }
    Vector NextRimDirection(Vector other)
    {
        // Exclude the 45° on either side of each remembered point. At
        // least half the circumference is always available.
        double limit=Math.Cos(Math.PI/4);
        Vector direction;
        do
        {
            double angle=Random.Shared.NextDouble()*Math.Tau;
            direction=new(Math.Cos(angle),Math.Sin(angle));
        }while(direction*rimDirection>limit || direction*other>limit);
        return direction;
    }
    internal bool TrySpark(string kind,Func<JewelLight,Point,bool> visible)
    {
        double w=ActualWidth,h=ActualHeight;
        if(!IsVisible || Running || Math.Min(w,h)<12)return false;
        double r=(Math.Min(w,h)/2-1.5)*.84;
        bool round=kind is "Play" or "Stop";
        var direction=round?NextRimDirection(previousDirection):default;
        var p=round?new Point(w/2,h/2)+direction*(r*.96):
            kind=="Plain"?new Point(w*.72,h*.29):new Point(w-7,3.3);
        if(!visible(this,p))return false;
        previousDirection=rimDirection;
        rimDirection=direction;
        sparkPoint=p;
        sparkRadius=round?r*.27:Math.Min(6.5,h*.2);
        idleSpark=true;
        Start(kind=="Play"?610:490);
        return true;
    }
    // WPF does not advance Phase until the next frame. Reserve the light
    // immediately so an idle tick in the same frame sees a new hover.
    AnimationClock? current;
    internal bool Running=>current!=null;
    void Start(int milliseconds)
    {
        var animation=new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(milliseconds)){FillBehavior=FillBehavior.Stop};
        current=animation.CreateClock();
        current.Completed+=OnLightCompleted;
        ApplyAnimationClock(PhaseProperty,current);
    }
    void OnLightCompleted(object? sender,EventArgs e)
    {
        if(sender==current)current=null;
    }
    internal void Stop()
    {
        nextResponse=0;
        idleSpark=false;
        current=null;
        ApplyAnimationClock(PhaseProperty,null);
    }

    static double Pulse(double t,double centre,double width)
    {
        double v=Math.Max(0,1-Math.Abs(t-centre)/width);
        return v*v*(3-2*v);
    }
    static void Spark(DrawingContext dc,Point pt,double radius,double intensity)
    {
        if(intensity<=0)return;
        dc.PushOpacity(intensity);
        dc.PushTransform(new TranslateTransform(pt.X,pt.Y));
        double r=radius*(.5+.5*intensity);
        dc.DrawEllipse(glow,null,new(),r*1.18,r*1.18);
        dc.PushTransform(new ScaleTransform(r,r));
        dc.DrawGeometry(Brushes.White,null,star);
        dc.Pop();dc.Pop();dc.Pop();
    }
    protected override void OnRender(DrawingContext dc)
    {
        double t=Phase,w=ActualWidth,h=ActualHeight;
        if(t<=0 || t>=1 || Math.Min(w,h)<4)return;
        if(Surface!=LightSurface.Button)
        {
            DrawReflection(dc,t,w,h);
            return;
        }
        if(Math.Min(w,h)<12)return;
        if(idleSpark)
        {
            Spark(dc,sparkPoint,sparkRadius,Pulse(t,.48,.48));
            return;
        }
        bool round=cut is "Play" or "Stop";
        Point c=new(w/2,h/2);
        double r=(Math.Min(w,h)/2-1.5)*.84;
        if(!round)
        {
            double span=Math.Min(w*.68,h*.78);
            double x=(w+span)*t-span/2;
            dc.PushClip(Crystal.Cut(w,h,cut=="Selected"?1.25:3.4,4.5));
            dc.DrawRectangle(beam,null,new Rect(x-span/2,0,span,h));
            dc.Pop();
            Spark(dc,new(w-7,3.3),Math.Min(6,h*.15),Pulse(t,.69,.22));
            return;
        }
        GemSurface.For(cut=="Play").Illuminate(dc,c,r,t);
        Spark(dc,c+previousDirection*(r*.91),r*.31,Pulse(t,.29,.18));
        Spark(dc,c+rimDirection*(r*.96),r*.21,Pulse(t,.77,.14));
    }
}
