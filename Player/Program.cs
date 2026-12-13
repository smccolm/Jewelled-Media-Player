global using System;
global using System.IO;
global using System.Linq;
global using System.Collections.Generic;
global using System.Threading;
global using System.Threading.Tasks;
global using System.Text.Json;
global using System.Windows;
global using Emerald.Core;
namespace Emerald;
static class Program
{
    public const string Name = "Jewelled Media Player";
    [STAThread]
    static int Main(string[] args)
    {
        if(args.Contains("--worker")) return Decoder.Run(args.Contains("--measure"));
        var app=new Application();
        app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("pack://application:,,,/Skin.xaml",UriKind.Absolute)});
        var test=args.Contains("--capture") || args.Contains("--test-profile");
        var folder=test?Path.Combine(Environment.CurrentDirectory,"artifacts",args.Contains("--capture")?"preview":"test-profile")
                       :Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Emerald");
        try{
            Directory.CreateDirectory(folder);
            using var fileLock=new FileStream(Path.Combine(folder,"owner.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            var store=new Store(folder);
            var session=args.Contains("--capture")?Fixture.Reference():store.Read();
            var window=new MainWindow(session,args.Contains("--capture")?null:store,test);
            window.DenyTestGrant=args.Contains("--no-grant");
            if(args.Contains("--capture"))window.Capture(folder);
            else if(args.Contains("--minimized"))window.WindowState=WindowState.Minimized;
            return app.Run(window);
        }catch(Exception ex){
            if(test){File.WriteAllText(Path.Combine(folder,"failure.txt"),ex.ToString());return 1;}
            MessageBox.Show("Could not open your profile. Check for a running player or a locked database.\n\n"+ex.Message,Name);
            return 1;
        }
    }
}
