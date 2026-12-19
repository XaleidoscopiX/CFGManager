using CFGManager.Core;
using System.IO;

namespace CFGManager.Desktop;

internal static class Demo
{
    public static void Generate(string root)
    {
        var folder=Path.Combine(root,"Steam","userdata","42");
        var game=Path.Combine(root,"game");
        var user=Path.Combine(folder,"730","local","cfg");
        void Create(string file,string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            if(!File.Exists(file))File.WriteAllText(file,text);
        }
        string Tree(string name,Dictionary<string,string> pairs) =>
            $"\"config\"\r\n{{\r\n\t\"{name}\"\r\n\t{{\r\n"+
            string.Join("\r\n",pairs.Select(p=>$"\t\t\"{p.Key}\"\t\t\"{p.Value}\""))+"\r\n\t}\r\n}\r\n";
        var cross=CrosshairCode.Defaults();
        Create(Path.Combine(root,"Steam","config","loginusers.vdf"),
            "users { \""+((0x01100001UL<<32)|42)+"\" { PersonaName \"北岸练习生\" } }");
        cross["sensitivity"]="1.35000000";
        cross["zoom_sensitivity_ratio"]="0.97";
        cross["sensitivity_y_scale"]="1";
        cross["viewmodel_fov"]="65";
        cross["cl_crosshaircolor_r"]="93";
        cross["cl_crosshaircolor_b"]="202";
        Create(Path.Combine(user,Workspace.Official[1]),Tree("convars",cross));
        Create(Path.Combine(user,Workspace.Official[0]),Tree("bindings",new(){
            ["ESCAPE"]="cancelselect",["F3"]="autobuy",["F4"]="rebuy",["F10"]="cs_quit_prompt",
            ["KP_2"]="buy vest; buy flashbang",["T"]="+spray_menu",["I"]="show_loadout_toggle",
            ["w"]="+forward",["a"]="+left",["s"]="+back",["d"]="+right",["SPACE"]="+jump",
            ["MOUSE1"]="+attack",["MOUSE2"]="+attack2",["MWHEELUP"]="invprev",["r"]="+reload",["q"]="lastinv",
            ["g"]="drop",["e"]="+use",["CTRL"]="+duck",["SHIFT"]="+sprint",["1"]="slot1",["2"]="slot2",["3"]="slot3"
        }));
        Create(Path.Combine(user,Workspace.Official[2]),Tree("convars",new(){
            ["volume"]="0.47",["fps_max"]="240",["fps_max_ui$2"]="90",["snd_headphone_eq"]="1",
            ["snd_menumusic_volume$4"]="0.05",["snd_tensecondwarning_volume$4"]="0.12",["cl_radar_scale"]="0.38"
        }));
        Create(Path.Combine(user,Workspace.Official[3]),"""
            "video.cfg"
            {
              "setting.defaultres" "1920"
              "setting.defaultresheight" "1080"
              "setting.refreshrate_numerator" "144"
              "setting.refreshrate_denominator" "1"
              "setting.fullscreen" "1"
              "setting.nowindowborder" "1"
              "setting.r_csgo_cmaa_enable" "0"
              "setting.mat_vsync" "0"
              "setting.msaa_samples" "2"
              "setting.videocfg_shadow_quality" "2"
            }
            """);
        Create(Path.Combine(folder,"config","localconfig.vdf"),"demo { apps { 730 { LaunchOptions \"+exec practice_demo\" } } }");
        Create(Path.Combine(game,"practice_demo.cfg"),"// 模拟旧版设置\nsv_cheats 1\nsv_grenade_trajectory_prac_trailtime 6 // 秒\n//sv_showimpacts 1\nexec optional_demo\nbind SPACE +jump\nsensitivity 1.26\ncl_cmdrate 80\ncl_crosshairsize 3.5\n");
        Create(Path.Combine(game,"autoexec.cfg"),"// 启动脚本示例\nalias local_example \"echo ready; echo ok\"\n");
        Create(Path.Combine(game,"pwa_userconfig"+((0x01100001UL<<32)|42)+".cfg"),
            "volume 0.32\nsensitivity 1.3500\nunbindall\nbind SPACE +jump\nbind r +reload\n");
    }
}
