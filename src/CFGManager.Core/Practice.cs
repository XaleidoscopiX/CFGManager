using System.Text;
using System.Text.RegularExpressions;

namespace CFGManager.Core;

public record PracticeCommand(string Group,string Example,string Title)
{
    public string Name=>Example.Split(' ')[0];
}

public static class Practice
{
    public static readonly PracticeCommand[] Commands=[
        new("练习基础","sv_cheats 1","允许练习作弊指令 · 0 关闭"),
        new("练习基础","sv_infinite_ammo 1","无限弹药 · 2 仍需换弹"),
        new("练习基础","noclip","切换自由飞行"),
        new("弹着点","sv_showimpacts 1","显示弹着点 · 红色客户端，蓝色服务器"),
        new("弹着点","sv_showimpacts_time 5","弹着点保留时间 · 0–10 秒"),
        new("弹着点","sv_showimpacts_penetration 1","穿透信息"),
        new("投掷物","sv_grenade_trajectory_prac_pipreview 1","落点画中画预览"),
        new("投掷物","sv_grenade_trajectory_prac_trailtime 8","投掷轨迹保留时间 · 0–8 秒"),
        new("投掷物","ammo_grenade_limit_total 5","可携带投掷物总数"),
        new("投掷物","sv_rethrow_last_grenade","重丢上一颗投掷物 · 执行一次"),
        new("回合与购买","mp_roundtime 60","普通回合时长 · 分钟"),
        new("回合与购买","mp_roundtime_defuse 60","爆破回合时长 · 分钟"),
        new("回合与购买","mp_roundtime_hostage 60","人质回合时长 · 分钟"),
        new("回合与购买","mp_freezetime 0","开局冻结时间 · 秒"),
        new("回合与购买","mp_maxmoney 60000","金钱上限 · 建议先于初始金额"),
        new("回合与购买","mp_startmoney 60000","初始金额"),
        new("回合与购买","mp_buytime 3600","购买时间 · 秒"),
        new("回合与购买","mp_buy_anywhere 1","双方任意位置购买"),
        new("机器人","bot_kick","移除机器人"),
        new("机器人","bot_add_t","添加 T 方机器人"),
        new("机器人","bot_add_ct","添加 CT 方机器人"),
        new("机器人","bot_stop 1","冻结机器人 · 0 恢复"),
        new("机器人","bot_place","在准星处放置机器人"),
        new("热身与重开","mp_warmuptime 600","热身时间 · 秒"),
        new("热身与重开","mp_warmup_start","开始热身"),
        new("热身与重开","mp_warmup_end","立即结束热身"),
        new("热身与重开","mp_restartgame 1","1 秒后重开 · 建议放末尾")
    ];
    static readonly Dictionary<string,PracticeCommand> Known=Commands.ToDictionary(c=>c.Name,StringComparer.OrdinalIgnoreCase);
    public static bool Detect(ConfigFile f)
    {
        if(f.Original.Format!=ConfigFormat.Commands)return false;
        if(f.Original.Entries.Any(e=>Known.ContainsKey(e.Name.Text)))return true;
        if(f.Origin==Origin.Custom && f.Original.Entries.Any(e=>e.Name.Text.ToLowerInvariant() is "alias" or "exec" or "execifexists"))return true;
        using var lines=new StringReader(f.Original.Source);
        while(lines.ReadLine() is {} line)
        {
            string code=line.TrimStart();
            if(code.StartsWith("//") && Known.ContainsKey(code[2..].TrimStart().Split([' ','\t',';'],2)[0]))return true;
        }
        return false;
    }
    public static string Describe(Entry e)
    {
        string name=e.Name.Text;
        if(Known.TryGetValue(name,out var cmd))return cmd.Title;
        if(Catalog.Fields.TryGetValue(name,out var field))return field.Title;
        if(Compatibility.IsProtected(name))return "旧版或待核实 · 保留原文";
        return name.ToLowerInvariant() switch{
            "exec" or "execifexists" or "exec_async"=>"引用配置",
            "echo"=>"控制台输出","alias"=>"定义别名","bind"=>"绑定按键","unbind"=>"解绑按键",
            "unbindall"=>"清空全部键位","sv_grenade_trajectory" or "sv_grenade_trajectory_time"=>"旧版轨迹命令 · 请核对",
            _=>Catalog.Actions.GetValueOrDefault(name,"自定义 · "+name)
        };
    }

    public static IEnumerable<string> References(string source,string path,string game)
    {
        foreach(var entry in Parser.Read(source,ConfigFormat.Commands,[]))
        {
            if(entry.Name.Text.ToLowerInvariant() is not ("exec" or "execifexists" or "exec_async"))continue;
            string name=entry.Arguments.FirstOrDefault().Text??"";
            string prefix=$"第 {entry.Name.Line} 行 · {entry.Name.Text} ";
            if(name.Length==0||name.IndexOfAny(Path.GetInvalidPathChars())>=0 || name.Contains(':') ||
               Path.IsPathRooted(name)||name.Split('/','\\').Any(part=>part==".."||part.EndsWith(' ')||part.EndsWith('.')))
            {yield return prefix+"路径异常或超出目录，未检查";continue;}
            if(!name.EndsWith(".cfg",StringComparison.OrdinalIgnoreCase))name+=".cfg";
            bool local=File.Exists(Path.Combine(Path.GetDirectoryName(path)!,name));
            bool installed=game!=""&&File.Exists(Path.Combine(game,name));
            yield return prefix+name+(installed?" · 游戏目录已找到":local?" · 同目录存在，请核对游戏搜索路径":" · 未在游戏或同级目录找到");
        }
    }
}

// Keep separators separate from line bodies. TextBox normalizes line endings on Windows.
public sealed class ScriptText
{
    public readonly List<string> Lines=[];
    readonly List<string> ends=[];
    readonly string newline;
    public ScriptText(string source)
    {
        int offset=0;
        foreach(Match m in Regex.Matches(source,@"\r\n|\r|\n"))
        {
            Lines.Add(source[offset..m.Index]);ends.Add(m.Value);
            offset=m.Index+m.Length;
        }
        Lines.Add(source[offset..]);ends.Add("");
        newline=ends.Count>1?ends[0]:"\r\n";
    }
    public override string ToString()=>string.Concat(Lines.Select((l,i)=>l+ends[i]));
    public void EditText(string input)
    {
        var next=input.ReplaceLineEndings("\n").Split('\n');
        int a=0,n=Lines.Count;
        while(a<n && a<next.Length && Lines[a]==next[a])a++;
        if(a==n && n==next.Length)return;
        // Assign existing separators from the right so an insertion keeps the original line terminator.
        int diff=next.Length-n;
        if(diff>0)ends.InsertRange(a,Enumerable.Repeat(newline,diff));
        if(diff<0)ends.RemoveRange(a,-diff);
        if(ends.Count>1 && ends[^2]=="")ends[^2]=newline;
        ends[^1]="";
        Lines.Clear();Lines.AddRange(next);
    }
    public void Toggle(int i)
    {
        var line=Lines[i];var body=line.TrimStart();
        if(body.Length==0)return;
        int start=line.Length-body.Length;
        Lines[i]=body.StartsWith("//")?line.Remove(start,2):line.Insert(start,"//");
    }
    public void Move(int i,int delta)
    {
        int j=i+delta;
        if(j>=0 && j<Lines.Count)(Lines[i],Lines[j])=(Lines[j],Lines[i]);
    }
    public void Duplicate(int i)
    {
        Lines.Insert(i+1,Lines[i]);ends.Insert(i,newline);
    }
    public void Append(IEnumerable<string> items)
    {
        foreach(string item in items)
        {
            if(Lines[^1]==""){Lines[^1]=item;if(Lines.Count==1)continue;}
            else {ends[^1]=newline;Lines.Add(item);ends.Add("");continue;}
            ends[^1]=newline;Lines.Add("");ends.Add("");
        }
    }
    public static (string Title,Token? Number) Describe(string line)
    {
        int prefix=line.Length-line.TrimStart().Length;
        bool disabled=line.AsSpan(prefix).StartsWith("//");
        if(disabled)prefix+=2;
        var commands=Parser.Read(line[prefix..],ConfigFormat.Commands,[]);
        string title=commands.Count==0?"空行":string.Join(" · ",commands.Select(Practice.Describe));
        if(disabled && (commands.Count==0||title.StartsWith("自定义")))title="注释";
        if(disabled && title!="注释")title="已注释 · "+title;
        if(title=="注释" || commands.Count!=1 || commands[0].Arguments.Count!=1)return(title,null);
        var t=commands[0].Arguments[0];
        return(title,Catalog.Number(t.Text)!=null?t with{Offset=t.Offset+prefix}:null);
    }
    public void Number(int i,string value)
    {
        if(Describe(Lines[i]).Number is not Token t || Catalog.Number(value)==null ||
            !Regex.IsMatch(value,@"\A(?:true|false|[+-]?(?:[0-9]+\.?[0-9]*|\.[0-9]+)(?:[Ee][+-]?[0-9]+)?)\z"))
            throw new ArgumentException("请输入有效数值或 true / false。");
        Lines[i]=Lines[i].Remove(t.Offset,t.Text.Length).Insert(t.Offset,value);
    }
    public string Diff(string original)
    {
        var old=new ScriptText(original);
        int start=0,end=0,limit=Math.Min(old.Lines.Count,Lines.Count);
        bool Same(int i,int j)=>old.Lines[i]==Lines[j]&&old.ends[i]==ends[j];
        while(start<limit && Same(start,start))start++;
        while(end<limit-start && Same(old.Lines.Count-1-end,Lines.Count-1-end))end++;
        var result=new StringBuilder();
        void Show(ScriptText doc,string mark)
        {
            for(int i=start;i<doc.Lines.Count-end;i++)result.AppendLine($"{mark} {i+1,4}  {doc.Lines[i]}");
        }
        Show(old,"−");Show(this,"+");return result.ToString();
    }
}
