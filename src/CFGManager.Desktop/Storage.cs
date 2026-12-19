using CFGManager.Core;
using Microsoft.Win32;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Runtime.InteropServices;

namespace CFGManager.Desktop;

public partial class MainWindow
{
    bool Dialog(string title,StackPanel contents,string confirm)
    {
        var win=new Window{Title=title,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=Math.Min(690,ActualWidth-32),
            MaxHeight=Math.Max(400,ActualHeight-50),SizeToContent=SizeToContent.Height,MaxWidth=850,
            Background=B("Base"),Foreground=B("Ink"),FontFamily=FontFamily,FontSize=14,ShowInTaskbar=false};
        var dock=new DockPanel{Margin=new(20)};
        var buttons=Row(Btn("取消",()=>win.DialogResult=false),Txt("    "),Btn(confirm,()=>win.DialogResult=true,true));
        buttons.HorizontalAlignment=HorizontalAlignment.Right;buttons.Margin=new(0,18,0,0);
        DockPanel.SetDock(buttons,Dock.Bottom);dock.Children.Add(buttons);
        dock.Children.Add(new ScrollViewer{Content=contents,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=win.MaxHeight-148});
        win.Content=dock;
        return win.ShowDialog()==true;
    }

    void Review()
    {
        if(ScriptDirty){ReviewScript();return;}
        if(draft.Count==0)return;
        var body=Stack(Txt("确认要写入的文件",20,"Ink",true,6),
            Txt("只写入勾选的文件。请先退出游戏与平台，等 Steam 同步完成。保存前会为每个文件创建独立备份。",13,"Muted",false,14));
        foreach(var warning in work.Warnings(draft.Keys).Concat(checkOnly.Warnings(draft.Keys)).Distinct())
            body.Children.Add(Card(Txt(warning,13,"Warn"),"WarnBg",10));
        List<(CheckBox Check,ConfigFile File,Dictionary<string,string> Values)> choices=[];
        foreach(var f in work.Files.OrderByDescending(Active.Contains))
        {
            bool primary=Active.Contains(f);
            if(!primary && f.Origin==Origin.Custom && IsScript(f))continue;
            var map=draft.Where(p=>(primary?Target(p.Key)==f:f.Effective.ContainsKey(p.Key))
                && !Bindings.Equal(p.Key,f.Effective.GetValueOrDefault(p.Key)?.Value??"",p.Value)).ToDictionary();
            // Keep a composite choice intact when another file starts from a different pair.
            if(!primary)
            foreach(var keys in VideoOptions.Pairs)
            {
                if(!keys.Any(draft.ContainsKey))continue;
                if(!keys.All(f.Effective.ContainsKey)||keys.Any(k=>Value(k)==null))
                {
                    foreach(var key in keys)map.Remove(key);
                    continue;
                }
                foreach(var key in keys)
                    if(!Catalog.Same(f.Effective[key].Value,Value(key)!))map[key]=Value(key)!;
            }
            if(map.Count==0)continue;
            bool allowed=f.CanWrite && map.Keys.All(f.CanStage);
            string note=!allowed?"   ·   只读或含受保护的项":f.Protected?"   ·   脚本，默认不修改":!primary?"   ·   可选同步":"";
            var check=new CheckBox{Content=Display(f)+note,IsChecked=primary&&!f.Protected&&allowed,IsEnabled=allowed,Foreground=B("Ink")};
            var box=Stack(check,Txt(f.Path,11,"Muted"),Line());
            if(map.Keys.Any(k=>VideoOptions.DisplayKeys.Contains(k)))
            {
                string Mode(bool next)
                {
                    string? Get(string k)=>next && map.TryGetValue(k,out var v)?v:f.Effective.GetValueOrDefault(k)?.Value;
                    int index=VideoOptions.DisplayIndex(Get(VideoOptions.DisplayKeys[0]),Get(VideoOptions.DisplayKeys[1]));
                    return index>=0?VideoOptions.DisplayLabels[index]:"未确定";
                }
                box.Children.Add(Txt("显示模式    "+Mode(false)+"  →  "+Mode(true),14,"Mint",true,7));
            }
            var actual=Stack();
            var after=allowed?f.Apply(map,manualBindings:true):null;
            foreach(var (id,val) in map)
            {
                var old=f.Effective.GetValueOrDefault(id);
                string written=old?.Raw??(id.StartsWith("bind:")?id[5..]:f.Original.Format==ConfigFormat.Commands?id:Catalog.StorageName(id));
                box.Children.Add(Pair(Txt(written+(old!=null?$"   ·   行 {old.Line}":"   ·   新增"),13,"Muted"),
                    Txt((old==null?Missing:Brief(old.Value))+"    →    "+(val==Bindings.Clear?"解绑":Brief(val)),13,allowed?"Mint":"Warn",true)));
                if(id.StartsWith("bind:") && Bindings.Warning(val) is {Length:>0} warning)
                    box.Children.Add(Txt(warning,12,"Warn"));
                if(after==null)continue;
                var entry=after.Entries.LastOrDefault(e=>id.StartsWith("bind:")&&after.Format==ConfigFormat.Commands?
                    e.Name.Text.Equals(val==Bindings.Clear?"unbind":"bind",StringComparison.OrdinalIgnoreCase) && e.Arguments.Count>=1 &&
                    Bindings.Decode(e.Arguments[0].Text).Equals(written,StringComparison.OrdinalIgnoreCase):
                    (id.StartsWith("bind:")?Bindings.Decode(e.Name.Text):e.Name.Text).Equals(written,StringComparison.OrdinalIgnoreCase)&&e.Arguments.Count==1);
                if(entry==null)continue;
                static string Slice(ConfigDocument doc,Entry e)
                {
                    var last=e.Arguments[^1];
                    return doc.Source[(e.Name.Offset-(e.Name.Quoted?1:0))..(last.Offset+last.Text.Length+(last.Quoted?1:0))];
                }
                if(old!=null)actual.Children.Add(Txt("−  "+Slice(f.Original,f.Original.Entries[old.Index]),12,"Rose"));
                actual.Children.Add(Txt("+  "+Slice(after,entry),12,"Mint",false,4));
            }
            if(actual.Children.Count>0)box.Children.Add(new Expander{Header="查看原始指令差异",Content=actual,Margin=new(0,8,0,0)});
            choices.Add((check,f,map));
            body.Children.Add(Card(box));
        }
        if(!Dialog("预览更改",body,"备份并写入"))return;
        var selected=choices.Where(c=>c.Check.IsChecked==true && c.Check.IsEnabled).ToArray();
        if(selected.Length==0){Info("未选择任何文件，没有写入。");return;}
        var plans=selected.Select(c=>new WritePlan(c.File,c.File.Apply(c.Values,manualBindings:true).ToBytes())).ToArray();
        if(!demo && Catalog.Number(Value("setting.fullscreen"))!=0 && selected.Any(s=>s.Values.Keys.Any(k=>k.StartsWith("setting.defaultres")||k.StartsWith("setting.refreshrate"))))
            CheckDisplays();
        var left=draft.Where(p=>!selected.Any(c=>c.File==Target(p.Key)&&c.Values.ContainsKey(p.Key))).ToArray();
        store.Commit(plans);
        ReadProfile(true);
        foreach(var (k,v) in left)if(Target(k)?.CanStage(k)==true)draft[k]=v;
        Render(true);
        Info($"已备份并保存 {plans.Length} 个文件。"+(draft.Count>0?"未勾选的主要修改仍保留在草稿中。":"可以在「备份与还原」里恢复。"));
    }

    // DEVMODEW is 220 bytes. Read the display mode fields at their native offsets.
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern bool EnumDisplaySettingsW(string? device,int index,[In,Out] byte[] mode);
    static IEnumerable<(int W,int H,int Hz)> DisplayModes()
    {
        var mode=new byte[220];mode[68]=220;
        for(int i=0;i<10000 && EnumDisplaySettingsW(null,i,mode);i++)
        {
            int w=BitConverter.ToInt32(mode,172),h=BitConverter.ToInt32(mode,176),hz=BitConverter.ToInt32(mode,184);
            if(w>=640 && h>=480 && hz>1)yield return (w,h,hz);
        }
    }
    void CheckDisplays()
    {
        int w=Dimension("setting.defaultres",0),h=Dimension("setting.defaultresheight",0);
        decimal num=Catalog.Number(Value("setting.refreshrate_numerator"))??0;
        decimal den=Catalog.Number(Value("setting.refreshrate_denominator"))??0;
        decimal hz=den>0?num/den:0;
        if(DisplayModes().Any(m=>m.W==w && m.H==h && (hz==0 || Math.Abs(m.Hz-hz)<1)))return;
        throw new InvalidOperationException("未在主显示器支持列表找到该分辨率与刷新率组合，已停止写入。请在游戏中核实。");
    }

    void Backups()
    {
        Add(Card(Pair(Stack(Txt("本地备份",15,"Ink",true,5),Txt("按文件路径独立保存，恢复前也会备份当前版本。",12,"Muted")),
            Btn("备份当前来源",()=>{
                foreach(var f in Active)store.Backup(f);
                Render();Status.Text="已创建手动备份。";
            },true))));
        var history=work.Files.SelectMany(store.History).OrderByDescending(s=>s.Date).ToArray();
        Heading($"此账号与共享脚本  ·  {history.Length} 份");
        foreach(var snapshot in history.Take(150))
        {
            var f=snapshot.File;
            var restore=Btn("还原",()=>{
                if(!ConfirmLeave())return;
                var plan=store.Restore(snapshot);
                var old=ConfigDocument.Parse(plan.Content,f.Original.Format);
                var box=Stack(Txt("将还原 "+Display(f),16,"Ink",true,8),Txt(f.Path,12,"Muted",false,12));
                if(f.Protected)box.Children.Add(Txt("注意：这将替换受保护的脚本。",14,"Warn",true,9));
                var a=f.Original.Source.ReplaceLineEndings("\n").Split('\n');
                var b=old.Source.ReplaceLineEndings("\n").Split('\n');
                int n=0;
                for(int i=0;i<Math.Max(a.Length,b.Length);i++)
                {
                    string? from=a.ElementAtOrDefault(i),to=b.ElementAtOrDefault(i);
                    if(from==to)continue;
                    if(++n>300){box.Children.Add(Txt("其余差异过多，已截断显示。",13,"Warn"));break;}
                    box.Children.Add(Txt($"− {i+1}   {from}",12,"Rose"));
                    box.Children.Add(Txt($"+ {i+1}   {to}",12,"Mint",false,6));
                }
                if(n==0 && f.Original.ToBytes().SequenceEqual(plan.Content)){Info("文件已与备份一致。");return;}
                if(n==0)box.Children.Add(Txt("仅编码或换行存在差异。"));
                if(!Dialog("还原前确认",box,"备份当前文件并还原"))return;
                store.Commit([plan]);ReadProfile(true);Info("还原成功。");
            });
            restore.IsEnabled=f.CanWrite;
            Add(Card(Pair(Stack(Txt(Display(f),14,"Ink",true),Txt(snapshot.Date.ToString("yyyy-MM-dd  HH:mm:ss"),12,"Muted")),restore),"Card",12,7));
        }
        if(history.Length==0)Hint("还没有备份。首次保存前将自动创建，也可手动备份。");
    }

    string PresetDir=>Directory.CreateDirectory(Path.Combine(root,"Presets")).FullName;
    static Dictionary<string,string> LoadPreset(string path)
    {
        if(new FileInfo(path).Length>200_000)throw new InvalidDataException("预设太大。");
        return JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(path))??throw new InvalidDataException("无效预设。");
    }
    void StagePreset(Dictionary<string,string> preset,string title)
    {
        var map=new Dictionary<string,string>();
        int skipped=0;
        foreach(var (id,value) in preset)
        {
            bool safe=value!=null && value.Length<=40 && (id.StartsWith("bind:") ?
                Catalog.SafeKey(id[5..]) && Catalog.Actions.ContainsKey(value):
                Catalog.Fields.TryGetValue(id,out var meta) && meta.Valid(value) &&
                (value.All(c=>"0123456789+-.eE".Contains(c))||value is "true" or "false"));
            if(!safe || Target(id)?.Supports(id)!=true){skipped++;continue;}

            map[id]=value!;
        }
        foreach(var pair in VideoOptions.Pairs)
        {
            if(!pair.Any(map.ContainsKey))continue;
            string? Candidate(string key)=>map.GetValueOrDefault(key)??Value(key);
            if(pair.All(k=>Candidate(k)!=null) &&
               (pair!=VideoOptions.DisplayKeys || VideoOptions.DisplayIndex(Candidate(pair[0]),Candidate(pair[1]))>=0) &&
               (pair!=VideoOptions.SampleKeys || VideoOptions.SampleIndex(Candidate(pair[0]),Candidate(pair[1]))>=0))continue;
            foreach(var key in pair)if(map.Remove(key))skipped++;
        }
        CompareImport(title,map,skipped==0?[]:[$"跳过 {skipped} 项不支持的设置。"]);
    }

    void Presets()
    {
        ImportTools();
        Hint("保存当前来源中支持的设置与草稿。跳过显卡、设备编号、复杂绑键和未知命令。");
        var name=new TextBox{Text="我的配置 "+DateTime.Now.ToString("MMdd-HHmm"),MaxLength=48};
        Add(Card(Pair(name,Btn("新建预设",()=>{
            string title=name.Text.Trim();
            if(title.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || title.Length==0 || title.EndsWith('.'))throw new ArgumentException("请输入有效的预设名。");
            var path=Path.Combine(PresetDir,title+".json");
            var map=Active.SelectMany(f=>f.Effective.Values).Where(f=>f.Editable).Select(f=>f.Id)
                .Concat(draft.Keys).Distinct().Where(id=>!id.StartsWith("bind:")||Catalog.Actions.ContainsKey(Value(id)??"")).ToDictionary(id=>id,id=>Value(id));
            if(map.Count==0){Info("当前来源没有可保存的项目。");return;}
            if(File.Exists(path)&&!Ask("同名预设已存在，确定替换吗？"))return;
            File.WriteAllText(path+".tmp",JsonSerializer.Serialize(map,new JsonSerializerOptions{WriteIndented=true}));
            File.Move(path+".tmp",path,true);Render();
        },true))));
        Add(Pair(Txt("本地预设",16,"Ink",true),Btn("导入 JSON 到草稿",()=>{
            var dialog=new OpenFileDialog{Filter="CFG Manager 预设|*.json"};
            if(dialog.ShowDialog(this)==true)StagePreset(LoadPreset(dialog.FileName),"导入预设");
        })));
        Add(Line());
        foreach(var path in Directory.GetFiles(PresetDir,"*.json").OrderByDescending(File.GetLastWriteTime))
        {
            var title=Path.GetFileNameWithoutExtension(path);
            var buttons=Row(Btn("应用",()=>StagePreset(LoadPreset(path),title)),Txt("  "),Btn("导出",()=>{
                var picker=new SaveFileDialog{FileName=title+".json",Filter="预设|*.json",DefaultExt=".json"};
                if(picker.ShowDialog(this)==true)
                {
                    if(!picker.FileName.EndsWith(".json",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("只支持导出 JSON。");
                    if(Path.GetFullPath(picker.FileName)==path)return;
                    File.Copy(path,picker.FileName,true);
                }
            }),Txt("  "),Btn("移除",()=>{
                if(!Ask("确定移除预设「"+title+"」吗？文件将移到本地归档。"))return;
                File.Move(path,path+"."+Guid.NewGuid().ToString("N")+".archived");Render();
            }));
            Add(Card(Pair(Txt(title),buttons)));
        }
    }
}
