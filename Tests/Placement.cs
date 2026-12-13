using System.Drawing;
using System.Text.Json;
using Emerald.Core;
using Xunit;

namespace Emerald.Tests;

public sealed class Placement
{
    [Theory]
    [InlineData(1920,0,1)]
    [InlineData(3840,48,1.25)]
    [InlineData(-2560,-320,1.5)]
    [InlineData(80,-2160,2)]
    public void TogglingPreservesDeckCorner(int x,int y,double scale)
    {
        var display=new DisplayArea(new(x,y,2400,1900),scale);
        int right=x+2100,top=y+32;
        var compact=display.Fit(right,top,480,205,446,205,true);
        Assert.Equal(new Rectangle(right-(int)(480*scale),top,(int)(480*scale),(int)Math.Round(205*scale)),compact);
        var full=display.Fit(compact.Right,compact.Top,940,820,446,370,true);
        Assert.Equal(right,full.Right);
        Assert.Equal(top,full.Top);
        Assert.True(display.Work.Contains(full));
    }

    [Fact]public void ExpandedPanelFitsAroundTaskbarOnLeftDisplay()
    {
        var display=new DisplayArea(new(-1880,-240,1880,1032),1.25);
        var full=display.Fit(-1250,500,940,820,446,370,true);
        Assert.Equal(new Rectangle(-1880,-233,1175,1025),full);
    }

    [Fact]public void LargeSavedSizeFitsSmallerDisplay()
    {
        var display=new DisplayArea(new(3840,-100,1280,720),1.5);
        Assert.Equal(display.Work,display.Fit(5100,400,2000,1500,446,370,false));
    }

    [Fact]public void SnapshotsRememberDisplayAndReadLegacyPositions()
    {
        var session=JsonSerializer.Deserialize<Session>("""{"Layout":{"Left":2450,"Top":80}}""")!;
        Assert.Null(session.Layout.Location);
        Assert.Equal(2450,session.Layout.Left);
        var location=new WindowLocation("display-three",124.5,80);
        session.Layout.Location=location;
        var snapshot=session.Capture();
        session.Layout.Location=null;
        Assert.Equal(location,JsonSerializer.Deserialize<Session>(JsonSerializer.Serialize(snapshot))!.Layout.Location);
    }
}
