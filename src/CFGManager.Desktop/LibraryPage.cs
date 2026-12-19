using CFGManager.Core;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CFGManager.Desktop;

public partial class MainWindow
{
    void UpdateSelector()
    {
        var current=Current;
        var title=Txt(current==null?"选择工作区":Caption(current),13,"Ink",true);
        title.MaxHeight=42;
        var details=Txt(current==null?"尚未加入配置":current.Label+"   ·   "+current.Paths.Length+" 份",11,"Muted");
        Profiles.Content=Pair(Stack(title,details),Txt("⌄",16,"Mint"));
        Profiles.ToolTip=current==null?"打开工作区列表":string.Join("\n",current.Paths.Select(p=>p+"    "+LibraryItem.Timestamp(p)));
        SourceTag.Text=(current?.Label??"")+(ScriptMode?" · 脚本 / 跑图":"");
    }

    FrameworkElement ItemSummary(LibraryItem item)
    {
        var nickname=AccountName(item);
        var note=prefs.Notes.GetValueOrDefault(item.Key);
        string label=item.Label+(item.Manual&&item.Source!=Origin.Custom?" · 手动导入":"");
        string name=string.Join("  ·  ",new[]{note,nickname}.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct());
        var title=Txt(name!=""?name:item.Group?"账号配置组":item.AccountId!=""?"本地账号":"本地文件",14,"Ink",true);
        var badge=Card(Txt(label,11,item.Source==Origin.Startup?"Warn":"Mint",true),
            item.Source==Origin.Startup?"WarnBg":"Tint",5,0);
        var lines=Stack(Pair(title,badge));
        foreach(var file in item.Paths.OrderByDescending(LibraryItem.Modified))
        {
            var fn=Txt(Path.GetFileName(file),13,"Ink");
            fn.FontFamily=new FontFamily("Consolas, Microsoft YaHei UI");
            string timestamp=LibraryItem.Timestamp(file);
            var row=Pair(fn,Txt(timestamp,12,"Muted"));
            row.Margin=new(0,5,0,0);
            row.ToolTip=file;
            lines.Children.Add(row);
        }
        lines.ToolTip=string.Join("\n",item.Paths)+(item.AccountId.Length>0?"\n账号 ID   "+item.AccountId:"");
        return lines;
    }

    void SelectItem(LibraryItem item)
    {
        LibraryPopup.IsOpen=false;
        if(item==Current||!ConfirmLeave())return;
        Library.Current=item.Key;
        prefs.Save(root);
        page="概览";Scan();
    }

    void ShowLibrary()
    {
        LibraryRows.Children.Clear();
        foreach(var item in Library.Items)
        {
            var select=Btn("",()=>SelectItem(item));
            select.Padding=new(10,7,10,7);
            select.Background=Brushes.Transparent;
            select.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            select.Content=ItemSummary(item);
            var rename=Btn("备注",()=>{LibraryPopup.IsOpen=false;Rename(item);});
            var remove=Btn("移除",()=>{
                LibraryPopup.IsOpen=false;
                if(!ConfirmLeave())return;
                if(!Ask("从工作区移除「"+Caption(item)+"」？\n只移除列表记录，磁盘原文件和历史备份都会保留。","从列表移除"))return;
                bool reload=item==Current;
                Library.Remove(item);prefs.Save(root);
                if(reload)page="概览";
                Scan();
            });
            remove.ToolTip="仅从列表移除，不删除文件";
            LibraryRows.Children.Add(Card(Pair(select,Row(rename,Txt("  "),remove)),item==Current?"Tint":"Card",7,7));
        }
        if(Library.Items.Count==0)LibraryRows.Children.Add(Txt("工作区为空。添加想编辑的文件后，就可以在这里切换。",13,"Muted",false,12));
        LibraryRows.Children.Add(Btn("＋ 添加/导入配置",()=>{LibraryPopup.IsOpen=false;ImportConfigurations();},true));
        LibraryScroll.MaxHeight=Math.Clamp(ActualHeight-210,220,510);
        LibraryPopup.IsOpen=true;
    }

    void Rename(LibraryItem item)
    {
        var input=new TextBox{Text=prefs.Notes.GetValueOrDefault(item.Key,""),MaxLength=32};
        var panel=Stack(ItemSummary(item),Line(),Txt("这份配置的备注",13,"Ink",true,6),input);
        var account=new TextBox{Text=prefs.Names.GetValueOrDefault(item.AccountId,""),MaxLength=32};
        if(item.AccountId!="")
        {
            panel.Children.Add(Line());panel.Children.Add(Txt("账号备注 · 适用于这个账号的所有配置",13,"Ink",true,6));
            panel.Children.Add(account);
        }
        panel.Children.Add(Txt("留空后恢复昵称或文件名，原文件不会被重命名。",12,"Muted"));
        int view=prefs.ScriptViews.GetValueOrDefault(item.Key);
        if(!item.Group && item.Paths[0].EndsWith(".cfg",StringComparison.OrdinalIgnoreCase))
        {
            panel.Children.Add(Line());
            panel.Children.Add(Pair(Txt("打开方式 · 独立于启动和备份保护",13,"Muted"),
                Choice(["自动识别","脚本 / 跑图预设","个人设置"],view,i=>view=i,200)));
        }
        var role=item.Source;
        if(item.Source is Origin.Custom or Origin.Backup || item.Source==Origin.Startup &&
            prefs.Scripts.Any(s=>item.Contains(s.Path)&&s.Role==Origin.Startup))
        {
            Origin[] roles=[Origin.Custom,Origin.Startup,Origin.Backup];
            panel.Children.Add(Line());
            panel.Children.Add(Pair(Txt("脚本用途 · 不更改 Steam 启动项",13,"Muted"),
                Choice(["自定义配置","启动脚本","备份脚本"],Array.IndexOf(roles,role),i=>role=roles[i])));
        }
        if(!Dialog("设置备注",panel,"保存备注"))return;
        bool switchView=view!=prefs.ScriptViews.GetValueOrDefault(item.Key);
        if((role!=item.Source||switchView)&&!ConfirmLeave())return;
        prefs.ScriptViews[item.Key]=view;
        if(role!=item.Source)
        {
            var path=item.Paths[0];
            Library.Items[Library.Items.IndexOf(item)]=item with{Source=role};
            prefs.Scripts.RemoveAll(s=>item.Contains(s.Path));
            prefs.Scripts.Add(new(path,role,role!=Origin.Backup));
        }
        if(input.Text.Trim() is {Length:>0} text)prefs.Notes[item.Key]=text;
        else prefs.Notes.Remove(item.Key);
        if(item.AccountId!="")
        {
            if(account.Text.Trim() is {Length:>0} alias)prefs.Names[item.AccountId]=alias;
            else prefs.Names.Remove(item.AccountId);
        }
        prefs.Save(root);
        if(switchView || role!=item.Source){page="概览";Scan();}else Render(true);
    }

    void ImportConfigurations(int initial=0)
    {
        if(!ConfirmLeave())return;
        var options=new Dictionary<string,LibraryItem>(StringComparer.OrdinalIgnoreCase);
        var picked=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int filter=0;
        var win=new Window{Title="添加/导入配置",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=Math.Min(816,ActualWidth-28),Height=Math.Min(720,ActualHeight-22),MinWidth=630,MinHeight=430,
            Background=B("Base"),Foreground=B("Ink"),FontFamily=FontFamily,ShowInTaskbar=false};
        var content=new DockPanel{Margin=new(22)};
        var rows=new StackPanel();
        var scroll=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var status=Txt("",13,"Muted");
        var ok=Btn("加入工作区",()=>win.DialogResult=true,true);
        var message=Txt("按最后修改时间从新到旧排列。账号组包含下方列出的本体文件，也可单独勾选。",12,"Muted",false,10);
        var filters=new[]{"全部来源","官方本体","完美平台","启动脚本","自定义 CFG","手动导入"};
        var query=new Wpf.Ui.Controls.TextBox{PlaceholderText="搜索昵称、备注、文件名或路径",Height=36};
        void Count()
        {
            status.Text=$"已选择 {picked.Count} 项    ·    仅记录位置，不复制或改动原文件";
            ok.IsEnabled=picked.Count>0;
        }
        var visible=new Dictionary<string,CheckBox>();
        void Show()
        {
            rows.Children.Clear();visible.Clear();scroll.ScrollToHome();
            foreach(var item in options.Values.OrderByDescending(x=>x.Paths.Max(LibraryItem.Modified)).ThenByDescending(x=>x.Group))
            {
                if(filter!=0 && !(filter switch{
                    1=>item.Source==Origin.Official,2=>item.Source==Origin.Platform,
                    3=>item.Source==Origin.Startup,4=>item.Source is Origin.Custom or Origin.Backup,_=>item.Manual}))continue;
                if(!string.Join(" ",item.Paths.Append(Caption(item)).Append(AccountName(item))).Contains(query.Text.Trim(),StringComparison.OrdinalIgnoreCase))continue;
                bool added=Library.Items.Any(i=>i.Key.Equals(item.Key,StringComparison.OrdinalIgnoreCase));
                var check=new CheckBox{VerticalAlignment=VerticalAlignment.Center,IsEnabled=!added,
                    IsChecked=added||picked.Contains(item.Key),ToolTip=added?"已加入工作区":"选择此配置"};
                System.Windows.Automation.AutomationProperties.SetName(check,string.Join(" ",item.Paths.Select(Path.GetFileName)));
                visible[item.Key]=check;
                check.Checked+=(_,_)=>{
                    picked.Add(item.Key);
                    foreach(string key in picked.Where(k=>k!=item.Key && options[k].Group!=item.Group &&
                        options[k].Paths.Any(item.Contains)).ToArray())
                    {
                        picked.Remove(key);if(visible.TryGetValue(key,out var other))other.IsChecked=false;
                    }
                    Count();
                };
                check.Unchecked+=(_,_)=>{picked.Remove(item.Key);Count();};
                var row=new DockPanel();
                DockPanel.SetDock(check,Dock.Left);row.Children.Add(check);
                if(added)
                {
                    var chip=Txt("已加入",12,"Muted");chip.Margin=new(12,0,0,0);DockPanel.SetDock(chip,Dock.Right);row.Children.Add(chip);
                }
                var details=ItemSummary(item);
                details.Cursor=added?Cursors.Arrow:Cursors.Hand;
                details.MouseLeftButtonUp+=(_,_)=>{if(!added)check.IsChecked=check.IsChecked!=true;};
                row.Children.Add(details);
                rows.Children.Add(Card(row,"Card",13,8));
            }
            if(rows.Children.Count==0)rows.Children.Add(Card(Txt("未找到匹配项。可手动选择文件或目录，或在软件设置里更换 Steam 和游戏目录。",13,"Muted")));
            Count();
        }
        var combo=Choice(filters,0,i=>{filter=i;Show();},148);
        query.TextChanged+=(_,_)=>Show();
        nicknames=Core.Library.Nicknames(Steam);
        void Browse(int mode)
        {
            try
            {
                List<LibraryItem> found;
                if(mode==0)
                {
                    if(game=="")game=Workspace.FindGame(Steam);
                    found=Core.Library.Discover(Steam,game,prefs.UserFolder,prefs.Scripts);
                }
                else
                {
                    IEnumerable<string> paths;
                    if(demo)paths=Core.Library.DirectoryFiles(prefs.Game);
                    else if(mode==1)
                    {
                        var picker=new OpenFileDialog{Filter="CS2 配置|*.cfg;*.vcfg;cs2_video.txt",Multiselect=true};
                        if(picker.ShowDialog(win)!=true)return;
                        paths=picker.FileNames;
                    }
                    else
                    {
                        var picker=new OpenFolderDialog{Title="选择包含配置的文件夹"};
                        if(picker.ShowDialog(win)!=true)return;
                        paths=Core.Library.DirectoryFiles(picker.FolderName);
                    }
                    var launch=options.Values.Where(i=>i.Source==Origin.Startup).SelectMany(i=>i.Paths).ToList();
                    if(options.Count==0)
                    {
                        try
                        {
                            if(game=="")game=Workspace.FindGame(Steam);
                            launch.AddRange(Core.Library.Discover(Steam,game,prefs.UserFolder,prefs.Scripts)
                                .Where(i=>i.Source==Origin.Startup).SelectMany(i=>i.Paths));
                        }
                        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException)
                        { message.Text="启动脚本检查不完整，请核对脚本用途。"; }
                    }
                    found=Core.Library.Candidates(paths,launch,true).Select(item=>
                        item.Source==Origin.Custom && prefs.Scripts.Any(s=>s.Role==Origin.Backup && item.Contains(s.Path))?
                            item with{Source=Origin.Backup}:item).ToList();
                    if(mode==1)found.RemoveAll(x=>x.Group);
                }
                foreach(var item in found)
                {
                    options[item.Key]=item;
                    if(mode==1&&!Library.Items.Any(i=>i.Key.Equals(item.Key,StringComparison.OrdinalIgnoreCase)))
                    {
                        picked.RemoveWhere(k=>options[k].Group && options[k].Contains(item.Key));
                        picked.Add(item.Key);
                    }
                }
                query.Text="";combo.SelectedIndex=mode==0?0:5;
                message.Text=found.Count==0?"没有可导入的配置。已排除游戏内部、日志和第三方交互文件。":
                    "按修改时间从新到旧排列。可选整个账号组，或单独选择文件。悬停可看完整路径。";
                Show();
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException)
            {message.Text="部分位置无法访问。请检查目录权限，或手动选择配置文件。";Show();}
        }
        var top=Stack(Pair(Txt("添加/导入配置",21,"Ink",true),
            Row(Btn("本地发现",()=>Browse(0)),Txt("  "),Btn("选择文件",()=>Browse(1)),Txt("  "),Btn("选择目录",()=>Browse(2)))),
            Line(),Pair(query,combo),Txt("",6),message);
        DockPanel.SetDock(top,Dock.Top);content.Children.Add(top);
        var bottom=Stack(Line(),Pair(status,Row(Btn("取消",()=>win.DialogResult=false),Txt("   "),ok)));
        DockPanel.SetDock(bottom,Dock.Bottom);content.Children.Add(bottom);content.Children.Add(scroll);
        win.Content=new Border{Background=B("Base"),Child=content};
        win.Loaded+=(_,_)=>Browse(initial);
        if(win.ShowDialog()!=true||picked.Count==0)return;
        var selected=options.Values.Where(i=>picked.Contains(i.Key)).OrderByDescending(i=>i.Group).ToList();
        Library.Add(selected);
        prefs.Save(root);page="概览";Scan();
    }
}
