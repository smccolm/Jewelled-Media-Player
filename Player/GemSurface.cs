using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Emerald;

// Tools/GemCuts traces both the still stone and the moving softbox. Keep
// the latter lazy so disabling effects also avoids decoding the light maps.
internal sealed class GemSurface
{
    static readonly GemSurface Play=new("Play"), Stop=new("Stop");
    internal static GemSurface For(bool play)=>play?Play:Stop;

    internal readonly ImageBrush Stone;
    readonly Lazy<ImageBrush[]> lights;

    GemSurface(string name)
    {
        Stone=Brush(Read(name));
        lights=new(()=>Frames(Read(name+"Light")));
    }
    static BitmapSource Read(string name)
    {
        var uri=new Uri($"pack://application:,,,/Emerald;component/Stones/{name}.png");
        return BitmapFrame.Create(uri,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
    }
    static ImageBrush Brush(BitmapSource image)
    {
        var brush=new ImageBrush(image);
        brush.Freeze();
        return brush;
    }
    static ImageBrush[] Frames(BitmapSource atlas)
    {
        int size=atlas.PixelWidth;
        return Enumerable.Range(0,atlas.PixelHeight/size)
            .Select(i=>Brush(new CroppedBitmap(atlas,new Int32Rect(0,i*size,size,size)))).ToArray();
    }
    internal void Illuminate(DrawingContext dc,Point center,double radius,double t)
    {
        var frames=lights.Value;
        double position=t*(frames.Length-1);
        int index=(int)position;
        double mix=position-index;
        void Layer(int i,double opacity)
        {
            if(opacity<=0 || i==0 || i>=frames.Length-1)return;
            dc.PushOpacity(opacity);
            dc.DrawEllipse(frames[i],null,center,radius,radius);
            dc.Pop();
        }
        Layer(index,1-mix);
        Layer(index+1,mix);
    }
}
