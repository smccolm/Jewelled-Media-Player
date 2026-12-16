using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Emerald;

// Optical surfaces are drawn at their final DIP bounds. Edges do not stretch with the centre.
public sealed class Crystal : Decorator
{
    public Crystal()=>RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
    public static readonly DependencyProperty KindProperty=DependencyProperty.Register(nameof(Kind),typeof(string),typeof(Crystal),new FrameworkPropertyMetadata("Well",FrameworkPropertyMetadataOptions.AffectsRender));
    public string Kind {get=>(string)GetValue(KindProperty);set=>SetValue(KindProperty,value);}
    static Color C(string s)=>(Color)ColorConverter.ConvertFromString("#"+s);
    internal static Brush Solid(string s)=>new SolidColorBrush(C(s));
    internal static LinearGradientBrush G(string colors,bool horizontal=false)
    {
        var b=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=horizontal?new(1,0):new(0,1)};
        var stops=colors.Split(' ');
        for(int i=0;i<stops.Length;i++)
        {
            var pair=stops[i].Split('/');
            b.GradientStops.Add(new(C(pair[0]),pair.Length==1?(double)i/(stops.Length-1):double.Parse(pair[1],System.Globalization.CultureInfo.InvariantCulture)));
        }
        return b;
    }
    static RadialGradientBrush Shine(string color,double x,double y,double rx,double ry)
        => new(C(color),C("00000000")){Center=new(x,y),GradientOrigin=new(x,y),RadiusX=rx,RadiusY=ry};
    internal static StreamGeometry Poly(params Point[] points)
    {
        var path=new StreamGeometry();
        using var c=path.Open();
        c.BeginFigure(points[0],true,true);
        for(int i=1;i<points.Length;i++)c.LineTo(points[i],true,false);
        return path;
    }
    internal static Geometry Cut(double w,double h,double d,double k)
    {
        k=Math.Clamp(k,0,Math.Max(0,Math.Min(w,h)/2-d));
        return Poly(new(d+k,d),new(w-d-k,d),new(w-d,d+k),new(w-d,h-d-k),new(w-d-k,h-d),new(d+k,h-d),new(d,h-d-k),new(d,d+k));
    }
    internal const string Silver="FFFFFF A8C1AE 25312D/.4 111C16/.52 8CA192 F9FFF7";
    internal const string Rim="EDFEEF 57FDBC/.06 0B5134/.18 06271E/.42 026239/.82 1CFCA4/.96 B2FFDE";
    const string Flare="003EF4A6 651CFFA4/.1 F2ECFFF3/.21 200AF290/.35 1D06F88B/.62 BDE9FFF8/.73 0613FF82/.94 7F3BE48E";
    protected override void OnRender(DrawingContext d)
    {
        double w=ActualWidth,h=ActualHeight;
        if(w<3||h<3)return;
        var rect=new Rect(0,0,w,h);
        bool frame=Kind is "Frame" or "Header";
        if(SystemParameters.HighContrast)
        {
            bool active=Kind is "Selected" or "Fill";
            var pen=new Pen(SystemColors.WindowTextBrush,1);
            if(frame)d.DrawGeometry(SystemColors.WindowBrush,pen,Cut(w,h,.5,8));
            else d.DrawRectangle(active?SystemColors.HighlightBrush:SystemColors.WindowBrush,pen,rect);
            return;
        }
        if(Kind is "Play" or "Stop"){Round(d,w,h,Kind=="Play");return;}
        if(Kind is "Fill" or "Track" or "Thumb")
        {
            bool vertical=h>w;
            var rounded=new Rect(.6,.6,w-1.2,h-1.2);
            d.DrawRoundedRectangle(G(Kind=="Track"?"010706 00130A 244635":"C8FFED 00DB69/.2 007834/.44 004120/.7 00FF77",vertical),
                new Pen(G(Kind=="Track"?Silver:Rim,vertical),1),rounded,3,3);
            if(Kind=="Thumb" && w>=10 && h>=10) Facets(d,w/2,h/2,Math.Min(w,h)*.46,7);
            return;
        }
        bool key=Kind=="Key", band=Kind=="Selected", inner=Kind=="Inset";
        double k=frame?8:inner?5:key?6:band?6:3;
        double inset=frame?5:key?3.4:band||inner?1.25:2;
        var outer=Cut(w,h,.5,k);
        var body=Cut(w,h,inset,Math.Max(1,k-inset*.46));
        d.DrawGeometry(G(key?Silver:"003321 00110C 00482D"),new Pen(G(key||frame?Silver:band?Rim:"477A64 003620 008246"),.85),outer);
        d.PushClip(outer);
        if(key||frame)
        {
            d.DrawRectangle(Solid("00110B"),null,new(1,1,w-2,h-2));
            d.DrawGeometry(G("F5FFF9 059850/.06 00301E 03150D 008951"),null,Poly(new(0,0),new(inset,inset),new(inset,h-inset),new(0,h)));
            d.DrawGeometry(G("DBFFE7 00774B/.06 002C1D 001D13 00C77A"),null,Poly(new(w,0),new(w-inset,inset),new(w-inset,h-inset),new(w,h)));
            d.DrawGeometry(G(Silver),null,Poly(new(0,k),new(k,0),new(k+2,inset),new(inset,k+2)));
            d.DrawGeometry(G(Silver),null,Poly(new(w-k,0),new(w,k),new(w-inset,k+1),new(w-k-1,inset)));
            d.DrawGeometry(G(Rim),null,Poly(new(0,h-k),new(k,h),new(k+2,h-inset),new(inset,h-k-2)));
            d.DrawGeometry(G(Rim),null,Poly(new(w-k,h),new(w,h-k),new(w-inset,h-k-2),new(w-k-2,h-inset)));
            d.DrawRectangle(G(Flare,true),null,new(k,1,w-2*k,1));
            d.DrawRectangle(G(Flare,true),null,new(k,h-3,w-2*k,1.5));
        }
        d.Pop();
        string fill=Kind switch{
            "Header"=>"035231 003B1D 002F17 004725",
            "Key"=>"007C41 004125/.27 002913/.56 00180D/.73 008C49",
            "Selected"=>"218357 0F603B/.28 004329/.54 003B1C/.75 00763B",
            "Inset"=>"000906 00160D 002818",
            "Frame"=>"00241A 001810/.22 00160F/.82 002016",
            _=>"00291B 001A12/.18 00140D/.88 002719"};
        d.DrawGeometry(G(fill),new Pen(G(band?"F6FFFB 3EEC9D 046638 71FFB2":Kind=="Well"?"00432A 002617 007F4B":Rim),band?1.2:.75),body);
        d.PushClip(body);
        d.DrawRectangle(Shine("2600E576",.45,1,.6,.16),null,rect);
        d.DrawRectangle(Shine(Kind=="Header"?"525BF6A5":"18039954",.21,0,.32,.45),null,rect);
        if(key||Kind=="Header"||inner)
        {
            double u=Math.Min(w/4,h*.7);
            d.DrawGeometry(Solid(key?"5800BE58":"1500DD76"),null,Poly(new(0,0),new(u*.72,h*.5),new(0,h)));
            d.DrawGeometry(Solid(key?"52000600":"30000200"),null,Poly(new(w,0),new(w-u*.63,h*.5),new(w,h)));
            d.DrawGeometry(Solid("123AE986"),null,Poly(new(w-u*2.1,h),new(w-u*.82,0),new(w-u*.2,0),new(w-u*.9,h)));
            d.DrawGeometry(G("17FFFFFF 00FFFFFF"),null,Poly(new(u*.32,0),new(w*.74,0),new(w*.56,h*.37),new(u*.68,h*.47)));
        }
        if(band||key||frame||inner)
        {
            d.DrawRectangle(G(Flare,true),null,new(0,h-inset-1,w,1.15));
            d.DrawRectangle(G(Flare,true),null,new(0,inset,w,band?.8:1));
            d.DrawRectangle(Shine("5533FFAA",.82,1,.11,.12),null,rect);
        }
        d.Pop();
    }
    static void Round(DrawingContext d,double w,double h,bool play)
    {
        Point c=new(w/2,h/2);
        double r=Math.Min(w,h)/2-1.5;
        void Circle(Brush b,double size)=>d.DrawEllipse(b,null,c,r*size,r*size);
        d.DrawEllipse(Solid("89000000"),null,new(c.X,c.Y+2),r+1,r+1);
        if(play)
        {
            Circle(G(Silver),1); Circle(Solid("15261B"),.978); Circle(G("FFFFFF BFC9BE 657668 101511 4C5A4A FFFFFA"),.955);
            Circle(Solid("0A0F0D"),.903); Circle(G("F8FFF9 448553 0D1F14 C7FFDB"),.863);
        }
        else
        {
            // A curved silver bezel catches light at the top and bottom.
            Circle(new RadialGradientBrush {GradientStops={
                new(C("005326"),.825), new(C("9BFFCC"),.844), new(C("00552C"),.855),
                new(C("052216"),.869), new(C("24392A"),.883), new(C("F9FFF7"),.898),
                new(C("FFFFFF"),.932), new(C("79857C"),.974), new(C("FBFFF5"),.992),
                new(C("758778"),1)
            }},1);
            Circle(G("00081911 30081911/.2 E6081911/.53 50081911/.82 05081911"),1);
        }
        Circle(GemSurface.For(play).Stone,.84);
    }

    // The small slider thumb still uses its seven-sector vector cut.
    static readonly string[] EmeraldPalette=["079246","002A14","005C2A","01C356","006129","003716","00A54C","029F39","014C1D","013D1F","00923C","003412","006823","00F379","007435","004724"];
    internal static Point FacetPoint(double x,double y,double r,int n,int i,int ring)
    {
        double a=Math.Tau*(i+(ring==1?.48:ring==2?.18:0))/n;
        double radius=r*(ring==0?1:ring==1?.72+.09*Math.Cos(i*7):.47+.07*Math.Sin(i*5));
        return new(x+Math.Cos(a)*radius,y+Math.Sin(a)*radius);
    }
    static void Facets(DrawingContext d,double x,double y,double r,int n)
    {
        var colors=EmeraldPalette;
        Point Pt(int i,int ring)=>FacetPoint(x,y,r,n,i,ring);
        for(int i=0;i<n;i++)
        {
            void Face(int index,Point a,Point b,Point c)
            {
                d.DrawGeometry(G(colors[index%16]+" "+colors[(index*7+3)%16]),new Pen(Solid("36001004"),.35),Poly(a,b,c));
            }
            var a=Pt(i,0);var b=Pt(i+1,0);var m=Pt(i,1);var p=Pt(i+1,1);var u=Pt(i,2);var v=Pt(i+1,2);
            Face(i+2,a,b,m);Face(i*3,b,m,p);Face(i*7,v,m,p);Face(i+7,u,v,m);
            Face(i*5,u,v,new(x,y));
            if(i==10||i==4||i==14)d.DrawLine(new Pen(Solid("BCBDFFE5"),.8),a,m);
        }
    }
}

public sealed partial class JewelButton : Button
{
    public static readonly DependencyProperty GemProperty=DependencyProperty.Register(nameof(Gem),typeof(string),typeof(JewelButton),new PropertyMetadata("Key"));
    public string Gem {get=>(string)GetValue(GemProperty);set=>SetValue(GemProperty,value);}
    public static readonly DependencyProperty MarkProperty=DependencyProperty.Register(nameof(Mark),typeof(string),typeof(JewelButton),new PropertyMetadata(""));
    public string Mark {get=>(string)GetValue(MarkProperty);set=>SetValue(MarkProperty,value);}
}
public sealed class Glyph : FrameworkElement
{
    public static readonly DependencyProperty ShapeProperty=DependencyProperty.Register(nameof(Shape),typeof(string),typeof(Glyph),new FrameworkPropertyMetadata("",FrameworkPropertyMetadataOptions.AffectsRender));
    public string Shape {get=>(string)GetValue(ShapeProperty);set=>SetValue(ShapeProperty,value);}
    protected override void OnRender(DrawingContext d)
    {
        var shape=Shape switch {
            "play"=>"M 7,2 L 23,12 7,22 Z",
            "pause"=>"M5,3 H10 V21 H5 Z M14,3 H19 V21 H14 Z",
            "stop"=>"M4,4 H20 V20 H4 Z",
            "prev"=>"M2,6 H4 V18 H2 Z M4,12 L13,6 V18 Z M13,12 L22,6 V18 Z",
            "next"=>"M22,6 H20 V18 H22 Z M20,12 L11,6 V18 Z M11,12 L2,6 V18 Z",
            "save"=>"F0 M2,2 H20 L22,4 V22 H2 Z M5,4 V12 H19 V4 H17 V10 H8 V4 Z M13,4 H15 V8 H13 Z M5,14 H19 V20 H5 Z",
            "volume" or "mute"=>"M1,9 H5 L12,3 V21 L5,15 H1 Z",
            "repeat" or "one"=>"M2,12 Q2,5 9,5 H18 L16,3 18,2 22,6 18,10 16,9 18,7 H9 Q5,7 4,12 Z M22,12 Q22,19 15,19 H6 L8,21 6,22 2,18 6,14 8,15 6,17 H15 Q19,17 20,12 Z",
            "more"=>"M3,10 A2,2 0 1 0 3,14 A2,2 0 1 0 3,10 M12,10 A2,2 0 1 0 12,14 A2,2 0 1 0 12,10 M21,10 A2,2 0 1 0 21,14 A2,2 0 1 0 21,10",
            "plus"=>"M11,2 H13 V11 H22 V13 H13 V22 H11 V13 H2 V11 H11 Z",
            "right"=>"M7,3 L10,1 21,12 10,23 7,21 16,12 Z",
            "left"=>"M17,3 L14,1 3,12 14,23 17,21 8,12 Z",
            "close"=>"M3,5 L5,3 12,10 19,3 21,5 14,12 21,19 19,21 12,14 5,21 3,19 10,12 Z",
            "max"=>"F0 M3,3 H21 V21 H3 Z M6,6 H18 V18 H6 Z",
            "restore"=>"F0 M7,2 H22 V17 H19 V5 H7 Z M2,7 H17 V22 H2 Z M5,10 H14 V19 H5 Z",
            "fullscreen"=>"M2,2 H10 V5 H5 V10 H2 Z M14,2 H22 V10 H19 V5 H14 Z M2,14 H5 V19 H10 V22 H2 Z M19,14 H22 V22 H14 V19 H19 Z",
            "min"=>"M2,17 H22 V20 H2 Z",
            "bars"=>"M1,16 H4 V22 H1 Z M7,11 H10 V22 H7 Z M13,8 H16 V22 H13 Z M19,3 H22 V22 H19 Z",
            "menu"=>"M2,4 H22 V7 H2 Z M2,11 H22 V14 H2 Z M2,18 H22 V21 H2 Z",
            _=>null
        };
        if(shape==null)return;
        var scale=Math.Min(ActualWidth,ActualHeight)/24;
        d.PushTransform(new TranslateTransform((ActualWidth-scale*24)/2,(ActualHeight-scale*24)/2));
        d.PushTransform(new ScaleTransform(scale,scale));
        var geo=Geometry.Parse(shape);
        var metal=SystemParameters.HighContrast?SystemColors.WindowTextBrush:(Brush)new LinearGradientBrush(Colors.White,Color.FromRgb(148,175,155),72);
        d.PushTransform(new TranslateTransform(.45,.85));
        d.DrawGeometry(Brushes.Black,new Pen(Brushes.Black,.65),geo);
        d.Pop();d.DrawGeometry(metal,new Pen(Brushes.White,.4),geo);
        if(Shape=="volume")d.DrawGeometry(null,new Pen(metal,1.9),Geometry.Parse("M15,8 Q20,12 15,16 M18,5 Q26,12 18,19"));
        if(Shape=="mute")d.DrawGeometry(null,new Pen(metal,2),Geometry.Parse("M15,9 L22,16 M22,9 L15,16"));
        if(Shape=="one")d.DrawGeometry(null,new Pen(metal,1.7),Geometry.Parse("M10,11 L12,9 V15"));
        d.Pop();d.Pop();
    }
}
