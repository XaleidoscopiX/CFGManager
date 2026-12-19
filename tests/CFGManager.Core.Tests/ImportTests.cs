using System.Text;
namespace CFGManager.Core.Tests;

public class ImportTests
{
    [Fact]
    public void MixedPasteSeparatesLaunchAndOldCommands()
    {
        var p=ImportPlan.Parse("""
            viewmodel_fov 68; viewmodel_offset_x 2.5; viewmodel_offset_y 0; viewmodel_offset_z -1.5;
            -freq 360 -novid -console +fps_max 999
            +exec test; cl_crosshairsize 3; cl_bob_lower_amt 5
            bind "KP_2" "buy vest; buy flashbang"; volume "0.34" // test
            sensitivity 1.44 -high +exec config
            """);
        Assert.Equal(7,p.Values.Count);
        Assert.Equal("-1.5",p.Values["viewmodel_offset_z"]);
        Assert.Equal("buy vest; buy flashbang",p.Values["bind:KP_2"]);
        Assert.DoesNotContain("fps_max",p.Values.Keys);
        Assert.Equal(5,p.Notices.Count);
    }
    [Fact]
    public void ClearIsExpandedOnlyForRecordedKeysWithoutIncomingBindings()
    {
        var plan=ImportPlan.Parse("bind w +jump; unbindall; bind W +forward; unbind A; volume 0.2; volume 0.5");
        Assert.True(plan.ClearAll);
        Assert.Equal(["bind:B"],plan.ClearCandidates(["bind:A","bind:W","bind:B","volume"]));
        Assert.Equal("+forward",plan.Values["bind:W"]);
        Assert.Equal(Bindings.Clear,plan.Values["bind:A"]);
        Assert.Equal("0.5",plan.Values["volume"]);
    }
    [Fact]
    public void PlayerFieldsAndCodesValidate()
    {
        Assert.Equal(6,PlayerPreset.Top.Length);
        foreach(var p in PlayerPreset.Top)
        {
            Assert.All(p.Values,item=>Assert.True(Catalog.Fields[item.Key].Valid(item.Value)));
            var plan=ImportPlan.Parse(CrosshairCode.Encode(p.Values)+"\nvolume 0.4");
            Assert.Empty(plan.Notices);
            foreach(var pair in p.Values.Where(x=>x.Key.StartsWith("cl_")))
                Assert.True(Catalog.Same(pair.Value,plan.Values[pair.Key]));
        }
    }
    [Fact]
    public void DescribeWithoutExpandingAliases()
    {
        var d=ConfigDocument.Parse("alias loop loop;alias aim \"slot7;loop\""u8,ConfigFormat.Commands);
        Assert.Contains("别名 aim",Bindings.Describe("aim; toggle cl_radar_scale 0.4 1",d));
        Assert.Contains("切换",Bindings.Describe("toggle volume 0 1"));
        Assert.Contains("foo",Bindings.Describe("foo 123"));
        Assert.Contains("购买",Bindings.Describe("buy vest; buy ak47"));
        Assert.NotEmpty(Bindings.Warning("slot1; +moveleft"));
        Assert.NotEmpty(Bindings.Warning("+attack; +jump"));
        Assert.True(Catalog.Actions.Count>100);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ManualEditStaysOneBindingAndKeepsOriginalContext(bool kv)
    {
        var dir=Directory.CreateTempSubdirectory();
        var path=Path.Combine(dir.FullName,kv?Workspace.Official[0]:"test.cfg");
        try
        {
            var text=kv?"config { bindings { \"K\" \"unknown\" // note\r\n \"Z\" \"other\" } }":
                "alias x \"say ok\"; bind K unknown // note\r\nbind Z other";
            File.WriteAllText(path,text,Encoding.Unicode);
            var f=new ConfigFile(path,kv?Origin.Official:Origin.Custom);
            const string action="say \"Hello\";toggle cl_radar_scale 0.4 1; exec test";
            var updated=f.Apply(new Dictionary<string,string>{{"bind:K",action},{"bind:;","+moveleft"}},true);
            Assert.Equal(TextFormat.Utf16Le,updated.EncodingKind);
            Assert.Contains("// note\r\n",updated.Source);
            Assert.Equal(f.Original.Entries.Count+1,updated.Entries.Count);
            File.WriteAllBytes(path,updated.ToBytes());
            var changed=new ConfigFile(path,f.Origin);
            Assert.Equal(action,changed.Effective["bind:K"].Value);
            Assert.Equal("other",changed.Effective["bind:Z"].Value);
            Assert.Equal("+moveleft",changed.Effective["bind:;"].Value);
            Assert.Throws<InvalidOperationException>(()=>changed.Apply(new Dictionary<string,string>{{"bind:K","jump\nquit"}},true));
            var removed=changed.Apply(new Dictionary<string,string>{{"bind:K",Bindings.Clear}},true);
            Assert.Contains(kv?"\"<unbound>\"":"unbind \"K\"",removed.Source);
            Assert.Contains("// note\r\n",removed.Source);
        }
        finally{File.Delete(path);dir.Delete();}
    }

    [Fact]
    public void InsertInEmptyBindingsNotInComment()
    {
        var dir=Directory.CreateTempSubdirectory();
        var path=Path.Combine(dir.FullName,Workspace.Official[0]);
        try
        {
            File.WriteAllText(path,"config { // bindings { }\r\n \"bindings\" { // keep\r\n } }");
            var f=new ConfigFile(path,Origin.Official);
            Assert.True(f.CanStage("bind:KP_4"));
            var after=f.Apply(new Dictionary<string,string>{{"bind:KP_4","toggle volume 0 1"},{"bind:KP_6","say \"hi\""}},true);
            Assert.Equal(2,after.Entries.Count);
            Assert.All(after.Entries,e=>Assert.Equal("bindings",e.Scope.Last()));
            Assert.Contains("// bindings { }\r\n",after.Source);
            Assert.Contains("// keep\r\n",after.Source);
        }
        finally{File.Delete(path);dir.Delete();}
    }

    [Fact]
    public void CannotEscapeSingleBindingOrLoseBackslash()
    {
        var dir=Directory.CreateTempSubdirectory();
        var path=Path.Combine(dir.FullName,"actions.cfg");
        try
        {
            File.WriteAllText(path,"// sample\n");
            var f=new ConfigFile(path,Origin.Custom);
            const string action="say \"Hi\"; say \"ok\"; //test";
            var after=f.Apply(new Dictionary<string,string>{{"bind:\\",action}},true);
            File.WriteAllBytes(path,after.ToBytes());
            var changed=new ConfigFile(path,Origin.Custom);
            Assert.Single(changed.Original.Entries);
            Assert.Equal(action,changed.Effective["bind:\\"].Value);
            var removed=changed.Apply(new Dictionary<string,string>{{"bind:\\",Bindings.Clear}},true);
            Assert.Equal("unbind",removed.Entries.Single().Name.Text);
        }
        finally{File.Delete(path);dir.Delete();}
    }
}
