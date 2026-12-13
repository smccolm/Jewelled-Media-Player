using Windows.Media;
namespace Emerald;
public partial class MainWindow
{
    Windows.Media.Playback.MediaPlayer? keysPlayer;
    SystemMediaTransportControls? controls;
    void AttachMediaKeys()
    {
        if(testing)return;
        try{
            Windows.Media.Devices.MediaDevice.DefaultAudioRenderDeviceChanged+=OutputChanged;
            Closed+=(_,_)=>Windows.Media.Devices.MediaDevice.DefaultAudioRenderDeviceChanged-=OutputChanged;
            keysPlayer=new();
            keysPlayer.CommandManager.IsEnabled=false;
            controls=keysPlayer.SystemMediaTransportControls;
            controls.ButtonPressed+=(_,e)=>Dispatcher.BeginInvoke(()=>{
                if(!s.MediaKeys)return;
                switch(e.Button)
                {
                    case SystemMediaTransportControlsButton.Play:Run("playback.play");break;
                    case SystemMediaTransportControlsButton.Pause:Run("playback.pause");break;
                    case SystemMediaTransportControlsButton.Stop:Run("playback.stop");break;
                    case SystemMediaTransportControlsButton.Next:Run("playback.next");break;
                    case SystemMediaTransportControlsButton.Previous:Run("playback.previous");break;
                }
            });
            Closed+=(_,_)=>keysPlayer.Dispose();
            SyncMediaKeys();
        }catch{controls=null;Status("Windows media controls unavailable");}
    }
    void OutputChanged(object sender,Windows.Media.Devices.DefaultAudioRenderDeviceChangedEventArgs args)
    {
        Dispatcher.BeginInvoke(()=>{
            if(closing || !IsLive || args.Role!=Windows.Media.Devices.AudioDeviceRole.Default)return;
            Run("playback.pause");
            Status("Output changed. Check the device before resuming.",true);
        });
    }
    void SyncMediaKeys()
    {
        if(controls==null)return;
        try{
            controls.IsEnabled=s.MediaKeys;
            if(!s.MediaKeys)return;
            controls.IsPlayEnabled=controls.IsPauseEnabled=controls.IsStopEnabled=controls.IsNextEnabled=controls.IsPreviousEnabled=s.Current!=null;
            controls.PlaybackStatus=state switch{"playing"=>MediaPlaybackStatus.Playing,"paused"=>MediaPlaybackStatus.Paused,_=>MediaPlaybackStatus.Stopped};
            var info=controls.DisplayUpdater;
            info.Type=MediaPlaybackType.Music;
            info.MusicProperties.Title=s.ShowMetadata?s.Current?.Title??Program.Name:Program.Name;
            info.Update();
        }catch{controls=null;}
    }
}
