using CFGManager.Core;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace CFGManager.Desktop;

public partial class MainWindow
{
    [StructLayout(LayoutKind.Sequential)]
    struct MonitorInfo
    {
        public int Size,Left,Top,Right,Bottom,WorkLeft,WorkTop,WorkRight,WorkBottom,Flags;
    }
    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromWindow(IntPtr handle,uint flags);
    [DllImport("user32.dll",EntryPoint="GetMonitorInfoW")]
    static extern bool GetMonitorInfo(IntPtr handle,ref MonitorInfo info);

    static readonly (int W,int H)[] modes=[
        (1024,768),(1152,864),(1280,960),(1280,1024),(1440,1080),(1600,1200),(1920,1440),
        (1280,720),(1600,900),(1920,1080),(2560,1440),(3840,2160),(1680,1050),(1920,1200),(2560,1600),(3440,1440)];
    int screenChoice,gameChoice;
    bool stretch=true;
    int previewZoom=1;
    readonly record struct Screen(int W,int H,bool Fallback=false);
    Screen MonitorSize()
    {
        if(demo)return new(2560,1440);
        var info=new MonitorInfo{Size=Marshal.SizeOf<MonitorInfo>()};
        var handle=new WindowInteropHelper(this).Handle;
        if(handle!=IntPtr.Zero && GetMonitorInfo(MonitorFromWindow(handle,2),ref info) && info.Right>info.Left && info.Bottom>info.Top)
            return new(info.Right-info.Left,info.Bottom-info.Top);
        return new(1920,1080,true);
    }
    static Screen Resolution(int choice,Screen automatic)=>choice==0?automatic:new(modes[choice-1].W,modes[choice-1].H);
    Screen GameSize()
    {
        int w=Dimension("setting.defaultres",0),h=Dimension("setting.defaultresheight",0);
        return w>0 && h>0?new(w,h):new(1920,1080,true);
    }
    void PreviewControls(Action draw)
    {
        string[] List(string first)=>[first,..modes.Select(m=>$"{m.W} × {m.H}")];
        var controls=new WrapPanel();
        void AddChoice(string title,ChoiceButton button)
        {
            var row=Row(Txt(title+"  ",12,"Muted"),button);
            row.Margin=new(0,0,10,7);controls.Children.Add(row);
        }
        AddChoice("显示器",Choice(List("自动 · 当前屏幕"),screenChoice,i=>{screenChoice=i;draw();},151));
        AddChoice("游戏",Choice(List("跟随配置"),gameChoice,i=>{gameChoice=i;draw();},137));
        AddChoice("缩放",Choice(["全屏拉伸","保持比例（黑边）"],stretch?0:1,i=>{stretch=i==0;draw();},155));
        AddChoice("预览",Choice(["实机 1×","放大 3×"],previewZoom==1?0:1,i=>{previewZoom=i==0?1:3;draw();},105));
        Pinned.Children.Add(controls);
    }

    Screen previousMonitor;
    void MonitorChanged()
    {
        if(!IsLoaded || page is not ("准星" or "概览"))return;
        var monitor=MonitorSize();
        if(previousMonitor==monitor)return;
        previousMonitor=monitor;
        if(page=="准星" && Pinned.Children.OfType<Border>().FirstOrDefault() is {} host)host.Child=Preview(174);
        else if(page=="概览" && !ScriptMode && Active.Count!=0)Render(true);
    }
}
