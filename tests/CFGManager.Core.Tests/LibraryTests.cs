using System.Text.Json;
using System.Text;
namespace CFGManager.Core.Tests;

public sealed class LibraryTests : IDisposable
{
    readonly DirectoryInfo sandbox=Directory.CreateTempSubdirectory("cfg-library-");
    string New(string relative,string content)
    {
        var path=Path.GetFullPath(Path.Combine(sandbox.FullName,relative));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path,content);
        return path;
    }
    public void Dispose()
    {
        if(sandbox.Parent?.FullName==Path.TrimEndingDirectorySeparator(Path.GetTempPath()) && sandbox.Name.StartsWith("cfg-library-"))
            sandbox.Delete(true);
    }
    [Fact]
    public void ReadNicknamesOnlyNeverLoginOrPrivateFields()
    {
        var id=(0x01100001UL<<32)|27;
        var path=New("config/loginusers.vdf","users { "+id+" { AccountName secret PersonaName \"青 蓝\" Other field } }");
        var before=File.ReadAllBytes(path);
        var names=Library.Nicknames(sandbox.FullName);
        Assert.Equal("青 蓝",Assert.Single(names).Value);
        Assert.Equal("27",names.Keys.Single());
        Assert.Equal(before,File.ReadAllBytes(path));
        Assert.Empty(Library.Nicknames("missing"));
        New("config/loginusers.vdf","users { "+id+" { AccountName private } }");
        Assert.Empty(Library.Nicknames(sandbox.FullName));
        New("config/loginusers.vdf","users { "+id+" { PersonaName \"broken }");
        Assert.Empty(Library.Nicknames(sandbox.FullName));
    }
    [Fact]
    public void LibraryIsOptInSortedPersistsAndRemovalDoesNotTouchFile()
    {
        var f1=New("demo-a/aim.cfg","volume 0.5");
        var f2=New("demo-b/aim.cfg","volume 0.3");
        var unselected=New("demo-b/other.cfg","volume 0.1");
        File.SetLastWriteTimeUtc(f2,new DateTime(2026,2,4,13,24,0,DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(f1,new DateTime(2026,2,2,13,24,0,DateTimeKind.Utc));
        var library=new Library();
        var matches=Library.Candidates([f1,f2,f2,unselected],[],true);
        Assert.Equal([unselected,f2,f1],matches.Select(m=>m.Key));
        Assert.Empty(library.Items);
        Assert.Empty(library.Open("","",[],out _).Files);
        library.Add(matches.Skip(1));library.Add(matches.Skip(1));
        var copy=JsonSerializer.Deserialize<Library>(JsonSerializer.Serialize(library))!;
        Assert.Equal(2,copy.Items.Count);
        Assert.Equal(f2,copy.Selected!.Key);
        Assert.Equal(2,copy.Open("","",[],out _).Files.Count);
        var stamp=File.GetLastWriteTimeUtc(f2);
        copy.Remove(copy.Selected);
        Assert.Equal(f1,Assert.Single(copy.Open("","",[],out _).Files).Path);
        Assert.Equal("volume 0.3",File.ReadAllText(f2));
        Assert.Equal(stamp,File.GetLastWriteTimeUtc(f2));
        copy.Remove(copy.Selected!);
        Assert.Empty(copy.Items);
    }

    [Fact]
    public void AccountGroupsAreSnapshotsAndNeverIncludeOtherAccounts()
    {
        var dir=Path.Combine("userdata","84","730","local","cfg");
        var first=New(Path.Combine(dir,Workspace.Official[1]),"config { convars { sensitivity 1 } }");
        var keys=New(Path.Combine(dir,Workspace.Official[0]),"config { bindings { J +jump } }");
        var other=New(Path.Combine("userdata","28","730","local","cfg",Workspace.Official[1]),"config { convars { sensitivity 2 } }");
        var paths=Library.Discover(sandbox.FullName,"","",[]);
        var group=Assert.Single(paths,x=>x.Group);
        Assert.Equal("84",group.AccountId);
        Assert.True(group.Contains(first)&&group.Contains(keys));
        var lib=new Library();
        lib.Add([group,paths.Single(i=>i.Key==other)]);
        New(Path.Combine(dir,Workspace.Official[3]),"video.cfg { setting.fullscreen 0 }");
        var files=lib.Open(sandbox.FullName,"",[],out _).Files;
        Assert.Equal(2,files.Count);
        Assert.DoesNotContain(files,x=>x.Path==other);
    }
    [Fact]
    public void NonImportedScriptsMayWarnButAreNeverWriteTargets()
    {
        var a=New("game/autoexec.cfg","exec aim");
        var b=New("game/aim.cfg","sensitivity 1");
        var c=New("manual.cfg","sensitivity 2");
        var game=Path.GetDirectoryName(a)!;
        var library=new Library();
        library.Add(Library.Candidates([c],[],true));
        var opened=library.Open("",game,[],out var context);
        Assert.Equal(c,Assert.Single(opened.Files).Path);
        Assert.Single(context.Warnings(["sensitivity"]));
        Assert.Contains(context.Files,f=>f.Path==b);
        Assert.DoesNotContain(opened.Files,f=>f.Path==a||f.Path==b);
    }

    [Theory]
    [InlineData("1","1",0)]
    [InlineData("1","0",0)]
    [InlineData("0","1",1)]
    [InlineData("0","0",2)]
    [InlineData(null,"0",-1)]
    [InlineData("1",null,-1)]
    [InlineData("9","1",-1)]
    public void DecodeAndKeepDisplayState(string? full,string? border,int expected)
    {
        Assert.Equal(expected,VideoOptions.DisplayIndex(full,border));
        if(expected!=-1)Assert.Equal((full!,border!),VideoOptions.DisplayValues(expected,full,border));
    }

    [Fact]
    public void AntiAliasOptionsAreMutuallyExclusive()
    {
        for(int i=0;i<5;i++)
        {
            var (msaa,cmaa)=VideoOptions.SampleValues(i);
            Assert.Equal(i,VideoOptions.SampleIndex(msaa,cmaa));
        }
        Assert.Equal(-1,VideoOptions.SampleIndex("8","1"));
        Assert.Equal(-1,VideoOptions.SampleIndex("0",null));
    }

    [Fact]
    public void InsertOnlyWhenExplicitAndDoNotNormalizeOtherFields()
    {
        string settings="\"video.cfg\"\r\n{\r\n \"setting.fullscreen\" \"1\"\r\n \"setting.nowindowborder\" \"1\"\r\n \"setting.mat_vsync\" \"0\"\r\n}";
        var file=new ConfigFile(New("cs2_video.txt",settings),Origin.Official);
        var saved=file.Apply(new Dictionary<string,string>{{"setting.mat_vsync","1"}});
        Assert.Equal(settings.Replace("vsync\" \"0","vsync\" \"1"),saved.Source);
        Assert.DoesNotContain("cmaa",saved.Source);
        var changed=file.Apply(new Dictionary<string,string>{{"setting.r_csgo_cmaa_enable","1"},{"setting.msaa_samples","0"}});
        Assert.Equal(5,changed.Entries.Count);
        Assert.Contains("cmaa",changed.Source);
        Assert.Equal(settings,File.ReadAllText(file.Path));
    }

    [Fact]
    public void ReferenceValuesNeverPopulateUneditedInputs()
    {
        var path=New("cs2_user_convars_0_slot0.vcfg","config { convars { sensitivity 1.2500000 } }");
        var file=new ConfigFile(path,Origin.Official);
        Assert.True(Catalog.Fields["m_yaw"].Advanced);
        Assert.Equal("0.022",Catalog.Fields["m_yaw"].Reference);
        Assert.False(Catalog.Fields["sensitivity"].Valid("8.1"));
        Assert.True(Catalog.Fields["sensitivity_y_scale"].Valid("0"));
        Assert.False(Catalog.Fields["sensitivity_y_scale"].Valid("3"));
        Assert.Single(file.Apply(new Dictionary<string,string>{{"sensitivity","1.45"}}).Entries);
        var doc=file.Apply(new Dictionary<string,string>{{"m_yaw","0.022"}});
        Assert.Equal(2,doc.Entries.Count);Assert.Contains("1.2500000",doc.Source);
        Assert.DoesNotContain("m_pitch",doc.Source);
        Assert.False(file.Supports("setting.fullscreen"));
    }
}
