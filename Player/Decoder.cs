using LibVLCSharp.Shared;
using Forms = System.Windows.Forms;

namespace Emerald;

// The Forms message pump owns every native player and window operation.
sealed class Decoder : IDisposable
{
    readonly LibVLC vlc;
    readonly Forms.Panel surface=new(){BackColor=System.Drawing.Color.Black,TabStop=false};
    VideoWindow? video;
    bool VideoVisible=>video?.IsVisible==true;
    MediaPlayer? player;
    StreamMediaInput? input;
    Media? media;
    Stream? stream;
    int generation, volume, tick;
    long initial;
    double rate=1;
    bool ready,exit,bling,hasPicture;
    string? device;

    readonly SignalProbe? probe;
    Decoder(bool measure)
    {
        if(measure)probe=new();
        LibVLCSharp.Shared.Core.Initialize(Path.Combine(AppContext.BaseDirectory,"libvlc","win-x64"));
        vlc=new LibVLC("--ignore-config","--no-video-title-show","--no-sub-autodetect-file","--no-metadata-network-access",
            "--no-snapshot-preview","--no-osd","--quiet","--file-caching=150","--no-plugins-cache");
        // Keep one native playback handle. Audio alone needs no WPF window.
        _=surface.Handle;
    }
    void ShowVideo()
    {
        if(video==null)
        {
            video=new VideoWindow(surface);
            video.TogglePlay+=()=>{if(player is { CanPause:true } p)p.SetPause(p.IsPlaying);};
            if(probe!=null)
            {
                video.ShowActivated=false;video.ShowInTaskbar=false;
                video.WindowStartupLocation=WindowStartupLocation.Manual;
                video.Left=-10000;video.Top=0;
            }
            video.Closing+=(_,e)=>{
                if(exit)return;
                // WPF cannot hide a window during Closing. Keep VLC's host
                // alive for the next track and finish after the cancellation.
                e.Cancel=true;
                var closing=player;
                video.Dispatcher.BeginInvoke(()=>{
                    if(closing==null || player!=closing)return;
                    CloseTrack();Send(new(generation,"closed"));
                });
            };
        }
        video.SetBling(bling);
        if(!video.IsVisible)video.Show();
    }
    static void Send(Observation item) => Console.WriteLine(JsonSerializer.Serialize(item));

    void CloseTrack()
    {
        video?.Dismiss();
        ReleaseMedia();
    }

    // The queue decides whether an end event means another open or a stop.
    // Keep the window (and its fullscreen monitor) while changing decoders.
    void ReleaseMedia()
    {
        hasPicture=false;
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
            ReleaseMedia();
            stream=File.Open(c.Path!,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            if(Path.GetExtension(c.Path)?.ToLowerInvariant() is ".ogg" or ".oga")stream=VorbisStream.Adapt(stream);
            input=new StreamMediaInput(stream);
            media=new Media(vlc,input);
            player=new MediaPlayer(vlc){ Hwnd=surface.Handle,EnableHardwareDecoding=true };
            probe?.Connect(player);
            player.EnableKeyInput=false;
            player.EnableMouseInput=false;
            initial=c.Position; ready=false; tick=0; volume=c.Volume; rate=c.Rate; device=c.Device;bling=c.Bling;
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
            case "bling": bling=c.Bling;video?.SetBling(bling);break;
            case "fullscreen": video?.Fullscreen();break;
            case "monitor": if(c.Position>=0 && c.Position<Forms.Screen.AllScreens.Length)video?.MoveTo(Forms.Screen.AllScreens[c.Position]);break;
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
        {ReleaseMedia();Send(new(generation,"ended"));return;}
        if(state==VLCState.Playing && !ready)
        {
            ready=true;
            p.Volume=volume;
            if(initial>0 && p.IsSeekable)p.Time=initial;
            if(rate!=1) p.SetRate((float)rate);
        }
        if(!ready && tick>100){Fail("Timed out opening media.");return;}
        if(!hasPicture)
        {
            if(p.VoutCount>0)
            {
                ShowVideo();
                hasPicture=true;
            }
            // Playing can precede the first video frame. Only dismiss a
            // retained window once the new input reports audio alone.
            else if(VideoVisible && ready && p.AudioTrackCount>0 && p.VideoTrackCount==0)
                video?.Dismiss();
        }
        if(video is {IsVisible:true} && state is VLCState.Playing or VLCState.Paused)
            video.ShowPlayback(state==VLCState.Playing);
        if(ready)probe?.Frame(p);
        bool tracks=tick++%12==0;
        if(state==VLCState.Paused && !tracks && tick>1 && last==state)return;
        last=state;
        long duration=Math.Max(0,p.Length);
        Send(new(generation,state.ToString().ToLowerInvariant(),PlaybackClock.Bound(p.Time,duration),duration,hasPicture,p.IsSeekable,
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
                    surface.BeginInvoke((Action)(()=>{try{Command(command);} catch{Fail("Cannot read this file or device.");}}));
                }
            }finally{surface.BeginInvoke((Action)Forms.Application.ExitThread);}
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
    public void Dispose(){ exit=true;CloseTrack();video?.Close();surface.Dispose();vlc.Dispose(); }
}
