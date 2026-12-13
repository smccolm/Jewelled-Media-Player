using LibVLCSharp.Shared;
using Forms = System.Windows.Forms;
using System.Drawing;

namespace Emerald;

// The Forms message pump owns every native player and window operation.
sealed class Decoder : IDisposable
{
    readonly LibVLC vlc;
    readonly Forms.Form video = new() { Text=Program.Name, BackColor=Color.Black, Width=800, Height=490, KeyPreview=true };
    readonly Forms.Panel surface = new() {Dock=Forms.DockStyle.Fill};
    MediaPlayer? player;
    StreamMediaInput? input;
    Media? media;
    Stream? stream;
    int generation, volume, tick;
    long initial;
    double rate=1;
    bool ready,exit,full;
    Rectangle bounds;
    string? device;

    readonly SignalProbe? probe;
    Decoder(bool measure)
    {
        if(measure)probe=new();
        LibVLCSharp.Shared.Core.Initialize(Path.Combine(AppContext.BaseDirectory,"libvlc","win-x64"));
        vlc=new LibVLC("--ignore-config","--no-video-title-show","--no-sub-autodetect-file","--no-metadata-network-access",
            "--no-snapshot-preview","--no-osd","--quiet","--file-caching=150","--no-plugins-cache");
        video.Controls.Add(surface);
        _=video.Handle;
        _=surface.Handle;
        video.FormClosing+=(_,e)=>{ if(exit)return; e.Cancel=true; CloseTrack(); Send(new(generation,"closed")); };
        video.KeyDown+=(_,e)=>{if(e.KeyCode==Forms.Keys.F11 || (full && e.KeyCode==Forms.Keys.Escape)) Fullscreen();};
        surface.DoubleClick+=(_,_)=>Fullscreen();
    }
    void Fullscreen()
    {
        if(!video.Visible)return;
        if(!full) bounds=video.Bounds;
        full=!full;
        video.WindowState=Forms.FormWindowState.Normal;
        video.FormBorderStyle=full ? Forms.FormBorderStyle.None : Forms.FormBorderStyle.Sizable;
        video.Bounds=full?Forms.Screen.FromControl(video).Bounds:bounds;
    }
    static void Send(Observation item) => Console.WriteLine(JsonSerializer.Serialize(item));

    void CloseTrack()
    {
        if(full) Fullscreen();
        video.Hide();
        player?.Stop();
        player?.Dispose(); player=null;
        media?.Dispose(); media=null;
        input?.Dispose(); input=null;
        stream?.Dispose(); stream=null;
    }
    void Command(EngineCommand c)
    {
        if(c.Op=="exit"){ Forms.Application.ExitThread();return; }
        if(c.Op=="open")
        {
            generation=c.Generation;
            CloseTrack();
            stream=File.Open(c.Path!,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            if(Path.GetExtension(c.Path)?.ToLowerInvariant() is ".ogg" or ".oga")stream=VorbisStream.Adapt(stream);
            input=new StreamMediaInput(stream);
            media=new Media(vlc,input);
            player=new MediaPlayer(vlc){ Hwnd=surface.Handle,EnableHardwareDecoding=true };
            probe?.Connect(player);
            player.EnableKeyInput=false;
            player.EnableMouseInput=false;
            initial=c.Position; ready=false; tick=0; volume=c.Volume; rate=c.Rate; device=c.Device;
            player.Volume=volume;
            if(!string.IsNullOrEmpty(device)) player.SetOutputDevice(device);
            if(!player.Play(media)) Fail("Could not open this recording.");
            return;
        }
        if(c.Op=="signal"){probe?.Report();return;}
        if(c.Op=="devices")
        {
            using var probe=new MediaPlayer(vlc);
            var devices=(player??probe).AudioOutputDeviceEnum.Select(d=>new Device(d.DeviceIdentifier,d.Description)).ToArray();
            Send(new(generation,"devices",Devices:devices)); return;
        }
        if(c.Op=="stop"){generation=c.Generation; CloseTrack();return;}
        if(c.Generation!=generation || player is not {} p) return;
        switch(c.Op)
        {
            case "pause": p.SetPause(true);break;
            case "resume": p.SetPause(false);break;
            case "seek": if(p.IsSeekable) p.Time=c.Position; else Send(new(generation,"warning",Error:"This recording cannot seek."));break;
            case "volume": p.Volume=volume=c.Volume;break;
            case "rate": rate=c.Rate;p.SetRate((float)rate);break;
            case "device": device=c.Device;p.SetOutputDevice(device??"");break;
            case "fullscreen": Fullscreen();break;
            case "monitor": if(c.Position>=0 && c.Position<Forms.Screen.AllScreens.Length) video.Bounds=Forms.Screen.AllScreens[c.Position].WorkingArea;break;
            case "size": p.Scale=(float)c.Position;break;
            case "audio": p.SetAudioTrack((int)c.Position);break;
            case "subtitle":p.SetSpu((int)c.Position);break;
            case "delay":p.SetSpuDelay(c.Position*1000);break;
            case "sidecar":p.AddSlave(MediaSlaveType.Subtitle,new Uri(c.Path!).AbsoluteUri,true);break;
        }
    }
    void Fail(string message)
    {
        CloseTrack(); Send(new(generation,"failed",Error:message));
    }
    void Observe()
    {
        if(player is not {} p)return;
        var state=p.State;
        if(state==VLCState.Error) {Fail("Unsupported or damaged recording.");return;}
        if(state==VLCState.Ended || (ready && state==VLCState.Stopped))
        {CloseTrack();Send(new(generation,"ended"));return;}
        if(state==VLCState.Playing && !ready)
        {
            ready=true;
            p.Volume=volume;
            if(initial>0 && p.IsSeekable)p.Time=initial;
            if(rate!=1) p.SetRate((float)rate);
        }
        if(!ready && tick>100){Fail("Timed out opening media.");return;}
        if(p.VoutCount>0 && !video.Visible) video.Show();
        if(ready)probe?.Frame(p);
        bool tracks=tick++%12==0;
        if(state==VLCState.Paused && !tracks && tick>1 && last==state)return;
        last=state;
        Send(new(generation,state.ToString().ToLowerInvariant(),Math.Max(0,p.Time),Math.Max(0,p.Length),video.Visible,p.IsSeekable,
            tracks?p.AudioTrackDescription.Select(x=>new Choice(x.Id,x.Name)).ToArray():null,
            tracks?p.SpuDescription.Select(x=>new Choice(x.Id,x.Name)).ToArray():null));
    }
    VLCState last;
    void Pump()
    {
        using var timer=new Forms.Timer{Interval=125};
        timer.Tick+=(_,_)=>{try{Observe();}catch{Fail("Playback error.");}};
        timer.Start();
        _=Task.Run(async ()=>{
            try{
                while(await Console.In.ReadLineAsync() is {Length:<65536} line)
                {
                    var command=JsonSerializer.Deserialize<EngineCommand>(line)!;
                    video.BeginInvoke((Action)(()=>{try{Command(command);} catch{Fail("Cannot read this file or device.");}}));
                }
            }finally{video.BeginInvoke((Action)Forms.Application.ExitThread);}
        });
        Forms.Application.Run();
    }
    public static int Run(bool measure)
    {
        try{
            using var decoder=new Decoder(measure);
            decoder.Pump();
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    public void Dispose(){ exit=true;CloseTrack();video.Dispose();vlc.Dispose(); }
}
