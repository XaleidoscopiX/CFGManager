using CFGManager.Core;
using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace CFGManager.Desktop;

public partial class MainWindow
{
    void TryDemo()
    {
        if(demo)return;
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--demo"){UseShellExecute=false});
    }

    void Settings()
    {
        string[] themes=["深色","浅色","跟随系统"];
        Add(Card(Pair(Stack(Txt("外观",15,"Ink",true),Txt("主题应用于整个窗口",12,"Muted")),Choice(themes,
            Array.IndexOf(themes,prefs.Theme),i=>Run(()=>{prefs.Theme=themes[i];prefs.Save(root);Theme();Render(true);})))));
        if(Current is {} selected)
            Add(Card(Pair(Txt("工作区备注   ·   "+Caption(selected)),Btn("修改备注",()=>Rename(selected)))));
        if(!demo)
        {
            Heading("目录与文件");
            void Folder(string title,string current,Action<string> choose)
            {
                Add(Card(Pair(Stack(Txt(title,14,"Ink",true,4),Txt(current==""?"未找到":current,12,"Muted")),Btn("选择目录",()=>{
                    if(!ConfirmLeave())return;
                    var picker=new OpenFolderDialog{Title=title};
                    if(picker.ShowDialog(this)!=true)return;
                    choose(picker.FolderName);prefs.Save(root);Scan();
                }))));
            }
            Folder("Steam 安装位置",Steam,p=>{
                if(!Directory.Exists(Path.Combine(p,"userdata")))throw new ArgumentException("请选择含 userdata 的 Steam 文件夹。");
                prefs.Steam=p;prefs.Game="";prefs.UserFolder="";
            });
            Folder("游戏安装目录或 game / csgo / cfg",game,p=>{
                var dir=Path.Combine(p,"game","csgo","cfg");
                if(Directory.Exists(dir))p=dir;
                if(!Directory.EnumerateFiles(p,"*.cfg").Any())throw new ArgumentException("请选择含 CFG 文件的目录。");
                prefs.Game=p;
            });
            Add(Row(Btn("添加/导入配置",()=>ImportConfigurations(),true),Txt("    "),Btn("恢复自动定位",()=>{
                if(!ConfirmLeave())return;
                prefs.UserFolder=prefs.Steam=prefs.Game="";prefs.Save(root);Scan();
            }),Txt("    "),Btn("体验演示模式",TryDemo)));
            Heading("脚本保护");
            Hint("自动识别的启动脚本默认不勾选。下面可设为完全只读。手动添加的脚本在各账号间共享。");
            foreach(var f in work.Files.Where(f=>f.Protected||f.Origin==Origin.Custom))
            {
                var roles=Row(Btn(f.SyncAllowed?"设为只读":"允许手动同步",()=>{
                    if(!ConfirmLeave())return;
                    prefs.Scripts.RemoveAll(s=>s.Path==f.Path);prefs.Scripts.Add(new(f.Path,f.Origin,!f.SyncAllowed));
                    prefs.Save(root);ReadProfile(true);
                }));
                if(prefs.Scripts.Any(s=>s.Path==f.Path))
                {
                    roles.Children.Add(Txt("  "));roles.Children.Add(Btn("取消标记",()=>{
                        if(!ConfirmLeave())return;
                        prefs.Scripts.RemoveAll(s=>s.Path==f.Path);prefs.Save(root);ReadProfile(true);
                    }));
                }
                Add(Card(Pair(Stack(Txt(Display(f)),Txt(f.Path,11,"Muted")),roles)));
            }
        }
        Heading("隐私与本地数据  ·  v1.3.1");
        Add(Card(Stack(Txt("离线运行，不上传配置、不读取游戏内存、不执行 CFG。备份是原始文件的完整副本，可能含私人信息，请妥善保管。",13,"Muted",false,12),
            Txt(root,12,"Muted",false,12),Row(Btn("打开数据目录",()=>{
                Directory.CreateDirectory(root);
                Process.Start(new ProcessStartInfo(root){UseShellExecute=true});
            }),Txt("   "),Btn("导出脱敏日志",()=>{
                string log=Path.Combine(root,"Logs","events.log");
                if(!File.Exists(log)){Info("暂无错误日志。");return;}
                var save=new SaveFileDialog{Filter="错误日志|*.log",FileName="CFGManager.log"};
                if(save.ShowDialog(this)==true && Path.GetExtension(save.FileName)==".log")File.Copy(log,save.FileName,true);
            })))));
    }
}
