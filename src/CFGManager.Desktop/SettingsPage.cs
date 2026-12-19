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
    void PickFile()
    {
        if(demo||!ConfirmLeave())return;
        var picker=new OpenFileDialog{Filter="配置文件|*.cfg;*.vcfg;cs2_video.txt"};
        if(picker.ShowDialog(this)!=true)return;
        var path=picker.FileName;
        if(work.Files.Any(f=>f.Path.Equals(path,StringComparison.OrdinalIgnoreCase)))
        {
            Sources.SelectedIndex=groups.FindIndex(g=>g.Files.Any(f=>f.Path.Equals(path,StringComparison.OrdinalIgnoreCase)));
            ShowFile(work.Files.First(f=>f.Path.Equals(path,StringComparison.OrdinalIgnoreCase)));return;
        }
        if(!path.EndsWith(".cfg",StringComparison.OrdinalIgnoreCase))
        {
            if(!Workspace.Official.Contains(Path.GetFileName(path)))
            {Info("此版本只接管个人主槽位、机器和视频配置。");return;}
            prefs.UserFolder=Path.GetDirectoryName(path)!;
            prefs.Selected=accounts.FirstOrDefault(a=>a.Folder.Equals(prefs.UserFolder,StringComparison.OrdinalIgnoreCase))?.Id??prefs.UserFolder;
            prefs.Save(root);page="概览";Scan();return;
        }
        var name=Path.GetFileName(path).ToLowerInvariant();
        if(name=="trustedlaunch.cfg"||name.StartsWith("gamestate_integration_")||name.StartsWith("gamemode_"))
        {Info("此类游戏内部文件不接管编辑。");return;}
        int kind=0;
        var edit=new CheckBox{Content="允许在预览中手动勾选写入此脚本",IsChecked=false,Foreground=B("Ink"),Margin=new(0,14,0,4)};
        if(!Dialog("添加自定义脚本",Stack(Txt(name,16,"Ink",true,14),
            Choice(["备份脚本","启动脚本","自定义配置"],0,i=>kind=i,225),edit,Txt("此标记不会修改 Steam 启动项。",12,"Muted")),"添加"))return;
        prefs.Scripts.RemoveAll(s=>s.Path.Equals(path,StringComparison.OrdinalIgnoreCase));
        prefs.Scripts.Add(new(path,new[]{Origin.Backup,Origin.Startup,Origin.Custom}[kind],edit.IsChecked==true));
        prefs.Save(root);Scan();int index=groups.FindIndex(g=>g.Files.Any(f=>f.Path.Equals(path,StringComparison.OrdinalIgnoreCase)));
        if(index>=0){Sources.SelectedIndex=index;Go("概览");}else Info("无法读取该脚本，请查看配置检查。");
    }
    void Settings()
    {
        string[] themes=["深色","浅色","跟随系统"];
        Add(Card(Pair(Stack(Txt("外观",15,"Ink",true),Txt("主题应用于整个窗口",12,"Muted")),Choice(themes,
            Array.IndexOf(themes,prefs.Theme),i=>Run(()=>{prefs.Theme=themes[i];prefs.Save(root);Theme();Render(true);})))));
        var alias=new TextBox{Text=prefs.Names.GetValueOrDefault(prefs.Selected,""),MaxLength=24,Width=200};
        Add(Card(Pair(Txt("账号备注"),Row(alias,Txt("   "),Btn("保存备注",()=>{
            if(string.IsNullOrWhiteSpace(alias.Text))prefs.Names.Remove(prefs.Selected);
            else prefs.Names[prefs.Selected]=alias.Text.Trim();
            prefs.Save(root);loading=true;int index=Profiles.SelectedIndex;
            Profiles.ItemsSource=accounts.Select(AccountName).ToArray();Profiles.SelectedIndex=index;loading=false;
        })))));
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
                prefs.Steam=p;prefs.Game="";prefs.UserFolder="";prefs.Selected="";
            });
            Folder("游戏安装目录或 game / csgo / cfg",game,p=>{
                var dir=Path.Combine(p,"game","csgo","cfg");
                if(Directory.Exists(dir))p=dir;
                if(!Directory.EnumerateFiles(p,"*.cfg").Any())throw new ArgumentException("请选择含 CFG 文件的目录。");
                prefs.Game=p;
            });
            Folder("个人配置目录 · 730 / local / cfg",accounts[Profiles.SelectedIndex].Folder,p=>{
                if(!Workspace.Official.Any(f=>File.Exists(Path.Combine(p,f))))throw new ArgumentException("该目录中没有识别到 CS2 个人配置。");
                prefs.UserFolder=p;prefs.Selected=accounts.FirstOrDefault(a=>a.Folder.Equals(p,StringComparison.OrdinalIgnoreCase))?.Id??p;
            });
            Add(Row(Btn("添加配置或脚本",PickFile,true),Txt("    "),Btn("恢复自动定位",()=>{
                if(!ConfirmLeave())return;
                prefs.UserFolder=prefs.Steam=prefs.Game=prefs.Selected="";prefs.Save(root);Scan();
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
        Heading("隐私与本地数据  ·  v1.0.0");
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
