namespace Emerald.Core;

public static class PlaybackClock
{
    // A seek can put LibVLC's timestamp ahead of the remaining audio.
    // Only the decoder's end event should finish the track.
    public static long Bound(long position,long duration)=>
        duration>0 ? Math.Clamp(position,0,duration) : Math.Max(0,position);
}

public record EngineCommand(string Op, int Generation, string? Path=null, long Position=0, int Volume=35, double Rate=1, string? Device=null, bool Bling=true);
public record Choice(int Id,string Name);
public record Device(string Id,string Name);
public record Observation(int Generation,string State,long Position=0,long Length=0,bool Video=false,bool Seekable=false,
    Choice[]? Audio=null, Choice[]? Subtitles=null,Device[]? Devices=null,string? Error=null);
