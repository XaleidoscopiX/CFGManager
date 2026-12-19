using System.Text;

namespace CFGManager.Core.Tests;

public sealed class WorkspaceTests : IDisposable
{
    readonly string dir=Directory.CreateTempSubdirectory("cfgmanager-test-").FullName;
    string Make(string path,string body)
    {
        var p=Path.Combine(dir,path);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p,body,new UTF8Encoding(true));
        return p;
    }
    public void Dispose()
    {
        if(Path.GetDirectoryName(dir)==Path.TrimEndingDirectorySeparator(Path.GetTempPath())
            && Path.GetFileName(dir).StartsWith("cfgmanager-test-"))Directory.Delete(dir,true);
    }
    [Fact]
    public void DiscoveryMatchesOnlyCurrentAccountAndTraversesLaunchScripts()
    {
        var game=Path.Combine(dir,"lib","steamapps","common","training","game","csgo","cfg");
        Make("steamapps/libraryfolders.vdf","libraries { 0 { path \""+Path.Combine(dir,"lib").Replace("\\","\\\\")+"\" } }");
        Make("lib/steamapps/appmanifest_730.acf","AppState { installdir training }");
        const int sampleAccount=12;
        var user=Path.Combine("userdata",sampleAccount.ToString());
        Make(Path.Combine(user,"730","local","cfg","cs2_machine_convars.vcfg"),"config { convars { volume 0.35 } }");
        Make(Path.Combine(user,"config","localconfig.vdf"),"store { apps { 730 { LaunchOptions \"+exec \\\"demo one.cfg\\\"\" } 22 { LaunchOptions \"+exec unrelated\" } } }");
        Make(Path.Combine(game,"autoexec.cfg"),"exec child");
        Make(Path.Combine(game,"demo one.cfg"),"volume 0.75");
        Make(Path.Combine(game,"child.cfg"),"exec autoexec;exec ../forbidden;exec absent");
        Make(Path.Combine(game,"pwa_userconfig"+((0x01100001UL<<32)|sampleAccount)+".cfg"),"volume 0.5");
        Make(Path.Combine(game,"pwa_userconfig"+((0x01100001UL<<32)|13)+".cfg"),"volume 0.2");
        Assert.Equal(game,Workspace.FindGame(dir));
        var accounts=Workspace.Accounts(dir,game);
        Assert.Equal(2,accounts.Count);
        var work=Workspace.Scan(accounts.Single(x=>x.Id==sampleAccount.ToString()),game,[]);
        Assert.Equal(5,work.Files.Count);
        Assert.Single(work.Files,f=>f.Origin==Origin.Platform);
        Assert.Contains(work.Warnings(["volume"]),s=>s.Contains("demo one"));
        Assert.Equal(3,work.Notices.Count);
    }

    [Fact]
    public void OnlyExplicitBindingEditsCanChangeComplexBinds()
    {
        var path=Make("sample.cfg","alias action \"echo yes;echo no\"\nbind K \"echo msg; action\"\ncl_crosshairsize 4\nunbindall\nbind U \"action\"\nvolume 0.650000");
        var file=new ConfigFile(path,Origin.Startup);
        Assert.True(file.ClearsKeys);
        Assert.True(file.CanStage("bind:U"));
        Assert.False(file.Supports("bind:K"));
        Assert.False(file.Supports("bind:U"));
        Assert.False(file.Supports("cl_crosshairsize"));
        Assert.Equal("hud_scaling$82",Catalog.Normalize("hud_scaling$82"));
        Assert.Equal("hud_scaling",Catalog.Normalize("hud_scaling$3"));
        Assert.Equal(file.Original.Source.Replace("0.650000","0.3"),file.Apply(new Dictionary<string,string>{{"volume","0.3"}}).Source);
    }
    [Fact]
    public void InsertionsLeaveCommentsAndUnrelatedValuesInPlace()
    {
        var path=Make(Workspace.Official[0],"config {\r\n bindings { \"E\" \"+use\" // sample\r\n }\r\n}");
        var file=new ConfigFile(path,Origin.Official);
        var edit=file.Apply(new Dictionary<string,string>{{"bind:Q","slot7"},{"bind:E","+jump"}});
        Assert.Contains("// sample",edit.Source);
        Assert.Equal(2,edit.Entries.Count);
        Assert.Equal("+jump",edit.Entries[0].Arguments.Single().Text);
        Assert.Equal("slot7",edit.Entries[1].Arguments.Single().Text);
        Assert.Throws<InvalidOperationException>(()=>file.Apply(new Dictionary<string,string>{{"bind:J","exec danger"}}));
    }

    [Fact]
    public void SnapshotCanBeRestoredAndTamperingIsRejected()
    {
        var path=Make("sample.cfg","volume 0.80\n");
        var first=new ConfigFile(path,Origin.Custom);
        var store=new SafeStore(Path.Combine(dir,"backups"),()=>false);
        store.Commit([new(first,first.Apply(new Dictionary<string,string>{{"volume","0.6"}}).ToBytes())]);
        var now=new ConfigFile(path,Origin.Custom);
        Assert.Equal("volume 0.6\n",now.Original.Source);
        var snapshot=Assert.Single(store.History(now));
        store.Commit([store.Restore(snapshot)]);
        Assert.Equal(first.Original.ToBytes(),File.ReadAllBytes(path));
        Assert.Equal(2,store.History(now).Count());
        File.AppendAllText(snapshot.Location,"tamper");
        Assert.Throws<IOException>(()=>store.Restore(snapshot));
    }
    [Fact]
    public void InterruptingSecondWriteRestoresFirst()
    {
        var a=new ConfigFile(Make("a.cfg","volume 0.7"),Origin.Custom);
        var b=new ConfigFile(Make("b.cfg","volume 0.5"),Origin.Custom);
        int checks=0;
        var store=new SafeStore(Path.Combine(dir,"backups"),()=>++checks==4);
        Assert.Throws<IOException>(()=>store.Commit([new(a,"volume 1"u8.ToArray()),new(b,"volume 1"u8.ToArray())]));
        Assert.Equal(4,checks);
        Assert.Equal(a.Original.ToBytes(),File.ReadAllBytes(a.Path));
        Assert.Equal(b.Original.ToBytes(),File.ReadAllBytes(b.Path));
    }
    [Theory]
    [InlineData("readonly")]
    [InlineData("external")]
    [InlineData("protected")]
    [InlineData("running")]
    public void UnsafeSaveStopsBeforeWriting(string cause)
    {
        string path=Make("sample.cfg","volume 0.9");
        var file=new ConfigFile(path,Origin.Backup,cause!="protected");
        if(cause=="external")File.WriteAllText(path,"volume 0.8");
        if(cause=="readonly")File.SetAttributes(path,FileAttributes.ReadOnly);
        var expected=File.ReadAllBytes(path);
        var store=new SafeStore(dir,()=>cause=="running");
        try
        {
            Assert.Throws<IOException>(()=>store.Commit([new(file,"volume 0.2"u8.ToArray())]));
            Assert.Equal(expected,File.ReadAllBytes(path));
        }
        finally{File.SetAttributes(path,FileAttributes.Normal);}
    }

    [Fact]
    public void CurrentShareCodeIsInteroperable()
    {
        // Independent public cs2-v1 example from akiver/csgo-sharecode.
        const string example="CSvbPubOq37zTGqtsPTP5QTrp5CB4xFXiKRLfzJsm49ZRe";
        var values=CrosshairCode.Decode(example);
        Assert.Equal(example,CrosshairCode.Encode(values));
        values["cl_crosshair_gap"]="-86";
        values["cl_crosshaircolor_a"]="67";
        values["cl_ironsight_dot_scale"]="1.12";
        Assert.Equal(values,CrosshairCode.Decode(CrosshairCode.Encode(values)));
        Assert.Throws<FormatException>(()=>CrosshairCode.Decode(example[..^1]+"A"));
    }
}
