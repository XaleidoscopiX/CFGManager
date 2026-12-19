using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CFGManager.Core;

// Only explicit selections are serialized. Steam display names, launch options and timestamps stay in memory.
public sealed record LibraryItem(string[] Paths, Origin Source, string AccountId="", bool Group=false, bool Manual=false)
{
    [JsonIgnore] public string Key => Group ? "group:"+Path.GetDirectoryName(Paths[0]) : Paths[0];
    [JsonIgnore] public string Label => Source switch
    {
        Origin.Official => Group?"官方本体 · 账号组":"官方本体",
        Origin.Startup => "启动脚本", Origin.Backup=>"备份脚本",
        Origin.Platform=>"完美平台", _ => Manual?"手动导入":"自定义 CFG"
    };
    public bool Contains(string path)=>Paths.Contains(path,StringComparer.OrdinalIgnoreCase);
    public static DateTime Modified(string path)=>File.Exists(path)?File.GetLastWriteTimeUtc(path):DateTime.MinValue;
    public static string Timestamp(string path)=>Modified(path) is var t && t!=DateTime.MinValue ?
        t.ToLocalTime().ToString("yyyy-MM-dd HH:mm"):"文件不可用";
}

public sealed class Library
{
    public List<LibraryItem> Items {get;set;}=[];
    public string Current {get;set;}="";
    [JsonIgnore] public LibraryItem? Selected=>Items.FirstOrDefault(i=>i.Key==Current)??Items.FirstOrDefault();

    public void Add(IEnumerable<LibraryItem> choices)
    {
        var added=new List<LibraryItem>();
        foreach(var item in choices)
        {
            if(item.Paths.Length==0||item.Paths.Any(p=>!Allowed(p)))continue;
            if(Items.Any(i=>i.Key.Equals(item.Key,StringComparison.OrdinalIgnoreCase)))continue;
            Items.Add(item);added.Add(item);
        }
        if(added.Count>0)Current=added[0].Key;
    }

    public void Remove(LibraryItem item)
    {
        Items.Remove(item);
        if(Current==item.Key)Current=Items.FirstOrDefault()?.Key??"";
    }

    public static bool Allowed(string path)
    {
        var name=Path.GetFileName(path).ToLowerInvariant();
        return Workspace.Official.Contains(name) || (name.EndsWith(".cfg") &&
            name is not ("trustedlaunch.cfg" or "server.cfg" or "server_default.cfg" or "perftest.cfg") &&
            !name.StartsWith("gamestate_integration_") && !name.StartsWith("gamemode_"));
    }

    public static Dictionary<string,string> Nicknames(string steam)
    {
        var names=new Dictionary<string,string>();
        if(!Directory.Exists(steam))return names;
        try
        {
            var f=new FileInfo(Path.Combine(steam,"config","loginusers.vdf"));
            if(!f.Exists||f.Length>4_000_000||f.Attributes.HasFlag(FileAttributes.ReparsePoint))return names;
            var doc=ConfigDocument.Parse(File.ReadAllBytes(f.FullName),ConfigFormat.KeyValues);
            if(!doc.CanEdit)return names;
            foreach(var e in doc.Entries)
            {
                if(e.Scope.Count!=2||!e.Scope[0].Equals("users",StringComparison.OrdinalIgnoreCase)
                    ||!e.Name.Text.Equals("PersonaName",StringComparison.OrdinalIgnoreCase)||
                    !ulong.TryParse(e.Scope[1],out var id)||id>>32!=0x01100001)continue;
                var nick=e.Arguments[0].Text.Replace("\\\"","\"").Replace(@"\\",@"\").Trim();
                if(nick.Length is >0 and <=128 && !nick.Any(char.IsControl))names[((uint)id).ToString()]=nick;
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException){}
        return names;
    }

    public static string AccountFor(string path)
    {
        var match=Regex.Match(Path.GetFileName(path),@"^pwa_(?:userconfig|keybind)(\d+)\.cfg$",RegexOptions.IgnoreCase);
        if(match.Success && ulong.TryParse(match.Groups[1].Value,out var id) && id>>32==0x01100001)
            return ((uint)id).ToString();
        var dir=new FileInfo(path).Directory;
        if(dir?.Parent?.Parent?.Name=="730"&&uint.TryParse(dir.Parent.Parent.Parent?.Name,out var account))
            return account.ToString();
        return "";
    }

    public static List<LibraryItem> Candidates(IEnumerable<string> paths,IEnumerable<string> startups,bool manual)
    {
        var start=startups.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var items=new List<LibraryItem>();
        foreach(string p in paths.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if(!File.Exists(p)||!Allowed(p))continue;
            var name=Path.GetFileName(p).ToLowerInvariant();
            var origin=Workspace.Official.Contains(name)?Origin.Official:
                (start.Contains(p)||name=="autoexec.cfg")?Origin.Startup:
                (name.StartsWith("pwa_userconfig")||name.StartsWith("pwa_keybind"))?Origin.Platform:Origin.Custom;
            items.Add(new([p],origin,AccountFor(p),false,manual));
        }
        foreach(var grouping in items.Where(i=>i.Source==Origin.Official)
            .GroupBy(i=>Path.GetDirectoryName(i.Paths[0]),StringComparer.OrdinalIgnoreCase).ToArray())
        {
            var files=grouping.Select(i=>i.Paths[0]).OrderByDescending(LibraryItem.Modified).ToArray();
            if(files.Length>=2)items.Add(new(files,Origin.Official,grouping.First().AccountId,true,manual));
        }
        return items.OrderByDescending(i=>i.Paths.Max(LibraryItem.Modified)).ThenByDescending(i=>i.Group)
            .ThenBy(i=>i.Key,StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static IEnumerable<string> DirectoryFiles(string dir)
    {
        if(!Directory.Exists(dir))return [];
        return Directory.EnumerateFiles(dir,"*",new EnumerationOptions{
            IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint
        }).Where(Allowed);
    }

    public static List<LibraryItem> Discover(string steam,string game,string personal,IEnumerable<Script> saved)
    {
        var paths=new List<string>();
        var startup=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if(Directory.Exists(game))paths.AddRange(DirectoryFiles(game));
        if(Directory.Exists(personal))paths.AddRange(DirectoryFiles(personal));
        var accounts=Workspace.Accounts(steam,"");
        foreach(var account in accounts.DefaultIfEmpty(new("","","")))
        {
            paths.AddRange(DirectoryFiles(account.Folder));
            foreach(var file in Workspace.Scan(account,game,[],true).Files)
                if(startup.Add(file.Path))paths.Add(file.Path);
        }
        foreach(var s in saved)
        {
            paths.Add(s.Path);
            if(s.Role==Origin.Startup)startup.Add(s.Path);
        }
        return Candidates(paths,startup,false).Select(item=>item.Source==Origin.Custom &&
            saved.Any(s=>item.Contains(s.Path)&&s.Role==Origin.Backup)?item with{Source=Origin.Backup}:item).ToList();
    }

    public Workspace Open(string steam,string game,IEnumerable<Script> roles,out Workspace checkOnly)
    {
        var result=new Workspace();
        checkOnly=new();
        if(Selected is not {} active)return result;
        var imported=Items.SelectMany(i=>i.Paths).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var scripts=roles.Where(s=>imported.Contains(s.Path)).ToArray();
        Account account=new("",active.AccountId,"");
        try {account=Workspace.Accounts(steam,"",active.AccountId).FirstOrDefault()??account;}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {result.Notices.Add("无法读取账号启动项，已保留手动加入的文件。");}
        checkOnly=Workspace.Scan(account,game,scripts.Where(s=>s.Role==Origin.Startup),true);
        result.Notices.AddRange(checkOnly.Notices);
        var linked=checkOnly.Files.Select(f=>f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in Items.Prepend(active))
        {
            if(item!=active && item.AccountId.Length>0 && item.AccountId!=active.AccountId)continue;
            foreach(string path in item.Paths)
            {
                if(!seen.Add(path)||!Allowed(path))continue;
                var role=scripts.FirstOrDefault(s=>s.Path.Equals(path,StringComparison.OrdinalIgnoreCase));
                var source=linked.Contains(path)?Origin.Startup:role?.Role??item.Source;
                try {result.Files.Add(new ConfigFile(path,source,role?.Allow??true));}
                catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException)
                { result.Notices.Add("文件不可用 · "+Path.GetFileName(path)); }
            }
        }
        checkOnly.Files.RemoveAll(f=>seen.Contains(f.Path));
        return result;
    }
}
