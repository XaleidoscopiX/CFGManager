using System.Text.RegularExpressions;

namespace CFGManager.Core;

public static class Bindings
{
    public const string Clear="<unbound>";
    public static bool Valid(string value)=>value.Length is >0 and <=4096 && !string.IsNullOrWhiteSpace(value)
        && !value.Any(c=>char.IsControl(c)&&c!='\t');
    public static string Escape(string s)=>s.Replace("\\","\\\\").Replace("\"","\\\"");
    public static string Decode(string s)=>Regex.Replace(s,@"\\([\\""])","$1");
    public static bool Equal(string key,string a,string b)=>key.StartsWith("bind:")?a==b:Catalog.Same(a,b);

    internal static void Extend(Dictionary<string,string> actions)
    {
        const string pairs="""
cancelselect 取消菜单
escape 返回菜单
teammenu 选择队伍
show_loadout_toggle 显示装备
+cl_show_team_equipment 队友装备
+spray_menu 涂鸦
+quickinv 快速轮盘
+quickgrenaderadial 投掷轮盘
+quickbuyradial 购买轮盘
+quickgearradial 装备轮盘
switchhandsleft 左手持枪
switchhandsright 右手持枪
clutch_mode_toggle 残局静音
+turnleft 向左转
+turnright 向右转
+lookup 向上看
+lookdown 向下看
+strafe 平移
slot0 槽位0
slot11 槽位11
slot13 槽位13
invnextselect 选下一件
invprevselect 选上一件
autobuy 自动购买
rebuy 重新购买
sellbackall 退购全部
radio 无线电
radio1 指令电台
radio2 常规电台
radio3 汇报电台
+radialradio 通讯轮盘1
+radialradio2 通讯轮盘2
+radialradio3 通讯轮盘3
vote option1 投票选项1
vote option2 投票选项2
callvote 发起投票
jpeg 截图
save quick 快速保存
load quick 快速读取
cs_quit_prompt 退出确认
screenshot 截图
showconsole 打开控制台
noclip 穿墙(练习)
bot_place 放置机器人(练习)
bot_add 添加机器人(练习)
sv_rethrow_last_grenade 重投道具(练习)
toggle spec_show_xray 0 1 观战透视
spec_next 下一玩家
spec_prev 上一玩家
spec_mode 观战视角
spec_lock_to_current_player 锁定观战
spec_pos 观战位置
demoui 回放面板
demo_pause 暂停回放
demo_resume 继续回放
demo_togglepause 暂停切换
demo_step_tick 回放步进
demo_timescale 0.5 半速回放
demo_timescale 1 正常回放
demo_timescale 2 倍速回放
demo_marktick 标记帧
demo_info 回放信息
stop 停止录制
toggle cl_radar_scale 0.4 1 雷达缩放
toggle voice_modenable 0 1 语音开关
toggle cl_draw_only_deathnotices 0 1 界面切换
""";
        foreach(string line in pairs.ReplaceLineEndings("\n").Split('\n'))
        {
            int i=line.LastIndexOf(' ');
            actions[line[..i]]=line[(i+1)..];
        }
        foreach(string item in "vest vesthelm defuser taser hegrenade flashbang smokegrenade decoy molotov incgrenade p250 deagle tec9 fiveseven cz75a elite ak47 m4a1 m4a1_silencer awp ssg08 galilar famas aug sg556 mac10 mp9 mp7 mp5sd p90 ump45 nova xm1014 negev".Split(' '))
            actions["buy "+item]="购买"+(item switch{
                "vest"=>"护甲","vesthelm"=>"全甲","defuser"=>"拆弹器","taser"=>"电击枪",
                "hegrenade"=>"手雷","flashbang"=>"闪光","smokegrenade"=>"烟雾","decoy"=>"诱饵",
                "molotov"=>"燃烧瓶","incgrenade"=>"燃烧弹",_=>item.ToUpperInvariant()});
    }

    public static string Describe(string value,ConfigDocument? doc=null)
    {
        if(value==Clear || value=="")return "未绑定";
        if(Catalog.Actions.TryGetValue(value,out var label))return label;
        var entries=Parser.Read(value,ConfigFormat.Commands,[]);
        string One(Entry e)
        {
            var name=e.Name.Text;
            var arg=e.Arguments.FirstOrDefault().Text??"";
            if(doc?.Format==ConfigFormat.Commands && doc.Entries.Any(x=>x.Name.Text.Equals("alias",StringComparison.OrdinalIgnoreCase)
                && x.Arguments.Count>0 && x.Arguments[0].Text.Equals(name,StringComparison.OrdinalIgnoreCase)))return "别名 "+name;
            if(Catalog.Actions.TryGetValue(name+" "+arg,out var exact))return exact;
            if(Catalog.Actions.TryGetValue(name,out var simple))return simple;
            if(Catalog.Fields.TryGetValue(name,out var field))return field.Title;
            return name.ToLowerInvariant() switch{
                "toggle" or "incrementvar"=>"切换 "+(Catalog.Fields.GetValueOrDefault(arg)?.Title??arg),
                "buy"=>"购买 "+arg,"buyammo1"=>"主弹药(旧)","buyammo2"=>"副弹药(旧)",
                "say"=>"聊天 "+arg,"say_team"=>"队聊 "+arg,"playdemo"=>"播放录像","record"=>"录制",
                "demo_gototick" or "demo_goto"=>"跳转 "+arg,"demo_timescale"=>"倍速 "+arg,
                "spec_player"=>"观战 "+arg,"spec_goto"=>"观战定位","vote"=>"投票 "+arg,
                "playerchatwheel" or "playerradio"=>"无线电 "+arg,"exec"=>"脚本 "+arg,
                "disconnect"=>"断开连接","retry"=>"重新连接","kill"=>"自杀","echo"=>"输出 "+arg,"quit"=>"退出游戏","noclip"=>"穿墙(练习)",
                "rightleft" or "!forwardback" or "forwardback" or "yaw" or "pitch"=>"摇杆轴 "+name,
                _=>name+(arg.Length==0?"":" "+arg)
            };
        }
        if(entries.Count==0)return value;
        return string.Join(" + ",entries.Take(3).Select(One))+(entries.Count>3?" …":"");
    }

    public static string Warning(string value)
    {
        List<Diagnostic> issues=[];
        var parts=Parser.Read(value,ConfigFormat.Commands,issues);
        Compatibility.Inspect(parts,ConfigFormat.Commands,issues);
        var tips=issues.Select(x=>x.Message).Distinct().ToList();
        if(parts.Any(x=>x.Name.Text.ToLowerInvariant() is "buyammo1" or "buyammo2" or "use"))
            tips.Add("旧式购买或切枪命令可能失效。");
        if(parts.Count(x=>x.Name.Text.TrimStart('+','-').ToLowerInvariant() is "jump" or "duck" or "attack" or "attack2" or "forward" or "back" or "left" or "right" or "sprint" or "use" or "reload")>1)
            tips.Add("多个移动或射击动作可能被游戏忽略。");
        if(parts.Any(x=>x.Name.Text.ToLowerInvariant() is "exec" or "quit" or "disconnect" or "bind" or "unbind"))
            tips.Add("按下此键可能执行脚本、更改键位或退出。");
        if(parts.Any(x=>x.Name.Text.ToLowerInvariant() is "toggle" or "incrementvar" && x.Arguments.Count>0 && Compatibility.IsProtected(x.Arguments[0].Text)))
            tips.Add("切换目标含旧版或待核实指令。");
        return string.Join(" ",tips.Take(3));
    }
}
