using System.IO;
using System.Numerics;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GemCuts;

internal static class Render
{
    // Variant D, measured in the exposed band at 64 px. Fit a single exposure
    // per channel and one global contrast curve. Never assign facet colors.
    static readonly Vector3 Target = new(6.36f,110.32f,51.52f);
    const float TargetY=.13779f;
    internal record struct Grade(Vector3 Gain, float Contrast);

    static float Srgb(float linear) => 255*(linear<=.0031308f ? 12.92f*linear :
        1.055f*MathF.Pow(linear,1/2.4f)-.055f);
    static float Linear(float code) => code<=10.31475f ? code/3294.6f :
        MathF.Pow((code/255+.055f)/1.055f,2.4f);
    static float Map(float radiance,float exposure,float contrast)
        => Srgb(1-MathF.Exp(-exposure*MathF.Pow(radiance,contrast)));

    static Grade Match(Vector3[] samples)
    {
        float Gain(int channel,float contrast)
        {
            float lo=.00001f,hi=200;
            for(int i=0;i<23;++i)
            {
                float gain=(lo+hi)*.5f;
                double sum=0;
                foreach(var c in samples)sum+=Map(c[channel],gain,contrast);
                if(sum<samples.Length*Target[channel])lo=gain;else hi=gain;
            }
            return (lo+hi)*.5f;
        }
        float lower=.15f,upper=2;
        Grade g=default;
        for(int i=0;i<12;i++)
        {
            float s=(lower+upper)*.5f;
            g=new(new(Gain(0,s),Gain(1,s),Gain(2,s)),s);
            double y=0;
            foreach(var c in samples)
            {
                y+=.2126*Linear(Map(c.X,g.Gain.X,s))+.7152*Linear(Map(c.Y,g.Gain.Y,s))
                     +.0722*Linear(Map(c.Z,g.Gain.Z,s));
            }
            if(y< TargetY*samples.Length)lower=s;else upper=s;
        }
        return g;
    }

    public static Grade Calibrate(Cut cut)
    {
        var samples = new List<Vector3>();
        for(int y=0;y<64;++y)
        for(int x=0;x<64;++x)
        {
            var a = new Vector3(x-31.5f,31.5f-y,0);
            if(a.Length() is <15 or >24.8f)continue;
            samples.Add(Optics.Trace(cut,a*(cut.Aperture/25.62f)+2*Vector3.UnitZ,-Vector3.UnitZ,[]));
        }
        var grade=Match(samples.ToArray());
        Console.WriteLine($"{cut.Name} exposures {grade.Gain} contrast {grade.Contrast:F3}");
        return grade;
    }

    public static byte[] Image(Cut cut, Grade grade, int size, int aa)
    {
        var pixels=new byte[size*size*4];
        Parallel.For(0,size,y=>{
            for(int x=0;x<size;x++)
            {
                Vector3 value=default;
                for(int i=0;i<aa;++i)
                for(int j=0;j<aa;++j)
                {
                    var pos = Position(x,y,i,j,size,aa,cut.Aperture);
                    value+=Optics.Trace(cut,pos,-Vector3.UnitZ,[]);
                }
                value/=aa*aa;
                int k=(x+y*size)*4;
                for(int ch=0;ch<3;ch++)
                    pixels[k+2-ch]=(byte)Math.Clamp((int)MathF.Round(Map(value[ch],grade.Gain[ch],grade.Contrast)),0,255);
                pixels[k+3]=255;
            }
        });
        return pixels;
    }

    // Trace one more light at a set of positions. Store only its response
    // as mint-tinted opacity. WPF displays this above the still render.
    public static byte[] Highlights(Cut cut, int size, int count)
    {
        var atlas=new byte[size*size*4*count];
        Parallel.For(0,size,y=>{
            Span<float> power=stackalloc float[count];
            for(int x=0;x<size;x++)
            {
                power.Clear();
                for(int i=0;i<2;++i)
                for(int j=0;j<2;++j)
                    Optics.Trace(cut,Position(x,y,i,j,size,2,cut.Aperture),-Vector3.UnitZ,power);
                for(int frame=1;frame<count-1;frame++)
                {
                    int k=4*((frame*size+y)*size+x);
                    atlas[k]=216; atlas[k+1]=255; atlas[k+2]=163;
                    atlas[k+3]=(byte)MathF.Round(150*(1-MathF.Exp(-.72f*power[frame])));
                }
            }
        });
        return atlas;
    }

    static Vector3 Position(int x,int y,int i,int j,int size,int aa,float aperture)
    {
        var p=new Vector2(2*(x+(i+.5f)/aa)/size-1,1-2*(y+(j+.5f)/aa)/size);
        // Continue the rim out to the image boundary to avoid black fringes
        // when the circular opening is downsampled by WPF.
        if (p.LengthSquared()>1)p=Vector2.Normalize(p);
        return new(p*aperture,2);
    }
    public static void Write(string path, int w,int h, byte[] pixels)
    {
        var bitmap=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,4*w);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file=File.Create(path);
        encoder.Save(file);
    }
}
