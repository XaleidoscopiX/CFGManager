using System.Globalization;
using System.Numerics;
using System.Text;

namespace CFGManager.Core;

// Wire layout reference and interoperability example: https://github.com/akiver/csgo-sharecode
public static class CrosshairCode
{
    private const string Alphabet="ABCDEFGHJKLMNOPQRSTUVWXYZabcdefhijkmnopqrstuvwxyz23456789";
    private const string X="cl_crosshair";
    private static readonly string[] Slots=["_screen_height","style","_recoil","dot","_t","_drawoutline",
        "color_r","color_g","color_b","color_a","outline_r","outline_g","outline_b","outline_a",
        "_gap","_length","_thickness","_dynamic_spread_limit","_dynamic_splitdist",
        "_dynamic_splitalpha_innermod","_dynamic_splitalpha_outermod","_dynamic_maxdist_splitratio",
        "cl_ironsight_dot_scale","cl_ironsight_usecrosshaircolor"];
    private static string Name(int i)=>i<22?X+Slots[i]:Slots[i];
    public static Dictionary<string,string> Defaults(int height=1080)
        => Values([height,4,0,0,0,0,0,255,0,255,0,0,0,255,4,8,2,255,7,1,.5m,1,1,0]);
    private static Dictionary<string,string> Values(decimal[] numbers)
    {
        var values=new Dictionary<string,string>();
        for(int i=0;i<numbers.Length;i++)
        {
            string id=Name(i);
            string text=numbers[i].ToString("0.##",CultureInfo.InvariantCulture);
            if(!Catalog.Fields[id].Valid(text))throw new FormatException("准星参数超出范围 · "+id);
            values[id]=text;
        }
        return values;
    }

    public static Dictionary<string,string> Decode(string input)
    {
        var code=input.Trim();
        bool old=code.StartsWith("CSGO-");
        var data=old ? code[5..].Replace("-","") : code.StartsWith("CS")?code[2..]:"";
        if(data.Length!=(old?25:44))throw new FormatException("请输入完整的 CS2 准星分享码。");
        BigInteger n=0;
        foreach(char c in data.Reverse())
        {
            int digit=Alphabet.IndexOf(c);
            if(digit<0)throw new FormatException("分享码含无效字符。");
            n=n*Alphabet.Length+digit;
        }
        byte[] b=new byte[old?18:32];
        var raw=n.ToByteArray(true,true);
        if(raw.Length>b.Length)throw new FormatException("分享码长度异常。");
        raw.CopyTo(b,b.Length-raw.Length);
        if(b[0]!=(b.Skip(1).Sum(x=>(int)x)&255))throw new FormatException("准星码校验失败，请重新复制。");
        int Flag(int index,int mask)=>(b[index]&mask)==0?0:1;
        if(old)
        {
            if(b[1] is not (3 or 4))
                throw new FormatException("此旧版分享码采用旧单位。请先在游戏里导入并重新分享，避免误转换。");
            int v=BitConverter.ToInt32(b,10);
            var fields=Values([BitConverter.ToUInt16(b,14),b[2]&15,Flag(2,16),Flag(2,64),Flag(2,128),
                b[1]==3?Flag(2,32):(v>>28)&3,b[3],b[4],b[5],b[6],0,0,0,255,b[7],b[8],(v>>23)&31,b[9],
                v&127,((v>>7)&31)/20m,(((v>>12)&15)+6)/20m,((v>>16)&127)/100m]);
            for(int i=10;i<=13;i++)fields.Remove(Name(i));
            return fields;
        }
        if(b[1]!=1)throw new FormatException("暂不支持此版本的准星码。");
        int split=BitConverter.ToInt32(b,18);
        return Values([BitConverter.ToUInt16(b,2),b[4]&31,Flag(4,32),Flag(4,64),Flag(4,128),b[13]>>6,
            b[5],b[6],b[7],b[8],b[9],b[10],b[11],b[12],BitConverter.ToInt16(b,14),b[16],b[13]&63,b[17],
            split&127,((split>>7)&127)/100m,(((split>>14)&127)+30)/100m,((split>>21)&127)/100m,
            (b[22]+10)/100m,Flag(21,16)]);
    }

    public static string Encode(IReadOnlyDictionary<string,string> source,int height=1080)
    {
        var defaults=Defaults(height);
        int Value(int index,int multiple=1)
        {
            string key=Name(index);
            string s=source.GetValueOrDefault(key,defaults[key]);
            if(!Catalog.Fields[key].Valid(s))throw new FormatException("请检查 "+key);
            return (int)decimal.Round(Catalog.Number(s)!.Value*multiple,0,MidpointRounding.AwayFromZero);
        }
        byte[] bytes=new byte[32];
        bytes[1]=1;
        BitConverter.TryWriteBytes(bytes.AsSpan(2),(ushort)Value(0));
        bytes[4]=(byte)(Value(1)|(Value(2)<<5)|(Value(3)<<6)|(Value(4)<<7));
        for(int i=5;i<=12;i++)bytes[i]=(byte)Value(i+1);
        bytes[13]=(byte)(Value(16)|(Value(5)<<6));
        BitConverter.TryWriteBytes(bytes.AsSpan(14),(short)Value(14));
        bytes[16]=(byte)Value(15);
        bytes[17]=(byte)Value(17);
        BitConverter.TryWriteBytes(bytes.AsSpan(18),Value(18)|(Value(19,100)<<7)|
            ((Value(20,100)-30)<<14)|(Value(21,100)<<21)|(Value(23)<<28));
        bytes[22]=(byte)(Value(22,100)-10);
        bytes[0]=(byte)bytes.Sum(v=>(int)v);
        var builder=new StringBuilder("CS");
        var number=new BigInteger(bytes,true,true);
        for(int i=0;i<44;i++)
        {
            number=BigInteger.DivRem(number,Alphabet.Length,out var rem);
            builder.Append(Alphabet[(int)rem]);
        }
        return builder.ToString();
    }
}
