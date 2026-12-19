using System.Globalization;
using System.Text.Json;

namespace CFGManager.Core;

public record Parameter(string Category, string Title, decimal Min, decimal Max, decimal Step, string Tip, string[]? Choices, bool Advanced=false,string? Reference=null)
{
    public bool Valid(string value) => Catalog.Number(value) is decimal v && v>=Min && v<=Max
        && (Step<1 || v==Math.Truncate(v)) && (value is not ("true" or "false") || Choices?.Length==2);
}

public static class Catalog
{
    public static readonly Dictionary<string,Parameter> Fields = Read();
    private static Dictionary<string,Parameter> Read()
    {
        using var input = typeof(Catalog).Assembly.GetManifestResourceStream("Parameters.json")!;
        return new(JsonSerializer.Deserialize<Dictionary<string,Parameter>>(input,
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!, StringComparer.OrdinalIgnoreCase);
    }

    public static readonly Dictionary<string,string> Actions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["+forward"]="前进", ["+back"]="后退", ["+left"]="向左", ["+right"]="向右",
        ["+jump"]="跳跃", ["+duck"]="下蹲", ["+sprint"]="静步", ["+use"]="使用",
        ["+attack"]="开火", ["+attack2"]="辅助攻击", ["+reload"]="换弹", ["+lookatweapon"]="检视武器",
        ["+voicerecord"]="语音", ["+showscores"]="计分板", ["drop"]="丢弃", ["lastinv"]="切换上一武器",
        ["invprev"]="上一件", ["invnext"]="下一件", ["buymenu"]="购买菜单", ["switchhands"]="切换持枪手",
        ["player_ping"]="标记", ["toggleconsole"]="控制台", ["messagemode"]="聊天", ["messagemode2"]="队内聊天",
        ["slot1"]="主武器", ["slot2"]="副武器", ["slot3"]="近战", ["slot4"]="切换投掷物",
        ["slot5"]="炸弹", ["slot6"]="手雷", ["slot7"]="闪光弹", ["slot8"]="烟雾弹",
        ["slot9"]="诱饵弹", ["slot10"]="燃烧弹", ["slot12"]="医疗针", ["toggleradarscale"]="切换雷达缩放"
    };
    static Catalog()=>Bindings.Extend(Actions);
    private static readonly Dictionary<string,string> Mapping = new(StringComparer.OrdinalIgnoreCase)
    {
        ["fps_max_ui$2"]="fps_max_ui", ["hud_scaling$3"]="hud_scaling",
        ["snd_deathcamera_volume$4"]="snd_deathcamera_volume", ["snd_mapobjective_volume$4"]="snd_mapobjective_volume",
        ["snd_mvp_volume$4"]="snd_mvp_volume", ["snd_roundstart_volume$4"]="snd_roundstart_volume",
        ["snd_roundend_volume$4"]="snd_roundend_volume", ["snd_roundaction_volume$4"]="snd_roundaction_volume",
        ["snd_tensecondwarning_volume$4"]="snd_tensecondwarning_volume", ["snd_menumusic_volume$4"]="snd_menumusic_volume"
    };
    public static string Normalize(string name) => Mapping.GetValueOrDefault(name, name).ToLowerInvariant();
    public static string StorageName(string id)=>Mapping.FirstOrDefault(p=>p.Value==id).Key??id;
    public static decimal? Number(string? value) => value switch {
        "true" => 1, "false" => 0,
        _ => decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : null
    };
    public static bool Same(string a,string b) => string.Equals(a,b,StringComparison.OrdinalIgnoreCase)
        || (Number(a) is decimal x && Number(b) == x);
    public static bool SafeKey(string key) => key.Length is >0 and <=64 &&
        key.All(c => char.IsAsciiLetterOrDigit(c) || "_.,;'/-=[]\\\u0060".Contains(c));
}

public enum Origin { Official, Platform, Startup, Backup, Custom }
public record Field(string Id, string Raw, string Value, int Index, int Line, bool Editable)
{
    public bool Binding => Id.StartsWith("bind:");
    public string Title => Binding ? "按键 " + Id[5..] : Catalog.Fields.GetValueOrDefault(Id)?.Title ?? Raw;
}

public sealed class ConfigFile
{
    public string Path {get;}
    public string Name => System.IO.Path.GetFileName(Path);
    public Origin Origin { get; }
    public bool Protected => Origin is Origin.Startup or Origin.Backup;
    public ConfigDocument Original {get;}
    public bool ReadOnly {get;}
    public bool SyncAllowed {get;}
    public IReadOnlyList<Field> Items {get;}
    public Dictionary<string,Field> Effective {get;} = new(StringComparer.OrdinalIgnoreCase);
    public bool ClearsKeys => Original.Diagnostics.Any(d => d.Code == Issue.UnbindAll);
    public bool CanWrite => !ReadOnly && Original.CanEdit && SyncAllowed;

    public ConfigFile(string path, Origin origin, bool syncAllowed=true)
    {
        Path=System.IO.Path.GetFullPath(path);
        Origin=origin;
        SyncAllowed=syncAllowed;
        var file=new FileInfo(Path);
        if(file.Length>2_000_000 || file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("已跳过大文件或链接文件。");
        ReadOnly=file.IsReadOnly;
        Original=ConfigDocument.Parse(File.ReadAllBytes(Path),
            Name.EndsWith(".cfg",StringComparison.OrdinalIgnoreCase)?ConfigFormat.Commands:ConfigFormat.KeyValues);
        var items=new List<Field>();
        for(int i=0;i<Original.Entries.Count;i++)
        {
            var e=Original.Entries[i];
            var args=e.Arguments;
            bool cfg=Original.Format==ConfigFormat.Commands;
            string name=e.Name.Text;
            string? scope=e.Scope.LastOrDefault();
            if(cfg && name.Equals("unbindall",StringComparison.OrdinalIgnoreCase))
            {
                foreach(var key in Effective.Keys.Where(k=>k.StartsWith("bind:")).ToArray()) Effective.Remove(key);
                continue;
            }
            if(cfg && name.Equals("unbind",StringComparison.OrdinalIgnoreCase) && args.Count==1)
            {
                Effective.Remove("bind:"+Bindings.Decode(args[0].Text));
                continue;
            }
            bool bind=cfg ? name.Equals("bind",StringComparison.OrdinalIgnoreCase) && args.Count>=2 : scope=="bindings";
            if(!bind && (args.Count!=1 || (!cfg && scope is not ("convars" or "video.cfg")))) continue;
            var raw=bind && cfg? args[0].Text : name;
            if(bind && raw==@"\\")raw=@"\";
            var id=bind ? "bind:"+raw.ToUpperInvariant():Catalog.Normalize(raw);
            var val=bind && cfg ? string.Join(' ',args.Skip(1).Select(a=>a.Text)) : args[^1].Text;
            if(bind)val=Bindings.Decode(val);
            bool safe=bind ? Catalog.SafeKey(raw) && Catalog.Actions.ContainsKey(val) && (!cfg||args.Count==2)
                : Catalog.Fields.ContainsKey(id) && Catalog.Number(val)!=null;
            var field=new Field(id,raw,val,i,e.Name.Line,safe);
            items.Add(field);
            Effective[id]=field;
        }
        Items=items;
    }

    public bool CanStage(string id)
    {
        if(!id.StartsWith("bind:"))return Supports(id);
        if(!CanWrite || !Catalog.SafeKey(id[5..]))return false;
        return Effective.ContainsKey(id)||Original.Format==ConfigFormat.Commands||Supports(id);
    }

    public bool Supports(string id)
    {
        if(!CanWrite) return false;
        if(Effective.TryGetValue(id,out var field)) return field.Editable;
        if(Original.Format==ConfigFormat.Commands)
            return id.StartsWith("bind:") ? Catalog.SafeKey(id[5..]) && !Items.Any(x=>x.Id==id)
                : Catalog.Fields.ContainsKey(id) && !id.StartsWith("setting.");
        if(Origin!=Origin.Official) return false;
        if(id.StartsWith("bind:")) return Name=="cs2_user_keys_0_slot0.vcfg" && Catalog.SafeKey(id[5..])
            && (Original.Entries.Any(e=>e.Scope.LastOrDefault()=="bindings")||Parser.EmptyBlock(Original.Source,"bindings")>=0);
        if(!Catalog.Fields.TryGetValue(id,out var meta))return false;
        if(id.StartsWith("setting."))return Name=="cs2_video.txt" && Original.Entries.Any(e=>e.Scope.LastOrDefault()=="video.cfg");
        bool personal=meta.Category is "鼠标" or "准星" || id.StartsWith("viewmodel_") || id=="cl_prefer_lefthanded";
        return Name==(personal?"cs2_user_convars_0_slot0.vcfg":"cs2_machine_convars.vcfg")
            && Original.Entries.Any(e=>e.Scope.LastOrDefault()=="convars")
            && !Items.Any(e=>e.Raw.StartsWith(id+"$",StringComparison.OrdinalIgnoreCase));
    }

    public ConfigDocument Apply(IReadOnlyDictionary<string,string> edits,bool manualBindings=false)
    {
        if(!CanWrite) throw new InvalidOperationException("文件受到保护或存在语法异常。");
        var doc=Original;
        foreach(var (id,value) in edits.OrderBy(p=>Effective.ContainsKey(p.Key)?0:1))
        {
            bool binding=id.StartsWith("bind:");
            if(!(manualBindings?CanStage(id):Supports(id)) || !(binding?(manualBindings?Bindings.Valid(value):Catalog.Actions.ContainsKey(value)):Catalog.Fields[id].Valid(value))
                || (id=="setting.msaa_samples" && value is not ("0" or "2" or "4" or "8")))
                throw new InvalidOperationException("无法安全修改 "+id);
            if(binding && value==Bindings.Clear && !Effective.ContainsKey(id))continue;
            if(!Effective.TryGetValue(id,out var f))
                doc=doc.Insert(binding?id[5..]:Original.Format==ConfigFormat.Commands?id:Catalog.StorageName(id),
                    value,binding?"bindings":id.StartsWith("setting.")?"video.cfg":"convars");
            else if(!Bindings.Equal(id,f.Value,value))
                doc=binding?doc.Bind(f.Index,value):doc.WithScalar(f.Index,value);
        }
        return doc;
    }
}
