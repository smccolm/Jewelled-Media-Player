using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
namespace Emerald;

sealed class Row(Song song,int number,bool active) : ObservableObject
{
    public Song Song=>song;
    public string Id=>song.Id;
    public string Title=>song.Title;
    public string Label=>song.Label;
    public int Number=>number;
    public string Duration=>song.Duration;
    public bool Active {get=>field;set=>SetProperty(ref field,value);} =active;
    public override string ToString()=>Title;
}

public partial class MainWindow : Window
{
    readonly Session s;
    readonly Store? store;
    readonly Transport engine;
    readonly bool testing;
    bool updating,arranging,scrubbing,closing,done,initialized,loadedTrack;
    int generation;
    long length;
    string state="stopped",sort="";
    string? notice;
    DateTime until;
    readonly DispatcherTimer checkpoint=new(){Interval=TimeSpan.FromSeconds(5)};
    Choice[] audio=[],subtitles=[];
    Device[] devices=[];
    bool video;
    CancellationTokenSource? scan;
    bool IsLive=>state is "playing" or "opening" or "buffering";
    bool Motion=>!s.ReducedMotion && SystemParameters.ClientAreaAnimation && IsVisible && WindowState!=WindowState.Minimized;
    readonly List<JewelButton> jewels=[];
    void UpdateEffects()
    {
        bool enabled=s.Bling && Motion && !SystemParameters.HighContrast;
        foreach(var jewel in jewels)jewel.EffectsEnabled=enabled;
        EnableReflections(enabled);
    }
    void WindowsPreferenceChanged(object? sender,PropertyChangedEventArgs e)
    {
        if(e.PropertyName is nameof(SystemParameters.ClientAreaAnimation) or nameof(SystemParameters.HighContrast) or null or "")
            Dispatcher.InvokeAsync(UpdateEffects);
    }
    internal MainWindow(Session session,Store? database,bool test)
    {
        s=session;store=database;testing=test;
        s.Layout.InitializeWidths();
        engine=new(Dispatcher,Observe);
        Title=Program.Name;
        InitializeComponent();
        Play.SparkPartner=StopButton;
        StopButton.SparkPartner=Play;
        glintTimer.Tick+=AmbientTick;
        LengthColumn.MinWidth=Layout.MinLengthWidth;
        LengthColumn.MaxWidth=Layout.MaxLengthWidth;
        ApplyLengthWidth();
        if(SystemParameters.HighContrast){Resources["Text"]=SystemColors.WindowTextBrush;Resources["Surface"]=SystemColors.WindowBrush;}
        if(s.Current!=null)state="paused";
        length=s.Current?.Length??0;
        s.Position=s.Recall && s.CurrentId!=null ? PlaybackClock.Bound(s.Position,length) : 0;
        foreach(var b in Children<JewelButton>(Root))
        {
            jewels.Add(b);
            AutomationProperties.SetAutomationId(b,(string)b.Tag);
            AutomationProperties.SetName(b,b.ToolTip?.ToString()??"");
            b.Click+=ClickButton;
        }
        foreach(var list in new[]{Names,Edits,Tracks})SetupList(list);
        Deck.ContextMenuOpening+=(_,e)=>{e.Handled=true;Menu();};
        Deck.ContextMenu=new();
        Editor.MouseRightButtonUp+=(_,e)=>{if(!e.Handled){Menu();e.Handled=true;}};
        ContextMenuOpening+=(_,e)=>{if(!e.Handled&&e.Source==this){e.Handled=true;Menu();}};
        initialized=true;
        SetLayout(s.Layout.Editor,s.Layout.Queue,true);
        Refresh();
        StateChanged+=(_,_)=>{UpdateEffects();RestorePanelSize();};
        IsVisibleChanged+=(_,_)=>UpdateEffects();
        SystemParameters.StaticPropertyChanged+=WindowsPreferenceChanged;
        Closed+=(_,_)=>SystemParameters.StaticPropertyChanged-=WindowsPreferenceChanged;
        Loaded+=(_,_)=>{
            if(store!=null)WatchWindowSize();
            UpdateEffects();
            RestoreScroll();
            if(store!=null){engine.Start();StartAccess();AttachMediaKeys();checkpoint.Start();}
        };
        checkpoint.Tick+=(_,_)=>{if(IsLive)Checkpoint();};
        var statusTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
        statusTimer.Tick+=(_,_)=>{
            if(notice!=null && DateTime.UtcNow>=until){notice=null;UpdateDeck();}
            if(access!=0 && DateTime.UtcNow>expires)Revoke();
        };
        statusTimer.Start();Closed+=(_,_)=>{statusTimer.Stop();checkpoint.Stop();glintTimer.Stop();};
        Closing+=Shutdown;
    }
    static IEnumerable<T> Children<T>(DependencyObject parent) where T:DependencyObject
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
        {
            var child=VisualTreeHelper.GetChild(parent,i);
            if(child is T item)yield return item;
            foreach(var next in Children<T>(child))yield return next;
        }
    }
    static new T? Parent<T>(DependencyObject? obj) where T:DependencyObject
    {
        while(obj is Visual && obj is not T)obj=VisualTreeHelper.GetParent(obj);
        return obj as T;
    }
    async Task Persist(bool clock=false)
    {
        if(store==null)return;
        try{await store.Write(s,clock);}
        catch{Status("Save failed. Check available space and retry.",true);throw new Rule("save_failed");}
    }
    async void Checkpoint(){try{await Persist(true);}catch(Rule){}}
    void Remember()
    {
        if(!IsLoaded)return;
        if(WindowState==WindowState.Normal)
        {
            s.Layout.Left=Left;s.Layout.Top=Top;
            if(store!=null)RememberDisplay();
            s.Layout.Sizes[s.Layout.Mode]=[ActualWidth,ActualHeight];
        }
        foreach(var list in new[]{Names,Edits,Tracks})
        {
            if((list==Tracks && !s.Layout.Queue)||(list!=Tracks && !s.Layout.Editor))continue;
            var key=list.Name+(list==Edits?s.SelectedId:"");
            var scroll=Children<ScrollViewer>(list).FirstOrDefault();
            if(scroll!=null)s.Layout.Scroll[key]=scroll.VerticalOffset;
            s.Layout.Selections[key]=Ids(list);
        }
    }
    void RestoreScroll()
    {
        foreach(var list in new[]{Names,Edits,Tracks})
        {
            var key=list.Name+(list==Edits?s.SelectedId:"");
            if(s.Layout.Scroll.TryGetValue(key,out var y))Children<ScrollViewer>(list).FirstOrDefault()?.ScrollToVerticalOffset(y);
            if(list!=Names && s.Layout.Selections.TryGetValue(key,out var ids))SelectRows(list,ids);
        }
    }
    async void Shutdown(object? sender,CancelEventArgs e)
    {
        if(done||store==null)return;
        e.Cancel=true;if(closing)return;
        closing=true;checkpoint.Stop();Remember();
        try{await Persist();}
        catch{closing=false;checkpoint.Start();return;}
        scan?.Cancel();ShutdownAccess();engine.Close();
        await Task.WhenAny(engine.Closed.Task,Task.Delay(4000));
        done=true;Close();
    }
    void Resized(object sender,SizeChangedEventArgs e)
    {
        if(!initialized||arranging)return;
        ArrangeModules();
    }
    void ApplyLayoutSize(bool first)
    {
        var l=s.Layout;
        double height=l.Sizes.TryGetValue(l.Mode,out var size) && size.Length>1?size[1]:
            l.Mode switch{3=>820,0=>205,_=>800};
        arranging=true;
        try
        {
            PlaceLayout(first,height,l.Mode==0?205:370);
        }
        finally{arranging=false;}
        ArrangeModules();
    }
    void SetLayout(bool editor,bool queue,bool first=false)
    {
        if(!first)Remember();
        s.Layout.Editor=editor;s.Layout.Queue=queue;
        ApplyLayoutSize(first);
        if(!first)
        {
            if(Motion)
            {
                foreach(var element in new[]{QueuePanel,Editor}.Where(x=>x.Visibility==Visibility.Visible))
                    element.BeginAnimation(OpacityProperty,new DoubleAnimation(.45,1,TimeSpan.FromMilliseconds(175)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
            }
            Dispatcher.BeginInvoke(RestoreScroll,DispatcherPriority.Loaded);
            if(IsActive && !IsKeyboardFocusWithin)Play.Focus();
        }
    }
    void ArrangeModules()
    {
        var l=s.Layout;
        double w=WindowState==WindowState.Maximized?ActualWidth:Width;
        bool pair=l.SideBySide(w);
        JoinBacking.Visibility=Show(l.Editor || l.Queue);
        Editor.Visibility=Show(l.Editor);QueuePanel.Visibility=Show(l.Queue);
        Divider.Visibility=Show(pair);ShowEditor.Visibility=Show(!l.Editor);
        Gap.Width=new(pair?Layout.Gap:0);
        First.MinWidth=pair?Layout.MinPlaylist:0;
        Last.MinWidth=pair?Layout.MinMain:0;
        First.Width=new(l.LeftColumn(w));
        Last.Width=new(1,GridUnitType.Star);
        NamesCol.Width=new(l.Rail/(1-l.Rail)*75,GridUnitType.Star);
        Grid.SetColumn(Editor,pair?0:2);
        Grid.SetRow(Editor,pair?0:1);Grid.SetRowSpan(Editor,pair?2:1);
        Lower.Height=l.Mode==0?new(0):new(1,GridUnitType.Star);
        TopRow.Height=l.Mode==0?new(1,GridUnitType.Star):new(197);
        Editor.VerticalAlignment=QueuePanel.VerticalAlignment=VerticalAlignment.Stretch;
        Editor.Margin=QueuePanel.Margin=new(0);
        if(l.Mode==3&&!pair)
        {
            double half=Math.Max(75,(ActualHeight-205)/2);
            Editor.Margin=new(0,half,0,0);QueuePanel.Margin=new(0,0,0,half);
        }
        else QueuePanel.Margin=new(0,-3,0,0);
        if(l.Mode==0){Deck.Height=197;Deck.VerticalAlignment=VerticalAlignment.Top;MaxHeight=WindowState==WindowState.Normal?205:double.PositiveInfinity;}
        else{Deck.Height=double.NaN;Deck.VerticalAlignment=VerticalAlignment.Stretch;MaxHeight=double.PositiveInfinity;}
    }
    void EditorViewportChanged(object sender,ScrollChangedEventArgs e)
    {
        if(e.ViewportWidth<=0 || e.ViewportWidth==EditorHeader.Width)return;
        // Track the viewport's actual origin as well as its width. Windows themes
        // can inset the list content even when the ListBox padding is zero.
        if(e.OriginalSource is ScrollViewer scroll &&
           scroll.Template.FindName("PART_ScrollContentPresenter",scroll) is ScrollContentPresenter viewport)
            EditorHeader.Margin=new Thickness(viewport.TranslatePoint(new(),Edits).X,0,0,0);
        EditorHeader.Width=e.ViewportWidth;
        double available=e.ViewportWidth-EditorHeader.ColumnDefinitions[0].Width.Value-64;
        LengthColumn.MaxWidth=Math.Clamp(available,Layout.MinLengthWidth,Layout.MaxLengthWidth);
        ApplyLengthWidth();
    }
    void ApplyLengthWidth()
    {
        LengthColumn.Width=new(Math.Clamp(s.Layout.LengthWidth,Layout.MinLengthWidth,LengthColumn.MaxWidth));
    }
    void LengthHeaderChanged(object sender,SizeChangedEventArgs e)
    {
        // Only an explicit splitter move should replace the preferred width.
        if(!initialized || !e.WidthChanged || LengthColumn.Width.Value==Math.Min(s.Layout.LengthWidth,LengthColumn.MaxWidth))return;
        s.Layout.LengthWidth=LengthColumn.Width.Value;
    }
    void ResetLength(object sender,MouseButtonEventArgs e)
    {
        s.Layout.LengthWidth=Layout.DefaultLengthWidth;
        ApplyLengthWidth();
        e.Handled=true;
    }
    void SplitEnd(object sender,DragCompletedEventArgs e)
    {
        s.Layout.Rail=NamesCol.ActualWidth/(Editor.ActualWidth-14);
        ((Grid)NameDivider.Parent).ColumnDefinitions[2].Width=new(75,GridUnitType.Star);
        ArrangeModules();
    }
    void ResetSplit(object sender,MouseButtonEventArgs e)
    {
        s.Layout.Rail=.255;
        ((Grid)NameDivider.Parent).ColumnDefinitions[2].Width=new(75,GridUnitType.Star);
        ArrangeModules();
    }
    void DragWindow(object sender,MouseButtonEventArgs e)
    {
        if(e.ClickCount==2){Maximize();return;}
        if(WindowState==WindowState.Maximized)RestoreForDrag(e.GetPosition(this));
        if(e.LeftButton==MouseButtonState.Pressed)DragMove();
    }
    void Maximize(){MaxHeight=double.PositiveInfinity;WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
    static Visibility Show(bool value)=>value?Visibility.Visible:Visibility.Collapsed;
    void Refresh()
    {
        updating=true;
        Names.ItemsSource=s.Lists.Where(x=>!x.Deleted).ToList();
        Names.SelectedItem=s.Editor;
        Fill(Edits);Fill(Tracks);
        EmptyEditor.Visibility=Show(s.Editor==null || s.Editor.Rows.Count==0);
        AddToEditor.Content=s.Editor==null?"Create playlist":"Add files";
        EmptyQueue.Visibility=Show(s.Queue.Rows.Count==0);
        EditSave.Visibility=Show(s.Editor?.Dirty==true);
        Volume.Value=s.Volume;
        updating=false;UpdateDeck();
    }
    void Fill(ListBox box)
    {
        bool q=box==Tracks;
        var selected=Ids(box);
        var filter=(q?QueueFilter:EditorFilter).Text;
        IEnumerable<Song> source=q?s.Queue.Rows:s.Editor?.Rows??[];
        if(filter.Length!=0)source=source.Where(x=>(x.Label+" "+x.Album).Contains(filter,StringComparison.CurrentCultureIgnoreCase));
        if(!q)source=sort switch{"Title"=>source.OrderBy(x=>x.Title),"Length"=>source.OrderBy(x=>x.Length),_=>source};
        var sv=Children<ScrollViewer>(box).FirstOrDefault();
        var pos=sv?.VerticalOffset??0;
        box.ItemsSource=source.Select((song,i)=>new Row(song,i+1,q && song.Id==s.CurrentId && state!="stopped")).ToList();
        SelectRows(box,selected);
        sv?.ScrollToVerticalOffset(pos);
    }
    static void SelectRows(ListBox box,string[] ids)
    {
        var keys=ids.ToHashSet();
        box.UnselectAll();
        if(keys.Count>0)foreach(var row in box.Items.OfType<Row>().Where(x=>keys.Contains(x.Id)))box.SelectedItems.Add(row);
    }
    static string[] Ids(ListBox box)=>box.SelectedItems.Cast<object>().Select(x=>x is Row row?row.Id:((Playlist)x).Id).ToArray();
    void Status(string text,bool sticky=false)
    {
        notice=text;until=sticky?DateTime.MaxValue:DateTime.UtcNow.AddSeconds(2.7);UpdateDeck();
    }
    Row? activeRow;
    object? activeSource;
    void UpdateDeck()
    {
        string title=s.Current?.Title??"Open files or drop music here";
        Now.Text=notice!=null && !s.Layout.Queue?notice:title;
        Now.ToolTip=title+"\nClick for menu (F10)";
        Footer.Text=notice??Format.Summary(s.Queue.Rows)+(access!=0?"   ·   Agent on":"");
        Footer.ToolTip=Footer.Text;
        AgentLamp.Visibility=Show(access!=0 && !testing);
        Save.IsEnabled=s.Source==null || s.Queue.Dirty || s.Stale;
        Save.ToolTip=s.Source==null?"Save queue as…":(Save.IsEnabled?"Save queue to ":"Already saved to ")+s.Source.Name+" (Ctrl+S)";
        AutomationProperties.SetName(Save,(string)Save.ToolTip);
        Dirty.Visibility=Show(s.Queue.Dirty||s.Stale);
        Dirty.ToolTip=s.Stale?"Source has changed":"Unsaved queue";
        Mute.Mark=s.Muted?"mute":"volume";Mute.ToolTip=s.Muted?"Unmute":"Mute";
        Repeat.Mark=s.Repeat=="one"?"one":"repeat";Repeat.Gem=s.Repeat=="off"?"Key":"Selected";Repeat.ToolTip="Repeat "+s.Repeat;
        Play.ShowTransport(state);Play.ToolTip=state=="playing"?"Pause (Space)":"Play (Space)";
        foreach(var b in new[]{Play,Mute,Repeat})AutomationProperties.SetName(b,b.ToolTip.ToString()!);
        if(activeRow?.Id!=s.CurrentId || activeSource!=Tracks.ItemsSource)
        {
            bool follow=activeRow!=null && Tracks.SelectedItems.Count==1 && Tracks.SelectedItem==activeRow;
            if(activeRow!=null)activeRow.Active=false;
            activeSource=Tracks.ItemsSource;
            activeRow=Tracks.Items.OfType<Row>().FirstOrDefault(x=>x.Id==s.CurrentId);
            if(follow)Tracks.SelectedItem=activeRow;
        }
        if(activeRow!=null)activeRow.Active=IsLive || state=="paused";
        UpdateTime();SyncMediaKeys();
    }
    void UpdateTime()
    {
        if(scrubbing)return;
        long total=Math.Max(0,length);
        Clock.Text=Format.Clock(s.Position)+" / "+Format.Clock(total==0 && s.CurrentId!=null?-1:total);
        updating=true;Seek.Maximum=Math.Max(1,total);Seek.Value=total>0?s.Position:0;updating=false;
        Seek.IsEnabled=total>0;
    }
    void StartSeek(object sender,MouseButtonEventArgs e)
    {
        scrubbing=true;Seek.CaptureMouse();Scrub(sender,e);e.Handled=true;
    }
    void Scrub(object sender,MouseEventArgs e)
    {
        if(!scrubbing)return;
        Seek.Value=Math.Clamp(e.GetPosition(Seek).X/Seek.ActualWidth,0,1)*Seek.Maximum;
        Clock.Text=Format.Clock(PlaybackClock.Bound((long)Seek.Value,length))+" / "+Format.Clock(length);
    }
    void FinishSeek(object sender,MouseButtonEventArgs e)
    {
        if(!scrubbing)return;
        scrubbing=false;Seek.ReleaseMouseCapture();SeekTo((long)Seek.Value);e.Handled=true;
    }
    void SeekChanged(object sender,RoutedPropertyChangedEventArgs<double> e)
    {
        if(initialized&&!updating&&!scrubbing)SeekTo((long)e.NewValue);
    }
    void SeekTo(long ms)
    {
        s.Position=Math.Clamp(ms,0,Math.Max(0,length));if(loadedTrack)engine.Send(new("seek",generation,Position:s.Position));UpdateTime();
    }
    void VolumeChanged(object sender,RoutedPropertyChangedEventArgs<double> e)
    {
        if(!initialized||updating)return;
        SetVolume((int)Math.Round(e.NewValue),false);
    }
    void SetVolume(int value,bool muted)
    {
        s.Volume=Math.Clamp(value,0,100);s.Muted=muted;
        updating=true;Volume.Value=s.Volume;updating=false;
        Volume.ToolTip=s.Volume+"%";
        if(loadedTrack)engine.Send(new("volume",generation,Volume:muted?0:s.Volume));
        UpdateDeck();
    }
    void OpenCurrent()
    {
        if(s.Current is not {} track)throw new Rule("empty_queue");
        state="opening";notice=null;loadedTrack=true;length=track.Length;video=false;audio=[];subtitles=[];
        s.Position=PlaybackClock.Bound(s.Position,length);
        engine.Send(new("open",++generation,track.Path,s.Position,s.Muted?0:s.Volume,s.Rate,s.Device,s.Bling && !s.ReducedMotion));
        UpdateDeck();
    }
    void Stop()
    {
        if(loadedTrack)engine.Send(new("stop",++generation));
        loadedTrack=false;state="stopped";video=false;s.Position=0;UpdateDeck();
    }
    void Observe(Observation o)
    {
        if(closing)return;
        if(o.Devices!=null){devices=o.Devices;return;}
        if(o.Generation!=generation || !loadedTrack)return;
        if(o.State=="warning"){Status(o.Error!,true);return;}
        if(o.State=="ended")
        {
            // Stop must still notify the worker when there is no next track.
            if(s.Advance(automatic:true))OpenCurrent();
            else{Stop();state="ended";}
            Checkpoint();return;
        }
        if(o.State=="closed"){Stop();return;}
        if(o.State=="failed")
        {
            loadedTrack=false;state="failed";video=false;Status(o.Error!,true);return;
        }
        bool change=state!=o.State;state=o.State;
        if(o.Length>0)length=o.Length;
        // When the worker has no length yet, the library or a previous
        // observation can still supply one. Keep checkpoints and clients in sync.
        s.Position=PlaybackClock.Bound(o.Position,length);video=o.Video;
        if(o.Audio!=null)audio=o.Audio;if(o.Subtitles!=null)subtitles=o.Subtitles;
        if(change){UpdateDeck();if(state=="paused")Checkpoint();}
        else UpdateTime();
    }
}
