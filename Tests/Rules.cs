using Emerald.Core;
using Xunit;
namespace Emerald.Tests;
public class Rules
{
    [Theory]
    [InlineData(463000,460224,460224)]
    [InlineData(460224,460224,460224)]
    [InlineData(459999,460224,459999)]
    [InlineData(-1,460224,0)]
    [InlineData(12000,0,12000)]
    [InlineData(12000,-1,12000)]
    [InlineData(-1,-1,0)]
    public void ElapsedTimeRespectsKnownDuration(long elapsed,long duration,long expected)
        =>Assert.Equal(expected,PlaybackClock.Bound(elapsed,duration));

    [Fact]public void BlingDefaultsOnAndSurvivesRestartIndependentlyOfReducedMotion()
    {
        var s=System.Text.Json.JsonSerializer.Deserialize<Session>("""{"ReducedMotion":true}""")!;
        Assert.True(s.Bling);
        s.Bling=false;
        var snapshot=s.Capture();
        s.Bling=true;
        var saved=System.Text.Json.JsonSerializer.Serialize(snapshot);
        var restored=System.Text.Json.JsonSerializer.Deserialize<Session>(saved)!;
        Assert.False(restored.Bling);
        Assert.True(restored.ReducedMotion);
    }
    [Fact]public void RestoresLengthPreferenceAndDefaultsOldProfiles()
    {
        var s=System.Text.Json.JsonSerializer.Deserialize<Session>("""{"Layout":{"Rail":0.28}}""")!;
        Assert.Equal(95,s.Layout.LengthWidth);
        s.Layout.LengthWidth=125;
        var snapshot=s.Capture();
        s.Layout.LengthWidth=80;
        Assert.Equal(125,snapshot.Layout.LengthWidth);
    }
    static Song Track(string name)=>new(name,name,1000);
    static (Session s,Playlist source) Started()
    {
        Session s=new();var a=Track("A");
        var p=s.Create("Night Drive",[a,Track("B"),a.Copy()]);
        s.Load(p);return (s,p);
    }
    [Fact]public void AC02()
    {
        var (s,p)=Started();
        var day=s.Create("Daylight",[Track("C"),Track("D")]);
        day.Edit("up",[day.Rows[1].Id]);
        s.Add(day.Rows);s.Position=72000;
        var current=s.CurrentId;var second=s.Queue.Rows[2];
        s.EditQueue("move",[second.Id],s.Queue.Rows[1].Id);
        s.SaveQueue();
        Assert.Equal(current,s.CurrentId);Assert.Equal(72000,s.Position);
        Assert.Equal("AABDC",string.Concat(p.Saved.Select(x=>x.Title)));
        Assert.Equal(second.Id,p.Saved[1].Id);
        Assert.True(day.Dirty);Assert.Equal("C",day.Saved[0].Title);
    }
    [Fact]public void RejectStaleQueue()
    {
        var (s,p)=Started();p.Edit("remove",[p.Rows[0].Id]);s.SaveEditor(p);
        Assert.True(s.Stale);Assert.Throws<Rule>(()=>s.SaveQueue());
        s.SaveQueue("Recovered");Assert.Equal(2,p.Saved.Count);Assert.Equal(3,s.Source!.Saved.Count);
    }
    [Fact]public void AppendToNamedDraftCopiesInQueueOrderAndUndoesAsOneEdit()
    {
        var (s,open)=Started();
        var target=s.Create("Other",[Track("C")],select:false);
        var original=s.Queue.Rows;
        var ids=new[]{original[1].Id,original[2].Id,original[0].Id};
        target.InsertCopies(s.Queue.Selected(ids));
        Assert.Equal("CABA",string.Concat(target.Rows.Select(x=>x.Title)));
        Assert.Equal(original.Select(x=>x.MediaId),target.Rows.Skip(1).Select(x=>x.MediaId));
        Assert.Empty(target.Rows.Select(x=>x.Id).Intersect(ids));
        Assert.Equal(4,target.Rows.Select(x=>x.Id).Distinct().Count());
        Assert.True(target.Dirty);Assert.Single(target.Saved);
        Assert.Same(original,s.Queue.Rows);Assert.Same(open,s.Editor);Assert.False(open.Dirty);
        target.Undo(false);
        Assert.False(target.Dirty);Assert.Equal(target.Saved,target.Rows);
    }
    [Fact]public void PreserveDivergentDraft()
    {
        var (s,p)=Started();
        p.Edit("clear",[]);s.Add([Track("C")]);s.SaveQueue();
        Assert.Empty(p.Rows);Assert.Equal(4,p.Saved.Count);Assert.Throws<Rule>(()=>s.SaveEditor(p));
    }
    [Fact]public void CancelReplaceKeepsPosition()
    {
        var (s,p)=Started();s.Add([Track("C")]);s.Position=400;
        Assert.Throws<Rule>(()=>s.Load(p));Assert.Equal(400,s.Position);Assert.True(s.Queue.Dirty);
    }
    [Fact]public void DeleteUnbinds()
    {
        var (s,p)=Started();var current=s.CurrentId;s.Delete(p);Assert.Null(s.Source);
        Assert.True(s.Queue.Dirty);Assert.Equal(current,s.CurrentId);
    }
    [Fact]public void ShuffleVisitsAll()
    {
        var (s,_)=Started();s.Shuffle=true;var ids=new HashSet<string?>{s.CurrentId};
        while(s.Advance())Assert.True(ids.Add(s.CurrentId));
        Assert.Equal(3,ids.Count);s.Repeat="all";Assert.True(s.Advance());
    }
    [Fact]public void RepeatOneIsOnlyAutomatic()
    {
        var (s,_)=Started();s.Repeat="one";string? id=s.CurrentId;
        Assert.True(s.Advance(automatic:true));Assert.Equal(id,s.CurrentId);
        Assert.True(s.Advance());Assert.NotEqual(id,s.CurrentId);
        s.Position=3100;s.Advance(true);Assert.Equal(0,s.Position);Assert.NotEqual(id,s.CurrentId);
        s.Advance(true);Assert.Equal(id,s.CurrentId);
    }
    [Fact]public void UndoRedoRestoresExactKeys()
    {
        var (s,_)=Started();var ids=s.Queue.Rows.Select(x=>x.Id).ToArray();s.Queue.Edit("sort",[]);
        Assert.True(s.Queue.Dirty);s.Queue.Undo(false);Assert.False(s.Queue.Dirty);
        Assert.Equal(ids,s.Queue.Rows.Select(x=>x.Id));s.Queue.Undo(true);Assert.Equal(ids[2],s.Queue.Rows[1].Id);
    }
    [Fact]public void CurrentRemovalTakesSuccessor()
    {
        var (s,_)=Started();string last=s.Queue.Rows.Last().Id;
        Assert.True(s.EditQueue("remove",s.Queue.Rows.Take(2).Select(x=>x.Id).ToArray(),null));
        Assert.Equal(last,s.CurrentId);
        Assert.False(s.EditQueue("remove",[last],null));Assert.Null(s.Current);
    }
    [Fact]public void MissingLengths()
    {
        Assert.Contains("unknown",Format.Summary([new("a","Unknown")]));
        Assert.Equal("1:12:01",Format.Clock(4321000));
    }
    [Theory][InlineData(207)][InlineData(12345)][InlineData(984005)]
    public void Interleavings(int seed)
    {
        var rng=new Random(seed);var (s,_)=Started();var day=s.Create("Daylight",[Track("B"),Track("C")]);
        for(int i=0;i<600;i++)
        {
            var rows=s.Queue.Rows;
            string choose()=>rows[rng.Next(rows.Count)].Id;
            switch(rng.Next(7))
            {
                case 0:s.Add(day.Rows);break;
                case 1:s.EditQueue("move",[choose()],choose());break;
                case 2:s.Advance();break;
                case 3:if(rows.Count>1)s.EditQueue("remove",[choose()],null);break;
                case 4:if(s.Queue.Dirty)s.SaveQueue();break;
                case 5:day.Edit("up",[day.Rows.Last().Id]);break;
                case 6:s.Shuffle=!s.Shuffle;break;
            }
            Assert.NotNull(s.Current);
            Assert.Equal(s.Queue.Rows.Count,s.Queue.Rows.Select(x=>x.Id).Distinct().Count());
            Assert.NotEqual(s.SourceId,s.SelectedId);
        }
    }
    [Fact]public void RegistryHasUniqueTools()
    {
        Assert.Equal(Catalogue.All.Length,Catalogue.All.Select(x=>x.Tool).Distinct().Count());
        Assert.All(Catalogue.All.Where(a=>a.Write),a=>Assert.NotEqual("public",a.Scope));
    }
    [Fact]public async Task RejectOversizedFrameBeforePayload()
    {
        using var stream=new MemoryStream(BitConverter.GetBytes(65537));
        await Assert.ThrowsAsync<InvalidDataException>(()=>Wire.Read(stream,CancellationToken.None));
    }
    [Fact]public void UnknownAnchorLeavesRowsUntouched()
    {
        var (s,_)=Started();
        Assert.Throws<Rule>(()=>s.EditQueue("move",[s.CurrentId!],"absent"));
        Assert.False(s.Queue.Dirty);
    }
}
