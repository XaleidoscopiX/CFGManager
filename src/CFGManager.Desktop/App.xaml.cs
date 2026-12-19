using System.IO;
using System.Windows;
using System.Text.Json;
using CFGManager.Core;

namespace CFGManager.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
#if SMOKE_BUILD
        Desktop.MainWindow.Check(this);
        return;
#else
        DispatcherUnhandledException+=(_,args)=>{
            args.Handled=true;
            Log(args.Exception);
            MessageBox.Show("操作未完成，请重新扫描或检查文件权限。\n"+args.Exception.Message,"CFG Manager");
        };
        try
        {
            var window=new MainWindow(e.Args.Contains("--demo"));
            MainWindow=window;
            window.Show();
        }
        catch(Exception error)
        {
            Log(error);
            MessageBox.Show("启动失败，请确认文件完整并解压后运行。\n"+error.Message,"CFG Manager");
            Shutdown(1);
        }
#endif
    }

    internal static string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CFGManager");
    internal static void Log(Exception ex)
    {
        try
        {
            string dir=Directory.CreateDirectory(Path.Combine(Home,"Logs")).FullName;
            File.AppendAllText(Path.Combine(dir,"events.log"),$"{DateTime.UtcNow:u}  {ex.GetType().Name}  {ex.HResult:X8}\n");
        }
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
}

internal sealed class Preferences
{
    public string Steam {get;set;}="";
    public string Game {get;set;}="";
    public string UserFolder {get;set;}="";
    public Library Library {get;set;}=new();
    public Dictionary<string,string> Notes {get;set;}=[];
    public string Theme {get;set;}="深色";
    public Dictionary<string,int> ScriptViews {get;set;}=[];
    public List<Script> Scripts {get;set;}=[];
    public Dictionary<string,string> Names {get;set;}=[];
    public static Preferences Load(string root)
    {
        string path=Path.Combine(root,"preferences.json");
        if(!File.Exists(path))return new();
        try{return JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path))??new();}
        catch(Exception e) when(e is IOException or JsonException or UnauthorizedAccessException){return new();}
    }
    public void Save(string root)
    {
        Directory.CreateDirectory(root);
        string file=Path.Combine(root,"preferences.json");
        File.WriteAllText(file+".tmp",JsonSerializer.Serialize(this));
        File.Move(file+".tmp",file,true);
    }
}
