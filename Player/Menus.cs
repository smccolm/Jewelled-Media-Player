using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Media;
using System.Text.Json.Nodes;
using Microsoft.Win32;
namespace Emerald;

public partial class MainWindow
{
    string? Prompt(string message,string? initial,params string[] choices)
    {
        var dialog=new Window{Title=Program.Name,Owner=this,SizeToContent=SizeToContent.WidthAndHeight,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,Background=(Brush)FindResource("Surface"),Foreground=Foreground,FontFamily=FontFamily,FontSize=15};
        var panel=new StackPanel{Margin=new(18)};
        dialog.Content=new Crystal{Kind="Frame",Child=panel};
        panel.Children.Add(new TextBlock{Text=message,TextWrapping=TextWrapping.Wrap,MaxWidth=480,Margin=new(0,0,0,14)});
        var field=new TextBox{Text=initial??"",Height=34,MinWidth=300,MaxLength=128,Margin=new(0,0,0,12)};
        if(initial!=null){panel.Children.Add(field);dialog.Loaded+=(_,_)=>{field.Focus();field.SelectAll();};}
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        panel.Children.Add(buttons);
        string? result=null;
        foreach(var label in choices)
        {
            var b=new JewelButton{Content=label,IsCancel=label=="Cancel",IsDefault=label==choices[0],MinWidth=Math.Max(94,label.Length*9+25),Height=34,Margin=new(3,0,0,0)};
            b.Click+=(_,_)=>{result=label=="Cancel"?null:initial!=null?field.Text:label;dialog.Close();};
            buttons.Children.Add(b);
        }
        dialog.ShowDialog();return result;
    }
    string? Ask(string prompt,string initial)=>Prompt(prompt,initial,"Save","Cancel");
    string? Choose(string prompt,params string[] options)=>Prompt(prompt,null,options);
    bool Confirm(string prompt)=>Choose(prompt,"Continue","Cancel")=="Continue";
    void Info(string title,string text)=>Choose(title+"\n\n"+text,"OK");
    static MenuItem Item(ItemsControl menu,string title,Action? click=null,bool enabled=true,bool check=false)
    {
        var item=new MenuItem{Header=title,IsEnabled=enabled,IsChecked=check};
        if(click!=null)item.Click+=(_,e)=>{e.Handled=true;click();};
        menu.Items.Add(item);return item;
    }
    void ShowMenu(object sender,MouseButtonEventArgs e){if(s.Current==null)Pick(false);else Menu();}
    void Menu()
    {
        var menu=new ContextMenu{PlacementTarget=AppMenu,Placement=PlacementMode.Bottom};
        Item(menu,"Open files…     Ctrl+O",()=>Pick(false));Item(menu,"Open folder…",()=>Pick(true));
        if(scan!=null)Item(menu,"Cancel import",()=>Run("jobs.cancel"));
        var lists=Item(menu,"Playlists");ListOptions(lists);
        var queue=Item(menu,"Current queue");RowOptions(queue,Tracks);
        Item(menu,"Shuffle",()=>Run("playback.shuffle",new(){["enabled"]=!s.Shuffle}),check:s.Shuffle);
        var output=Item(menu,"Audio output");
        Item(output,"System default",()=>Run("playback.device"),check:string.IsNullOrEmpty(s.Device));
        foreach(var device in devices)Item(output,device.Name,()=>Run("playback.device",new(){["deviceId"]=device.Id}),check:s.Device==device.Id);
        if(devices.Length==0 && store!=null)engine.Send(new("devices",generation));
        Item(output,"Refresh devices",()=>{engine.Send(new("devices",generation));Status("Reopen the menu to see devices");});
        var speed=Item(menu,"Playback speed");
        foreach(double rate in new[]{.5,.75,1,1.25,1.5,1.75,2})Item(speed,rate+"×",()=>Run("playback.speed",new(){["rate"]=rate}),check:s.Rate==rate);
        var surface=Item(menu,"Video and tracks",enabled:loadedTrack);
        void Video(ItemsControl root,string label,string cmd,int value=0)=>Item(root,label,()=>Run("video."+cmd,new(){["value"]=(long)value}));
        Video(surface,"Fullscreen     F11","fullscreen");Video(surface,"Fit to window","size");Video(surface,"Actual size","size",1);
        var screens=Item(surface,"Display");
        for(int i=0;i<System.Windows.Forms.Screen.AllScreens.Length;i++)Video(screens,"Monitor "+(i+1),"monitor",i);
        var tracks=Item(surface,"Audio track");foreach(var track in audio)Video(tracks,track.Name,"audio",track.Id);
        var subs=Item(surface,"Subtitles");Video(subs,"Off","subtitle",-1);
        foreach(var track in subtitles.Where(t=>t.Id!=-1))Video(subs,track.Name,"subtitle",track.Id);
        Item(subs,"Open subtitle…",()=>{
            var picker=new OpenFileDialog{Filter="Subtitles|*.srt;*.ass;*.vtt"};
            if(picker.ShowDialog(this)==true && MediaFiles.Local(picker.FileName))engine.Send(new("sidecar",generation,picker.FileName));
        });
        foreach(int offset in new[]{-1000,-500,0,500,1000})Video(subs,$"Delay {offset} ms","delay",offset);
        var settings=Item(menu,"Settings");
        void Toggle(string title,string op,bool value)=>Item(settings,title,()=>Run("settings."+op,new(){["enabled"]=!value}),check:value);
        Toggle("Reduce motion","motion",s.ReducedMotion);Toggle("Remember position","recall",s.Recall);
        Toggle("Media keys","keys",s.MediaKeys);Toggle("Show titles on lock screen","metadata",s.ShowMetadata);
        Item(settings,"Back up library",async()=>{try{if(store!=null)await Task.Run(store.Backup);Status("Saved backup.db");}catch{Status("Backup failed",true);}});
        AccessOptions(menu);
        Item(menu,"Shortcuts",()=>Info("Keyboard shortcuts","Space    Play or pause\nCtrl+E / Q    Playlists / queue\nCtrl+O    Open files     Ctrl+Shift+O    Folder\nCtrl+N    New playlist     F2    Rename\nCtrl+S    Save queue     Ctrl+Shift+S    Save As\nCtrl+F    Search     Esc    Clear search or message\nCtrl+↑ / ↓    Move rows     Delete    Remove\nCtrl+Z / Y    Undo / redo\nCtrl+← / →    Previous / next\nCtrl+Alt+B    Toggle jewel effects\nF10    Menu     F11    Fullscreen video"));
        Item(menu,"About and diagnostics",()=>Info(Program.Name+"   ·   0.1.8",$"Windows x64   ·   Emerald\nLibVLC 3.0.24   ·   .NET {Environment.Version}\nPlayback {state}   ·   Generation {generation}\nLibrary revision {s.Revision}\nRight-click lists for editing commands."));
        menu.IsOpen=true;
    }
    void ListOptions(ItemsControl menu)
    {
        bool has=s.Editor!=null;
        Item(menu,"New playlist     Ctrl+N",NewListAction);
        Item(menu,s.Editor?.Dirty==true?"Load draft and play":"Load and play",()=>Run("playlist.load"),has);
        if(s.Editor?.Dirty==true)Item(menu,"Load saved version",()=>Run("playlist.load",new(){["saved"]=true}));
        Item(menu,"Add files…",()=>Pick(false,"editor"),has);Item(menu,"Add folder…",()=>Pick(true,"editor"),has);
        Item(menu,"Save Edits",()=>Run("playlist.save"),s.Editor?.Dirty==true);Item(menu,"Discard draft",()=>Run("playlist.revert"),s.Editor?.Dirty==true);
        Item(menu,"Rename     F2",()=>NewList(true),has);Item(menu,"Duplicate…",()=>Run("playlist.duplicate"),has);
        Item(menu,"Move up",()=>Run("playlist.up"),has);Item(menu,"Move down",()=>Run("playlist.down"),has);
        Item(menu,"Delete playlist",()=>Run("playlist.delete"),has);
        Item(menu,"Restore last deleted",()=>Run("playlist.restore"),s.Lists.Any(x=>x.Deleted));
        void NewListAction()=>NewList();
    }
    void RowOptions(ItemsControl menu,ListBox box)
    {
        bool q=box==Tracks,has=box.SelectedItem!=null;
        string area=q?"queue.":"editor.";
        void Edit(string label,string op,bool enabled=true)=>Item(menu,label,()=>Run(area+op,Args(box)),enabled);
        if(has && box.SelectedItem is Row row)
        {
            Item(menu,"Play",()=>Run(q?"playback.play":"playlist.load",new(){["occurrenceId"]=row.Id}));
            if(!q)
            {
                Item(menu,"Play next",()=>Run("queue.next",Args(box)));
                Item(menu,"Append to queue",()=>Run("queue.append",Args(box)));
            }
            else Item(menu,"Copy to open playlist",()=>Run("editor.append",Args(box)),s.Editor!=null);
            Edit("Move up     Ctrl+↑","up");Edit("Move down     Ctrl+↓","down");Edit("Duplicate","copy");Edit("Remove     Del","remove");
            Item(menu,"Properties",()=>Info(row.Title,$"{row.Song.Artist}\n{row.Song.Album}\n{row.Duration}   ·   {row.Song.Details}\n{row.Song.Path}"));
            Item(menu,"Locate file…",()=>Locate(q,row));
        }
        Item(menu,"Search     Ctrl+F",()=>Search(box));
        if(q)
        {
            Item(menu,"Show current track",()=>{var active=Tracks.Items.OfType<Row>().FirstOrDefault(x=>x.Id==s.CurrentId);if(active!=null)Tracks.ScrollIntoView(active);});
            Item(menu,"Save queue     Ctrl+S",()=>Run("queue.save"),Save.IsEnabled);
            Item(menu,"Save queue as…",()=>Run("queue.saveAs"));
        }
        else{Item(menu,"Add files…",()=>Pick(false,"editor"),s.Editor!=null);Item(menu,"Save Edits",()=>Run("playlist.save"),s.Editor?.Dirty==true);}
        Item(menu,"Export M3U8…",()=>Export(q));
        Edit("Commit A–Z order","sort");Edit("Undo     Ctrl+Z","undo");Edit("Redo     Ctrl+Y","redo");Edit("Clear","clear");
    }
    async void Locate(bool queue,Row row)
    {
        var picker=new OpenFileDialog{Filter=MediaFiles.Filter};if(picker.ShowDialog(this)!=true || !MediaFiles.Local(picker.FileName))return;
        var list=queue?s.Queue:s.Editor;if(list==null)return;
        try{
            var replacement=await Task.Run(()=>MediaFiles.Read(picker.FileName));
            list.Replace(list.Rows.Select(x=>x.Id==row.Id?replacement with{Id=x.Id}:x).ToList());
            s.Revision++;Refresh();await Persist();
        }catch(Exception ex){Error(ex);}
    }
    async void Export(bool queue)
    {
        var picker=new SaveFileDialog{Filter="UTF-8 playlist|*.m3u8",DefaultExt=".m3u8",OverwritePrompt=true};
        if(picker.ShowDialog(this)!=true)return;
        var rows=queue?s.Queue.Rows:s.Editor?.Rows??[];
        try{await Task.Run(()=>MediaFiles.Export(picker.FileName,rows));Status("Exported playlist");}catch(Exception ex){Error(ex);}
    }
    record DragRows(ListBox Source,string[] Keys);
    void SetupList(ListBox box)
    {
        box.PreviewMouseRightButtonDown+=(_,e)=>{if(Parent<ListBoxItem>(e.OriginalSource as DependencyObject) is {} item && !item.IsSelected)box.SelectedItem=item.DataContext;};
        box.MouseRightButtonUp+=(_,e)=>{
            e.Handled=true;var menu=new ContextMenu{PlacementTarget=box,Placement=PlacementMode.MousePoint};
            if(box==Names)ListOptions(menu);else RowOptions(menu,box);
            menu.IsOpen=true;
        };
        if(box==Names)return;
        // WPF selects on mouse-down. Only a plain release on the same occurrence
        // is a play request. Selection changes from editing or restore stay silent.
        (Point At,Row Row,ModifierKeys Modifiers)? press=null;
        Row? HitRow(Point at)=>Parent<ListBoxItem>(box.InputHitTest(at) as DependencyObject)?.DataContext as Row;
        box.PreviewMouseLeftButtonDown+=(_,e)=>{
            Point at=e.GetPosition(box);
            press=HitRow(at) is {} row?(at,row,Keyboard.Modifiers):null;
        };
        box.PreviewMouseLeftButtonUp+=(_,e)=>{
            var pending=press;
            press=null;
            if(box!=Tracks || pending is not {} down || down.Modifiers!=ModifierKeys.None || Keyboard.Modifiers!=ModifierKeys.None)return;
            var at=e.GetPosition(box);
            if((at-down.At).Length<6 && HitRow(at)==down.Row)PlayClickedRow(down.Row);
        };
        box.PreviewMouseMove+=(_,e)=>{
            if(e.LeftButton!=MouseButtonState.Pressed || press is not {} down || (e.GetPosition(box)-down.At).Length<6)return;
            press=null;
            if(box.SelectedItems.Count>0)DragDrop.DoDragDrop(box,new DataObject("Emerald.Rows",new DragRows(box,Ids(box))),DragDropEffects.Move|DragDropEffects.Copy);
        };
        box.DragOver+=(_,e)=>{
            if(e.Data.GetData("Emerald.Rows") is not DragRows drag)return;
            e.Effects=box==drag.Source?DragDropEffects.Move:DragDropEffects.Copy;e.Handled=true;
        };
        box.Drop+=(_,e)=>{
            if(e.Data.GetData("Emerald.Rows") is not DragRows drag)return;
            e.Handled=true;
            var row=(Parent<ListBoxItem>(e.OriginalSource as DependencyObject)?.DataContext as Row);
            Run(box==drag.Source?(box==Tracks?"queue.move":"editor.move"):(box==Tracks?"queue.append":"editor.append"),
                new(){["occurrenceIds"]=JsonSerializer.SerializeToNode(drag.Keys),["beforeOccurrenceId"]=row?.Id});
        };
    }
}
