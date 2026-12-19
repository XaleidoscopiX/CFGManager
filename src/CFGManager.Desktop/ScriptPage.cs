using CFGManager.Core;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CFGManager.Desktop;

public partial class MainWindow
{
    ScriptText? script;
    bool textMode;
    int scriptStart;
    ConfigFile? ScriptFile=>Active is [var file] && file.Original.Format==ConfigFormat.Commands?file:null;
    bool IsScript(ConfigFile file)=>prefs.ScriptViews.GetValueOrDefault(file.Path) switch
    {
        1=>true,2=>false,_=>Practice.Detect(file)
    };
    bool ScriptMode=>ScriptFile is {} file && IsScript(file);
    bool ScriptDirty=>script!=null && ScriptFile is {} file && script.ToString()!=file.Original.Source;
    void SwitchView(int view)
    {
        if(!ConfirmLeave())return;
        prefs.ScriptViews[Current!.Key]=view;prefs.Save(root);
        page="概览";ReadProfile();
    }

    static TextBox CodeArea(string text,bool locked,double height)=>new(){
        Text=text,FontFamily=new FontFamily("Consolas, Microsoft YaHei UI"),FontSize=14,Padding=new(10),
        IsReadOnly=locked,AcceptsReturn=true,AcceptsTab=true,Height=height,
        HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto
    };

    void ScriptPage()
    {
        var file=ScriptFile!;
        if(draft.Count!=0){Hint("个人设置已有草稿，请先保存或撤销，再编辑脚本。",true);return;}
        var model=script??=new ScriptText(file.Original.Source);
        var insert=Btn("＋ 练习指令",()=>{
            var body=Stack(Txt("只追加勾选的指令。适用于本地练习或有管理权限的服务器，部分指令需 sv_cheats 1。不会自动执行。",13,"Warn"));
            List<(CheckBox Box,string Value)> options=[];
            foreach(var group in Practice.Commands.GroupBy(x=>x.Group))
            {
                body.Children.Add(Line());body.Children.Add(Txt(group.Key,15,"Mint",true,5));
                foreach(var cmd in group)
                {
                    var check=new CheckBox{Content=Txt(cmd.Title+"    ·    "+cmd.Example,13),Margin=new(0,3,0,3)};
                    options.Add((check,cmd.Example));body.Children.Add(check);
                }
            }
            if(!Dialog("选择练习指令",body,"追加到末尾"))return;
            model.Append(options.Where(x=>x.Box.IsChecked==true).Select(x=>x.Value));
            textMode=false;scriptStart=Math.Max(0,(model.Lines.Count-1)/40*40);
            Render();Scroll.ScrollToEnd();
        },true);
        insert.IsEnabled=file.CanWrite;
        var controls=Row(Btn(textMode?"逐行编辑":"文本编辑",()=>{textMode=!textMode;Render();}),
            Txt("  "),insert,Txt("  "),Btn("个人设置视图",()=>SwitchView(2)));
        Add(Card(Pair(Stack(Txt(file.Name,14,"Ink",true),Txt($"{file.Original.EncodingKind}  ·  {model.Lines.Count} 行  ·  仅编辑，不执行",12,"Muted")),controls),"Card",12));
        if(!file.CanWrite)Hint("只读或语法异常，无法写入。"+Protection(file),true);
        if(file.Protected)Hint("启动或备份脚本已保护，保存时需要单独勾选。",true);
        var refs=Stack();
        void References()
        {
            refs.Children.Clear();
            foreach(var note in Practice.References(model.ToString(),file.Path,game).Take(20))
                refs.Children.Add(Txt(note,12,note.Contains("已找到")?"Muted":"Warn",false,6));
        }
        References();Add(refs);
        if(textMode)
        {
            var area=CodeArea(model.ToString(),!file.CanWrite,Math.Max(230,ActualHeight-360));
            area.Tag="script-text";
            area.TextChanged+=(_,_)=>{
                model.EditText(area.Text);
                UpdateStatus();
            };
            area.LostKeyboardFocus+=(_,_)=>References();
            Add(area);
            Add(Txt("保留原文件编码和换行。切回逐行编辑可检查引用，Ctrl + S 打开预览。",12,"Muted"));
            return;
        }

        int count=model.Lines.Count;
        scriptStart=Math.Clamp(scriptStart,0,(count-1)/40*40);
        if(count>40)
        {
            var prev=Btn("上一页",()=>{scriptStart-=40;Render();});prev.IsEnabled=scriptStart>0;
            var next=Btn("下一页",()=>{scriptStart+=40;Render();});next.IsEnabled=scriptStart+40<count;
            Add(Pair(Txt($"第 {scriptStart+1} – {Math.Min(scriptStart+40,count)} 行",13,"Muted"),Row(prev,Txt("  "),next)));
        }
        var rows=Stack();
        for(int index=scriptStart;index<Math.Min(count,scriptStart+40);index++)
        {
            int i=index;
            string line=model.Lines[i];
            bool disabled=line.TrimStart().StartsWith("//");
            var (title,number)=ScriptText.Describe(line);
            var code=Txt(line.Trim(),13,disabled?"Muted":"Ink");
            code.FontFamily=new FontFamily("Consolas, Microsoft YaHei UI");
            code.ToolTip=line;code.MaxHeight=65;
            Button ActionButton(string text,string help,Action action,bool enabled=true)
            {
                var b=Btn(text,()=>{action();Render(true);});
                b.ToolTip=help;b.Padding=new(8,4,8,4);b.Margin=new(3,0,0,0);
                b.IsEnabled=file.CanWrite&&enabled;return b;
            }
            var actions=Row();
            if(number is {} token)
            {
                var value=new TextBox{Text=token.Text,Width=66,IsReadOnly=!file.CanWrite,ToolTip="输入数值后按回车或移开焦点"};
                void Apply()
                {
                    if(!file.CanWrite || script!=model)return;
                    if(value.Text==ScriptText.Describe(model.Lines[i]).Number?.Text){UpdateStatus();return;}
                    try{model.Number(i,value.Text.Trim());code.Text=model.Lines[i].Trim();UpdateStatus();}
                    catch(ArgumentException ex){value.Text=ScriptText.Describe(model.Lines[i]).Number?.Text??"";UpdateStatus();Info(ex.Message);}
                }
                value.TextChanged+=(_,_)=>{if(value.IsKeyboardFocused)SaveButton.IsEnabled=true;};
                value.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Apply();e.Handled=true;}};
                value.LostKeyboardFocus+=(_,_)=>Apply();
                actions.Children.Add(value);
            }
            actions.Children.Add(ActionButton(title=="注释"?"去注释":disabled?"启用":"注释","切换整行 //",()=>{
                if(title!="注释" || Ask("这一行可能是说明文字。确定要移除 // 使它成为指令吗？"))model.Toggle(i);
            },line.Trim().Length>0));
            actions.Children.Add(ActionButton("↑","上移",()=>{model.Move(i,-1);if(i==scriptStart)scriptStart-=40;},i>0));
            actions.Children.Add(ActionButton("↓","下移",()=>{model.Move(i,1);if(i==scriptStart+39)scriptStart+=40;},i+1<count));
            actions.Children.Add(ActionButton("副本","在下方复制一行",()=>model.Duplicate(i)));
            var copy=Btn("复制",()=>{Clipboard.SetText(model.Lines[i]);Status.Text="已复制第 "+(i+1)+" 行";});
            copy.Padding=new(7,4,7,4);copy.Margin=new(3,0,0,0);copy.IsEnabled=line.Length>0;
            actions.Children.Add(copy);
            Append(rows,Pair(Stack(Txt($"{i+1:00}   {title}",12,disabled?"Muted":"Mint",true,3),code),actions));
        }
        Add(Card(rows));
    }

    void ReviewScript()
    {
        var f=ScriptFile!;
        if(!f.CanWrite || draft.Count!=0)throw new InvalidOperationException("脚本受保护或已有其他草稿。");
        var source=script!.ToString();
        var bytes=f.Original.ScriptBytes(source);
        var check=new CheckBox{Content=Txt(Display(f),14,"Ink",true),IsChecked=!f.Protected};
        var body=Stack(check,Txt(f.Path,12,"Muted"),Line(),
            Txt("− 原文 / + 草稿 · 展示首尾变化之间的完整区段。先退出游戏和平台，保存前自动备份。",13,"Muted",false,8));
        if(f.Protected)body.Children.Add(Txt("启动或备份脚本，请确认需要同步后手动勾选。",13,"Warn"));
        if(ConfigDocument.Parse(bytes,ConfigFormat.Commands).Diagnostics.Any(d=>d.Code==Issue.UnbindAll))
            body.Children.Add(Txt("脚本中有 unbindall，执行时将清空键位。",13,"Warn"));
        if(string.IsNullOrWhiteSpace(source))body.Children.Add(Txt("注意：将清空文件内容。",14,"Warn",true));
        foreach(var note in Practice.References(source,f.Path,game).Take(20))body.Children.Add(Txt(note,12,"Warn"));
        body.Children.Add(CodeArea(script.Diff(f.Original.Source),true,Math.Min(340,ActualHeight-320)));
        if(!Dialog("预览脚本更改",body,"备份并写入")||check.IsChecked!=true)return;
        store.Commit([new WritePlan(f,bytes)]);
        ReadProfile(true);
        Info("已备份并保存脚本，未执行任何命令。");
    }
}
