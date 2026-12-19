using CFGManager.Core;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace CFGManager.Desktop;

public partial class MainWindow
{
    void Empty()
    {
        bool unavailable=Current!=null;
        var card=Stack(Icon("Folder",39,"Mint"),Txt("",8),
            Txt(unavailable?"暂时无法打开这份配置":"选择要管理的 CS2 配置",21,"Ink",true,12),
            Txt(unavailable?"文件可能已移动、受到保护或暂时不可读。请重新定位，或从工作区移除后再添加。":
              "从本地发现勾选账号配置组或单个文件，也可以手动浏览。只有你加入的配置会显示在左上角。",14,"Muted",false,24),
            Row(Btn("本地发现",()=>ImportConfigurations(),true),Txt("   "),Btn("选择文件",()=>ImportConfigurations(1)),Txt("   "),Btn("选择目录",()=>ImportConfigurations(2))));
        Add(Card(card,"Card",28));
        if(!demo)Add(Card(Pair(Txt("想先体验编辑和还原？演示窗口仅使用模拟配置。",13,"Muted"),Btn("体验演示模式",TryDemo))));
    }
    static string Brief(string s)=>s.Length>40?s[..37]+"…":s;
    static string Friendly(string s)=>Catalog.Actions.TryGetValue(s,out var label)?label+"  "+s:
        Catalog.Number(s) is decimal n?n.ToString("0.########"): Brief(s);
    IEnumerable<(string Id,List<(ConfigFile File,Field Field)> Rows)> Differences()
    {
        foreach(var g in work.Files.SelectMany(file=>file.Effective.Values.Select(field=>(File:file,Field:field)))
            .Where(x=>x.Field.Binding||Catalog.Fields.ContainsKey(x.Field.Id)).GroupBy(x=>x.Field.Id))
        {
            var first=g.First().Field.Value;
            if(g.Any(x=>!Bindings.Equal(g.Key,x.Field.Value,first)))yield return (g.Key,g.ToList());
        }
    }

    void Overview()
    {
        int count=work.Files.Count, diff=Differences().Count();
        int warnings=work.Files.Sum(f=>f.Original.Diagnostics.Count)+work.Notices.Count+checkOnly.Files.Count;
        var banner=new Grid();
        banner.ColumnDefinitions.Add(new());
        banner.ColumnDefinitions.Add(new(){Width=new GridLength(225)});
        var activeLabel=Current!.Label;
        var caption=Stack(Txt("当前配置    /    "+activeLabel,12,"Mint",true,8),
            Txt(Caption(Current!),22,"Ink",true,9),
            Txt($"当前选中 {Active.Count} 份   ·   共 {count} 份参与对比",13,"Muted",false,18),
            Row(Btn("查看配置原文",()=>Go("原文")),Txt("   "),Btn("保存为预设",()=>Go("预设"))));
        caption.VerticalAlignment=VerticalAlignment.Center;
        banner.Children.Add(caption);
        var preview=Preview(144);Grid.SetColumn(preview,1);banner.Children.Add(preview);
        Add(Card(banner,"Card",20,14));
        var tiles=new UniformGrid{Rows=1,Columns=3,Margin=new(-5,0,-5,0)};
        void Tile(string name,string number,string next,string icon)
        {
            var b=Btn("",()=>Go(next));
            b.Background=B("Card");b.Margin=new(5,0,5,0);b.Padding=new(14,12,14,12);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.Content=Stack(Pair(Txt(name,13,"Muted"),Icon(icon,17,"Mint")),Txt(number,20,"Ink",true));
            tiles.Children.Add(b);
        }
        Tile("鼠标灵敏度",Pretty("sensitivity"),"鼠标","Cursor");
        Tile("已绑定键位",Active.Sum(f=>f.Effective.Values.Count(v=>v.Binding && Value(v.Id)!=Bindings.Clear)).ToString()+" 个","键位","Keyboard");
        Tile("画面分辨率",Value("setting.defaultres") is string width && Value("setting.defaultresheight") is string height?
            width+" × "+height:Missing,"画面","Desktop");
        Add(tiles);
        Heading("配置检查");
        Add(Card(Pair(Stack(Txt(diff>0?$"{diff} 项设置在不同来源中不一致":"未发现不同来源的值冲突",15,diff>0?"Warn":"Mint",true,5),
            Txt($"{warnings} 条兼容与文件提示。可检查启动覆盖、旧指令和异常写法。",13,"Muted")),
            Btn("查看详情",()=>Go("检查"))),diff>0?"WarnBg":"Card"));
        Heading("配置来源");
        foreach(var f in work.Files)
        {
            string type=f.Origin switch{Origin.Official=>"游戏本体",Origin.Startup=>"启动脚本",Origin.Backup=>"备份脚本",Origin.Platform=>"完美平台",_=>"自定义"};
            var title=Pair(Stack(Txt(Display(f),14,"Ink",true,3),Txt($"{type}   ·   {LibraryItem.Timestamp(f.Path)}   ·   {f.Items.Count} 项    {Protection(f)}",12,"Muted")),
                Btn("查看",()=>ShowFile(f)));
            Add(Card(title,"Card",13,7));
        }
        if(!demo)Add(Pair(Txt("只读扫描不会启动游戏或执行脚本。平台配置的执行时机取决于客户端。",12,"Muted"),Btn("体验演示模式",TryDemo)));
    }
    string Pretty(string key)=>Value(key) is string val?Friendly(val):Missing;
    static string Protection(ConfigFile f)=>f.ReadOnly?"文件只读":!f.Original.CanEdit?"异常保护":!f.SyncAllowed?"只读保护":f.Protected?"默认不写入":"";
    void ShowFile(ConfigFile f){rawPath=f.Path;Go("原文");}
    void Checks()
    {
        Hint("这里比较文件中写入的值。脚本或平台是否实际执行，以游戏启动方式为准。");
        foreach(string msg in work.Notices)Hint(msg,true);
        foreach(var f in checkOnly.Files)Hint($"启动覆盖提醒 · {f.Name}   未加入工作区，仅检查，不会写入。",true);
        var conflicts=Differences().ToArray();
        Heading($"跨来源差异  ·  {conflicts.Length}");
        foreach(var (id,rows) in conflicts.Take(200))
        {
            var content=Stack(Txt(rows[0].Field.Title+"    "+id,14,"Ink",true,6));
            foreach(var (file,field) in rows)
                content.Children.Add(Pair(Txt(Display(file)+"   ·   第 "+field.Line+" 行",13,"Muted"),
                    Txt(Friendly(field.Value),13,file.Protected?"Warn":"Ink")));
            Add(Card(content));
        }
        Heading("启动脚本与兼容提示");
        foreach(var f in work.Files)
        {
            var issues=f.Original.Diagnostics.Select(d=>$"行 {d.Line}    {d.Message}").ToList();
            foreach(var group in f.Items.GroupBy(v=>v.Id).Where(g=>g.Count()>1))
                issues.Add($"{Brief(group.First().Raw)} 重复 {group.Count()} 次，编辑时仅针对最后一次有效赋值。");
            if(f.Origin==Origin.Startup)
                issues.Insert(0,$"启动脚本含 {f.Items.Count(x=>x.Binding)} 条绑键和 {f.Items.Count(x=>!x.Binding)} 条赋值。启动后可能覆盖本体设置。");
            if(!f.CanWrite)issues.Insert(0,Protection(f)+"，不参与保存。");
            if(issues.Count==0)continue;
            var body=Stack(Pair(Txt(Display(f),14,"Ink",true),Btn("定位原文",()=>ShowFile(f))),Line());
            foreach(string issue in issues.Take(80))body.Children.Add(Txt(issue,13,"Muted",false,7));
            if(issues.Count>80)body.Children.Add(Txt("提示过多，请查看原文。",12,"Warn"));
            Add(Card(body));
        }
        if(work.Files.All(f=>f.Original.Diagnostics.Count==0 && !f.Protected))Add(Txt("没有发现已知旧版指令。",13,"Muted"));
    }

    string? rawPath;
    void Raw()
    {
        int idx=Math.Max(0,work.Files.FindIndex(f=>f.Path==rawPath));
        var file=work.Files[idx];
        var choices=Choice(work.Files.Select(Display).ToArray(),idx,i=>ShowFile(work.Files[i]),300);
        Add(Pair(choices,Txt($"{file.Original.EncodingKind}    ·    只读",12,"Muted")));
        Heading("原始文件  ·  未包含草稿");
        var source=file.Original.Source;
        var text=new TextBox{Text=source,IsReadOnly=true,FontFamily=new FontFamily("Consolas, Microsoft YaHei UI"),
            FontSize=14,Height=Math.Max(280,ActualHeight-330),HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,AcceptsReturn=true,Padding=new(13)};
        var query=new TextBox{MinWidth=145,Height=35,ToolTip="查找英文指令或原文"};
        void Find()
        {
            if(string.IsNullOrWhiteSpace(query.Text))return;
            int offset=text.Text.IndexOf(query.Text,Math.Min(text.Text.Length,text.SelectionStart+text.SelectionLength),StringComparison.OrdinalIgnoreCase);
            if(offset<0)offset=text.Text.IndexOf(query.Text,StringComparison.OrdinalIgnoreCase);
            if(offset<0){Info("没有找到该内容。");return;}
            text.Focus();text.Select(offset,query.Text.Length);text.ScrollToLine(text.GetLineIndexFromCharacterIndex(offset));
        }
        query.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Find();};
        Add(Pair(query,Btn("查找下一个",Find)));
        Add(new Border{Margin=new(0,10,0,0),Child=text});
        Add(Txt("原文可能包含账号或私人信息，请勿直接分享截图。",12,"Muted"));
    }
}
