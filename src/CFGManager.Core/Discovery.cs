using System.Text.RegularExpressions;

namespace CFGManager.Core;

public record Account(string Folder, string Id, string Launch, string Extra="")
{
    public string Label => Id.Length==0 ? "本地文件" : "Steam  ·  …"+Id[^Math.Min(5,Id.Length)..];
}

public record Script(string Path, Origin Role, bool Allow=false);
public sealed class Workspace
{
    public List<ConfigFile> Files {get;}=[];
    public List<string> Notices {get;}=[];
    public static string[] Official {get;}=["cs2_user_keys_0_slot0.vcfg","cs2_user_convars_0_slot0.vcfg",
        "cs2_machine_convars.vcfg","cs2_video.txt"];
    static IEnumerable<Entry> Vdf(string file)
    {
        if(!File.Exists(file)||new FileInfo(file).Length>16_000_000)return [];
        return ConfigDocument.Parse(File.ReadAllBytes(file),ConfigFormat.KeyValues).Entries;
    }

    public static string FindGame(string steam)
    {
        if(!Directory.Exists(steam))return "";
        var libs=Vdf(Path.Combine(steam,"steamapps","libraryfolders.vdf"))
            .Where(e=>e.Name.Text=="path").Select(e=>e.Arguments[0].Text.Replace(@"\\",@"\"));
        foreach(var lib in libs.Prepend(steam))
        {
            if(!Path.IsPathFullyQualified(lib) || lib.StartsWith(@"\\") || lib.Contains('\0'))continue;
            var app=Path.Combine(lib,"steamapps");
            var name=Vdf(Path.Combine(app,"appmanifest_730.acf")).FirstOrDefault(e=>e.Name.Text=="installdir")
                ?.Arguments[0].Text ?? "Counter-Strike Global Offensive";
            if(name!=Path.GetFileName(name)||name=="..")continue;
            var folder=Path.Combine(app,"common",name,"game","csgo","cfg");
            if(Directory.Exists(folder))return folder;
        }
        return "";
    }

    public static List<Account> Accounts(string steam,string game,string? only=null)
    {
        List<Account> accounts=[];
        var data=Path.Combine(steam,"userdata");
        if(Directory.Exists(steam)&&Directory.Exists(data))
        foreach(var dir in Directory.GetDirectories(data))
        {
            var id=Path.GetFileName(dir);
            var folder=Path.Combine(dir,"730","local","cfg");
            if(!uint.TryParse(id,out _)||!Directory.Exists(folder)||(only!=null&&id!=only))continue;
            string launch="";
            try
            {
                launch=Vdf(Path.Combine(dir,"config","localconfig.vdf")).FirstOrDefault(e=>
                    e.Scope.TakeLast(2).SequenceEqual(["apps","730"],StringComparer.OrdinalIgnoreCase)
                    && e.Name.Text.Equals("LaunchOptions",StringComparison.OrdinalIgnoreCase))?.Arguments[0].Text??"";
            }
            catch(IOException){launch="!unavailable";}
            catch(UnauthorizedAccessException){launch="!unavailable";}
            accounts.Add(new(folder,id,launch));
        }
        if(only==null && Directory.Exists(game))
        foreach(var f in Directory.EnumerateFiles(game,"pwa_userconfig*.cfg"))
        {
            var num=Path.GetFileNameWithoutExtension(f)["pwa_userconfig".Length..];
            if(ulong.TryParse(num,out var n) && n>>32==0x01100001 && !accounts.Any(a=>a.Id==((uint)n).ToString()))
                accounts.Add(new("",((uint)n).ToString(),"","仅完美"));
        }
        return accounts;
    }

    public static Workspace Scan(Account account,string game,IEnumerable<Script> scripts,bool scriptsOnly=false)
    {
        var w=new Workspace();
        var roles=scripts.DistinctBy(s=>s.Path,StringComparer.OrdinalIgnoreCase).ToDictionary(s=>s.Path,StringComparer.OrdinalIgnoreCase);
        Dictionary<string,ConfigFile> seen=new(StringComparer.OrdinalIgnoreCase);
        ConfigFile? Read(string file,Origin type,bool required=false)
        {
            file=Path.GetFullPath(file);
            if(seen.TryGetValue(file,out var old))return old;
            if(!File.Exists(file))
            {
                if(required)w.Notices.Add("找不到引用文件 "+Path.GetFileName(file));
                return null;
            }
            try
            {
                var allow=!roles.TryGetValue(file,out var role)||role.Allow;
                var item=new ConfigFile(file,type,allow);
                w.Files.Add(item);
                seen[file]=item;
                return item;
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException)
            { w.Notices.Add("无法读取 "+Path.GetFileName(file)+"，请检查权限、大小和文件类型。"); return null; }
        }
        if(!scriptsOnly && Directory.Exists(account.Folder))
            foreach(var file in Official)Read(Path.Combine(account.Folder,file),Origin.Official);
        if(!scriptsOnly && Directory.Exists(game) && uint.TryParse(account.Id,out uint id))
        {
            var steam64=((0x01100001UL<<32)|id).ToString();
            foreach(var prefix in new[]{"pwa_userconfig","pwa_keybind"})
                Read(Path.Combine(game,prefix+steam64+".cfg"),Origin.Platform);
        }
        var visiting=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var done=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Visit(string name,string root,int depth,bool required=true)
        {
            if(depth>16||done.Count+visiting.Count>=100){w.Notices.Add("已停止过深或过多的脚本引用。");return;}
            name=name.Trim().Replace(@"\\",@"\");
            if(!name.EndsWith(".cfg",StringComparison.OrdinalIgnoreCase))name+=".cfg";
            if(name.Contains(':')||Path.IsPathRooted(name)||name.IndexOfAny(Path.GetInvalidPathChars())>=0 ||
                name.Split('/','\\').Any(p=>p==".." || p.EndsWith('.') || p.EndsWith(' ')))
            {w.Notices.Add("已忽略目录外或无效的脚本引用。");return;}
            var path=Path.GetFullPath(Path.Combine(root,name));
            if(done.Contains(path))return;
            if(!visiting.Add(path)){w.Notices.Add("脚本循环引用 · "+Path.GetFileName(path));return;}
            for(var d=Path.GetDirectoryName(path);d!=null && !string.Equals(d,Path.TrimEndingDirectorySeparator(root),StringComparison.OrdinalIgnoreCase);
                d=Path.GetDirectoryName(d))
                if(Directory.Exists(d)&&File.GetAttributes(d).HasFlag(FileAttributes.ReparsePoint))
                {w.Notices.Add("跳过链接目录中的脚本。"); visiting.Remove(path);return;}
            var f=Read(path,Origin.Startup,required);
            if(f!=null)
                foreach(var e in f.Original.Entries.Where(e=>e.Arguments.Count>0 && e.Name.Text.ToLowerInvariant() is "exec" or "execifexists" or "exec_async"))
                    Visit(e.Arguments[0].Text,root,depth+1);
            visiting.Remove(path);done.Add(path);
        }
        if(account.Launch=="!unavailable") w.Notices.Add("无法读取 Steam 启动项。");
        if(Directory.Exists(game))
        {
            Visit("autoexec.cfg",game,0,false);
            foreach(Match m in Regex.Matches(account.Launch.Replace("\\\"","\""),
                "(?:^|\\s)\\+exec(?:_async|ifexists)?\\s+(?:\"([^\"]+)\"|([^\\s;]+))",RegexOptions.IgnoreCase))
                Visit(m.Groups[1].Success?m.Groups[1].Value:m.Groups[2].Value,game,0);
        }
        foreach(var s in roles.Values.Where(s=>s.Role==Origin.Startup))
            Visit(Path.GetFileName(s.Path),Path.GetDirectoryName(s.Path)!,0);
        foreach(var s in roles.Values)Read(s.Path,s.Role,true);
        return w;
    }

    public IEnumerable<string> Warnings(IEnumerable<string> ids)
    {
        var changed=ids.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var f in Files)
        {
            var hits=f.Effective.Keys.Where(changed.Contains).ToArray();
            if(hits.Length>0 && f.Protected)
                yield return f.Name+(f.Origin==Origin.Startup?" 启动时可能覆盖 ":" 备份还原时可能覆盖 ")+string.Join("、",hits.Take(5));
            if(f.ClearsKeys && changed.Any(i=>i.StartsWith("bind:")))
                yield return f.Name+" 含 unbindall，执行时会先清空键位。";
            if(changed.Any(i=>i.StartsWith("cl_crosshair")) && f.Original.Diagnostics.Any(d=>d.Code==Issue.Legacy))
                yield return f.Name+" 含旧参数，请核对准星版本。旧字段不会自动转换。";
        }
    }
}
