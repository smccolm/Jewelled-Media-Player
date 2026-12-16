using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;
using Microsoft.Win32;
using System.Text.Json.Nodes;
namespace Emerald;
public partial class MainWindow
{
    // Both UI gestures and the local broker enter here on the dispatcher.
    async Task Act(string action,JsonObject? args=null,string? receipt=null,string? fingerprint=null)
    {
        if(closing)throw new Rule("closing");
        var a=args??new();
        string? Text(string key)=>a[key]?.GetValue<string>();
        string? id=Text("occurrenceId"),name=Text("name");
        string[] ids=a["occurrenceIds"]?.Deserialize<string[]>()??[];
        bool flag=a["enabled"]?.GetValue<bool>()??false;
        bool discard=Text("decision")=="discard";
        long position=a["positionMs"]?.GetValue<long>()??0;
        Playlist List()=>Text("playlistId") is string key?s.Find(key):s.Editor??throw new Rule("no_playlist");
        string op=action[(action.IndexOf('.')+1)..];
        bool refresh=true;
        switch(action)
        {
            case "playback.play":
                if(id!=null){s.Choose(id);OpenCurrent();}
                else if(!IsLive){if(loadedTrack)engine.Send(new("resume",generation));else OpenCurrent();}
                refresh=false;break;
            case "playback.pause":if(loadedTrack)engine.Send(new("pause",generation));refresh=false;break;
            case "playback.stop":Stop();refresh=false;break;
            case "playback.next":case "playback.previous":
                if(s.Advance(action.EndsWith("previous")))OpenCurrent();else Stop();refresh=false;break;
            case "playback.seek":
                if(s.Current==null || length<=0)throw new Rule("not_seekable");
                SeekTo(position);refresh=false;break;
            case "playback.volume":SetVolume(a["percent"]!.GetValue<int>(),false);refresh=false;break;
            case "playback.mute":SetVolume(s.Volume,flag);refresh=false;break;
            case "playback.shuffle":s.Shuffle=flag;s.Seen.Clear();refresh=false;break;
            case "playback.repeat":s.Repeat=Text("mode") is "off" or "all" or "one"?Text("mode")!:throw new Rule("invalid_mode");refresh=false;break;
            case "playback.speed":
                double speed=a["rate"]!.GetValue<double>();
                if(speed<.5 || speed>2)throw new Rule("invalid_rate");
                s.Rate=speed;if(loadedTrack)engine.Send(new("rate",generation,Rate:speed));refresh=false;break;
            case "playback.device":
                string? device=Text("deviceId");
                if(!string.IsNullOrEmpty(device) && !devices.Any(d=>d.Id==device))throw new Rule("not_found");
                s.Device=device;if(loadedTrack)engine.Send(new("device",generation,Device:device));refresh=false;break;
            case "video.fullscreen":case "video.size":case "video.monitor":case "video.delay":case "video.subtitle":case "video.audio":
                if(!loadedTrack)throw new Rule("no_media");
                engine.Send(new(op,generation,Position:a["value"]?.GetValue<long>()??0));refresh=false;break;
            case "playlist.create":s.Create(name??"");break;
            case "playlist.select":Remember();s.SelectedId=List().Id;sort="";EditorFilter.Clear();break;
            case "playlist.rename":var current=List();current.Name=s.ValidateName(name,current.Id);break;
            case "playlist.duplicate":s.Create(name??"",List().Rows.Select(x=>x.Copy()));break;
            case "playlist.delete":s.Delete(List());break;
            case "playlist.restore":
                var deleted=s.Lists.LastOrDefault(p=>p.Deleted)??throw new Rule("no_history");
                deleted.Name=s.ValidateName(name??deleted.Name);deleted.Deleted=false;s.SelectedId=deleted.Id;break;
            case "playlist.up":case "playlist.down":
                var item=List();int at=s.Lists.IndexOf(item);s.Lists.Remove(item);
                s.Lists.Insert(Math.Clamp(at+(op=="up"?-1:1),0,s.Lists.Count),item);break;
            case "playlist.save":s.SaveEditor(List());Status("Playlist edits saved");break;
            case "playlist.revert":
                var draft=List();draft.Replace([..draft.Saved],true,false);draft.Base=draft.Version;break;
            case "playlist.load":
                s.Load(List(),id,discard,a["saved"]?.GetValue<bool>()??false);
                Stop();length=s.Current?.Length??0;
                if(s.Current!=null && (a["play"]?.GetValue<bool>()??true))OpenCurrent();break;
            case "queue.append":case "queue.next":
                s.Add(List().Selected(ids),op=="next");Status("Added to queue");break;
            case "editor.append":
                var destination=List();
                var source=Text("sourcePlaylistId") is string sourceId?s.Find(sourceId):s.Queue;
                destination.InsertCopies(source.Selected(ids));
                Status($"Added {ids.Length} to {destination.Name}");break;
            case "queue.save":case "queue.saveAs":
                s.SaveQueue(op=="saveAs"?name??"":null);Status("Saved to "+s.Source!.Name);break;
            case "layout.set":
                double main=a["mainWidth"]?.GetValue<double>()??s.Layout.MainWidth;
                double side=a["playlistWidth"]?.GetValue<double>()??s.Layout.PlaylistWidth;
                if(!double.IsFinite(main+side) || main<Layout.MinMain || side<Layout.MinPlaylist)throw new Rule("invalid_width");
                if(a["lengthWidth"] is {} width)
                {
                    double requested=width.GetValue<double>();
                    if(requested is <Layout.MinLengthWidth or >Layout.MaxLengthWidth)throw new Rule("invalid_width");
                    s.Layout.LengthWidth=requested;
                    ApplyLengthWidth();
                }
                if(a["editorVisible"]!=null || a["queueVisible"]!=null || a["mainWidth"]!=null || a["playlistWidth"]!=null)
                {
                    s.Layout.MainWidth=main;s.Layout.PlaylistWidth=side;
                    SetLayout(a["editorVisible"]?.GetValue<bool>()??s.Layout.Editor,a["queueVisible"]?.GetValue<bool>()??s.Layout.Queue);
                }
                refresh=false;break;
            case "settings.motion":s.ReducedMotion=flag;UpdateEffects();refresh=false;break;
            case "settings.bling":
                s.Bling=flag;UpdateEffects();refresh=false;
                if(flag)Play.CatchLight();
                if(notice==null || until!=DateTime.MaxValue)
                    Status(!flag?"Bling off":s.ReducedMotion?"Bling on · Reduce motion is active":
                        !SystemParameters.ClientAreaAnimation || SystemParameters.HighContrast?"Bling on · Paused by Windows":"Bling on");
                break;
            case "settings.recall":s.Recall=flag;break;
            case "settings.metadata":s.ShowMetadata=flag;break;
            case "settings.keys":s.MediaKeys=flag;break;
            case "window.minimize":WindowState=WindowState.Minimized;return;
            case "window.restore":WindowState=WindowState.Normal;return;
            case "window.maximize":WindowState=WindowState.Maximized;return;
            case "window.exit":_=Dispatcher.BeginInvoke(Close);return;
            case "ui.select":case "ui.reveal":case "ui.focus":
                var box=Text("target")=="editor"?Edits:Tracks;
                if(action=="ui.select")SelectRows(box,ids);
                else if(action=="ui.focus")box.Focus();
                else{var row=box.Items.OfType<Row>().FirstOrDefault(x=>x.Id==id)??throw new Rule("not_found");box.ScrollIntoView(row);}
                return;
            case "jobs.cancel":scan?.Cancel();return;
            default:
                if(action.StartsWith("editor.")){List().Edit(op,ids,Text("beforeOccurrenceId"));sort="";}
                else if(action.StartsWith("queue."))
                {
                    if(op=="clear" && s.Queue.Dirty && !discard)throw new Rule("needs_decision");
                    var old=s.CurrentId;
                    bool advance=s.EditQueue(op,ids,Text("beforeOccurrenceId"));
                    if(s.CurrentId!=old)
                    {
                        if(advance&&IsLive)OpenCurrent();else{Stop();length=s.Current?.Length??0;}
                    }
                }
                else throw new Rule("unknown_action");
                break;
        }
        if(loadedTrack && action is "settings.motion" or "settings.bling")
            engine.Send(new("bling",generation,Bling:s.Bling && !s.ReducedMotion));
        s.Revision++;
        if(receipt!=null)
        {
            s.Receipts[receipt]=fingerprint!;
            if(s.Receipts.Count>128)s.Receipts.Remove(s.Receipts.Keys.First());
        }
        if(refresh)Refresh();else UpdateDeck();
        if(action=="playlist.select")RestoreScroll();
        await Persist();
    }

    async void Run(string action,JsonObject? args=null)
    {
        try{
            switch(action)
            {
                case "menu":Menu();return;
                case "access.revoke":Revoke();return;
                case "editor.empty":if(s.Editor==null)NewList();else Pick(false,s.Editor);return;
                case "open.files":Pick(false);return;
                case "open.folder":Pick(true);return;
                case "playlist.new":NewList();return;
                case "playlist.rename":NewList(true);return;
                case "playlist.duplicate":
                    var clone=Ask("Duplicate playlist",s.Editor?.Name+" copy");if(clone==null)return;args=new(){["name"]=clone};break;
                case "playlist.delete":
                    if(!Confirm("Move this playlist to Recently deleted? Media files stay in place."))return;break;
                case "playlist.revert":if(!Confirm("Discard unsaved editor changes?"))return;break;
                case "editor.toggle":case "queue.toggle":args=new(){[action.StartsWith("editor")?"editorVisible":"queueVisible"]=action.StartsWith("editor")?!s.Layout.Editor:!s.Layout.Queue};action="layout.set";break;
                case "playback.toggle":
                    if(s.Current==null){Pick(false);return;}action=IsLive?"playback.pause":"playback.play";break;
                case "playback.repeat" when args==null:args=new(){["mode"]=s.Repeat switch{"off"=>"all","all"=>"one",_=>"off"}};break;
                case "playback.mute":args=new(){["enabled"]=!s.Muted};break;
                case "window.maximize":Maximize();return;
                case "queue.save":case "queue.saveAs":await SaveQueue(action.EndsWith("As"));return;
                case "playlist.load":case "queue.clear":
                    args??=new();
                    if(!await ReplaceOK())return;
                    args["decision"]="discard";break;
                case "editor.clear":if(!Confirm("Remove all entries from this draft?"))return;break;
                case "playlist.save" when s.Editor is {} p && p.Version!=p.Base:
                    var copy=Ask("The saved playlist changed. Keep this draft as",p.Name+" edits");
                    if(copy!=null)await Act("playlist.duplicate",new(){["name"]=copy});return;
            }
            await Act(action,args);
        }catch(Exception ex){Error(ex);}
    }
    void Error(Exception error)=>Status(error is Rule?error.Message.Replace('_',' '):"Could not complete the operation. Check file access.",true);
    void ClickButton(object sender,RoutedEventArgs e)=>Run((string)((FrameworkElement)sender).Tag);
    void Browse(object sender,SelectionChangedEventArgs e)
    {
        if(!updating && Names.SelectedItem is Playlist p && p.Id!=s.SelectedId)Run("playlist.select",new(){["playlistId"]=p.Id});
    }
    void ActivateList(object sender,MouseButtonEventArgs e)
    {
        if(Parent<ListBoxItem>(e.OriginalSource as DependencyObject)!=null)Run("playlist.load");
    }
    void ActivateEditorRow(object sender,MouseButtonEventArgs e)
    {
        if(e.ChangedButton==MouseButton.Left && Parent<ListBoxItem>(e.OriginalSource as DependencyObject)?.DataContext is Row row)
            Run("playlist.load",new(){["occurrenceId"]=row.Id});
    }
    void PlayClickedRow(Row row)
    {
        if(Tracks.SelectedItems.Count!=1 || Tracks.SelectedItem!=row)
        {
            Tracks.UnselectAll();
            Tracks.SelectedItem=row;
        }
        if(row.Id==s.CurrentId)
        {
            // A second click on the same track shouldn't restart its decoder.
            if(!IsLive)Run("playback.play");
            return;
        }
        Run("playback.play",new(){["occurrenceId"]=row.Id});
    }
    void FilterChanged(object sender,TextChangedEventArgs e){if(initialized)Fill(sender==EditorFilter?Edits:Tracks);}
    void ViewSort(object sender,MouseButtonEventArgs e)
    {
        string order=((TextBlock)sender).Text;sort=sort==order?"":order;Fill(Edits);Status(sort==""?"Manual order":"View sorted by "+sort);
    }
    string? renameId;
    void NewList(bool rename=false)
    {
        if(!s.Layout.Editor)SetLayout(true,s.Layout.Queue);
        renameId=rename?s.Editor?.Id:null;
        NewName.Text=rename?s.Editor?.Name??"":"New playlist";NewName.Visibility=Visibility.Visible;
        NewName.Focus();NewName.SelectAll();
    }
    async void NameKey(object sender,KeyEventArgs e)
    {
        if(e.Key is not (Key.Escape or Key.Enter))return;
        e.Handled=true;
        try{
            if(e.Key==Key.Enter)await Act(renameId==null?"playlist.create":"playlist.rename",new(){["playlistId"]=renameId,["name"]=NewName.Text});
            NewName.Visibility=Visibility.Collapsed;Names.Focus();
        }catch(Exception ex){Error(ex);}
    }
    void OnKey(object sender,KeyEventArgs e)
    {
        var keys=e.Key==Key.System?e.SystemKey:e.Key;
        if(keys==Key.B && Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Alt))
        {
            e.Handled=true;
            if(!e.IsRepeat)Run("settings.bling",new(){["enabled"]=!s.Bling});
            return;
        }
        if(e.OriginalSource is GridSplitter or PanelDivider && e.Key is Key.Left or Key.Right or Key.Escape)return;
        if(e.OriginalSource is TextBox text)
        {
            if(e.Key==Key.Escape && text!=NewName){text.Clear();text.Visibility=Visibility.Collapsed;(text==EditorFilter?Edits:Tracks).Focus();e.Handled=true;}
            return;
        }
        bool ctrl=Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        bool shift=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        var box=Edits.IsKeyboardFocusWithin||Names.IsKeyboardFocusWithin?Edits:Tracks;
        string area=box==Edits?"editor.":"queue.";
        if(ctrl)
        {
            switch(keys)
            {
                case Key.O:Pick(shift);break;
                case Key.S:Run(shift?"queue.saveAs":"queue.save");break;
                case Key.N:NewList();break;
                case Key.E:Run("editor.toggle");break;
                case Key.Q:Run("queue.toggle");break;
                case Key.F:Search(box);break;
                case Key.Z:Run(area+"undo");break;
                case Key.Y:Run(area+"redo");break;
                case Key.Up:case Key.Down:Run(area+(keys==Key.Up?"up":"down"),Args(box));break;
                case Key.Right:Run("playback.next");break;
                case Key.Left:Run("playback.previous");break;
                default:return;
            }
        }
        else switch(keys)
        {
            case Key.Space:Run("playback.toggle");break;
            case Key.Escape:if(scrubbing){scrubbing=false;Seek.ReleaseMouseCapture();UpdateTime();}else{notice=null;UpdateDeck();}break;
            case Key.F10:Menu();break;
            case Key.F11:Run("video.fullscreen");break;
            case Key.F2:if(s.Editor!=null)NewList(true);break;
            case Key.Delete:if(Names.IsKeyboardFocusWithin)Run("playlist.delete");else if(box.IsKeyboardFocusWithin)Run(area+"remove",Args(box));else return;break;
            case Key.Enter when Names.IsKeyboardFocusWithin:Run("playlist.load");break;
            case Key.Enter when box.IsKeyboardFocusWithin && box.SelectedItem is Row r:Run(box==Tracks?"playback.play":"playlist.load",new(){["occurrenceId"]=r.Id});break;
            case Key.Left:case Key.Right:
                if(e.OriginalSource is Slider || box.IsKeyboardFocusWithin || Names.IsKeyboardFocusWithin)return;
                SeekTo(s.Position+(keys==Key.Left?-5000:5000));break;
            default:return;
        }
        e.Handled=true;
    }
    void Search(ListBox box)
    {
        var t=box==Tracks?QueueFilter:EditorFilter;t.Visibility=Visibility.Visible;t.Focus();t.SelectAll();
    }
    static JsonObject Args(ListBox box)=>new(){["occurrenceIds"]=JsonSerializer.SerializeToNode(Ids(box))};
    async Task<bool> SaveQueue(bool separate=false)
    {
        if(s.Stale && !separate)
        {
            var choice=Choose($"Saved revision {s.Source!.Version} differs from your queue (revision {s.SourceVersion}).","Save As","Compare","Cancel");
            if(choice=="Compare"){Info("Saved and current queue",string.Join("\n",s.Source.Saved.Take(12).Select(x=>x.Title))+"\n\nQueue\n"+string.Join("\n",s.Queue.Rows.Take(12).Select(x=>x.Title)));return false;}
            if(choice!="Save As")return false;
            separate=true;
        }
        if(separate||s.Source==null)
        {
            var name=Ask("Save queue as",s.Source==null?"New playlist":s.Source.Name+" copy");if(name==null)return false;
            await Act("queue.saveAs",new(){["name"]=name});
        }
        else if(s.Queue.Dirty)await Act("queue.save");
        else Status("Queue already saved");
        return true;
    }
    async Task<bool> ReplaceOK()
    {
        if(!s.Queue.Dirty)return true;
        string? choice=Choose("Keep your unsaved queue changes?","Save","Save As","Discard","Cancel");
        return choice=="Discard" || (choice is "Save" or "Save As") && await SaveQueue(choice=="Save As");
    }
    void Pick(bool folder,Playlist? playlist=null)
    {
        string[] paths;
        if(folder)
        {
            var d=new OpenFolderDialog();if(d.ShowDialog(this)!=true)return;paths=[d.FolderName];
        }
        else
        {
            var d=new OpenFileDialog{Filter=MediaFiles.Filter,Multiselect=true};
            if(d.ShowDialog(this)!=true)return;paths=d.FileNames;
        }
        Import(paths,playlist);
    }
    void MediaDrag(object sender,DragEventArgs e)
    {
        var drag=e.Data.GetDataPresent(RowFormat)?e.Data.GetData(RowFormat) as DragRows:null;
        if(drag==null && !e.Data.GetDataPresent(DataFormats.FileDrop))return;
        e.Handled=true;
        e.Effects=DragDropEffects.None;

        // Use the drag position, including the header and empty space below
        // the songs. Mouse hover can still reflect where the drag started.
        bool Over(FrameworkElement area)=>area.IsVisible && new Rect(area.RenderSize).Contains(e.GetPosition(area));
        var item=Parent<ListBoxItem>(e.OriginalSource as DependencyObject)?.DataContext;
        Playlist? playlist=null;
        if(Over(Editor))
        {
            playlist=Over(PlaylistArea)?s.Editor:item as Playlist;
            if(playlist==null)return;
        }
        else if(drag!=null && !Over(Tracks))return;

        bool reorder=drag!=null && drag.PlaylistId==playlist?.Id;
        if(reorder && playlist!=null && !Over(Edits))return;
        e.Effects=e.AllowedEffects & (reorder?DragDropEffects.Move:DragDropEffects.Copy);
        if(e.Effects==DragDropEffects.None || e.RoutedEvent!=DragDrop.PreviewDropEvent)return;

        if(drag==null)
        {
            if(e.Data.GetData(DataFormats.FileDrop) is string[] files)Import(files,playlist);
            return;
        }
        var ids=JsonSerializer.SerializeToNode(drag.Keys);
        if(reorder)
            Run(playlist==null?"queue.move":"editor.move",new(){["occurrenceIds"]=ids,["beforeOccurrenceId"]=(item as Row)?.Id});
        else if(playlist!=null)
            Run("editor.append",new(){["occurrenceIds"]=ids,["playlistId"]=playlist.Id,["sourcePlaylistId"]=drag.PlaylistId});
        else
            Run("queue.append",new(){["occurrenceIds"]=ids,["playlistId"]=drag.PlaylistId});
    }
    async void Import(string[] paths,Playlist? playlist)
    {
        if(scan!=null){Status("Import in progress. Cancel from the menu.");return;}
        string? target=null;
        if(playlist==null)
        {
            target=s.Queue.Rows.Count==0 && !s.Queue.Dirty?"Replace":Choose("Add media to the current queue","Append","Play Next","Replace","Cancel");
            if(target==null || target=="Cancel")return;
        }
        var revision=s.Queue.Revision;
        try{
            scan=new();
            var token=scan.Token;
            var progress=new Progress<int>(n=>{if(scan!=null)Status($"Reading {n} files…",true);});
            Status("Reading files…",true);
            var (songs,skipped)=await Task.Run(()=>MediaFiles.Scan(paths,token,progress),token);
            token.ThrowIfCancellationRequested();
            if(songs.Count==0){Status("No supported media found",true);return;}
            if(target=="Replace")
            {
                if(s.Queue.Revision!=revision || !await ReplaceOK()){Status("Import cancelled");return;}
                Stop();s.Queue.Replace(songs,true,true);s.SourceId=null;s.SourceVersion=0;s.ResetTraversal(songs[0].Id);OpenCurrent();
            }
            else if(playlist!=null)
            {
                var list=s.Find(playlist.Id);list.Replace([..list.Rows,..songs]);
            }
            else s.Add(songs,target=="Play Next");
            s.Revision++;Refresh();await Persist();
            var added=playlist!=null?$"Added {songs.Count} to {playlist.Name}":$"Added {songs.Count}";
            Status(skipped==0?added:$"{added}   ·   {skipped} skipped");
        }catch(OperationCanceledException){Status("Import cancelled");}
        catch(Exception ex){Error(ex);}
        finally{scan?.Dispose();scan=null;}
    }
}
