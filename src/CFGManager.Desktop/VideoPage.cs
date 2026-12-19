using CFGManager.Core;
using System.Windows;
using System.Windows.Controls;
using static CFGManager.Core.VideoOptions;

namespace CFGManager.Desktop;

public partial class MainWindow
{
    void SetPair(string[] keys,string a,string b)
    {
        if(!keys.All(Supports)||Target(keys[0])!=Target(keys[1])||
            !Catalog.Fields[keys[0]].Valid(a)||!Catalog.Fields[keys[1]].Valid(b))
            throw new InvalidOperationException("需要在同一份可编辑的视频配置中设置这两个字段。");
        Edit(keys[0],a);Edit(keys[1],b);
        Render(true);
    }
    void VideoControls()
    {
        string? A(string[] pair)=>Value(pair[0]);
        string? Bv(string[] pair)=>Value(pair[1]);
        int display=DisplayIndex(A(DisplayKeys),Bv(DisplayKeys));
        int samples=SampleIndex(A(SampleKeys),Bv(SampleKeys));
        bool missing(string[] pair)=>A(pair)==null||Bv(pair)==null;
        string unknown(string[] pair)=>missing(pair)?Missing+" · 字段不完整":"特殊组合 · 保留原值";
        bool available(string[] pair)=>pair.All(Supports)&&Target(pair[0])==Target(pair[1]);
        var group=Stack();
        void Item(string title,string[] keys,string note,FrameworkElement input)
        {
            var info=Stack(Txt(title,14,keys.Any(draft.ContainsKey)?"Mint":"Ink",true,3),Txt(note,12,"Muted"));
            string detail=string.Join("\n",keys.Select(k=>$"{k}   {Value(k)??Missing}"));
            info.ToolTip=detail;
            input.ToolTip=detail;
            input.IsEnabled=available(keys);
            Append(group,Pair(info,Row(input,Txt("  "),Reset(keys))));
        }
        FrameworkElement Select(string[] keys,string[] names,int index,Action<int> action)
        {
            var box=Choice(names,index,i=>Run(()=>action(i)),214);
            box.Tag=keys[0];
            if(index>=0)return box;
            var layer=new Grid{Width=214};
            layer.Children.Add(box);
            var label=Txt(unknown(keys),12,"Muted");
            label.Margin=new(12,0,28,0);label.IsHitTestVisible=false;
            layer.Children.Add(label);
            return layer;
        }
        var mode=Select(DisplayKeys,DisplayLabels,display,i=>{
            var (a,b)=DisplayValues(i,Original(DisplayKeys[0]),Original(DisplayKeys[1]));
            SetPair(DisplayKeys,a,b);
        });
        Item("显示模式",DisplayKeys,display<0?"未确定实际模式，选择后才会写入。":
            display==0?"全屏下可调整游戏刷新率。":"窗口模式下刷新率通常跟随桌面。",mode);

        var modes=demo?new (int W,int H,int Hz)[]{(1920,1080,144),(1920,1080,60),(1280,960,144),(1280,960,60)}:
            available(SizeKeys)||available(RateKeys)?DisplayModes().Distinct().OrderByDescending(m=>m.W)
                .ThenByDescending(m=>m.H).ThenByDescending(m=>m.Hz).ToArray():[];
        var sizes=modes.Select(m=>(m.W,m.H)).Distinct().ToArray();
        decimal? width=Catalog.Number(A(SizeKeys)),height=Catalog.Number(Bv(SizeKeys));
        static string SizeText(int w,int h)
        {
            int a=w,b=h;
            while(b>0)(a,b)=(b,a%b);
            return $"{w} × {h}    {w/a}:{h/a}";
        }
        string sizeLabel=width is >=640 and <=16384 && height is >=480 and <=8640 ?
            SizeText((int)width,(int)height):unknown(SizeKeys);
        var size=Choice([sizeLabel,..sizes.Where(s=>s.W!=width||s.H!=height).Select(s=>SizeText(s.W,s.H))],0,i=>Run(()=>{
            if(i==0)return;
            var s=sizes.Where(s=>s.W!=width||s.H!=height).ElementAt(i-1);
            SetPair(SizeKeys,s.W.ToString(),s.H.ToString());
        }),214);
        Item("分辨率",SizeKeys,"可选主显示器支持的分辨率，保留文件里的自定义值。",size);
        var numerator=Catalog.Number(A(RateKeys));var denominator=Catalog.Number(Bv(RateKeys));
        decimal? hz=numerator is >=0 and <=1000000 && denominator is >=1?numerator/denominator:null;
        string rateLabel=hz==null?unknown(RateKeys):hz==0?"自动":$"{hz:0.###} Hz";
        var rates=modes.Where(m=>m.W==width&&m.H==height).Select(m=>m.Hz).Distinct().Where(v=>v!=hz).ToArray();
        var rate=Choice([rateLabel,..rates.Select(f=>f+" Hz")],0,i=>Run(()=>{
            if(i>0)SetPair(RateKeys,rates[i-1].ToString(),"1");
        }),214);
        Item("刷新率",RateKeys,display>0?"当前显示文件记录值，实际由桌面决定。":
            rates.Length==0?"没有其他已检测到的刷新率。":"根据所选分辨率列出可用刷新率。",rate);
        if(display>0)rate.IsEnabled=false;
        var aa=Select(SampleKeys,SampleLabels,samples,i=>{
            var (a,b)=SampleValues(i);SetPair(SampleKeys,a,b);
        });
        Item("抗锯齿模式",SampleKeys,"CMAA2 较轻量，MSAA 采样越高，显卡负担越大。",aa);
        Add(Card(group));
        if(draft.Keys.Any(SizeKeys.Contains)&&hz>0&&!modes.Any(m=>m.W==width&&m.H==height&&Math.Abs(m.Hz-hz.Value)<1))
            Hint("该分辨率不支持原刷新率，请选择匹配的刷新率。",true);
    }
}
