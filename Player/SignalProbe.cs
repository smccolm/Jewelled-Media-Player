using LibVLCSharp.Shared;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
namespace Emerald;

// Offline integration path. No endpoint is opened for the measured audio.
// Uses the same stream, demux, renderer and native libraries as the worker.
sealed class SignalProbe
{
    readonly short[] samples=new short[48000];
    int written;
    readonly List<string> frames=[];
    readonly MediaPlayer.LibVLCAudioPlayCb receive;
    public SignalProbe()
    {
        receive=(_,address,count,_)=>{
            int index=Volatile.Read(ref written);
            int take=(int)Math.Min(count,samples.Length-index);
            if(take<=0)return;
            Marshal.Copy(address,samples,index,take);
            Volatile.Write(ref written,index+take);
        };
    }
    public void Connect(MediaPlayer player)
    {
        player.SetAudioFormat("S16N",48000,1);
        player.SetAudioCallbacks(receive,null,null,null,null);
    }
    public void Frame(MediaPlayer player)
    {
        if(player.VoutCount==0 || frames.Count>=2 || player.Time<500+frames.Count*850)return;
        var file=Path.Combine(Path.GetTempPath(),Format.Key()+".png");
        try{
            if(player.TakeSnapshot(0,file,320,0) && File.Exists(file))
                frames.Add(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))));
        }finally{if(File.Exists(file))File.Delete(file);}
    }
    public void Report()
    {
        int n=Volatile.Read(ref written);
        double energy=0;
        for(int i=0;i<n;i++)energy+=(double)samples[i]*samples[i];
        double strongest=0;int hz=0;
        if(n>0)
        {
            // Frequency scan over the two expected fixture tones and surrounding bins.
            for(int f=350;f<=520;f++)
            {
                double prev=0,prev2=0,k=2*Math.Cos(Math.Tau*f/48000);
                for(int i=0;i<n;i++){double next=samples[i]+k*prev-prev2;prev2=prev;prev=next;}
                double power=prev*prev+prev2*prev2-k*prev*prev2;
                if(power>strongest){strongest=power;hz=f;}
            }
        }
        Console.WriteLine(JsonSerializer.Serialize(new{State="signal",Samples=n,Frequency=hz,Rms=Math.Sqrt(energy/Math.Max(1,n)),Frames=frames}));
    }
}
