using System.Globalization;
using System.IO;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GemCuts;

// Orthographic drawings use the same outward polygon loops as the tracer.
// The OBJ describes the cut before microscopic polishing of Play's edges.
internal static class Study
{
    public static void Export(string folder, Cut[] cuts)
    {
        const int w=756,h=620;
        var canvas=new DrawingVisual();
        using(var d=canvas.RenderOpen())
        {
            static Brush Ink(string s)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+s));
            void Label(string text,int x,int y,int size,string color,bool center=false)
            {
                var ft=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                    new Typeface("Segoe UI Semibold"),size,Ink(color),1);
                d.DrawText(ft,new Point(center?x-ft.Width/2:x,y));
            }
            d.DrawRectangle(Ink("001A13"),null,new Rect(0,0,w,h));
            string[] columns=["Crown","Profile","Ray-traced stone"];
            for(int col=0;col<3;col++)Label(columns[col],126+252*col,11,19,"E4FFF4",true);
            for(int row=0;row<cuts.Length;row++)
            {
                var cut=cuts[row];
                using var obj=File.CreateText(Path.Combine(folder,cut.Name+".obj"));
                obj.WriteLine("o "+cut.Name);
                foreach(var p in cut.Vertices)
                    obj.WriteLine(FormattableString.Invariant($"v {p.X:R} {p.Y:R} {p.Z:R}"));
                foreach(var face in cut.Faces)
                    obj.WriteLine("f "+string.Join(" ",face.Loop.Select(i=>i+1)));
                int top=48+row*282;
                d.DrawLine(new Pen(Ink("276247"),1),new(20,top),new(w-20,top));
                Label(cut.Name,23,top+8,21,"73FFBC");
                int crown=cut.Faces.Count(f=>f.Normal.Z>.001f);
                int pavilion=cut.Faces.Count(f=>f.Normal.Z<-.001f);
                Label($"{crown} upper faces    ·    {pavilion} lower faces",94,top+14,16,"ACCEC0");
                int cy=top+159;
                DrawMesh(d,cut,126,cy,Matrix4x4.Identity);
                DrawMesh(d,cut,378,cy-16,Matrix4x4.CreateRotationZ(.12f)*Matrix4x4.CreateRotationX(-1.34f));
                var path=Path.GetFullPath(Path.Combine(folder,cut.Name+".png"));
                var stone=new BitmapImage(new Uri(path));
                d.DrawEllipse(new ImageBrush(stone),new Pen(Ink("61B894"),1),new Point(630,cy),105,105);
            }
        }
        var paper=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        paper.Render(canvas);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(paper));
        using var output=File.Create(Path.Combine(folder,"Cuts.png"));
        encoder.Save(output);
    }

    static void DrawMesh(DrawingContext d,Cut cut,int cx,int cy,Matrix4x4 view)
    {
        Point Project(int i)
        {
            var p=Vector3.Transform(cut.Vertices[i],view);
            return new Point(cx+107*p.X,cy-107*p.Y);
        }
        var line=new Pen(new SolidColorBrush(Color.FromRgb(110,224,178)),.86);
        var key=Vector3.Normalize(new(-.7f,.6f,.6f));
        foreach(var face in cut.Faces)
        {
            var n=Vector3.TransformNormal(face.Normal,view);
            if (n.Z<=.0001f)continue;
            var shape=new StreamGeometry();
            using(var ctx=shape.Open())
            {
                ctx.BeginFigure(Project(face.Loop[0]),true,true);
                foreach(int i in face.Loop.Skip(1))ctx.LineTo(Project(i),true,false);
            }
            float light=MathF.Max(0,Vector3.Dot(n,key));
            var shade=Color.FromRgb(2,(byte)(40+68*light),(byte)(32+38*light));
            d.DrawGeometry(new SolidColorBrush(shade),line,shape);
        }
    }
}
