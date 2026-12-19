using CFGManager.Core;
using Microsoft.Win32;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Wpf.Ui.Appearance;
using SymbolIcon=Wpf.Ui.Controls.SymbolIcon;
using SymbolRegular=Wpf.Ui.Controls.SymbolRegular;
using Button=System.Windows.Controls.Button;
using TextBlock=System.Windows.Controls.TextBlock;
using MessageBox=System.Windows.MessageBox;
using Application=System.Windows.Application;
using Window=System.Windows.Window;

namespace CFGManager.Desktop;

public partial class MainWindow : Window
{
    readonly string root;
    readonly bool demo;
    readonly Preferences prefs;
    readonly SafeStore store;
    Workspace work=new();
    Library Library=>prefs.Library;
    LibraryItem? Current=>Library.Selected;
    List<ConfigFile> Active => work.Files.Where(f=>Current?.Contains(f.Path)==true).ToList();
    Workspace checkOnly=new();
    Dictionary<string,string> nicknames=[];
    readonly Dictionary<string,string> draft=new(StringComparer.OrdinalIgnoreCase);
    string page="概览";

    string selectedKey="SPACE";
    readonly string[] pages=["概览","键位","准星","鼠标","画面","声音","其他","检查","原文","预设","备份","设置"];
    readonly string[] icons=["Home","Keyboard","Target","Cursor","Desktop","Speaker2","Options","ShieldCheckmark","Document","Library","History","Settings"];
    readonly string[] titles=["配置概览","键位与鼠标按键","准星设置","鼠标灵敏度","画面设置","声音设置","视角与雷达","冲突与兼容检查","配置原文","我的预设","备份与还原","软件设置"];

    public MainWindow(bool demoMode=false,string? isolatedRoot=null)
    {
        demo=demoMode;
        root=isolatedRoot??(demo?Path.Combine(App.Home,"Demo"):App.Home);
        if(demo)Demo.Generate(root);
        prefs=Preferences.Load(root);
        if(demo)
        {
            prefs.Steam=Path.Combine(root,"Steam");prefs.Game=Path.Combine(root,"game");
            prefs.UserFolder="";
            bool IsExample(string path)=>Path.GetFullPath(path).StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
            prefs.Library.Items.RemoveAll(i=>!i.Paths.All(IsExample));
            prefs.Scripts.RemoveAll(s=>!IsExample(s.Path));
        }
        store=new(Path.Combine(root,"Backups"),()=>!demo && Running());
        InitializeComponent();
        Width=Math.Min(Width,SystemParameters.WorkArea.Width-24);
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-24);
        MinHeight=Math.Min(MinHeight,Height);
        MinWidth=Math.Min(MinWidth,Width);
        Refresh.Click+=(_,_)=>Run(()=>{if(ConfirmLeave())Scan();});
        Discard.Click+=(_,_)=>{if(ConfirmLeave()){draft.Clear();script=null;Render();}};
        SaveButton.Click+=(_,_)=>Run(()=>{Refresh.Focus();Review();});
        TrackPopup(Profiles,LibraryPopup);
        Profiles.Click+=(_,_)=>{if(LibraryPopup.IsOpen)LibraryPopup.IsOpen=false;else Run(ShowLibrary);};
        Import.Click+=(_,_)=>Run(()=>ImportConfigurations());
        Closing+=(_,e)=>e.Cancel=!ConfirmLeave();
        PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.F5){e.Handled=true;Run(()=>{if(ConfirmLeave())Scan();});}
            if(e.Key==Key.S && Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;Refresh.Focus();Run(Review);}
        };
        SourceInitialized+=(_,_)=>Dispatcher.BeginInvoke(MonitorChanged);
        LocationChanged+=(_,_)=>MonitorChanged();
        DpiChanged+=(_,_)=>{previousMonitor=default;Dispatcher.BeginInvoke(MonitorChanged);};
        Theme();
        Scan();
    }

    static bool Running()
    {
        foreach(string name in new[]{"cs2","pwa","PerfectWorldArena","PerfectWorldArenaClient","完美世界竞技平台","5EClient","5EPlay","5EArena","5E对战平台"})
        {
            var processes=Process.GetProcessesByName(name);
            foreach(var p in processes)p.Dispose();
            if(processes.Length>0)return true;
        }
        return false;
    }
    void Theme()
    {
        bool dark=prefs.Theme=="深色" || (prefs.Theme=="跟随系统" &&
            Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is 0);
        ApplicationThemeManager.Apply(dark?ApplicationTheme.Dark:ApplicationTheme.Light);
        var palette=new Dictionary<string,(string Dark,string Light)>{
            ["Base"]=("#0F141B","#F2F5F8"),["Side"]=("#141A23","#FFFFFF"),["Card"]=("#19212C","#FFFFFF"),
            ["Input"]=("#253140","#E8EEF4"),["Line"]=("#293441","#DFE6EE"),["Ink"]=("#F0F4FA","#162535"),
            ["Muted"]=("#A0B0C2","#506378"),["Mint"]=("#60E6BF","#00795E"),["Solid"]=("#60E6BF","#53DDB4"),
            ["Tint"]=("#183B37","#DDF6EE"),["Warn"]=("#F3BE72","#975415"),["WarnBg"]=("#332A21","#FFF1DD"),
            ["Blue"]=("#86B9FF","#2768AD"),["Rose"]=("#FF9691","#AD4141")
        };
        foreach(var (key,pair) in palette)Application.Current.Resources[key]=Paint(dark?pair.Dark:pair.Light);
        Refresh.Content=Icon("ArrowClockwise",17);
    }
    string AccountName(LibraryItem item)
    {
        if(prefs.Names.TryGetValue(item.AccountId,out var note) && item.AccountId!="")return note;
        if(nicknames.TryGetValue(item.AccountId,out var nick))return nick;
        return item.AccountId!=""?"本地账号":item.Group?"本地配置组":"";
    }
    string Caption(LibraryItem item)=>prefs.Notes.GetValueOrDefault(item.Key,
        AccountName(item) is {Length:>0} nick?nick:item.Group?"本地配置组":Path.GetFileNameWithoutExtension(item.Paths[0]));
    string Steam=>prefs.Steam!=""?prefs.Steam:(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath","") as string
        ?? Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam","InstallPath","") as string??"").Replace('/','\\');
    string game="";
    void Scan()
    {
        game=prefs.Game;
        if(game=="" && Library.Items.Count>0)
        {
            try {game=Workspace.FindGame(Steam);}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){}
        }
        nicknames=Library.Items.Count==0?[]:Core.Library.Nicknames(Steam);
        ReadProfile();
    }
    void ReadProfile(bool keep=false)
    {
        work=Library.Open(Library.Items.Count==0?"":Steam,game,prefs.Scripts,out checkOnly);
        if(!Directory.Exists(game))work.Notices.Add("未定位游戏 CFG 目录，启动脚本检查不完整。请在软件设置中选择目录。");
        if(!keep)rawPath=null;
        draft.Clear();script=null;scriptStart=0;
        Render();
    }
    string Display(ConfigFile file)
    {
        string label=file.Origin switch{
            Origin.Platform=>"完美",Origin.Startup=>"启动",Origin.Backup=>"备份",
            Origin.Official=>"本体",_=>"自定义"
        };
        return label+" · "+file.Name;
    }

    bool Ask(string message,string title="请确认")=>MessageBox.Show(this,message,title,MessageBoxButton.YesNo,
        MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
    bool ConfirmLeave()=>draft.Count==0 && !ScriptDirty||Ask("还有未保存的修改。确定放弃全部草稿吗？");
    void Info(string text)
    {
#if SMOKE_BUILD
        if(!text.StartsWith("已备份并保存"))throw new InvalidOperationException(text);
#else
        MessageBox.Show(this,text,"CFG Manager",MessageBoxButton.OK,MessageBoxImage.Information);
#endif
    }
    void Run(Action action)
    {
        try{action();}
        catch(Exception ex){if(!demo)App.Log(ex);Info(ex.Message);}
    }
    static Brush Paint(string color)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
    static Brush B(string key)=>(Brush)Application.Current.Resources[key];
    static TextBlock Txt(string text,double size=14,string color="Ink",bool bold=false,double bottom=0)=>new(){
        Text=text,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,0,bottom)
    };
    static new SymbolIcon Icon(string name,double size=19,string color="Ink")=>new(){
        Symbol=Enum.TryParse<SymbolRegular>(name+"24",out var sym)?sym:SymbolRegular.Circle24,
        FontSize=size,Foreground=B(color),VerticalAlignment=VerticalAlignment.Center
    };
    static StackPanel Stack(params UIElement[] items)
    {
        var panel=new StackPanel();
        foreach(var item in items)panel.Children.Add(item);
        return panel;
    }
    static StackPanel Row(params UIElement[] items)
    {
        var panel=Stack(items);panel.Orientation=Orientation.Horizontal;panel.VerticalAlignment=VerticalAlignment.Center;
        return panel;
    }
    static DockPanel Pair(UIElement main,FrameworkElement right)
    {
        var p=new DockPanel();
        DockPanel.SetDock(right,Dock.Right);
        right.Margin=new Thickness(12,0,0,0);
        right.VerticalAlignment=VerticalAlignment.Center;
        p.Children.Add(right);p.Children.Add(main);
        return p;
    }
    static Border Card(UIElement inside,string color="Card",double pad=17,double bottom=12)=>new(){
        Background=B(color),BorderBrush=B(color=="Card"?"Line":color),BorderThickness=new(1),
        Padding=new(pad),CornerRadius=new(12),Margin=new(0,0,0,bottom),Child=inside
    };
    static Border Line()=>new(){Height=1,Background=B("Line"),Margin=new(0,12,0,12)};
    Button Btn(string text,Action click,bool accent=false)
    {
        var b=new Button{Content=text};
        if(accent){b.Background=B("Solid");b.Foreground=Paint("#09261E");b.FontWeight=FontWeights.Bold;}
        b.Click+=(_,_)=>Run(click);
        return b;
    }
    static ChoiceButton Choice(string[] items,int index,Action<int> onChange,double width=170)=>
        new(items,index,onChange,width);
    void Add(UIElement item)=>Page.Children.Add(item);
    void Heading(string title)=>Add(new Border{Child=Txt(title,15,"Ink",true),Margin=new(1,10,0,12)});
    void Hint(string message,bool warning=false)=>Add(Card(Txt(message,13,warning?"Warn":"Mint"),warning?"WarnBg":"Tint",13));
    void Go(string id){page=id;Render();}

    void Render(bool stay=false)
    {
        UpdateSelector();
        var pos=Scroll.VerticalOffset;
        Nav.Children.Clear();Lower.Children.Clear();Page.Children.Clear();Pinned.Children.Clear();
        TitleText.Text=ScriptMode && page=="概览"?"脚本 / 跑图预设":titles[Array.IndexOf(pages,page)];
        for(int i=0;i<pages.Length;i++)
        {
            var key=pages[i];bool active=key==page;
            if(i is 1 or 7)Nav.Children.Add(new Border{Margin=new(13,11,0,5),Child=Txt(i==1?"游戏设置":"管理工具",11,"Muted",true)});
            var b=Btn("",()=>Go(key));
            b.Content=Row(Icon(icons[i],18,active?"Mint":"Muted"),Txt("    "+(i==0?(ScriptMode?"脚本编辑":"概览"):titles[i]),13,active?"Mint":"Ink",active));
            b.Padding=new(12,7,12,7);b.MinHeight=37;b.Margin=new(0,1,0,1);
            b.HorizontalContentAlignment=HorizontalAlignment.Left;
            b.Background=active?B("Tint"):Brushes.Transparent;
            (i==11?Lower:Nav).Children.Add(b);
        }
        if(demo)Hint("演示模式    ·    本窗口只操作独立样例，关闭窗口即可退出演示。");
        if(Active.Count==0 && page!="设置")Empty();
        else if(ScriptDirty && page is not ("概览" or "原文" or "检查" or "备份" or "设置"))
        {
            Hint("脚本草稿尚未保存。请先保存或撤销，再编辑其他设置。",true);
            Add(Btn("返回脚本编辑",()=>Go("概览")));
        }
        else
        {
            if(page is "键位" or "准星" or "鼠标" or "声音" or "画面" or "其他" && Active.All(f=>!f.CanWrite))
                Hint("当前来源只读或存在语法异常。可在「冲突与兼容检查」中查看原因。",true);
            switch(page)
            {
                case "概览":
                    if(ScriptMode)ScriptPage();
                    else
                    {
                        if(ScriptFile!=null)Add(Card(Pair(Txt("此 CFG 也支持逐行和文本编辑",13,"Muted"),Btn("切换为脚本 / 跑图预设",()=>SwitchView(1))),"Card",10));
                        Overview();
                    }
                    break;
                case "键位":Keys();break;
                case "准星":Crosshair();break;
                case "检查":Checks();break;
                case "原文":Raw();break;
                case "设置":Settings();break;
                case "预设":Presets();break;
                case "备份":Backups();break;
                default: Parameters(page);break;
            }
        }
        UpdateStatus();
        Scroll.ScrollToVerticalOffset(stay?pos:0);
    }
    void UpdateStatus()
    {
        bool changed=draft.Count>0||ScriptDirty;
        Status.Text=ScriptDirty?"脚本已修改    ·    尚未写入文件":changed?$"已修改 {draft.Count} 项    ·    尚未写入文件": "未修改    ·    保存前将自动备份";
        Status.Foreground=B(changed?"Mint":"Muted");
        SaveButton.IsEnabled=changed;Discard.Visibility=changed?Visibility.Visible:Visibility.Collapsed;
    }
    ConfigFile? Target(string id)=>Active.FirstOrDefault(f=>f.Effective.ContainsKey(id))??Active.FirstOrDefault(f=>f.CanStage(id));
    string? Original(string id)=>Target(id)?.Effective.GetValueOrDefault(id)?.Value;
    string? Value(string id)=>draft.GetValueOrDefault(id)??Original(id);
    void Edit(string id,string value)
    {
        if(Target(id)?.CanStage(id)!=true)throw new InvalidOperationException("该来源不允许更改此项。");
        if(Original(id) is string old && Bindings.Equal(id,old,value))draft.Remove(id);
        else draft[id]=value;
        UpdateStatus();
    }
}
