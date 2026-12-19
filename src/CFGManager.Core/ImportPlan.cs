using System.Text;

namespace CFGManager.Core;

// Parse data only. No evaluation of aliases, launch arguments or script references.
public sealed class ImportPlan
{
    public Dictionary<string,string> Values {get;}=new(StringComparer.OrdinalIgnoreCase);
    public List<string> Notices {get;}=[];
    public bool ClearAll {get;private set;}
    public static ImportPlan Parse(string input)
    {
        if(input.Length>200000)throw new FormatException("请分段粘贴，每次最多 20 万字符。");
        var plan=new ImportPlan();
        void Skip(string why,string command)=>plan.Notices.Add(why+" · "+command);
        void Put(string key,string val)
        {
            if(plan.Values.ContainsKey(key))Skip("重复项取最后一个有效值",key);
            plan.Values[key]=val;
        }
        var doc=ConfigDocument.Parse(Encoding.UTF8.GetBytes(input.TrimStart('\uFEFF')),ConfigFormat.Commands);
        if(!doc.CanEdit)throw new FormatException("请检查未闭合引号、换行或空字符。");
        foreach(var e in doc.Entries)
        {
            string raw=e.Name.Text, name=Catalog.Normalize(raw);
            var args=e.Arguments;
            if(name.StartsWith('-') || name.StartsWith('+') || name=="launch" || name=="does" && args.Any(a=>a.Text=="Launch"))
            {
                Skip("启动项或独立按键动作，不写入 CFG",raw);
                continue;
            }
            if(raw.StartsWith("CS",StringComparison.Ordinal) && raw.Length>=20)
            {
                try { foreach(var pair in CrosshairCode.Decode(raw))Put(pair.Key,pair.Value); }
                catch(FormatException ex){Skip("分享码未导入",ex.Message);}
                if(args.Count>0)Skip("分享码后附加内容不写入 CFG",args[0].Text);
                continue;
            }
            if(name=="unbindall" && args.Count==0)
            {
                plan.ClearAll=true;
                foreach(var k in plan.Values.Keys.Where(k=>k.StartsWith("bind:")).ToArray())plan.Values.Remove(k);
                continue;
            }
            if(name is "bind" or "unbind")
            {
                if((name=="unbind"?args.Count!=1:args.Count<2)||!Catalog.SafeKey(args[0].Text))
                {Skip("按键格式异常",raw);continue;}
                string id="bind:"+args[0].Text.ToUpperInvariant();
                var action=name=="unbind"?Bindings.Clear:Bindings.Decode(string.Join(" ",args.Skip(1).Select(t=>t.Text)));
                if(!Bindings.Valid(action)){Skip("无效动作",id);continue;}
                Put(id,action);
                continue;
            }
            if(Compatibility.IsProtected(name)||name.StartsWith("cl_bob")||name=="viewmodel_presetpos")
            {Skip("旧版或待核实，保留原配置",raw);continue;}
            if(!Catalog.Fields.TryGetValue(name,out var field)||name.StartsWith("setting."))
            {Skip("不支持的指令，不写入 CFG",raw);continue;}
            if(args.Count>1 && args[1].Text.StartsWith('-') && args[1].Text.Length>1 && char.IsLetter(args[1].Text[1]))
                Skip("后续启动项不写入 CFG",args[1].Text);
            else if(args.Count!=1){Skip("参数数量异常",raw);continue;}
            var value=args[0].Text;
            if(!field.Valid(value)||value.Length>40||!(value is "true" or "false" || value.All(c=>"0123456789+-.eE".Contains(c))))
            {Skip("数值超出范围",raw);continue;}
            Put(name,value);
        }
        return plan;
    }

    public IEnumerable<string> ClearCandidates(IEnumerable<string> current)=>
        current.Where(id=>ClearAll && id.StartsWith("bind:") && !Values.ContainsKey(id)).Distinct(StringComparer.OrdinalIgnoreCase);
}

public record PlayerPreset(string Name,int Dpi,string Updated,Dictionary<string,string> Values)
{
    public string Link=>"https://prosettings.net/players/"+Name.ToLowerInvariant()+"/";
    public static readonly PlayerPreset[] Top=[
        Create("donk",800,"11","1.25",960,2,2,1,255,255,0,255,227),
        Create("m0NESY",400,"11","2.3",960,2,1,1,0,255,255,255,227),
        Create("ZywOo",400,"15","2",768,2,2,2,218,234,123,220,181),
        Create("NiKo",800,"16","0.8",960,2,3,2,0,255,145,255,227),
        Create("s1mple",400,"19","3.09",960,2,2,1,0,255,255,255,170),
        Create("ropz",400,"15","1.77",1080,4,1,2,0,255,0,255,255)
    ];
    static PlayerPreset Create(string name,int dpi,string day,string sens,int height,int length,int thickness,int gap,
        int r,int g,int b,int a,int limit)
    {
        var values=CrosshairCode.Defaults(height);
        values["sensitivity"]=sens;
        values["zoom_sensitivity_ratio"]="1";
        values["viewmodel_fov"]="68";
        values["viewmodel_offset_x"]="2.5";
        values["viewmodel_offset_y"]="0";
        values["viewmodel_offset_z"]="-1.5";
        values["cl_crosshair_length"]=length.ToString();
        values["cl_crosshair_thickness"]=thickness.ToString();
        values["cl_crosshair_gap"]=gap.ToString();
        values["cl_crosshaircolor_r"]=r.ToString();
        values["cl_crosshaircolor_g"]=g.ToString();
        values["cl_crosshaircolor_b"]=b.ToString();
        values["cl_crosshaircolor_a"]=a.ToString();
        values["cl_crosshair_dynamic_spread_limit"]=limit.ToString();
        values["cl_crosshair_dynamic_splitdist"]=name=="ZywOo"?"2":"3";
        values["cl_crosshair_dynamic_splitalpha_innermod"]=name=="donk"?"0.1":"0";
        values["cl_crosshair_dynamic_splitalpha_outermod"]="1";
        return new(name,dpi,"2026-12-"+day,values);
    }
}
