using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32.SafeHandles;

namespace Emerald.Core;

public record Operation(string Id,string Scope,string Description,string Fields,bool Write=false)
{
    public string Tool=>Id.Replace('.','_');
    public object Schema()
    {
        var properties=new Dictionary<string,object>();
        var required=new List<string>();
        foreach(string field in (Fields+(Write?" expectedRevision! idempotencyKey!":"")).Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            var key=field.TrimEnd('!');
            if(field.EndsWith('!'))required.Add(key);
            properties[key]=key switch{
                "enabled" or "saved" or "play" or "editorVisible" or "queueVisible"=>new{type="boolean"},
                "occurrenceIds" or "mediaIds"=>new{type="array",items=new{type="string"},maxItems=500},
                "percent"=>new{type="integer",minimum=0,maximum=100},
                "lengthWidth"=>new{type="number",minimum=Layout.MinLengthWidth,maximum=Layout.MaxLengthWidth},
                "mainWidth"=>new{type="number",minimum=Layout.MinMain},
                "playlistWidth"=>new{type="number",minimum=Layout.MinPlaylist},
                "rate"=>new{type="number",minimum=.5,maximum=2},
                "positionMs" or "offset" or "limit" or "timeoutMs" or "expectedRevision" or "cursor"=>new{type="integer",minimum=0},
                "value"=>new{type="integer"},
                "decision"=>new{type="string",@enum=new[]{"discard"}},
                "mode"=>new{type="string",@enum=new[]{"off","one","all"}},
                _=>new{type="string"}
            };
        }
        return new{type="object",properties,required,additionalProperties=false};
    }
    public object Describe()=>new{id=Id,tool=Tool,scope=Scope,description=Description,inputSchema=Schema(),mutates=Write,
        precondition=Write?"Use state.get revision and a new idempotencyKey.":"",errors=new[]{"permission_denied","invalid_arguments","revision_conflict","not_found","needs_decision"}};
}

public static class Catalogue
{
    public static readonly Operation[] All=Build().ToArray();
    static IEnumerable<Operation> Build()
    {
        yield return new("actions.list","public","Discover operations by name or domain.","text");
        yield return new("actions.describe","public","Get one operation and its input schema.","id!");
        yield return new("access.status","public","Read the current desktop grant.","");
        yield return new("access.request","public","Signal the owner to open Automation access. Cannot grant permission.","");
        yield return new("state.get","observe","Get transport, playlist and queue state. Pages start at offset zero.","offset limit");
        yield return new("state.wait","observe","Wait for playback state, up to 10 seconds.","state! timeoutMs");
        yield return new("events.read","observe","Read recent actions after a numeric cursor.","cursor");
        yield return new("ui.tree","observe","Inspect panels, buttons and selection.","");
        yield return new("ui.describe","observe","Inspect a named control.","id!");
        yield return new("jobs.get","observe","Read import activity.","");
        yield return new("jobs.cancel","edit","Cancel the active import.","",true);
        yield return new("media.list","observe","List recordings staged by the owner. Paths are withheld.","offset limit");
        yield return new("media.add","edit","Append staged media IDs to queue or editor.","mediaIds! target",true);
        foreach(var (name,fields) in new (string,string)[]{("play","occurrenceId"),("pause",""),("stop",""),("previous",""),("next",""),("seek","positionMs!"),("mute","enabled!"),("shuffle","enabled!"),("repeat","mode!"),("volume","percent!"),("speed","rate!"),("device","deviceId")})
            yield return new("playback."+name,"playback","Playback control: "+name+".",fields,true);
        foreach(var name in new[]{"fullscreen","monitor","size","subtitle","audio","delay"})
            yield return new("video."+name,"playback","Video "+name+". Track ID, monitor index, size (0 fit or 1 actual) or delay in ms.",name=="fullscreen"?"":"value!",true);
        foreach(var name in new[]{"create","select","rename","duplicate","up","down","delete","restore","save","revert","load"})
            yield return new("playlist."+name,"edit","Playlist "+name+". Defaults to the open editor when playlistId is omitted.",name switch{
                "create"=>"name!","rename" or "duplicate"=>"playlistId name!","restore"=>"name","load"=>"playlistId occurrenceId saved play decision",_=>"playlistId"},true);
        foreach(string side in new[]{"editor","queue"})
            foreach(string name in new[]{"append","copy","move","remove","clear","sort","up","down","undo","redo"})
                yield return new(side+"."+name,"edit",name=="append"?"Append occurrences from the other pane to "+side+".":side+" "+name+".",name switch{
                    "append" or "remove" or "up" or "down"=>"occurrenceIds!","move" or "copy"=>"occurrenceIds! beforeOccurrenceId","clear"=>"decision",_=>""},true);
        yield return new("queue.next","edit","Insert editor occurrences after the current item.","occurrenceIds!",true);
        yield return new("queue.save","edit","Commit the current queue to its original source.","",true);
        yield return new("queue.saveAs","edit","Commit the queue to a new named playlist.","name!",true);
        yield return new("layout.set","edit","Set panel visibility and preferred main, left Playlists or Length column widths in DIPs.","editorVisible queueVisible mainWidth playlistWidth lengthWidth",true);
        foreach(string name in new[]{"focus","reveal","select"})
            yield return new("ui."+name,"edit","Target editor or queue.",name switch{"select"=>"target! occurrenceIds!","reveal"=>"target! occurrenceId!",_=>"target!"},true);
        yield return new("settings.bling","edit","Set jewel lighting and button animations. Reduced motion takes priority.","enabled!",true);
        foreach(string name in new[]{"motion","recall","metadata","keys"})
            yield return new("settings."+name,"edit","Set "+(name=="motion"?"reduced motion":name)+".","enabled!",true);
        foreach(string name in new[]{"minimize","maximize","restore","exit"})
            yield return new("window."+name,"edit","Window "+name+".","",true);
    }
}

public static class Wire
{
    public static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    public static string Pipe(bool test)=>"Emerald.v1."+Process.GetCurrentProcess().SessionId+(test?".test":"");
    public static JsonObject Request(string id,JsonObject args)
    {
        var request=new JsonObject{["version"]=1,["requestId"]=Format.Key(),["action"]=id};
        foreach(var key in new[]{"expectedRevision","idempotencyKey"})
            if(args.Remove(key,out var value))request[key]=value;
        request["args"]=args;
        return request;
    }
    public static string Reply(JsonObject request,object? result=null,string? error=null)=>JsonSerializer.Serialize(new{version=1,requestId=request["requestId"]?.ToString(),status=error==null?"completed":"failed",error,result},Json);
    [DllImport("kernel32.dll")]static extern bool GetNamedPipeServerProcessId(SafePipeHandle handle,out int id);
    [DllImport("kernel32.dll")]static extern bool GetNamedPipeClientProcessId(SafePipeHandle handle,out int id);
    public static bool Verified(PipeStream pipe,bool server)
    {
        int pid;
        if(!(server?GetNamedPipeClientProcessId(pipe.SafePipeHandle,out pid):GetNamedPipeServerProcessId(pipe.SafePipeHandle,out pid)))return false;
        using var peer=Process.GetProcessById(pid);
        using var self=Process.GetCurrentProcess();
        if(peer.SessionId!=self.SessionId)return false;
        var file=peer.MainModule?.FileName;
        return (server?new[]{"Emerald.Cli.exe","Emerald.Mcp.exe"}:new[]{"Emerald.exe"}).Any(name=>
            string.Equals(Path.Combine(AppContext.BaseDirectory,name),file,StringComparison.OrdinalIgnoreCase));
    }
    public static async Task<string> Read(Stream stream,CancellationToken token,int max=65536)
    {
        byte[] header=new byte[4];await stream.ReadExactlyAsync(header,token);
        int len=BitConverter.ToInt32(header);
        if(len<=0||len>max)throw new InvalidDataException();
        byte[] data=new byte[len];await stream.ReadExactlyAsync(data,token);return Encoding.UTF8.GetString(data);
    }
    public static async Task Write(Stream stream,string data,CancellationToken token)
    {
        var bytes=Encoding.UTF8.GetBytes(data);
        await stream.WriteAsync(BitConverter.GetBytes(bytes.Length),token);
        await stream.WriteAsync(bytes,token);
    }
    public static async Task<string> Call(JsonObject request,bool test,CancellationToken token=default)
    {
        var action=request["action"]?.ToString();
        if(action=="actions.list")
        {
            string text=request["args"]?["text"]?.ToString()??"";
            return Reply(request,Catalogue.All.Where(a=>a.Id.Contains(text,StringComparison.OrdinalIgnoreCase)).Select(a=>a.Describe()));
        }
        if(action=="actions.describe")
        {
            var op=Catalogue.All.FirstOrDefault(a=>a.Id==request["args"]?["id"]?.ToString());
            return Reply(request,op?.Describe(),op==null?"unknown_action":null);
        }
        try{
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(14000);
            using var pipe=new NamedPipeClientStream(".",Pipe(test),PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
            await pipe.ConnectAsync(1500,timeout.Token);
            if(!Verified(pipe,false))return Reply(request,null,"untrusted_peer");
            await Write(pipe,request.ToJsonString(),timeout.Token);
            return await Read(pipe,timeout.Token,2097152);
        }catch(Exception ex){return Reply(request,null,ex is OperationCanceledException?"timeout":"player_unavailable");}
    }
}
