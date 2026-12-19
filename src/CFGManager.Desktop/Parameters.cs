using CFGManager.Core;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CFGManager.Desktop;

public partial class MainWindow
{
    const string Missing="该项目未设置";
    static string DecimalText(decimal n)=>n.ToString("0.############################",CultureInfo.InvariantCulture);
    static bool Volume(string id)=>id=="volume"||id.EndsWith("_volume")||id=="snd_voipvolume";
    string LabelValue(string id,string value)
    {
        var meta=Catalog.Fields[id];
        if(Catalog.Number(value) is not decimal number || !meta.Valid(value))return value;
        if(meta.Choices is {} choices && number>=0 && number<choices.Length)return choices[(int)number];
        return Volume(id)?DecimalText(number*100)+"%":value;
    }
    Button Reset(params string[] keys)
    {
        var reset=Btn("↶",()=>{foreach(var key in keys)draft.Remove(key);Render(true);});
        reset.Padding=new(4);reset.Width=30;reset.ToolTip="撤销此项修改";
        reset.IsEnabled=keys.Any(draft.ContainsKey);
        return reset;
    }
    bool Supports(string id)=>Target(id)?.CanStage(id)==true;
    static void Append(StackPanel group,UIElement row)
    {
        if(group.Children.Count>0)group.Children.Add(Line());
        group.Children.Add(row);
    }
    void Configure(string id)
    {
        var p=Catalog.Fields[id];
        var input=new Wpf.Ui.Controls.TextBox{PlaceholderText="输入数值",Text=Value(id)??""};
        var dropdown=Choice(p.Choices??[],-1,_=>{},190);
        var body=Stack(Txt(p.Title+"   ·   "+id,16,"Ink",true,10),
            Txt(p.Tip,13,p.Advanced?"Warn":"Muted",false,12));
        if(p.Reference!=null)body.Children.Add(Txt("游戏参考默认值  "+p.Reference,13,"Muted",false,8));
        if(p.Choices!=null)body.Children.Add(dropdown);
        else
        {
            body.Children.Add(Txt($"允许范围 {p.Min} – {p.Max}"+(Volume(id)?"（0 到 1，0.5 表示 50%）":""),13,"Muted",false,8));
            body.Children.Add(input);
        }
        if(!Dialog("设置此项",body,"加入草稿"))return;
        string text=p.Choices==null?input.Text.Trim():dropdown.SelectedIndex.ToString();
        if(!p.Valid(text)||text.Length>32||text.Any(c=>!"0123456789eE+-.".Contains(c)))throw new ArgumentException("请输入范围内的数值或选择一个选项。");
        Edit(id,text);Render(true);
    }
    UIElement Scalar(string id,Action? update)
    {
        var meta=Catalog.Fields[id];var value=Value(id);
        bool editable=Supports(id);
        var file=Target(id);
        var caption=Txt(meta.Title,14,draft.ContainsKey(id)?"Mint":"Ink",true,3);
        var raw=Txt(file?.Effective.GetValueOrDefault(id)?.Raw??id,11,"Muted");
        raw.FontFamily=new FontFamily("Consolas");
        var info=Stack(caption,raw,Txt(meta.Tip,12,meta.Advanced?"Warn":"Muted"));
        info.ToolTip=file!=null?Display(file):"当前来源不支持新增该参数";
        if(value==null)
        {
            if(meta.Reference!=null)info.Children.Add(Txt("游戏参考默认值  "+meta.Reference,12,"Muted"));
            var set=Btn("设置此项",()=>Configure(id));set.IsEnabled=editable;
            return Pair(info,Row(Txt(Missing,12,"Muted"),Txt("   "),set));
        }
        if(!meta.Valid(value))
        {
            info.Children.Add(Txt("当前文件值超出参考范围，原样保留。",12,"Warn"));
            var change=Btn("调整",()=>Configure(id));change.IsEnabled=editable;
            return Pair(info,Row(Txt(Brief(value),13,"Warn"),Txt("   "),change));
        }
        var controls=Row();
        var reset=Reset(id);reset.Margin=new(8,0,0,0);
        void Set(string text)
        {
            Edit(id,text);reset.IsEnabled=draft.ContainsKey(id);caption.Foreground=B(reset.IsEnabled?"Mint":"Ink");
            update?.Invoke();
        }
        if(meta.Choices is {} choices)
        {
            var box=Choice(choices,(int)Catalog.Number(value)!,i=>Run(()=>{
                Set(value is "true" or "false" ? (i==0?"false":"true"):i.ToString());
                if(id is "cl_crosshair_drawoutline" or "cl_crosshairstyle")Render(true);
            }),155);
            controls.Children.Add(box);
        }
        else
        {
            bool adjusting=false;var factor=Volume(id)?100m:1m;
            var input=new TextBox{Width=92,MaxLength=32,ToolTip=$"{meta.Min*factor} – {meta.Max*factor}",
                Text=Volume(id)?DecimalText(Catalog.Number(value)!.Value*factor):value,VerticalContentAlignment=VerticalAlignment.Center};
            var limits=id switch{"cl_crosshair_length"=>(0d,40d),"cl_crosshair_gap"=>(-20d,40d),
                _=>((double)meta.Min,(double)meta.Max)};
            var slider=new Slider{Width=113,Minimum=limits.Item1,Maximum=limits.Item2,
                TickFrequency=(double)meta.Step,IsSnapToTickEnabled=true,Value=(double)Catalog.Number(value)!,
                VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,10,0)};
            string shown=input.Text;
            input.TextChanged+=(_,_)=>{if(input.IsKeyboardFocused)SaveButton.IsEnabled=true;};
            slider.ValueChanged+=(_,_)=>{
                if(adjusting)return;
                var number=(decimal)Math.Round(slider.Value,5);
                input.Text=shown=DecimalText(number*factor);Set(DecimalText(number));
            };
            void Finish()
            {
                var s=input.Text.Trim();
                if(s==shown){UpdateStatus();return;}
                if(s.Length>32 || s.Any(c=>!"0123456789eE+-.".Contains(c))||Catalog.Number(s) is not decimal n
                    || n<meta.Min*factor || n>meta.Max*factor || !meta.Valid(DecimalText(n/factor)))
                {
                    input.Text=shown;UpdateStatus();
                    Status.Text=$"{meta.Title}  请输入 {meta.Min*factor} 到 {meta.Max*factor} 之间的有效数值。";
                    Status.Foreground=B("Warn");return;
                }
                adjusting=true;slider.Value=(double)(n/factor);adjusting=false;
                shown=s;Set(factor==1?s:DecimalText(n/factor));
            }
            input.LostKeyboardFocus+=(_,_)=>Finish();
            input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Finish();e.Handled=true;}};
            if(id=="cl_crosshair_gap" || (meta.Max<=1000 && meta.Max>=1 && meta.Min>=-10))controls.Children.Add(slider);
            controls.Children.Add(input);
            if(Volume(id))controls.Children.Add(Txt(" %",13,"Muted"));
        }
        controls.IsEnabled=editable;controls.Children.Add(reset);
        return Pair(info,controls);
    }

    readonly HashSet<string> expanded=[];
    Expander Fold(string key,string name,UIElement contents)
    {
        var section=new Expander{Header=Txt(name,14,"Warn",true),Content=contents,
            HorizontalContentAlignment=HorizontalAlignment.Stretch,IsExpanded=expanded.Contains(key),Margin=new(0,2,0,12)};
        section.Expanded+=(_,_)=>expanded.Add(key);section.Collapsed+=(_,_)=>expanded.Remove(key);
        return section;
    }

    void Parameters(string category,Action? update=null)
    {
        if(category=="画面")VideoControls();
        if(category=="准星")
        {
            ColorControl(false);
            if(Catalog.Number(Value("cl_crosshair_drawoutline"))>0)ColorControl(true);
            else Add(Fold("outline","描边颜色 · 仅启用描边时生效",ColorPanel(true)));
        }
        var normal=Stack();var advanced=Stack();
        if(category=="其他")
        {
            Heading("持枪位置");
            var offset=Stack();
            foreach(var axis in "xyz")Append(offset,Scalar("viewmodel_offset_"+axis,update));
            Add(Card(offset));
            Heading("视角与界面");
        }
        foreach(var (id,p) in Catalog.Fields.Where(x=>x.Value.Category==category))
        {
            if(VideoOptions.Pairs.Any(pair=>pair.Contains(id)) || id.StartsWith("cl_crosshaircolor_")||
                id.StartsWith("cl_crosshairoutline_")||id.StartsWith("viewmodel_offset_"))continue;
            Append(p.Advanced?advanced:normal,Scalar(id,update));
        }
        if(normal.Children.Count!=0)Add(Card(normal));
        if(advanced.Children.Count>0)
        {
            string note=category=="准星"?"参考高度和动态扩散通常交给游戏管理。":"一般不建议改动，修改前请保留原始值。";
            var body=Stack(Txt(note,13,"Warn",false,12),advanced);
            Add(Fold(category,"高级 / 谨慎修改    ·    "+advanced.Children.OfType<DockPanel>().Count()+" 项",Card(body)));
        }
    }

    void ColorControl(bool edge)=>Add(ColorPanel(edge));
    Border ColorPanel(bool edge)
    {
        var prefix=edge?"cl_crosshairoutline_":"cl_crosshaircolor_";
        string[] rgb="rgb".Select(c=>prefix+c).ToArray();
        var swatch=new Border{Width=40,Height=30,CornerRadius=new(6),Tag=prefix+"swatch",BorderBrush=B("Line"),BorderThickness=new(1)};
        var resetColor=Reset(rgb);
        var header=Txt("",12,"Muted");
        var body=Stack(Pair(Stack(Txt(edge?"描边颜色":"准星颜色",14,"Ink",true),header),Row(swatch,Txt("  "),resetColor)));
        var field=new Wpf.Ui.Controls.TextBox{Width=120,PlaceholderText="#RRGGBB",Tag=prefix+"hex",IsEnabled=rgb.All(Supports)};
        var inputs=new TextBox[3];
        var sliders=new Slider[3];
        bool syncing=false;
        string Hex()=>rgb.All(k=>byte.TryParse(Value(k),out _))?
            "#"+string.Concat(rgb.Select(k=>byte.Parse(Value(k)!).ToString("X2"))):"";
        void Sync(bool redraw=true)
        {
            syncing=true;
            try
            {
                for(int i=0;i<3;i++)
                {
                    bool present=byte.TryParse(Value(rgb[i]),out var value);
                    string text=present?value.ToString():"";
                    if(inputs[i].Text!=text)inputs[i].Text=text;
                    sliders[i].Value=value;
                }
                var hex=Hex();
                if(field.Text!=hex)field.Text=hex;
                swatch.Background=hex.Length>0?Paint(hex):B("Input");
                swatch.ToolTip=hex.Length>0?hex:Missing;
                resetColor.IsEnabled=rgb.Any(draft.ContainsKey);
                header.Text=hex.Length>0?"RGB    ·    0 – 255":Missing+" · 颜色分量不完整";
                if(redraw && Pinned.Children.OfType<Border>().FirstOrDefault() is {} host)host.Child=Preview(174);
            }
            finally{syncing=false;}
        }
        string[] channels=["R  红","G  绿","B  蓝"];
        string[] accents=["#ED6262","#22B876","#509AF5"];
        for(int j=0;j<3;j++)
        {
            int i=j;
            string key=rgb[i];
            var slider=sliders[i]=new Slider{Tag=key,Maximum=255,SmallChange=1,LargeChange=10,TickFrequency=1,
                IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,IsEnabled=Supports(key),Foreground=Paint(accents[i]),
                Margin=new(18,0,10,0),VerticalAlignment=VerticalAlignment.Center};
            var number=inputs[i]=new Wpf.Ui.Controls.TextBox{Tag=key+"-input",Width=80,PlaceholderText="未设置",
                IsEnabled=Supports(key),HorizontalContentAlignment=HorizontalAlignment.Center,ToolTip="0 到 255 的整数"};
            slider.ValueChanged+=(_,_)=>{
                if(syncing)return;
                Edit(key,((int)slider.Value).ToString());Sync();
            };
            void Commit()
            {
                if(syncing)return;
                if(number.Text=="" && Value(key)==null){UpdateStatus();return;}
                if(byte.TryParse(number.Text.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out byte value))
                {Edit(key,value.ToString());Sync();}
                else
                {
                    Sync(false);UpdateStatus();Status.Text="颜色分量必须是 0 到 255 的整数，已恢复上次的值。";Status.Foreground=B("Warn");
                }
            }
            number.TextChanged+=(_,_)=>{if(!syncing && number.IsKeyboardFocused)SaveButton.IsEnabled=true;};
            number.LostKeyboardFocus+=(_,_)=>Commit();
            number.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;Commit();number.SelectAll();}};
            var label=Stack(Txt(channels[i],13,"Ink",true),Txt(key,11,"Muted"));
            label.Width=160;
            var row=new DockPanel{Margin=new(0,7,0,0)};
            DockPanel.SetDock(number,Dock.Right);row.Children.Add(number);row.Children.Add(label);row.Children.Add(slider);
            body.Children.Add(row);
        }
        void ApplyHex()
        {
            if(syncing)return;
            var input=field.Text.Trim();
            if(input.StartsWith('#'))input=input[1..];
            if(input.Length!=6||!input.All(char.IsAsciiHexDigit))
            {
                Sync(false);UpdateStatus();Status.Text="请使用六位十六进制色码，例如 #55EEAA。";Status.Foreground=B("Warn");return;
            }
            for(int i=0;i<3;i++)Edit(rgb[i],Convert.ToByte(input.Substring(i*2,2),16).ToString());
            Sync();
        }
        field.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;ApplyHex();}};
        field.TextChanged+=(_,_)=>{if(!syncing && field.IsKeyboardFocused)SaveButton.IsEnabled=true;};
        field.LostKeyboardFocus+=(_,_)=>{if(field.Text!=Hex())ApplyHex();};
        var use=Btn("应用色码",ApplyHex);use.IsEnabled=field.IsEnabled;
        body.Children.Add(new Expander{Header="十六进制色码",Margin=new(0,8,0,0),Content=Row(field,Txt("  "),use)});
        Sync(false);
        string alpha=prefix+"a";
        var opacity=Value(alpha);
        if(byte.TryParse(opacity,out var n))
        {
            var slider=new Slider{Width=152,Maximum=255,TickFrequency=1,IsSnapToTickEnabled=true,Value=n};
            var amount=Txt($"{n*100/255d:0}%",13,"Ink",true);amount.Width=46;
            var reset=Reset(alpha);slider.IsEnabled=Supports(alpha);
            slider.ValueChanged+=(_,_)=>{
                Edit(alpha,((int)slider.Value).ToString());
                amount.Text=$"{slider.Value*100/255:0}%";reset.IsEnabled=draft.ContainsKey(alpha);
                if(Pinned.Children.OfType<Border>().FirstOrDefault() is {} host)host.Child=Preview(174);
            };
            Append(body,Pair(Stack(Txt("不透明度"),Txt(alpha,11,"Muted")),Row(slider,Txt("   "),amount,reset)));
        }
        else Append(body,Scalar(alpha,()=>Render(true)));
        return Card(body);
    }
}
