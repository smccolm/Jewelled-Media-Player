namespace Emerald.Core;

public record EngineCommand(string Op, int Generation, string? Path=null, long Position=0, int Volume=35, double Rate=1, string? Device=null);
public record Choice(int Id,string Name);
public record Device(string Id,string Name);
public record Observation(int Generation,string State,long Position=0,long Length=0,bool Video=false,bool Seekable=false,
    Choice[]? Audio=null, Choice[]? Subtitles=null,Device[]? Devices=null,string? Error=null);
