using CFGManager.Core;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace CFGManager.Desktop;

public partial class MainWindow
{
    void Keys()
    {
        Hint("点选键帽，再选择动作。浅绿色表示已绑定，复杂命令和旧指令保留原样。");
        string[][] rows=[
          ["ESCAPE","F1","F2","F3","F4","F5","F6","F7","F8","F9","F10","F11","F12"],
          ["\u0060","1","2","3","4","5","6","7","8","9","0","-","=","BACKSPACE"],
          ["TAB","Q","W","E","R","T","Y","U","I","O","P","[","]","\\"],
          ["CAPSLOCK","A","S","D","F","G","H","J","K","L",";","'","ENTER"],
          ["SHIFT","Z","X","C","V","B","N","M",",",".","/","RSHIFT"],
          ["CTRL","ALT","SPACE","RALT","RCTRL","LEFTARROW","UPARROW","DOWNARROW","RIGHTARROW"],
          ["MOUSE1","MOUSE2","MOUSE3","MOUSE4","MOUSE5","MWHEELUP","MWHEELDOWN"]
        ];
        var keyboard=Stack();
        foreach(var keys in rows)
        {
            var grid=new Grid{Margin=new(0,2,0,2)};
            for(int i=0;i<keys.Length;i++)
            {
                var k=keys[i];
                double width=k=="SPACE"?5.4:k.Length>2?1.4:1;
                grid.ColumnDefinitions.Add(new(){Width=new(width,GridUnitType.Star)});
                var id="bind:"+k;
                var val=Value(id);
                var keycap=Btn("",()=>{selectedKey=k;Render(true);});
                keycap.Margin=new(2,0,2,0);keycap.Padding=new(1);keycap.Height=44;
                keycap.Background=B(k==selectedKey?"Solid":val!=null?"Tint":"Input");
                var label=k switch{"ESCAPE"=>"Esc","BACKSPACE"=>"←","CAPSLOCK"=>"Caps","LEFTARROW"=>"←",
                    "UPARROW"=>"↑","DOWNARROW"=>"↓","RIGHTARROW"=>"→","MWHEELUP"=>"滚轮上","MWHEELDOWN"=>"滚轮下",_=>k};
                var glyph=Txt(label,12,k==selectedKey?"Base":val!=null?"Mint":"Muted",true);
                glyph.TextAlignment=TextAlignment.Center;
                var act=Txt(val==null?"":Catalog.Actions.GetValueOrDefault(val,"自定义"),10,k==selectedKey?"Base":"Ink");
                act.TextAlignment=TextAlignment.Center;act.TextWrapping=TextWrapping.NoWrap;act.TextTrimming=TextTrimming.CharacterEllipsis;
                if(k==selectedKey)glyph.Foreground=act.Foreground=Paint("#0D2822");
                keycap.Content=Stack(glyph,act);keycap.ToolTip=k+"   "+(val==null?"未记录":Brief(val));
                Grid.SetColumn(keycap,i);grid.Children.Add(keycap);
            }
            keyboard.Children.Add(grid);
        }
        Add(Card(keyboard,"Card",10));
        var allKeys=rows.SelectMany(r=>r).Concat(Active.SelectMany(f=>f.Items).Where(f=>f.Binding).Select(f=>f.Id[5..])).Distinct().ToArray();
        var key="bind:"+selectedKey;
        string? action=Value(key);
        var actions=Catalog.Actions.Keys.ToArray();
        var picker=Choice(actions.Select(a=>Catalog.Actions[a]+"    "+a).ToArray(),Array.FindIndex(actions,a=>a.Equals(action,StringComparison.OrdinalIgnoreCase)),
            i=>Run(()=>{Edit(key,actions[i]);Render(true);}),225);
        picker.IsEnabled=Target(key)?.Supports(key)==true;
        var options=Row(Choice(allKeys,Array.IndexOf(allKeys,selectedKey),i=>{selectedKey=allKeys[i];Render(true);},135),
            Txt("     →     ",14,"Muted"),picker);
        if(draft.ContainsKey(key)){options.Children.Add(Txt("    "));options.Children.Add(Btn("复原",()=>{draft.Remove(key);Render(true);}));}
        var desc=picker.IsEnabled? "当前动作    "+(action??"未记录，可选择动作新增"):
            "此项为自定义命令、受保护的绑定，或当前来源无法新增。";
        Add(Card(Stack(options,Line(),Txt(desc,13,"Muted"))));
        if(action!=null)
        {
            var other=allKeys.Where(k=>k!=selectedKey && Value("bind:"+k)==action);
            if(other.Any())Hint("相同动作还绑定到 "+string.Join("、",other)+"。同一动作可绑定多个键。",true);
        }
        var more=Active.SelectMany(f=>f.Effective.Values).Where(f=>f.Binding && !rows.SelectMany(r=>r).Contains(f.Id[5..])).ToList();
        if(more.Count>0)
        {
            Heading("其他按键");
            var wrap=new WrapPanel();
            foreach(var f in more)
            {
                var b=Btn(f.Raw+" · "+Friendly(Value(f.Id)!),()=>{selectedKey=f.Id[5..];Render();});
                b.Margin=new(0,0,7,7);wrap.Children.Add(b);
            }
            Add(wrap);
        }
    }

    void Parameters(string category,Action? update=null)
    {
        var list=Catalog.Fields.Where(p=>p.Value.Category==category && Value(p.Key)!=null).ToList();
        if(list.Count==0){Hint("当前来源没有可识别的此类参数。请切换到游戏本体或其他配置。");return;}
        if(category=="画面")
        {
            var n=Catalog.Number(Value("setting.refreshrate_numerator"));
            var d=Catalog.Number(Value("setting.refreshrate_denominator"));
            if(n!=null&&d>0)Hint($"当前刷新率  {n/d:0.##} Hz    ·    保存全屏设置前将检查显示器支持的模式。");
            if(!demo && new[]{"setting.defaultres","setting.defaultresheight","setting.refreshrate_numerator","setting.refreshrate_denominator"}
                .All(k=>Target(k)?.Supports(k)==true))
            {
                var modes=DisplayModes().Distinct().OrderByDescending(m=>m.W).ThenByDescending(m=>m.H)
                    .ThenByDescending(m=>m.Hz).ToArray();
                if(modes.Length>0)
                {
                    var options=Choice(["选择分辨率与刷新率",..modes.Select(m=>$"{m.W} × {m.H}    {m.Hz} Hz")],0,i=>Run(()=>{
                        if(i==0)return;
                        var m=modes[i-1];
                        Edit("setting.defaultres",m.W.ToString());Edit("setting.defaultresheight",m.H.ToString());
                        Edit("setting.refreshrate_numerator",m.Hz.ToString());Edit("setting.refreshrate_denominator","1");
                        Render();
                    }),230);
                    Add(Card(Pair(Txt("主显示器支持的模式",14,"Ink",true),options)));
                }
            }
        }
        var panel=Stack();
        foreach(var (id,meta) in list)
        {
            string val=Value(id)!;
            var file=Target(id)!;
            bool enabled=file.Supports(id);
            var caption=Txt(meta.Title,14,"Ink",true,3);
            var raw=Txt(file.Effective.GetValueOrDefault(id)?.Raw??id,11,"Muted");
            raw.FontFamily=new FontFamily("Consolas");
            var info=Stack(caption,raw,Txt(meta.Tip,12,"Muted"));
            info.ToolTip=Display(file);
            var controls=Row();
            var reset=Btn("↶",()=>{draft.Remove(id);Render(true);});
            reset.Padding=new(5);reset.Width=32;reset.Margin=new(9,0,0,0);
            reset.ToolTip="恢复原始值";reset.IsEnabled=draft.ContainsKey(id);
            void Set(string text)
            {
                Edit(id,text);reset.IsEnabled=draft.ContainsKey(id);caption.Foreground=B(reset.IsEnabled?"Mint":"Ink");
                update?.Invoke();
            }
            caption.Foreground=B(reset.IsEnabled?"Mint":"Ink");
            string[]? choices=meta.Choices;
            if(choices!=null||id=="setting.msaa_samples")
            {
                var nums=choices==null?new[]{0,2,4,8}:Enumerable.Range(0,choices.Length).ToArray();
                var labels=choices??["关闭","2× MSAA","4× MSAA","8× MSAA"];
                var box=Choice(labels,Array.FindIndex(nums,x=>x==Catalog.Number(val)),i=>
                    Set(val is "true" or "false" ? (i==0?"false":"true"):nums[i].ToString()),155);
                controls.Children.Add(box);
            }
            else
            {
                bool adjusting=false;
                var input=new TextBox{Width=112,Text=val,ToolTip=$"{meta.Min} – {meta.Max}",VerticalContentAlignment=VerticalAlignment.Center};
                input.TextChanged+=(_,_)=>{if(input.IsKeyboardFocused)SaveButton.IsEnabled=true;};
                var limits=id switch{"sensitivity"=>(0.01,6d),"cl_crosshair_length"=>(0d,40d),
                    "cl_crosshair_gap"=>(-20d,40d),_=>( (double)meta.Min,(double)meta.Max )};
                var slider=new Slider{Width=126,Minimum=limits.Item1,Maximum=limits.Item2,
                    TickFrequency=(double)meta.Step,IsSnapToTickEnabled=true,Value=(double)(Catalog.Number(val)??0),
                    VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,12,0)};
                slider.ValueChanged+=(_,_)=>{
                    if(adjusting)return;
                    string text=Math.Round(slider.Value,5).ToString("0.#####",CultureInfo.InvariantCulture);
                    input.Text=text;Set(text);
                };
                void Finish()
                {
                    string text=input.Text.Trim();
                    if(text==Value(id)){UpdateStatus();return;}
                    if(!meta.Valid(text) || text.Length>32 || text.Any(c=>!"0123456789eE+-.".Contains(c)))
                    {
                        input.Text=Value(id);UpdateStatus();
                        Status.Text=$"{meta.Title}  请输入 {meta.Min} 到 {meta.Max} 之间的有效数值。";
                        Status.Foreground=B("Warn");return;
                    }
                    adjusting=true;slider.Value=(double)Catalog.Number(text)!;adjusting=false;
                    Set(text);
                }
                input.LostKeyboardFocus+=(_,_)=>Finish();
                input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Finish();e.Handled=true;}};
                if(id=="cl_crosshair_gap" || (meta.Max<=1000 && meta.Max>=1 && meta.Min>=-10 && !id.StartsWith("setting.default")))
                    controls.Children.Add(slider);
                controls.Children.Add(input);
            }
            controls.IsEnabled=enabled;controls.Children.Add(reset);
            if(panel.Children.Count>0)panel.Children.Add(Line());
            panel.Children.Add(Pair(info,controls));
        }
        Add(Card(panel));
    }

    int Dimension(string key,int fallback)=>Catalog.Number(Value(key)??work.Files.Where(f=>f.Origin==Origin.Official)
        .Select(f=>f.Effective.GetValueOrDefault(key)?.Value).FirstOrDefault(s=>s!=null)) is decimal n && n>=240 && n<=16384?(int)n:fallback;
    int backdrop;
    Border Preview(int height)
    {
        int w=Dimension("setting.defaultres",1920), h=Dimension("setting.defaultresheight",1080);
        var scene=new Grid{Height=height,ClipToBounds=true};
        string[] sky=["#233F53","#C8D8E1","#1B2025"], ground=["#131F2D","#958578","#1B2025"];
        var colors=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(sky[backdrop]),(Color)ColorConverter.ConvertFromString(ground[backdrop]),90);
        var host=new Border{CornerRadius=new(9),Background=colors,Child=scene};
        for(int i=-8;i<=8;i++)
        {
            scene.Children.Add(new Border{Height=1,Margin=new(0,i*48,0,0),Background=Brushes.White,Opacity=.055,VerticalAlignment=VerticalAlignment.Center});
            scene.Children.Add(new Border{Width=1,Margin=new(i*48,0,0,0),Background=Brushes.White,Opacity=.055,HorizontalAlignment=HorizontalAlignment.Center});
        }
        if(!Active.Any(f=>f.Items.Any(x=>x.Id.StartsWith("cl_crosshair"))))
        { var msg=Txt("此来源没有准星参数",13,"Muted");msg.HorizontalAlignment=HorizontalAlignment.Center;scene.Children.Add(msg);return host; }
        var defaults=CrosshairCode.Defaults(h);
        double V(string name,double fallback=0)
        {
            var id="cl_crosshair"+name;
            return Math.Clamp((double)(Catalog.Number(Value(id)??defaults.GetValueOrDefault(id))??(decimal)fallback),-4000,65535);
        }
        bool old=Value("cl_crosshair_length")==null && Value("cl_crosshairsize")!=null;
        double scale=(height>150?3:2)*h/Math.Max(240,V("_screen_height"));
        double length=Math.Clamp((old?V("size")*2:V("_length"))*scale,0,200);
        double width=Math.Clamp((old?V("thickness")*2:V("_thickness"))*scale,0,64);
        double gap=Math.Clamp((old?V("gap")+3:V("_gap")/2)*scale,-140,140);
        int style=(int)V("style");
        byte C(string field)=>(byte)Math.Clamp(V(field,field=="alpha"?255:0),0,255);
        var ink=new SolidColorBrush(Color.FromArgb(C(old?"alpha":"color_a"),C("color_r"),C("color_g"),C("color_b")));
        var edge=new SolidColorBrush(Color.FromArgb(C("outline_a"),C("outline_r"),C("outline_g"),C("outline_b")));
        var canvas=new Canvas{Width=0,Height=0,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        scene.Children.Add(canvas);
        void Bar(double x,double y,double a,double b,bool ring=false)
        {
            if(a<=0||b<=0)return;
            Shape shape=ring?new Ellipse():new Rectangle();
            shape.Width=a;shape.Height=b;
            if(ring){shape.Stroke=ink;shape.StrokeThickness=Math.Min(width,a/2);}
            else{shape.Fill=ink;if(V("_drawoutline")>0){shape.Stroke=edge;shape.StrokeThickness=1;}}
            Canvas.SetLeft(shape,x);Canvas.SetTop(shape,y);canvas.Children.Add(shape);
        }
        double radius=Math.Max(2,length+gap);
        if(style is 1 or 3)Bar(-radius,-radius,radius*2,radius*2,true);
        else if(style is 7 or 8 or 9)
        {
            double arm=style==8?radius:length;
            foreach(double x in new[]{-radius,radius-arm})
            foreach(double y in new[]{-radius,radius-width})Bar(x,y,arm,width);
            foreach(double y in new[]{-radius,radius-arm})
            foreach(double x in new[]{-radius,radius-width})Bar(x,y,width,arm);
        }
        else if(style!=6)
        {
            Bar(-gap-length,-width/2,length,width);Bar(gap,-width/2,length,width);
            if(V("_t")==0)Bar(-width/2,-gap-length,width,length);
            Bar(-width/2,gap,width,length);
        }
        if(V("dot")>0||style==6){var dot=Math.Max(2,width);Bar(-dot/2,-dot/2,dot,dot);}
        int gcd=Gcd(w,h);
        var label=Txt($"{w} × {h}   ·   {w/gcd}:{h/gcd}   ·   "+(old?"旧版示意":"静态示意"),11);
        label.HorizontalAlignment=HorizontalAlignment.Center;label.VerticalAlignment=VerticalAlignment.Bottom;
        label.Foreground=Brushes.White;label.Margin=new(0,0,0,9);scene.Children.Add(label);
        return host;
        static int Gcd(int a,int b)=>b==0?a:Gcd(b,a%b);
    }
    void Crosshair()
    {
        var slot=new Border{Child=Preview(174),Margin=new(0,0,0,10)};
        void Draw()=>slot.Child=Preview(174);
        Pinned.Children.Add(slot);
        var code=new Wpf.Ui.Controls.TextBox{PlaceholderText="在此粘贴 CS2 准星分享码",VerticalContentAlignment=VerticalAlignment.Center};
        var commands=Row(Btn("导入草稿",()=>{
            var map=CrosshairCode.Decode(code.Text);
            StagePreset(map,"导入准星");
        }),Txt("  "),Btn("复制分享码",()=>{
            var map=Catalog.Fields.Keys.Where(k=>Value(k)!=null).ToDictionary(k=>k,k=>Value(k)!);
            if(!map.ContainsKey("cl_crosshair_length")){Info("没有新版长度参数，无法可靠生成新版分享码。");return;}
            code.Text=CrosshairCode.Encode(map,Dimension("setting.defaultresheight",1080));Clipboard.SetText(code.Text);
            Status.Text="分享码已复制。缺失字段使用默认值。";
        }),Txt("  "),Btn("换背景",()=>{backdrop=(backdrop+1)%3;Draw();}));
        Add(Pair(code,commands));
        if(Active.Any(f=>f.Items.Any(x=>x.Id is "cl_crosshairsize" or "cl_crosshairgap" or "cl_crosshairthickness")))
        {
            Heading("旧版字段 · 按原文保留");
            Hint(string.Join("     ",Active.SelectMany(f=>f.Items).Where(x=>x.Id is "cl_crosshairsize" or "cl_crosshairgap" or "cl_crosshairthickness")
                .Select(x=>x.Raw+"  "+x.Value))+"。旧版单位不同，不自动转换。",true);
        }
        string[] rgb=["cl_crosshaircolor_r","cl_crosshaircolor_g","cl_crosshaircolor_b"];
        if(rgb.All(k=>Target(k)?.Supports(k)==true))
        {
            Heading("常用颜色");
            var chips=new WrapPanel();
            foreach(string hex in new[]{"#00FF00","#00FFFF","#FFFFFF","#FFFF00","#FF5263","#A27BFF","#FF8B33","#1BA0FF"})
            {
                var b=Btn("",()=>{
                    for(int i=0;i<3;i++)Edit(rgb[i],Convert.ToByte(hex.Substring(1+i*2,2),16).ToString());
                    Render(true);
                });
                b.Background=Paint(hex);b.ToolTip=hex;b.Width=52;b.MinHeight=25;b.Margin=new(0,0,8,0);
                chips.Children.Add(b);
            }
            Add(chips);
        }
        Heading("形状与颜色");
        Parameters("准星",Draw);
    }
}
