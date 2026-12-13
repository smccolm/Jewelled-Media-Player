namespace Emerald.Core;

public partial class Layout
{
    // Panel widths exclude the outer 4-DIP margins and the divider.
    public const double Margins=8, Gap=5, MinMain=438, MinPlaylist=348;
    public const double DefaultMain=472, DefaultPlaylist=455;
    public double MainWidth {get;set;}
    public double PlaylistWidth {get;set;}

    public void InitializeWidths()
    {
        if(MainWidth>=MinMain && PlaylistWidth>=MinPlaylist)return;
        // Versions through 0.1.5 saved an outer window size per layout and
        // a percentage for the two-column layout. Convert those just once.
        double OldWidth(int mode)=>Sizes.TryGetValue(mode,out var size) && size.Length>0 ? size[0] : 0;
        double full=OldWidth(3),available=full-Margins-Gap;
        bool hadColumns=full>=798;
        double side=hadColumns?Math.Clamp(Math.Round(available*Split),MinPlaylist,available-MinMain):DefaultPlaylist;
        double single=OldWidth(Mode);
        if(Mode==3 && hadColumns)single=0;
        if(single==0 || single==DefaultMain+Margins)
        {
            // Prefer a custom single-column size over an untouched default.
            double custom=new[]{OldWidth(1),OldWidth(0),OldWidth(2)}.FirstOrDefault(w=>w>=MinMain+Margins && w!=DefaultMain+Margins);
            if(!hadColumns || full==940 && Split==.5)single=custom;
        }
        if(MainWidth<MinMain)MainWidth=single>=MinMain+Margins?single-Margins:hadColumns?available-side:DefaultMain;
        if(PlaylistWidth<MinPlaylist)PlaylistWidth=side;
    }

    public bool SideBySide(double width)=>Mode==3 && width+.75>=MainWidth+Margins+Gap+MinPlaylist;
    public double WindowWidth(double limit=double.PositiveInfinity)
    {
        double desired=MainWidth+Margins;
        if(SideBySide(limit))desired+=Gap+PlaylistWidth;
        return Math.Min(limit,desired);
    }
    public double LeftColumn(double width)=>SideBySide(width)
        ?Math.Clamp(width-Margins-Gap-MainWidth,MinPlaylist,PlaylistWidth):0;

    public void ResizeWindow(double previous,double width,bool fromLeft)
    {
        double side=LeftColumn(previous);
        if(side==0 || width<Margins+Gap+MinMain+MinPlaylist)
            MainWidth=Math.Max(MinMain,width-Margins);
        else if(fromLeft)
            PlaylistWidth=Math.Max(MinPlaylist,side+width-previous);
        else
            MainWidth=Math.Max(MinMain,width-Margins-Gap-side);
    }
}
