using System.Windows;
using System.Windows.Controls;
using CFGManager.Core;

namespace CFGManager.Desktop;
public partial class MainWindow
{
    void ImportTools()
    {
        var input=new Wpf.Ui.Controls.TextBox{AcceptsReturn=true,Height=96,TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Tag="paste-cfg",
            PlaceholderText="粘贴 CS 准星码、多行 CFG 或以分号分隔的命令。启动项将单独提示。"};
        var parse=Btn("解析并对比",()=>{
            var plan=ImportPlan.Parse(input.Text);
            CompareImport("粘贴导入 CFG",plan.Values,plan.Notices,plan);
        },true);
        Add(Card(Stack(Pair(Txt("粘贴导入 CFG",16,"Ink",true),parse),Txt("",6),input)));
        var people=Stack(Txt("热门选手   ·   ProSettings.net",16,"Ink",true,5),
            Txt("2026-12-19 核对 · 鼠标、准星与持枪。DPI 仅供参考，选手设置可能随比赛或版本调整。",12,"Muted",false,10));
        foreach(var p in PlayerPreset.Top)
        {
            var item=Pair(Stack(Txt(p.Name,14,"Ink",true),Txt($"{p.Dpi} DPI    ×    {p.Values["sensitivity"]}    ·    来源更新 {p.Updated}",12,"Muted")),
                Btn("对比设置",()=>CompareImport(p.Name+" · ProSettings.net",p.Values,
                    [p.Link+"   "+p.Updated+"  ·  "+p.Dpi+" DPI，仅供参考"])));
            item.ToolTip=p.Link;item.Margin=new(0,6,0,6);people.Children.Add(item);
        }
        Add(Card(people));
    }

    void CompareImport(string title,Dictionary<string,string> map,List<string> notices,ImportPlan? plan=null)
    {
        var body=Stack(Txt(title,18,"Ink",true,6),Txt("当前值（含草稿） → 导入值。勾选后加入草稿，仍需预览并保存。",13,"Muted",false,8));
        if(plan?.ClearAll==true)
        {
            body.Children.Add(Card(Txt("警告 · unbindall 会清空键位。下方将其拆为逐键解绑，默认全不选。只处理当前配置已记录的键，不写入全局清空命令。",14,"Warn",true),"WarnBg"));
            var keys=Active.SelectMany(f=>f.Effective.Keys).Concat(draft.Keys);
            foreach(string key in plan.ClearCandidates(keys).ToArray())
                if(Value(key)!=Bindings.Clear)map[key]=Bindings.Clear;
        }
        if(notices.Count>0)body.Children.Add(Card(Txt(string.Join("\n",notices.Distinct().Take(25))+
            (notices.Count>25?"\n更多提示已折叠。":""),12,"Warn"),"WarnBg"));
        if(map.Count==0)body.Children.Add(Txt("没有可导入的设置。",14,"Muted"));
        if(map.Count>650)throw new FormatException("项目过多，请分段导入。");
        var selected=new Dictionary<string,CheckBox>();
        string Kind(string id)=>id.StartsWith("bind:")?map[id]==Bindings.Clear?"解绑 · 谨慎操作":"键位":id.StartsWith("viewmodel_")?"持枪":Catalog.Fields[id].Category;
        foreach(var category in map.GroupBy(p=>Kind(p.Key)))
        {
            var group=Stack();
            var boxes=new List<CheckBox>();
            void Pick(bool value){foreach(var box in boxes)if(box.IsEnabled)box.IsChecked=value;}
            group.Children.Add(Pair(Txt(category.Key,15,"Ink",true),
                Row(Btn("全选",()=>Pick(true)),Txt("  "),Btn("取消",()=>Pick(false)))));
            foreach(var (id,value) in category)
            {
                var old=Value(id);
                bool bind=id.StartsWith("bind:");
                string Show(string? val)=>val==null?Missing:val==Bindings.Clear?"解绑":val;
                bool same=old==null?value==Bindings.Clear:Bindings.Equal(id,old,value);
                bool supported=Supports(id);
                var state=same?"一致":old==null?"未设置":"将覆盖";
                if(!supported)state+=" · 当前来源不可写";
                var check=new CheckBox{IsChecked=false,IsEnabled=supported&&!same,VerticalAlignment=VerticalAlignment.Center,Tag=id};
                selected[id]=check;boxes.Add(check);
                string label=bind?"按键 "+id[5..]:Catalog.Fields[id].Title+"  ·  "+id;
                var detail=Stack(Txt(label,13,"Ink",true),Txt(Show(old)+"   →   "+Show(value),13,same?"Muted":"Mint"));
                if(bind && Bindings.Warning(value) is {Length:>0} warning)detail.Children.Add(Txt(warning,12,"Warn"));
                var line=new DockPanel{Margin=new(0,9,0,0)};
                DockPanel.SetDock(check,Dock.Left);line.Children.Add(check);
                var content=Pair(detail,Txt(state,12,same||!supported?"Muted":"Warn"));
                content.MouseLeftButtonUp+=(_,_)=>{if(check.IsEnabled)check.IsChecked=check.IsChecked!=true;};
                line.Children.Add(content);group.Children.Add(line);
            }
            body.Children.Add(Card(group));
        }
        if(!Dialog("按项导入",body,map.Count>0?"加入草稿":"关闭"))return;
        var changes=selected.Where(p=>p.Value.IsChecked==true).ToDictionary(p=>p.Key,p=>map[p.Key]);
        if(changes.Count==0)return;
        foreach(var pair in VideoOptions.Pairs.Where(p=>p.Any(changes.ContainsKey)))
        {
            string? A(string id)=>changes.GetValueOrDefault(id)??Value(id);
            if(pair.Any(id=>A(id)==null)||(pair==VideoOptions.DisplayKeys && VideoOptions.DisplayIndex(A(pair[0]),A(pair[1]))<0)||
               (pair==VideoOptions.SampleKeys && VideoOptions.SampleIndex(A(pair[0]),A(pair[1]))<0))
                throw new InvalidOperationException("组合字段不完整，请同时选择匹配的画面参数。");
        }
        foreach(var (id,value) in changes)
        {
            if(value==Bindings.Clear && Original(id)==null)draft.Remove(id);
            else Edit(id,value);
        }
        UpdateStatus();
    }
}
