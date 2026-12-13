using System.Windows.Controls;
using System.Windows.Automation;
using System.Text.Json.Nodes;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;

namespace Emerald;
public partial class MainWindow
{
    int access;
    internal bool DenyTestGrant {get;set;}
    DateTime expires;
    readonly CancellationTokenSource shutdown=new();
    string epoch=Format.Key();
    string grant=Format.Key();
    List<Song> staged=[];
    readonly List<(long Cursor,string Action,DateTime At)> recent=[];
    long cursor;
    void StartAccess()
    {
        if(testing && !DenyTestGrant)
        {
            access=3;expires=DateTime.UtcNow.AddMinutes(15);
            var dir=Path.Combine(Environment.CurrentDirectory,"artifacts","fixtures");
            if(Directory.Exists(dir))staged=Directory.GetFiles(dir,"*.flac").Select(MediaFiles.Read).ToList();
            SetVolume(0,false);
        }
        _=Task.Run(Listen);
    }
    void ShutdownAccess(){Revoke();shutdown.Cancel();}
    void Revoke(){access=0;staged.Clear();grant=Format.Key();UpdateDeck();}
    void AccessOptions(ItemsControl menu)
    {
        var options=Item(menu,access==0?"Automation access":"Automation on  ·  "+expires.ToLocalTime().ToShortTimeString());
        void Enable(int level,string label)=>Item(options,label,()=>{
            if(!Confirm("For 30 minutes, allow local users of this installation’s CLI and MCP bridge to "+
                (level==1?"read player state":level==2?"read state and control playback":"read state, control playback and edit playlists")+
                "? Other software running as you can also launch these tools. An external client may share metadata with its provider."))return;
            Revoke();access=level;expires=DateTime.UtcNow.AddMinutes(30);Status("Automation on for 30 minutes");
        });
        Enable(1,"Observe");Enable(2,"Control playback");Enable(3,"Control and edit");
        Item(options,"Share files for import…",async()=>{
            var picker=new Microsoft.Win32.OpenFileDialog{Filter=MediaFiles.Filter,Multiselect=true};
            if(picker.ShowDialog(this)!=true)return;
            var active=grant;
            try{
                var paths=picker.FileNames;
                var result=await Task.Run(()=>MediaFiles.Scan(paths,CancellationToken.None,new Progress<int>()));
                if(active==grant){staged=result.Songs;Status("Shared "+staged.Count+" recordings");}
            }catch(Exception ex){Error(ex);}
        },access==3);
        Item(options,"Recent activity",()=>Info("Agent activity",string.Join("\n",recent.TakeLast(12).Select(x=>$"{x.At.ToLocalTime():t}   {x.Action}"))));
        Item(options,"Revoke immediately",Revoke,access!=0);
    }
    async Task Listen()
    {
        var token=shutdown.Token;
        using var slots=new SemaphoreSlim(4);
        while(!token.IsCancellationRequested)
        {
            try{
                await slots.WaitAsync(token);
                var pipe=new NamedPipeServerStream(Wire.Pipe(testing),PipeDirection.InOut,4,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(token);
                _=Task.Run(async ()=>{
                    using(pipe)
                    using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        timeout.CancelAfter(13000);
                        try{
                            if(!Wire.Verified(pipe,true))return;
                            var json=await Wire.Read(pipe,timeout.Token);
                            var request=JsonNode.Parse(json,null,new(){MaxDepth=12})!.AsObject();
                            var reply=await Dispatcher.InvokeAsync(()=>Handle(request,timeout.Token)).Task.Unwrap();
                            await Wire.Write(pipe,reply,timeout.Token);
                        }catch(Exception){}finally{if(!token.IsCancellationRequested)slots.Release();}
                    }
                });
            }catch(OperationCanceledException){return;}
            catch{if(!token.IsCancellationRequested)await Task.Delay(200);}
        }
    }
    object Snapshot(JsonObject a)
    {
        int offset=Math.Max(0,a["offset"]?.GetValue<int>()??0),limit=Math.Clamp(a["limit"]?.GetValue<int>()??100,1,250);
        object Page(Sequence? list)=>new{list?.Revision,list?.Dirty,count=list?.Rows.Count??0,
            rows=list?.Rows.Skip(offset).Take(limit).Select(x=>new{occurrenceId=x.Id,x.MediaId,x.Title,x.Artist,x.Album,durationMs=x.Length})};
        return new{epoch,cursor,s.Revision,state,positionMs=s.Position,durationMs=length,currentOccurrenceId=s.CurrentId,playbackGeneration=generation,
            s.Volume,s.Muted,s.Shuffle,s.Repeat,s.Rate,s.Device,devices,video,audio,subtitles,
            s.SelectedId,s.SourceId,s.SourceVersion,s.Stale,queue=Page(s.Queue),editor=Page(s.Editor),
            playlists=s.Lists.Where(p=>!p.Deleted).Take(500).Select(p=>new{p.Name,p.Id,p.Version,p.Dirty,p.Base,count=p.Rows.Count}),
            layout=new{editorVisible=s.Layout.Editor,queueVisible=s.Layout.Queue,s.Layout.LengthWidth,
                s.Layout.MainWidth,s.Layout.PlaylistWidth,sideBySide=Divider.Visibility==Visibility.Visible,
                deckWidth=Deck.ActualWidth,editorWidth=s.Layout.Editor?Editor.ActualWidth:0,
                queueWidth=s.Layout.Queue?QueuePanel.ActualWidth:0,window=WindowState.ToString(),Width,Height},
            s.Recall,s.ReducedMotion,s.Bling,s.MediaKeys,s.ShowMetadata};
    }
    async Task<string> Handle(JsonObject r,CancellationToken token)
    {
        string Ok(object? value)=>Wire.Reply(r,value);
        string Fail(string error)=>Wire.Reply(r,new{revision=s.Revision},error);
        try{
            if(r["version"]?.GetValue<int>()!=1)throw new Rule("unsupported_version");
            string action=r["action"]!.GetValue<string>();
            var op=Catalogue.All.FirstOrDefault(x=>x.Id==action)??throw new Rule("unknown_action");
            var a=r["args"]?.AsObject()??new();
            if(expires<=DateTime.UtcNow && access!=0)Revoke();
            if(action=="access.status")return Ok(new{level=access,expires});
            if(action=="access.request"){Status("Access requested. Open F10 → Automation access.");return Fail("approval_required");}
            int level=op.Scope switch{"observe"=>1,"playback"=>2,_=>3};
            if(access<level || closing)throw new Rule("permission_denied");
            string granted=grant;
            if(action=="state.wait")
            {
                var until=DateTime.UtcNow.AddMilliseconds(Math.Clamp(a["timeoutMs"]?.GetValue<int>()??5000,0,10000));
                while(state!=a["state"]?.ToString())
                {
                    if(DateTime.UtcNow>=until)return Fail("timeout");
                    await Task.Delay(50,token);
                    if(granted!=grant||expires<=DateTime.UtcNow)throw new Rule("permission_denied");
                }
            }
            if(action is "state.get" or "state.wait")return Ok(Snapshot(a));
            if(action=="jobs.get")return Ok(new{importRunning=scan!=null});
            if(action=="events.read")
            {
                var after=a["cursor"]?.GetValue<long>()??0;
                return Ok(new{epoch,cursor,gap=after<cursor-recent.Count,events=recent.Where(x=>x.Cursor>after).Select(x=>new{x.Cursor,x.Action,x.At})});
            }
            if(action=="media.list")return Ok(staged.Skip(Math.Max(0,a["offset"]?.GetValue<int>()??0)).Take(Math.Clamp(a["limit"]?.GetValue<int>()??100,1,250)).Select(x=>new{x.MediaId,x.Title,x.Artist,x.Length}));
            if(action is "ui.tree" or "ui.describe")return Ok(new{
                controls=Children<JewelButton>(Root).Where(b=>a["id"]==null||a["id"]!.ToString()==b.Tag.ToString()).Select(b=>new{id=b.Tag,name=AutomationProperties.GetName(b),b.IsVisible,b.IsEnabled,b.IsKeyboardFocused}),
                queueSelection=Ids(Tracks),editorSelection=Ids(Edits)});
            if(!op.Write)return Fail("unknown_action");
            var fields=op.Fields.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            if(a.Any(kv=>!fields.Any(f=>f.TrimEnd('!')==kv.Key)) || fields.Any(f=>f.EndsWith('!')&&a[f[..^1]]==null))return Fail("invalid_arguments");
            string? key=r["idempotencyKey"]?.GetValue<string>();
            if(string.IsNullOrWhiteSpace(key)||key.Length>120)return Fail("key_required");
            string receipt=grant+"-"+key;
            var fingerprint=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(action+a.ToJsonString()+r["expectedRevision"])));
            if(s.Receipts.TryGetValue(receipt,out var prior))return prior==fingerprint?Ok(new{replayed=true,s.Revision}):Fail("key_reused");
            if(r["expectedRevision"]?.GetValue<long>()!=s.Revision)return Fail("revision_conflict");
            if(token.IsCancellationRequested || closing || grant!=granted)return Fail("permission_denied");
            if(action=="media.add")
            {
                var ids=a["mediaIds"]!.Deserialize<string[]>()!;
                if(ids.Length is 0 or >500)return Fail("invalid_arguments");
                var rows=ids.Select(id=>staged.Find(x=>x.MediaId==id)??throw new Rule("not_found")).ToList();
                s.Add(rows,editor:a["target"]?.ToString()=="editor");s.Revision++;Refresh();
                s.Receipts[receipt]=fingerprint;if(s.Receipts.Count>128)s.Receipts.Remove(s.Receipts.Keys.First());await Persist();
            }
            else await Act(action,a,receipt,fingerprint);
            recent.Add((++cursor,action,DateTime.UtcNow));if(recent.Count>100)recent.RemoveAt(0);
            return Ok(new{s.Revision,s.CurrentId,generation,cursor});
        }catch(Rule ex){return Fail(ex.Message);}
        catch{return Fail("invalid_arguments");}
    }
}
