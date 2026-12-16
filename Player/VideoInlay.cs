using System.Windows.Media;
using static Emerald.Crystal;

namespace Emerald;

// The rails grow with the picture. The stones and their silver settings
// keep the same cut at every window size.
public sealed class VideoInlay : FrameworkElement
{
    public bool Crown {get;set;}
    protected override void OnRender(DrawingContext dc)
    {
        double w=ActualWidth,h=ActualHeight;
        if(SystemParameters.HighContrast || w<1 || h<1)return;
        if(Crown)
        {
            if(w<52)return;
            dc.PushTransform(new TranslateTransform(w/2,h/2));
            if(w<110)EmeraldCut(dc,1);
            else Ornament(dc,w/2,false);
            dc.Pop();
            return;
        }
        if(h<90 || w<140)return;
        // A dark reveal separates the brightest facets from the film.
        dc.DrawRectangle(Solid("000704"),new Pen(G(Silver),1),new Rect(10.5,50.5,w-21,h-65));
        for(int side=0;side<2;side++)
        {
            dc.PushTransform(new TranslateTransform(side==0?6:w-6,48));
            dc.PushTransform(new RotateTransform(90));
            Rail(dc,h-54,side==0);
            dc.Pop();dc.Pop();
        }
        dc.PushTransform(new TranslateTransform(w/2,h-8));
        Ornament(dc,w/2-9,true);
        dc.Pop();
    }

    static void Ornament(DrawingContext d,double reach,bool foot)
    {
        for(int side=0;side<2;side++)
        {
            d.PushTransform(new ScaleTransform(side==0?1:-1,1));
            double start=foot?11:23;
            if(foot)
            {
                d.PushTransform(new TranslateTransform(start,0));
                Rail(d,reach-start,false);
                d.Pop();
            }
            else
            {
                // Paired silver blades taper into the dark glass of the header.
                d.DrawGeometry(G("A3F9FFFC 158BFBC4",true),null,Poly(new(15,-.8),new(reach,0),new(15,.8)));
                double tip=Math.Min(reach-3,146);
                for(int half=0;half<2;half++)
                {
                    d.PushTransform(new ScaleTransform(1,half==0?1:-1));
                    d.DrawGeometry(G(half==0?"143AFFA1 D1BBFFE2":"E3EFFFF8 1557D98D"),null,
                        Poly(new(10,9),new(23,9),new(31,4),new(tip,1),new(32,5.3),new(24,11),new(10,11)));
                    d.DrawGeometry(G("006337 00F695 006B45"),null,
                        Poly(new(15,2),new(29,2),new(22,7),new(17,7)));
                    if(reach>84)
                    {
                        d.DrawGeometry(G("006B42 0AC883 002317"),null,
                            Poly(new(30,10),new(37,6),new(tip*.86,3),new(50,8)));
                        d.DrawGeometry(G("DDCAFFF7 0D47FE92",true),null,
                            Poly(new(29,13),new(52,8),new(tip,3),new(53,9)));
                    }
                    d.Pop();
                }
                Kite(d,37,0,8);
                if(reach>76)Kite(d,54,0,5);
                if(reach>130)Kite(d,reach-8,0,4);
            }
            d.Pop();
        }
        EmeraldCut(d,foot?.56:1.17);
    }

    static void Rail(DrawingContext d,double length,bool reverse)
    {
        if(length<16)return;
        d.PushTransform(new ScaleTransform(1,reverse?-1:1));
        d.DrawRectangle(G("0C422E 93FAD2 001409/.24 000C06/.78 0C7051 F2FFF9"),null,new(0,-4,length,8));
        double joint=length*.5;
        for(int i=0;i<2;i++)
        {
            d.PushTransform(new TranslateTransform(i*joint,0));
            d.DrawGeometry(G("B9FFEE 00AA6B 015932 002516 00E585"),null,
                Poly(new(2,0),new(6,-2.6),new(joint-5,-2.6),new(joint-2,0),new(joint-6,2.6),new(5,2.6)));
            d.DrawGeometry(G("812BFBB6 03003A1B A200301A 7F00DF78",true),null,
                Poly(new(5,2),new(joint*.38,-2.6),new(joint-4,-2.6),new(joint*.7,2.4)));
            d.DrawGeometry(G("06B2FFEB BDE9FFF7 0800CF99",true),null,
                Poly(new(1,-2.5),new(joint-3,-2.5),new(joint*.34,-1.2)));
            d.Pop();
        }
        Kite(d,joint,0,5.4);
        if(length>180)
        {
            Kite(d,joint-11,0,3.5);
            Kite(d,joint+11,0,3.5);
        }
        Kite(d,length,0,5.6);
        d.Pop();
    }

    static void Kite(DrawingContext d,double x,double y,double r)
    {
        d.PushTransform(new TranslateTransform(x,y));
        d.DrawGeometry(G(Silver),null,Poly(new(-r,0),new(0,-r),new(r,0),new(0,r)));
        double a=r*.74;
        d.DrawGeometry(G("9EFFF0 03E796 00401F 00AB65"),null,Poly(new(-a,0),new(0,-a),new(a,0),new(0,a)));
        d.DrawGeometry(Solid("BE002B17"),null,Poly(new(0,-a),new(a,0),new(0,a),new(a*.28,0)));
        d.Pop();
    }

    static void EmeraldCut(DrawingContext d,double scale)
    {
        d.PushTransform(new ScaleTransform(scale,scale));
        d.PushTransform(new TranslateTransform(-20,-13));
        d.DrawGeometry(G(Silver),new Pen(Solid("001D12"),1),Cut(40,26,0,9));
        d.DrawGeometry(G("20322C EFFFF5 446457 010807 F4FFF3"),null,Cut(40,26,1.4,8));
        d.DrawGeometry(G("002B17 009858 00FC94 002618"),new Pen(Solid("041E0E"),1),Cut(40,26,3,7));
        Point[] rim=[new(10,3),new(30,3),new(37,10),new(37,16),new(30,23),new(10,23),new(3,16),new(3,10)];
        Point[] table=[new(14,7),new(26,7),new(30,11),new(30,15),new(26,19),new(14,19),new(10,15),new(10,11)];
        string[] facets=["00472B","00CE77","005D27","01FE8A","00803A","00F5A6","009854","18FFBA"];
        for(int i=0;i<8;i++)
        {
            int j=(i+1)%8;
            d.DrawGeometry(G(facets[i]+" 00251C"),null,Poly(rim[i],rim[j],table[i]));
            d.DrawGeometry(G("00FF99 "+facets[j],true),null,Poly(table[i],rim[j],table[j]));
        }
        d.DrawGeometry(GemSurface.For(false).Stone,new Pen(Solid("8700ED8B"),.6),Poly(table));
        d.DrawGeometry(G("9FFFFFFF 00FFFFFF"),null,Poly(new(7,6),new(31,4),new(26,9),new(11,11)));
        d.Pop();d.Pop();
    }
}
