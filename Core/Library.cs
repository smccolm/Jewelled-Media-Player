using System.Text.Json.Serialization;
namespace Emerald.Core;

public static class Format
{
    public static string Key()=>Guid.NewGuid().ToString("N");
    public static string Clock(long ms) => ms<0?"–:––": ms>=3600000?$"{ms/3600000}:{ms/60000%60:00}:{ms/1000%60:00}":$"{ms/60000}:{ms/1000%60:00}";
    public static string Summary(IReadOnlyList<Song> rows)
    {
        long total=rows.Sum(x=>Math.Max(x.Length,0));
        int unknown=rows.Count(x=>x.Length<0);
        var length=total<3600000?Clock(total):$"{total/3600000d:0.#} hours";
        return $"{rows.Count} {(rows.Count==1?"item":"items")}, {length}"+(unknown>0?$" + {unknown} unknown":"");
    }
}

public sealed record Song(string Path,string Title,long Length=-1,string Artist="",string Album="",string Details="")
{
    public string Id {get;init;}=Format.Key();
    public string MediaId {get;init;}=Format.Key();
    [JsonIgnore] public string Duration=>Format.Clock(Length);
    [JsonIgnore] public string Label=>string.IsNullOrWhiteSpace(Artist)?Title:$"{Title}  ·  {Artist}";
    public Song Copy()=>this with{Id=Format.Key()};
    public override string ToString()=>Label;
}

public class Rule(string code) : Exception(code);

public class Sequence
{
    // Row lists are replaced on edit. The writer sees the old references, never undo stacks.
    public Sequence Capture()=> (Sequence)MemberwiseClone();
    public List<Song> Rows {get;set;}=[];
    public long Revision {get;set;}
    public bool Dirty {get;set;}
    readonly Stack<(List<Song>,bool)> undo=new(),redo=new();
    public void Replace(List<Song> updated,bool reset=false,bool dirty=true)
    {
        if(updated.Count>100000)throw new Rule("too_many_items");
        if(reset)undo.Clear();
        else{
            if(undo.Count>=60)undo.Clear();
            undo.Push((Rows,Dirty));
        }
        redo.Clear(); Rows=updated; Revision++; Dirty=dirty;
    }
    public void Clean()
    {
        Dirty=false; Revision++; undo.Clear();redo.Clear();
    }
    public void Undo(bool forward)
    {
        var (from,to)=forward?(redo,undo):(undo,redo);
        if(!from.TryPop(out var snapshot))throw new Rule("no_history");
        to.Push((Rows,Dirty));(Rows,Dirty)=snapshot;Revision++;
    }
    public List<Song> Selected(string[] ids)
    {
        var keys=ids.ToHashSet();
        var found=Rows.Where(s=>keys.Contains(s.Id)).ToList();
        if(found.Count==0 || found.Count!=keys.Count)throw new Rule("not_found");
        return found;
    }
    public void InsertCopies(IEnumerable<Song> rows,int? index=null)
    {
        var list=Rows.ToList();
        list.InsertRange(index??list.Count,rows.Select(x=>x.Copy()));
        Replace(list);
    }
    public void Edit(string action,string[] ids,string? before=null)
    {
        switch(action)
        {
            case "clear": Replace([]);return;
            case "sort": Replace(Rows.OrderBy(s=>s.Title,StringComparer.CurrentCultureIgnoreCase).ToList());return;
            case "undo": case "redo": Undo(action=="redo");return;
        }
        var chosen=Selected(ids);
        var keys=ids.ToHashSet();
        var rest=Rows.Where(s=>!keys.Contains(s.Id)).ToList();
        if(action=="remove"){Replace(rest);return;}
        if(action=="copy"){rest=[..Rows];chosen=chosen.Select(x=>x.Copy()).ToList();}
        if(action is "up" or "down")
        {
            int index=action=="up"?Rows.IndexOf(chosen.First())-1:Rows.IndexOf(chosen.Last())-chosen.Count+2;
            rest.InsertRange(Math.Clamp(index,0,rest.Count),chosen);
        }
        else if(action is "move" or "copy")
        {
            if(action=="move" && before!=null && keys.Contains(before))return;
            int index=before==null?rest.Count:rest.FindIndex(s=>s.Id==before);
            if(index<0)throw new Rule("not_found");
            rest.InsertRange(index,chosen);
        }
        else throw new Rule("unknown_action");
        Replace(rest);
    }
}

public class Playlist : Sequence
{
    public string Id {get;set;}=Format.Key();
    public string Name {get;set;}="";
    public long Version {get;set;}=1;
    public long Base {get;set;}=1;
    public List<Song> Saved {get;set;}=[];
    public bool Deleted {get;set;}
    [JsonIgnore] public string Display=>Name+(Dirty?" •":"");
    public void Commit(List<Song> rows,bool fromQueue)
    {
        Version++; Saved=[..rows];
        if(!fromQueue || !Dirty || Rows.SequenceEqual(rows))
        {
            Base=Version;Rows=[..rows];Clean();
        }
    }
    public override string ToString()=>Display;
}

// Device-relative offsets in WPF units survive changes to desktop origin and DPI.
public sealed record WindowLocation(string Display,double X,double Y);

public partial class Layout
{
    public const double DefaultLengthWidth=95, MinLengthWidth=72, MaxLengthWidth=240;
    public double LengthWidth {get;set;}=DefaultLengthWidth;
    public bool Editor {get;set;}=true;
    public bool Queue {get;set;}=true;
    public double Split {get;set;}=.5;
    public double Rail {get;set;}=.255;
    public double Left {get;set;}=-99999;
    public double Top {get;set;}=-99999;
    public WindowLocation? Location {get;set;}
    public Dictionary<int,double[]> Sizes {get;set;}=[];
    public Dictionary<string,string[]> Selections {get;set;}=[];
    public Dictionary<string,double> Scroll {get;set;}=[];
    [JsonIgnore] public int Mode=>(Editor?2:0)+(Queue?1:0);
}

public class Session
{
    public List<Playlist> Lists {get;set;}=[];
    public Session Capture()
    {
        var snapshot=(Session)MemberwiseClone();
        snapshot.Queue=Queue.Capture();
        snapshot.Lists=Lists.Select(p=>(Playlist)p.Capture()).ToList();
        snapshot.Layout=new Layout{Editor=Layout.Editor,Queue=Layout.Queue,Split=Layout.Split,Rail=Layout.Rail,LengthWidth=Layout.LengthWidth,Left=Layout.Left,Top=Layout.Top,
            MainWidth=Layout.MainWidth,PlaylistWidth=Layout.PlaylistWidth,
            Location=Layout.Location,Sizes=new(Layout.Sizes),Selections=new(Layout.Selections),Scroll=new(Layout.Scroll)};
        snapshot.Back=[..Back];snapshot.Seen=[..Seen];snapshot.Receipts=new(Receipts);
        return snapshot;
    }
    public string? SelectedId {get;set;}
    public Sequence Queue {get;set;}=new();
    public string? SourceId {get;set;}
    public long SourceVersion {get;set;}
    public string? CurrentId {get;set;}
    public long Position {get;set;}
    public int Volume {get;set;}=35;
    public bool Muted {get;set;}
    public string Repeat {get;set;}="off";
    public bool Shuffle {get;set;}
    public bool ReducedMotion {get;set;}
    public bool Bling {get;set;}=true;
    public bool Recall {get;set;}=true;
    public bool MediaKeys {get;set;}=true;
    public bool ShowMetadata {get;set;}
    public string? Device {get;set;}
    public double Rate {get;set;}=1;
    public Layout Layout {get;set;}=new();
    public List<string> Back {get;set;}=[];
    public List<string> Seen {get;set;}=[];
    public long Revision {get;set;}
    public Dictionary<string,string> Receipts {get;set;}=[];
    [JsonIgnore] public Playlist? Editor=>Lists.Find(x=>x.Id==SelectedId && !x.Deleted);
    [JsonIgnore] public Playlist? Source=>Lists.Find(x=>x.Id==SourceId && !x.Deleted);
    [JsonIgnore] public Song? Current=>Queue.Rows.Find(x=>x.Id==CurrentId);
    [JsonIgnore] public bool Stale=>Source!=null && Source.Version!=SourceVersion;
    public Playlist Find(string? id)=>Lists.Find(x=>x.Id==id && !x.Deleted)??throw new Rule("not_found");
    public string ValidateName(string? name,string? except=null)
    {
        name=name?.Trim();
        if(string.IsNullOrEmpty(name) || name.Length>128 || name.Any(char.IsControl))throw new Rule("invalid_name");
        if(Lists.Any(l=>l.Id!=except && !l.Deleted && string.Equals(l.Name,name,StringComparison.OrdinalIgnoreCase)))throw new Rule("name_in_use");
        return name;
    }
    public Playlist Create(string name,IEnumerable<Song>? from=null,bool select=true)
    {
        var list=new Playlist{Name=ValidateName(name),Saved=from?.ToList()??[]};
        list.Rows=[..list.Saved];Lists.Add(list);
        if(select)SelectedId=list.Id;
        return list;
    }
    public void Delete(Playlist p)
    {
        p.Deleted=true;
        if(SelectedId==p.Id)SelectedId=Lists.FirstOrDefault(l=>!l.Deleted)?.Id;
        if(SourceId==p.Id){SourceId=null;SourceVersion=0;Queue.Dirty=true;Queue.Revision++;}
    }
    public void Load(Playlist p,string? id=null,bool discard=false,bool saved=false)
    {
        if(Queue.Dirty && !discard)throw new Rule("needs_decision");
        var rows=saved?p.Saved:p.Rows;
        if(id!=null && !rows.Any(x=>x.Id==id))throw new Rule("not_found");
        Queue.Replace([..rows],true,!saved && p.Dirty);
        SourceId=p.Id;SourceVersion=saved?p.Version:p.Base;
        ResetTraversal(id??rows.FirstOrDefault()?.Id);
    }
    public void ResetTraversal(string? id)
    {
        CurrentId=id; Position=0;Back.Clear();Seen.Clear();
    }
    public void Add(IEnumerable<Song> rows,bool next=false,bool editor=false)
    {
        Sequence target=editor?Editor??throw new Rule("no_playlist"):Queue;
        target.InsertCopies(rows,next?target.Rows.FindIndex(x=>x.Id==CurrentId)+1:null);
        if(!editor)CurrentId??=target.Rows.FirstOrDefault()?.Id;
    }
    public void SaveQueue(string? name=null)
    {
        if(name!=null)
        {
            var list=Create(name,Queue.Rows,Editor==null);
            SourceId=list.Id;
        }
        else
        {
            var p=Source??throw new Rule("save_as_required");
            if(Stale)throw new Rule("revision_conflict");
            if(!Queue.Dirty)throw new Rule("already_saved");
            p.Commit(Queue.Rows,true);
        }
        SourceVersion=Source!.Version;Queue.Clean();
    }
    public void SaveEditor(Playlist p)
    {
        if(p.Base!=p.Version)throw new Rule("revision_conflict");
        p.Commit(p.Rows,false);
    }
    public void Choose(string id,bool remember=true)
    {
        if(!Queue.Rows.Any(x=>x.Id==id))throw new Rule("not_found");
        if(CurrentId!=null && remember && CurrentId!=id)
        {
            if(Back.Count>=2000)Back.RemoveAt(0);
            Back.Add(CurrentId);
        }
        CurrentId=id;Position=0;
        if(!Seen.Contains(id))Seen.Add(id);
    }
    public bool Advance(bool previous=false,bool automatic=false)
    {
        var rows=Queue.Rows;
        if(rows.Count==0)return false;
        if(automatic && Repeat=="one"){Position=0;return true;}
        if(previous)
        {
            if(Position>3000){Position=0;return true;}
            while(Back.Count>0)
            {
                var last=Back[^1]; Back.RemoveAt(Back.Count-1);
                if(rows.Any(x=>x.Id==last)){Choose(last,false);return true;}
            }
        }
        int index=rows.FindIndex(x=>x.Id==CurrentId);
        if(Shuffle && !previous)
        {
            if(CurrentId!=null && !Seen.Contains(CurrentId))Seen.Add(CurrentId);
            var seen=Seen.ToHashSet();
            var available=rows.Where(x=>!seen.Contains(x.Id)).ToArray();
            if(available.Length==0)
            {
                if(Repeat!="all")return false;
                Seen.Clear();available=rows.Where(x=>rows.Count==1||x.Id!=CurrentId).ToArray();
            }
            Choose(available[Random.Shared.Next(available.Length)].Id);
            return true;
        }
        index+=previous?-1:1;
        if(index>=rows.Count && Repeat!="all")return false;
        if(index<0)index=Repeat=="all"?rows.Count-1:0;
        Choose(rows[index%rows.Count].Id,!previous);
        return true;
    }
    public bool EditQueue(string op,string[] ids,string? before)
    {
        var old=Queue.Rows;
        var index=old.FindIndex(x=>x.Id==CurrentId);
        Queue.Edit(op,ids,before);
        if(Current!=null)return false;
        var remaining=Queue.Rows.Select(x=>x.Id).ToHashSet();
        var successor=old.Skip(index+1).FirstOrDefault(x=>remaining.Contains(x.Id));
        CurrentId=(successor??Queue.Rows.FirstOrDefault())?.Id;Position=0;
        return successor!=null;
    }
}
