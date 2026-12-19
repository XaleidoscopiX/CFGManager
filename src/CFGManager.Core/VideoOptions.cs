namespace CFGManager.Core;

public static class VideoOptions
{
    public static readonly string[] DisplayKeys=["setting.fullscreen","setting.nowindowborder"];
    public static readonly string[] SampleKeys=["setting.msaa_samples","setting.r_csgo_cmaa_enable"];
    public static readonly string[] SizeKeys=["setting.defaultres","setting.defaultresheight"];
    public static readonly string[] RateKeys=["setting.refreshrate_numerator","setting.refreshrate_denominator"];
    public static readonly string[][] Pairs=[DisplayKeys,SampleKeys,SizeKeys,RateKeys];
    public static readonly string[] DisplayLabels=["全屏","全屏窗口（无边框）","窗口化"];
    public static readonly string[] SampleLabels=["关闭","CMAA2","2× MSAA","4× MSAA","8× MSAA"];
    public static int DisplayIndex(string? full,string? border)=>(Catalog.Number(full),Catalog.Number(border)) switch
    {
        (1,0 or 1)=>0,(0,1)=>1,(0,0)=>2,_=>-1
    };
    public static int SampleIndex(string? samples,string? cmaa)=>(Catalog.Number(samples),Catalog.Number(cmaa)) switch
    {
        (0,0)=>0,(0,1)=>1,(2,0)=>2,(4,0)=>3,(8,0)=>4,_=>-1
    };
    public static (string,string) DisplayValues(int index,string? originalFull,string? originalBorder)
    {
        if(index==DisplayIndex(originalFull,originalBorder) && index>=0)return (originalFull!,originalBorder!);
        return index switch{0=>("1","0"),1=>("0","1"),2=>("0","0"),_=>throw new ArgumentOutOfRangeException(nameof(index))};
    }
    public static (string,string) SampleValues(int index)=>index switch
    {
        0=>("0","0"),1=>("0","1"),2=>("2","0"),3=>("4","0"),4=>("8","0"),
        _=>throw new ArgumentOutOfRangeException(nameof(index))
    };
}
