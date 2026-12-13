using System.Drawing;

namespace Emerald.Core;

// All anchoring and clipping takes place in virtual desktop pixels. Only
// logical sizes and monitor-relative saved offsets need a DPI conversion.
public readonly record struct DisplayArea(Rectangle Work,double Scale)
{
    public int Pixels(double dip)=>(int)Math.Round(dip*Scale);

    public Rectangle Fit(int x,int top,double width,double height,double minimumWidth,double minimumHeight,bool anchorRight)
    {
        int w=Math.Max(Pixels(minimumWidth),Math.Min(Pixels(width),Work.Width));
        int h=Math.Max(Pixels(minimumHeight),Math.Min(Pixels(height),Work.Height));
        int left=anchorRight?x-w:x;
        return new(Math.Clamp(left,Work.Left,Math.Max(Work.Left,Work.Right-w)),
                   Math.Clamp(top,Work.Top,Math.Max(Work.Top,Work.Bottom-h)),w,h);
    }
}
