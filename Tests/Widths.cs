using System.Text.Json;
using Emerald.Core;
using Xunit;

namespace Emerald.Tests;

public class Widths
{
    [Fact]public void UpgradeKeepsTheVisibleSplitAndIgnoresOldPerModeWidths()
    {
        var layout=JsonSerializer.Deserialize<Layout>("""{"Split":0.5,"Sizes":{"3":[1142,820],"1":[480,800],"0":[480,205],"2":[480,800]}}""")!;
        layout.InitializeWidths();
        Assert.Equal(1142,layout.WindowWidth());
        Assert.InRange(layout.MainWidth,564,565);
        Assert.InRange(layout.PlaylistWidth,564,565);
        layout.Editor=false;
        Assert.Equal(layout.MainWidth+8,layout.WindowWidth());
        layout.Queue=false;layout.Editor=true;
        Assert.Equal(layout.MainWidth+8,layout.WindowWidth());
        Assert.Equal(0,layout.LeftColumn(layout.WindowWidth()));
        layout.Queue=true;
        Assert.Equal(1142,layout.WindowWidth());
    }

    [Fact]public void UpgradeKeepsCustomSingleWidthAndFormerLeftWidth()
    {
        var layout=new Layout{Editor=false,Queue=true,Sizes=new(){[1]=[700,670],[3]=[1013,810]},Split=.42};
        layout.InitializeWidths();
        Assert.Equal(692,layout.MainWidth);
        Assert.Equal(420,layout.PlaylistWidth);
        layout.Editor=true;
        Assert.Equal(1125,layout.WindowWidth());
    }

    [Fact]public void EachOuterEdgeChangesOnlyItsOwnPanel()
    {
        var l=new Layout();
        l.InitializeWidths();
        l.ResizeWindow(940,1040,false);
        Assert.Equal(572,l.MainWidth);
        Assert.Equal(455,l.PlaylistWidth);
        l.ResizeWindow(1040,1060,true);
        Assert.Equal(572,l.MainWidth);
        Assert.Equal(475,l.PlaylistWidth);
        l.Queue=false;
        l.ResizeWindow(580,720,true);
        Assert.Equal(712,l.MainWidth);
        l.Queue=true;
        Assert.Equal(475,l.PlaylistWidth);
        Assert.Equal(1200,l.WindowWidth());
    }

    [Fact]public void SmallDisplaysConstrainTheLeftPanelThenStackWithoutOverwritingEitherWidth()
    {
        var l=new Layout{MainWidth=640,PlaylistWidth=700};
        Assert.Equal(1353,l.WindowWidth());
        Assert.Equal(1100,l.WindowWidth(1100));
        Assert.Equal(447,l.LeftColumn(1100));
        Assert.Equal(648,l.WindowWidth(990));
        Assert.False(l.SideBySide(648));
        Assert.Equal(620,l.WindowWidth(620));
        Assert.Equal(1353,l.WindowWidth(1920));
        Assert.Equal(700,l.LeftColumn(1353));
    }

    [Fact]public void HiddenLeftPanelKeepsItsWidthInSavedSnapshots()
    {
        var s=new Session();
        s.Layout.Queue=false;
        s.Layout.MainWidth=632;
        s.Layout.PlaylistWidth=520;
        var snapshot=s.Capture();
        s.Layout.PlaylistWidth=400;
        var l=JsonSerializer.Deserialize<Session>(JsonSerializer.Serialize(snapshot))!.Layout;
        l.InitializeWidths();
        Assert.Equal(640,l.WindowWidth());
        Assert.Equal(520,l.PlaylistWidth);
        l.Queue=true;
        Assert.Equal(1165,l.WindowWidth());
    }
}
