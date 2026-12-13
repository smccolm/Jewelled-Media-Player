using System.Text;
using System.Security.Cryptography;
namespace Emerald;

static class MediaFiles
{
    const string Formats="mp3 wav flac ogg oga opus aac m4a m4b wma aiff aif wv ape alac ac3 mp4 m4v mkv webm mov mpg mpeg avi wmv ts flv mka";
    static readonly HashSet<string> extensions=Formats.Split(' ').Select(x=>"."+x).ToHashSet(StringComparer.OrdinalIgnoreCase);
    public static string Filter=>"Audio, video and playlists|"+string.Join(';',extensions.Select(x=>"*"+x))+";*.m3u8;*.m3u;*.pls|All files|*.*";
    public static bool Local(string p)=>Path.IsPathFullyQualified(p) && p.Length>=3 && char.IsAsciiLetter(p[0]) && p[1]==':' && !p.AsSpan(2).Contains(':') && !p.Any(char.IsControl) && new DriveInfo(p[..3]).DriveType!=DriveType.Network;
    static string Clean(string? value)=>new((value??"").Where(c=>!char.IsControl(c) && c is not (>= '\u202A' and <= '\u202E')).Take(512).ToArray());
    public static Song Read(string path)
    {
        var name=Clean(Path.GetFileNameWithoutExtension(path));
        string id=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant())))[..32];
        try{
            using var file=TagLib.File.Create(path);
            var p=file.Properties;var t=file.Tag;
            var title=Clean(t.Title);
            string detail=$"{Path.GetExtension(path).Trim('.').ToUpperInvariant()}   ·   {Clean(p.Description)}\nTrack {t.Track}   ·   {p.AudioBitrate} kbps   ·   {p.AudioSampleRate} Hz   ·   {p.AudioChannels} ch";
            if(p.VideoWidth>0)detail+=$"\n{p.VideoWidth} × {p.VideoHeight}";
            return new(path,string.IsNullOrWhiteSpace(title)?name:title,p.Duration.TotalMilliseconds>0?(long)p.Duration.TotalMilliseconds:-1,Clean(t.FirstPerformer),Clean(t.Album),detail){MediaId=id};
        }catch{return new(path,name,Details:File.Exists(path)?"Metadata unavailable":"File missing"){MediaId=id};}
    }
    public static (List<Song> Songs,int Skipped) Scan(string[] paths,CancellationToken token,IProgress<int> progress)
    {
        var songs=new List<Song>();int skipped=0;
        void Visit(string p,bool playlists)
        {
            token.ThrowIfCancellationRequested();
            if(songs.Count>=100000)throw new Rule("too_many_items");
            try{
                if(!Local(p)){skipped++;return;}
                p=Path.GetFullPath(p);
                if(Directory.Exists(p))
                {
                    if(!playlists){skipped++;return;}
                    var opts=new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System,MaxRecursionDepth=40};
                    foreach(var entry in Directory.EnumerateFiles(p,"*",opts))
                        Visit(entry,false);
                    return;
                }
                var ext=Path.GetExtension(p).ToLowerInvariant();
                if(playlists && ext is ".m3u8" or ".m3u" or ".pls")
                {
                    if(new FileInfo(p).Length>8388608){skipped++;return;}
                    foreach(var line in File.ReadLines(p,Encoding.UTF8).Take(100000))
                    {
                        var s=line.Trim();
                        if(s.Length==0 || s[0]=='#')continue;
                        if(ext==".pls")
                        {
                            if(!s.StartsWith("File",StringComparison.OrdinalIgnoreCase)||!s.Contains('='))continue;
                            s=s[(s.IndexOf('=')+1)..];
                        }
                        if(s.Length>32767||s.Contains("://")||s.StartsWith(@"\\")||s.StartsWith("//")){skipped++;continue;}
                        Visit(Path.GetFullPath(s,Path.GetDirectoryName(p)!),false);
                    }
                    return;
                }
                if(!extensions.Contains(ext)){skipped++;return;}
                songs.Add(Read(p));
                if(songs.Count%20==0)progress.Report(songs.Count);
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){skipped++;}
        }
        foreach(var p in paths)Visit(p,true);
        return(songs,skipped);
    }
    public static void Export(string path,IEnumerable<Song> songs)
    {
        if(!Local(path)||!path.EndsWith(".m3u8",StringComparison.OrdinalIgnoreCase))throw new Rule("invalid_destination");
        var tmp=path+"."+Format.Key()+".tmp";
        try{File.WriteAllLines(tmp,songs.Select(x=>x.Path).Prepend("#EXTM3U"),new UTF8Encoding(false));File.Move(tmp,path,true);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
