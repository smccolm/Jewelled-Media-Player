using Microsoft.Data.Sqlite;
using System.Threading.Channels;
namespace Emerald;

// Only the writer loop opens a writable connection after startup.
sealed class Store(string directory)
{
    readonly string path=Path.Combine(directory,"library.db");
    readonly Channel<(Session? Data,string Progress,TaskCompletionSource Ack)> inbox=Channel.CreateUnbounded<(Session?,string,TaskCompletionSource)>();
    SqliteConnection Connect()
    {
        var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=path,Pooling=false,DefaultTimeout=3}.ToString());
        db.Open();return db;
    }
    public Session Read()
    {
        using var db=Connect();using var cmd=db.CreateCommand();
        cmd.CommandText="PRAGMA user_version";
        if(Convert.ToInt32(cmd.ExecuteScalar())>1)throw new InvalidDataException("Newer library format.");
        cmd.CommandText="""
            PRAGMA journal_mode=WAL;
            PRAGMA synchronous=FULL;
            CREATE TABLE IF NOT EXISTS state(id INTEGER PRIMARY KEY, data TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS playback(id INTEGER PRIMARY KEY, data TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS snapshots(id INTEGER PRIMARY KEY AUTOINCREMENT, data TEXT NOT NULL);
            PRAGMA user_version=1;
            """;
        cmd.ExecuteNonQuery();
        cmd.CommandText="SELECT data FROM state WHERE id=1";
        var data=cmd.ExecuteScalar() is string json ? JsonSerializer.Deserialize<Session>(json)! : new Session();
        cmd.CommandText="SELECT data FROM playback WHERE id=1";
        if(cmd.ExecuteScalar() is string progress)
        {
            var p=JsonSerializer.Deserialize<Progress>(progress)!;
            if(p.Current!=null && data.Queue.Rows.Any(x=>x.Id==p.Current))data.CurrentId=p.Current;
            data.Position=data.Recall?p.Position:0;
            data.Volume=p.Volume;data.Muted=p.Muted;
        }
        _=Task.Run(Pump);return data;
    }
    record Progress(string? Current,long Position,int Volume,bool Muted);
    public Task Write(Session data,bool progressOnly=false)
    {
        var ack=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var p=JsonSerializer.Serialize(new Progress(data.CurrentId,data.Recall?data.Position:0,data.Volume,data.Muted));
        // Capture an immutable snapshot on the state owner before queuing disk work.
        Session? copy=null;
        if(!progressOnly)copy=data.Capture();
        inbox.Writer.TryWrite((copy,p,ack));return ack.Task;
    }
    async Task Pump()
    {
        await foreach(var item in inbox.Reader.ReadAllAsync())
        {
            try{
                using var db=Connect();using var tx=db.BeginTransaction();
                using var cmd=db.CreateCommand();cmd.Transaction=tx;
                cmd.CommandText="REPLACE INTO playback VALUES(1,$p);";
                cmd.Parameters.AddWithValue("$p",item.Progress);
                if(item.Data!=null)
                {
                    cmd.CommandText+="""
                       INSERT INTO snapshots(data) SELECT data FROM state WHERE id=1;
                       DELETE FROM snapshots WHERE id<=(SELECT MAX(id)-5 FROM snapshots);
                       REPLACE INTO state VALUES(1,$data);
                       """;
                    cmd.Parameters.AddWithValue("$data",JsonSerializer.Serialize(item.Data));
                }
                cmd.ExecuteNonQuery();tx.Commit();item.Ack.SetResult();
            }catch(Exception e){item.Ack.SetException(e);}
        }
    }
    public void Backup()
    {
        using var db=Connect();
        using var copy=new SqliteConnection($"Data Source={Path.Combine(directory,"backup.db")};Pooling=False");
        copy.Open();db.BackupDatabase(copy);
    }
}
