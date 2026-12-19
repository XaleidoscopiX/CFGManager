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
        Hint("选择键帽后可搜索动作或编辑指令。按 Enter 加入草稿，保存前可复核原文。");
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
                bool bound=val is not (null or "" or Bindings.Clear);
                var keycap=Btn("",()=>{selectedKey=k;Render(true);});
                keycap.Margin=new(2,0,2,0);keycap.Padding=new(1);keycap.Height=44;
                keycap.Background=B(k==selectedKey?"Solid":bound?"Tint":"Input");
                var label=k switch{"ESCAPE"=>"Esc","BACKSPACE"=>"←","CAPSLOCK"=>"Caps","LEFTARROW"=>"←",
                    "UPARROW"=>"↑","DOWNARROW"=>"↓","RIGHTARROW"=>"→","MWHEELUP"=>"滚轮上","MWHEELDOWN"=>"滚轮下",_=>k};
                var glyph=Txt(label,12,k==selectedKey?"Base":bound?"Mint":"Muted",true);
                glyph.TextAlignment=TextAlignment.Center;
                var act=Txt(val==null?"":Bindings.Describe(val,Target(id)?.Original),10,k==selectedKey?"Base":"Ink");
                act.TextAlignment=TextAlignment.Center;act.TextWrapping=TextWrapping.NoWrap;act.TextTrimming=TextTrimming.CharacterEllipsis;
                if(k==selectedKey)glyph.Foreground=act.Foreground=Paint("#0D2822");
                keycap.Content=Stack(glyph,act);keycap.ToolTip=k+"   "+(val==null?Missing:Bindings.Describe(val,Target(id)?.Original)+"\n"+val);
                Grid.SetColumn(keycap,i);grid.Children.Add(keycap);
            }
            keyboard.Children.Add(grid);
        }
        Add(Card(keyboard,"Card",10));
        var extras=Enumerable.Range(0,10).Select(i=>"KP_"+i).Concat(["INS","DEL","HOME","END","PGUP","PGDN","PAUSE","NUMLOCK","KP_ENTER","KP_PLUS","KP_MINUS","KP_MULTIPLY","KP_DIVIDE","KP_DEL"]);
        var allKeys=rows.SelectMany(r=>r).Concat(extras).Concat(draft.Keys.Where(k=>k.StartsWith("bind:")).Select(k=>k[5..])).Concat(Active.SelectMany(f=>f.Items).Where(f=>f.Binding).Select(f=>f.Id[5..])).Distinct().ToArray();
        var key="bind:"+selectedKey;
        string? action=Value(key);
        var file=Target(key);
        bool allowed=file?.CanStage(key)==true;
        var actions=Catalog.Actions.Keys.ToArray();
        var command=new Wpf.Ui.Controls.TextBox{Text=action==Bindings.Clear?"":action??"",MaxLength=4096,
            Tag="bind-input",IsReadOnly=!allowed,PlaceholderText="输入动作，例如 buy vest; buy flashbang"};
        var tip=Txt("",12,"Warn");
        void UpdateTip()
        {
            var text=command.Text.Trim();
            string warning=Bindings.Warning(text);
            tip.Text=!allowed?"当前文件只读或不支持此键。":text==""?(action==Bindings.Clear?"已解绑":"请输入动作，或点击解绑"):
                Bindings.Describe(text,file?.Original)+(warning.Length>0?"   ·   "+warning:"");
            tip.Foreground=B(warning.Length>0?"Warn":"Muted");
        }
        command.TextChanged+=(_,_)=>UpdateTip();
        UpdateTip();
        void Stage(string value)
        {
            if(!Bindings.Valid(value))throw new ArgumentException("请输入一行指令，清空绑定请使用「解绑」。");
            if(value==Bindings.Clear && Original(key)==null)draft.Remove(key);
            else Edit(key,value);
            Render(true);
        }
        command.KeyDown+=(_,e)=>{if(e.Key==Key.Enter && allowed){e.Handled=true;Run(()=>Stage(command.Text.Trim()));}};
        var picker=new ChoiceButton(actions.Select(a=>Catalog.Actions[a]+"    "+a).ToArray(),-1,
            i=>{command.Text=actions[i];command.Focus();},160,"搜索预设动作"){IsEnabled=allowed,Tag="bind-picker"};
        var clear=Btn("解绑",()=>Stage(Bindings.Clear));
        clear.IsEnabled=allowed&&action!=null&&action!=Bindings.Clear;
        var apply=Btn("加入草稿",()=>Stage(command.Text.Trim()),true);
        apply.IsEnabled=allowed;
        var options=Row(Choice(allKeys,Array.IndexOf(allKeys,selectedKey),i=>{selectedKey=allKeys[i];Render(true);},132),
            Txt("   →   ",14,"Muted"),picker,Txt("   "),clear,Txt("   "),Reset(key));
        Add(Card(Stack(options,Line(),Pair(command,apply),Txt("",5),tip)));
        if(action!=null && action!=Bindings.Clear)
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
                var b=Btn(f.Raw+" · "+Brief(Bindings.Describe(Value(f.Id)!,Target(f.Id)?.Original)),()=>{selectedKey=f.Id[5..];Render(true);});
                b.ToolTip=Value(f.Id);b.Margin=new(0,0,7,7);wrap.Children.Add(b);
            }
            Add(wrap);
        }
    }


    int Dimension(string key,int fallback)=>Catalog.Number(Value(key)??work.Files.Where(f=>f.Origin==Origin.Official)
        .Select(f=>f.Effective.GetValueOrDefault(key)?.Value).FirstOrDefault(s=>s!=null)) is decimal n && n>=240 && n<=16384?(int)n:fallback;
    int backdrop;
    Border Preview(int height)
    {
        bool full=height>150;
        var desktop=Resolution(full?screenChoice:0,MonitorSize());
        var gameRes=Resolution(full?gameChoice:0,GameSize());
        int w=gameRes.W,h=gameRes.H;
        bool fill=full && stretch;
        var scene=new Grid{Height=height,ClipToBounds=true};
        string[] sky=["#233F53","#C8D8E1","#1B2025"], ground=["#131F2D","#958578","#1B2025"];
        var colors=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(sky[backdrop]),(Color)ColorConverter.ConvertFromString(ground[backdrop]),90);
        var host=new Border{CornerRadius=new(9),Background=colors,Child=scene};
        for(int i=-8;i<=8;i++)
        {
            scene.Children.Add(new Border{Height=1,Margin=new(0,i*48,0,0),Background=Brushes.White,Opacity=.055,VerticalAlignment=VerticalAlignment.Center});
            scene.Children.Add(new Border{Width=1,Margin=new(i*48,0,0,0),Background=Brushes.White,Opacity=.055,HorizontalAlignment=HorizontalAlignment.Center});
        }
        if(!draft.Keys.Any(k=>k.StartsWith("cl_crosshair")) && !Active.Any(f=>f.Items.Any(x=>x.Id.StartsWith("cl_crosshair"))))
        { var msg=Txt("此来源没有准星参数",13,"Muted");msg.HorizontalAlignment=HorizontalAlignment.Center;scene.Children.Add(msg);return host; }
        var defaults=CrosshairCode.Defaults();
        double V(string name,double fallback=0)
        {
            var id="cl_crosshair"+name;
            return Math.Clamp((double)(Catalog.Number(Value(id)??defaults.GetValueOrDefault(id))??(decimal)fallback),-4000,65535);
        }
        bool Legacy(string now,string before)=>Value("cl_crosshair"+now)==null && Value("cl_crosshair"+before)!=null;
        bool ol=Legacy("_length","size"),ot=Legacy("_thickness","thickness"),og=Legacy("_gap","gap");
        bool old=ol||ot||og;
        var layout=CrosshairScale.Compute(desktop.W,desktop.H,w,h,fill,V("_screen_height"),
            V(ol?"size":"_length"),V(ot?"thickness":"_thickness"),V(og?"gap":"_gap"),ol,ot,og);
        var dpi=VisualTreeHelper.GetDpi(this);
        var transform=layout.Transform(dpi.DpiScaleX,dpi.DpiScaleY,full?previewZoom:2);
        double length=layout.Length,width=layout.Thickness,gap=layout.Gap;
        int style=(int)V("style");
        byte C(string field)=>(byte)Math.Clamp(V(field,field=="alpha"?255:0),0,255);
        var ink=new SolidColorBrush(Color.FromArgb(C(Legacy("color_a","alpha")?"alpha":"color_a"),C("color_r"),C("color_g"),C("color_b")));
        if(old && Value("cl_crosshaircolor")!=null && "rgba".All(c=>Value("cl_crosshaircolor_"+c)==null))
        {
            var preset=(int)V("color");
            var legacy=preset switch{0=>Colors.Red,1=>Colors.Lime,2=>Colors.Yellow,3=>Colors.Blue,4=>Colors.Cyan,_=>ink.Color};
            legacy.A=V("usealpha",1)==0?(byte)255:ink.Color.A;ink.Color=legacy;
        }
        var edge=new SolidColorBrush(Color.FromArgb(C("outline_a"),C("outline_r"),C("outline_g"),C("outline_b")));
        var canvas=new Canvas{Width=0,Height=0,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        canvas.UseLayoutRounding=true;
        canvas.RenderTransform=new ScaleTransform(transform.X,transform.Y);
        if(full && !fill)
        {
            // Bars illustrate viewport area, not a downscaled crosshair.
            var picture=new Grid{HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,
                Width=74,Height=74d*desktop.H/desktop.W,Background=Brushes.Black,Margin=new(9),ToolTip="屏幕内的游戏画面占比"};
            picture.Children.Add(new Border{Background=Paint("#607990"),Width=picture.Width*w*layout.X/desktop.W,
                Height=picture.Height*h*layout.Y/desktop.H});
            scene.Children.Add(picture);
        }
        scene.Children.Add(canvas);
        void Bar(double x,double y,double a,double b,bool ring=false)
        {
            if(a<=0||b<=0)return;
            void Box(double left,double top,double w,double h,Brush brush,bool outline)
            {
                var horizontal=CrosshairScale.Snap(left,w,transform.X*dpi.DpiScaleX);
                var vertical=CrosshairScale.Snap(top,h,transform.Y*dpi.DpiScaleY);
                var rect=new Rectangle{Width=horizontal.Size,Height=vertical.Size,Fill=brush,UseLayoutRounding=false};
                RenderOptions.SetEdgeMode(rect,EdgeMode.Aliased);
                Canvas.SetLeft(rect,horizontal.Start);Canvas.SetTop(rect,vertical.Start);
                if(outline)canvas.Children.Insert(0,rect);else canvas.Children.Add(rect);
            }
            if(ring)
            {
                var circle=new Ellipse{Width=a,Height=b,Stroke=ink,StrokeThickness=Math.Min(width,Math.Min(a,b)/2),UseLayoutRounding=false};
                Canvas.SetLeft(circle,x);Canvas.SetTop(circle,y);canvas.Children.Add(circle);
                return;
            }
            if(V("_drawoutline")>0)
            {
                double border=V("_drawoutline")==2?0.5:1;
                Box(x-border,y-border,a+2*border,b+2*border,edge,true);
            }
            Box(x,y,a,b,ink,false);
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
        if(V("dot")>0||style==6){var dot=width;Bar(-dot/2,-dot/2,dot,dot);}
        int gcd=Gcd(w,h);
        string note=old?"旧版估算":defaults.Keys.Any(k=>Value(k)==null)?"含参考值":"静态";
        string mode=fill?"拉伸":"黑边";
        string line=full?$"显示器 {desktop.W}×{desktop.H}{(desktop.Fallback?"（参考）":"")} · 游戏 {w}×{h} ({w/gcd}:{h/gcd}){(gameRes.Fallback?"（参考）":"")} · {mode} · 横 {layout.X:0.##}× / 纵 {layout.Y:0.##}× · {note}":
            $"{w} × {h} · {note} · 放大 2×";
        var label=Txt(line,11);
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
        PreviewControls(Draw);
        var code=new Wpf.Ui.Controls.TextBox{PlaceholderText="在此粘贴 CS2 准星分享码",VerticalContentAlignment=VerticalAlignment.Center};
        var commands=Row(Btn("导入草稿",()=>{
            var map=CrosshairCode.Decode(code.Text);
            StagePreset(map,"导入准星");
        }),Txt("  "),Btn("复制分享码",()=>{
            var map=Catalog.Fields.Keys.Where(k=>Value(k)!=null).ToDictionary(k=>k,k=>Value(k)!);
            if(!map.ContainsKey("cl_crosshair_length")){Info("没有新版长度参数，无法可靠生成新版分享码。");return;}
            if(CrosshairCode.Defaults().Keys.Any(k=>!map.ContainsKey(k)) && !Ask("有未设置的准星项。要用软件参考值补齐分享码吗？原文件不会改变。"))return;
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
        if(rgb.All(k=>Target(k)?.CanStage(k)==true))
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
