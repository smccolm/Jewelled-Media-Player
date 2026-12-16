using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace Emerald;

internal static class Fixture
{
    public static Session Reference()
    {
        static Song Make(string item)
        {
            var parts=item.Split('|');var time=parts[1].Split(':');
            return new("",parts[0],(int.Parse(time[0])*60+int.Parse(time[1]))*1000);
        }
        var s=new Session();
        s.Create("Favourites");
        var night="Neon River|4:20;City Lights|3:48;Nightfall|4:31;Midnight City|5:06;Slow Motion|3:44;Silver Lines|4:12;The Crossing|5:32;Distant Signal|3:58;Northern Lights|4:46;Without You|3:52;Satellite|4:25;Last Train|5:13".Split(';').Select(Make).ToList();
        for(int i=13;i<=41;i++)night.Add(new("","Night Drive "+i,335000));
        var source=s.Create("Night Drive",night);
        var day=s.Create("Daylight","First Light|3:52;Golden Hour|4:16;Wild Honey|3:18;Bluebird|2:54;Paper Stars|3:26;Long Way Home|4:42;Driftwood|3:39;In Bloom|4:02;Solaris|5:10;Glass Lake|3:45;Sunday|3:12;Open Road|4:24;Into the Sun|3:56;West Coast|4:07;Still Water|3:33;Afterglow|4:36".Split(';').Select(Make));
        foreach(var name in new[]{"Acoustic","Piano","Classics","Ambient"})s.Create(name);
        s.SelectedId=day.Id;s.Load(source,night[3].Id);s.Position=72000;
        return s;
    }
}
partial class MainWindow
{
    internal void Capture(string folder)
    {
        Width=940;Height=839;FontSize=19;Names.FontSize=17.5;ShowInTaskbar=false;ShowActivated=false;
        WindowStartupLocation=WindowStartupLocation.Manual;Left=-10000;Top=0;
        Loaded+=async(_,_)=>{
            try{
                File.WriteAllText(Path.Combine(folder,"bounds.txt"),string.Empty);
                foreach(var mode in new[]{3,1,0,2})
                {
                    if(mode!=3)SetLayout(mode>=2,mode%2!=0);
                    await Task.Delay(320);UpdateLayout();
                    File.AppendAllText(Path.Combine(folder,"bounds.txt"),$"{mode} {ActualWidth} {ActualHeight} root {Root.ActualWidth} {Root.ActualHeight} deck {Deck.ActualHeight}\n");
                    var view=new DrawingVisual();
                    double ratio=1327d/940;
                    int w=(int)Math.Round(ActualWidth*ratio),h=(int)Math.Round(ActualHeight*ratio);
                    using(var ctx=view.RenderOpen())
                    {
                        ctx.DrawRectangle(Background,null,new(0,0,w,h));
                        ctx.DrawRectangle(new VisualBrush(Root){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new(4,4,Root.ActualWidth,Root.ActualHeight),Stretch=Stretch.Fill},null,new(5,5,w-10,h-10));
                    }
                    SavePng(view,w,h,Path.Combine(folder,$"mode-{mode}.png"));
                }
                // Use the deck's silver glyph, slightly larger for the taskbar.
                var gem=new Crystal{Kind="Play",Child=new Glyph{Shape="play",Margin=new Thickness(52)}};
                gem.Measure(new(256,256));gem.Arrange(new(new System.Windows.Size(256,256)));
                SavePng(gem,256,256,Path.Combine(folder,"app-icon.png"));
                await VerifyEditorColumns(folder);
                await VerifyLighting(folder);
                VerifyPlaybackClock(folder);
            }catch(Exception ex){File.WriteAllText(Path.Combine(folder,"failure.txt"),ex.ToString());Application.Current.Shutdown(1);return;}
            Close();
        };
    }
    void VerifyPlaybackClock(string folder)
    {
        // The capture window has no worker. Exercise the real observation
        // handler, including a late timestamp and a missing length on the next tick.
        var log=new List<string>();
        string? original=s.CurrentId;
        loadedTrack=true;
        void Check(long elapsed,long duration,long expected,string clock)
        {
            Observe(new(generation,"playing",elapsed,duration));
            log.Add($"reported={elapsed} duration={duration} displayed={Clock.Text} position={s.Position} seek={Seek.Value}");
            if(Clock.Text!=clock || Seek.Value!=expected || s.Position!=expected ||
               s.CurrentId!=original || state!="playing")throw new InvalidOperationException(log[^1]);
        }
        Check(459999,460224,459999,"7:39 / 7:40");
        Check(463000,460224,460224,"7:40 / 7:40");
        Check(463125,0,460224,"7:40 / 7:40");
        Check(450000,460224,450000,"7:30 / 7:40");
        Check(463000,460224,460224,"7:40 / 7:40");
        Observe(new(generation,"ended"));
        if(s.CurrentId==original || s.Position!=0 || Seek.Value!=0 || state!="opening")
            throw new InvalidOperationException("Expected the next track only after the end event.");
        log.Add($"Next track after end event: {Clock.Text}");
        s.Choose(s.Queue.Rows[^1].Id);
        int lastGeneration=generation;
        Observe(new(generation,"ended"));
        if(state!="ended" || loadedTrack || generation!=lastGeneration+1)
            throw new InvalidOperationException("Expected a stop command at the end of the queue.");
        log.Add("Stopped the decoder at the end of the queue.");
        File.WriteAllLines(Path.Combine(folder,"playback-clock.txt"),log);
    }
    async Task VerifyEditorColumns(string folder)
    {
        var log=new List<string>();
        async Task Check(string name,bool rail,double width)
        {
            await Dispatcher.InvokeAsync(UpdateLayout,System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            var scroll=Children<ScrollViewer>(Edits).First();
            var cells=Children<Border>(Edits).Where(b=>b.Name=="LengthCell").ToList();
            double x=LengthHeader.TranslatePoint(new(),Editor).X;
            double drift=cells.Max(b=>Math.Abs(x-b.TranslatePoint(new(),Editor).X));
            var viewport=(ScrollContentPresenter)scroll.Template.FindName("PART_ScrollContentPresenter",scroll);
            double right=viewport.TranslatePoint(new(viewport.ActualWidth,0),Editor).X;
            double overrun=cells.Max(b=>Math.Abs(b.TranslatePoint(new(b.ActualWidth,0),Editor).X-right));
            bool durations=cells.All(b=>b.Child is TextBlock text && b.DataContext is Row row &&
                text.Text==row.Duration && text.ActualWidth>=Layout.MinLengthWidth-2);
            bool visible=scroll.ComputedVerticalScrollBarVisibility==Visibility.Visible;
            log.Add($"{name} scrollbar={visible} viewport={scroll.ViewportWidth} extent={scroll.ExtentWidth} width={LengthHeader.ActualWidth} headerX={x} rowX={cells[0].TranslatePoint(new(),Editor).X} rows={cells.Count} maxOffset={drift} rightOffset={overrun} durations={durations}");
            File.WriteAllLines(Path.Combine(folder,"columns.txt"),log);
            var preview=new DrawingVisual();
            using(var context=preview.RenderOpen())
                context.DrawRectangle(new VisualBrush(Editor),null,new Rect(Editor.RenderSize));
            SavePng(preview,(int)Math.Ceiling(Editor.ActualWidth),(int)Math.Ceiling(Editor.ActualHeight),Path.Combine(folder,name+".png"));
            if(visible!=rail || drift>.5 || overrun>.5 || !durations || Math.Abs(LengthHeader.ActualWidth-width)>1)
                throw new InvalidOperationException(log[^1]);
        }
        FontSize=Names.FontSize=16;
        Height=560;
        await Check("playlist-scroll",true,95);
        var splitter=(ITransformProvider)new GridSplitterAutomationPeer(LengthDivider).GetPattern(PatternInterface.Transform)!;
        splitter.Move(-25,0);
        await Check("playlist-wide",true,120);
        EditorFilter.Text="First Light";
        await Check("playlist-filtered",false,120);
        EditorFilter.Clear();
        splitter.Move(40,0);
        await Check("playlist-narrow",true,80);
        LengthDivider.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,System.Windows.Input.MouseButton.Left){RoutedEvent=Control.MouseDoubleClickEvent});
        await Check("playlist-reset",true,95);

        // A previously wider editor can leave cached rows wider than the
        // visible list. Use more than one viewport and titles that need ellipses.
        var original=s.Editor!.Rows;
        var originalLayout=s.Capture().Layout;
        s.Editor.Rows=Enumerable.Range(1,71).Select(i=>new Song("",
            i==1?"First Light":i==2?"Golden Hour":$"Night Drive — A much longer title for track {i}",180000+i*1000)).ToList();
        s.Layout.MainWidth=467;s.Layout.PlaylistWidth=556;
        SetLayout(true,true);
        Fill(Edits);
        await Task.Delay(240);
        await Check("playlist-left",true,95);
        SetLayout(true,false);
        Height=800;
        await Task.Delay(240);
        await Check("playlist-stacked",true,95);
        var viewer=Children<ScrollViewer>(Edits).First();
        viewer.ScrollToVerticalOffset(1050);
        await Check("playlist-recycled",true,95);
        splitter.Move(-30,0);
        await Check("playlist-stacked-wide",true,125);
        SetLayout(true,true);
        await Task.Delay(240);
        await Check("playlist-return",true,125);
        SetLayout(false,true);
        await Task.Delay(200);
        SetLayout(true,false);
        await Task.Delay(240);
        await Check("playlist-reopened",true,125);
        s.Layout=originalLayout;
        s.Editor.Rows=original;
        Fill(Edits);
        ApplyLayoutSize(false);
        ApplyLengthWidth();
        viewer.ScrollToTop();
        await Dispatcher.InvokeAsync(UpdateLayout,System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }
    async Task VerifyLighting(string folder)
    {
        var light=Children<JewelLight>(Play).Single();
        var icon=Children<Glyph>(Play).Single(g=>g.Name=="Icon");
        var log=new List<string>();
        void Check(bool condition,string name)
        {
            if(!condition)throw new InvalidOperationException(name);
            log.Add(name);
        }
        bool allowed=SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
        Check(Play.EffectsEnabled==allowed,"Honours Windows preferences");
        if(allowed)
        {
            Play.CatchLight();
            await Task.Delay(90);
            Check(light.Phase is >0 and <1,"Live clock advances");
            Play.ShowTransport("playing");
            await Task.Delay(40);
            Check(icon.Opacity is >0 and <1,"Glyph crossfades");
        }
        await Act("settings.bling",new(){["enabled"]=false});
        Play.CatchLight();
        Check(!Play.EffectsEnabled && light.Phase<0 && icon.Opacity==1,"Off cancels current effects and blocks new ones");
        await Act("settings.motion",new(){["enabled"]=true});
        await Act("settings.bling",new(){["enabled"]=true});
        Check(!Play.EffectsEnabled && s.Bling && light.Phase<0,"Reduce motion overrides the saved preference");
        await Act("settings.motion",new(){["enabled"]=false});
        Check(Play.EffectsEnabled==allowed,"Restores the saved preference");
        if(allowed)
        {
            Play.CatchLight();
            await Task.Delay(820);
            Check(light.Phase<0 && !Play.Reflecting,"The button reflection finishes");
            // Sample the same WPF surface at fixed phases, free of timing jitter.
            var strip=new DrawingVisual();
            using(var dc=strip.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0,26,19)),null,new Rect(0,0,720,180));
                int i=0;
                foreach(double t in new[]{-1,.29,.52,.77})
                {
                    light.SetValue(JewelLight.PhaseProperty,t);
                    UpdateLayout();
                    var frame=new RenderTargetBitmap(166,166,192,192,PixelFormats.Pbgra32);
                    var drawing=new DrawingVisual();
                    using(var context=drawing.RenderOpen())
                        context.DrawRectangle(new VisualBrush(Play),null,new Rect(0,0,83,83));
                    frame.Render(drawing);
                    dc.DrawImage(frame,new Rect(7+180*i++,7,166,166));
                }
                light.ClearValue(JewelLight.PhaseProperty);
            }
            SavePng(strip,720,180,Path.Combine(folder,"jewel-light.png"));
            await VerifyReflections(Check);
        }
        File.WriteAllLines(Path.Combine(folder,"lighting.txt"),log);
    }
    async Task VerifyReflections(Action<bool,string> check)
    {
        SetLayout(true,true);
        Width=940;Height=560;
        await Task.Delay(240);
        UpdateLayout();
        // A restored scroll offset can start a thumb reflection during layout.
        for(int i=0;i<20 && Reflections.Any(l=>l.Surface==LightSurface.Scroll && l.Phase>=0);i++)
            await Task.Delay(50);
        var knob=Children<JewelLight>(Volume).Single();
        var viewer=Children<ScrollViewer>(Tracks).First();
        var bar=Children<ScrollBar>(viewer).First(b=>b.IsVisible && b.Orientation==Orientation.Vertical);
        var grip=Children<JewelLight>(bar).Single();
        var trim=Reflections.Where(l=>l.Surface is LightSurface.Frame or LightSurface.Header or LightSurface.Inset).ToArray();
        check(trim.Length==7 && trim.All(l=>l.Ready && !l.IsHitTestVisible),"Seven fixed edges available in the full layout");
        check(knob.Ready && grip.Ready && Reflections.Contains(knob) && Reflections.Contains(grip),"Volume and queue thumbs attached");
        check(Children<JewelLight>(Edits).Any(l=>l.Surface==LightSurface.Scroll && l.Ready),"Playlist scrollbar attached");
        var volume=(IRangeValueProvider)new SliderAutomationPeer(Volume).GetPattern(PatternInterface.RangeValue)!;
        volume.SetValue(42);
        viewer.ScrollToVerticalOffset(93);
        await Task.Delay(125);
        check(s.Volume==42 && knob.Phase is >0 and <1,"Volume change moves the knob and reflects light");
        check(viewer.VerticalOffset>0 && grip.Phase is >0 and <1,"Queue scroll moves and lights the thumb");
        await Act("settings.bling",new(){["enabled"]=false});
        check(!glintTimer.IsEnabled && Reflections.All(l=>l.Phase<0),"Bling off cancels thumb motion and ambient scheduling");
        volume.SetValue(32);
        viewer.ScrollToTop();
        await Task.Delay(90);
        check(s.Volume==32 && viewer.VerticalOffset==0 && Reflections.All(l=>l.Phase<0),"Inputs work with lighting disabled");
        await Act("settings.bling",new(){["enabled"]=true});
        check(glintTimer.IsEnabled && glintTimer.Interval.TotalSeconds is >=7 and <=16,"Idle lighting scheduled");
        await VerifyButtonSparkles(check);
        IlluminateOne(Exposed);
        check(lastGlint==null,$"No reflection on the offscreen test window at {Left},{Top}");
        // Simulate an unobscured edge without activating the offscreen window.
        IlluminateOne((light,point)=>light.Surface==LightSurface.Header);
        await Task.Delay(90);
        check(lastGlint?.Surface==LightSurface.Header && Reflections.Count(l=>l.Phase>0)==1,"One visible header glints without input");
        await Act("settings.motion",new(){["enabled"]=true});
        check(Reflections.All(l=>l.Phase<0) && !glintTimer.IsEnabled,"Reduce motion cancels an active ambient glint");
        await Act("settings.motion",new(){["enabled"]=false});
        SetLayout(false,false);
        await Task.Delay(200);
        IlluminateOne((light,point)=>true);
        check(lastGlint!=null && Deck.IsAncestorOf(lastGlint),"Compact mode skips hidden panels");
        WindowState=WindowState.Minimized;
        check(!glintTimer.IsEnabled && Reflections.All(l=>l.Phase<0) && jewels.All(b=>!b.Reflecting),"Minimizing suspends all reflections");
    }
    async Task VerifyButtonSparkles(Action<bool,string> check)
    {
        var light=Children<JewelLight>(Play).Single();
        var stopLight=Children<JewelLight>(StopButton).Single();
        // Enabling Bling starts a confirmation sweep. The first idle tick
        // normally follows several seconds after that animation finishes.
        light.Stop();
        check(!Play.TrySpark(Exposed) && !StopButton.TrySpark(Exposed),"Covered buttons skip idle sparkles");
        // Step the real timer schedule without waiting for the full idle interval.
        glintTimer.Stop();
        static Vector Offset(JewelLight l,Point p)=>p-new Point(l.ActualWidth/2,l.ActualHeight/2);
        static bool OnRim(JewelLight l,Point p)
        {
            double radius=(Math.Min(l.ActualWidth,l.ActualHeight)/2-1.5)*.84;
            return Offset(l,p).Length/radius is >=.90 and <=1;
        }
        foreach(var button in new[]{Play,StopButton})
        {
            var reflection=Children<JewelLight>(button).Single();
            Vector previous=default,older=default;
            bool varied=true;
            for(int i=0;i<32 && varied;i++)
            {
                varied=button.TrySpark((l,p)=>{
                    Vector next=Offset(l,p);
                    next.Normalize();
                    bool distinct=Math.Max(previous*next,older*next)<=Math.Sqrt(.5)+1e-9;
                    older=previous;
                    previous=next;
                    return OnRim(l,p) && distinct;
                });
                reflection.Stop();
            }
            check(varied,$"{button.Gem} keeps 32 idle sparkles at least 45° from the last two positions");
        }
        double elapsed=glintTimer.Interval.TotalMilliseconds;
        AmbientStep((l,p)=>l==light && OnRim(l,p));
        await Task.Delay(100);
        check(Play.Reflecting && jewels.Count(b=>b.Reflecting)==1,"Play sparkles on the rim without hover");
        check(!StopButton.TrySpark((_,_)=>true),"Play blocks a simultaneous Stop sparkle");
        StopButton.CatchLight();
        check(!Play.TrySpark((_,_)=>true),"Stop takes priority even before the next frame");
        await Task.Delay(100);
        check(!Play.Reflecting && StopButton.Reflecting,"Stop hover takes over from Play");
        stopLight.Stop();
        bool found=false;
        while(!found && elapsed<40000)
        {
            elapsed+=glintTimer.Interval.TotalMilliseconds;
            AmbientStep((l,p)=>found=l==stopLight && OnRim(l,p));
        }
        await Task.Delay(100);
        check(elapsed is >=20000 and <=40000 && StopButton.Reflecting,"Stop sparkles on the rim after 20–40 seconds");
        check(stopLight.Phase is >0 and <1 && light.Phase<0,"Only Stop's star is visible");
        check(!Play.TrySpark((_,_)=>true),"Stop blocks a simultaneous Play sparkle");
        Play.CatchLight();
        await Task.Delay(100);
        check(Play.Reflecting && !StopButton.Reflecting,"Play hover takes over from Stop");
        await Act("settings.bling",new(){["enabled"]=false});
        check(!glintTimer.IsEnabled && jewels.All(b=>!b.Reflecting) && !Play.TrySpark((_,_)=>true) && !StopButton.TrySpark((_,_)=>true),
            "Bling off cancels and blocks idle button sparkles");
        await Act("settings.bling",new(){["enabled"]=true});
        light.Stop();
        check(!SparkAnotherButton((l,_)=>l==light || l==stopLight),"Shuffle excludes Play and Stop");
        var eligible=jewels.Where(b=>b!=Play && b!=StopButton && b.IsVisible && b.IsEnabled).ToHashSet();
        int count=eligible.Count;
        while(eligible.Count>0)
        {
            check(SparkAnotherButton((l,_)=>l.TemplatedParent is JewelButton b && eligible.Remove(b)),
                $"Shuffled sparkle {count-eligible.Count} of {count}");
        }
        await Act("settings.motion",new(){["enabled"]=true});
        check(!glintTimer.IsEnabled && jewels.All(b=>!b.Reflecting),"Reduce motion cancels button sparkles");
        await Act("settings.motion",new(){["enabled"]=false});
    }
    static void SavePng(Visual view,int width,int height,string path)
    {
        var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);image.Render(view);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
        using var output=File.Create(path);encoder.Save(output);
    }
}
