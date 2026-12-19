using System.Text;
namespace CFGManager.Core.Tests;

public class PracticeTests
{
    [Theory]
    [InlineData(65001,false)]
    [InlineData(65001,true)]
    [InlineData(1200,true)]
    [InlineData(1201,true)]
    public void LosslessScriptEditing(int code,bool bom)
    {
        var enc=Encoding.GetEncoding(code);
        byte[] Bytes(string text)=>[..bom?enc.GetPreamble():Array.Empty<byte>(),..enc.GetBytes(text)];
        const string raw="  sv_cheats \"1\" // 注释\r\nalias t \"a;b\"\nunknown x\r//sv_showimpacts 2\n";
        var file=ConfigDocument.Parse(Bytes(raw),ConfigFormat.Commands);
        var m=new ScriptText(file.Source);
        m.EditText(raw.ReplaceLineEndings("\r\n"));
        m.Toggle(0);m.Toggle(0);m.Move(0,1);m.Move(1,-1);
        Assert.Equal(Bytes(raw),file.ScriptBytes(m.ToString()));
        m.Number(0,"0");m.Number(3,"3");m.Toggle(3);
        Assert.Equal(Bytes(raw.Replace("\"1\"","\"0\"").Replace("//sv_showimpacts 2","sv_showimpacts 3")),file.ScriptBytes(m.ToString()));
        Assert.Contains("unknown x",m.Diff(raw));
        Assert.Throws<ArgumentException>(()=>m.Number(0,"1; quit"));
        Assert.Throws<InvalidOperationException>(()=>file.ScriptBytes("echo \"broken"));
    }

    [Fact]
    public void ManualEditingKeepsMixedLineEndingsAndAppendStyle()
    {
        var m=new ScriptText("a\nb\r\nc\rd");
        m.EditText("a\r\nadded\r\nb\r\nc\r\nd");
        Assert.Equal("a\nadded\nb\r\nc\rd",m.ToString());
        m.EditText("a\r\nb\r\nc\r\nd");
        m.Duplicate(2);
        m.Append(["bot_kick","echo hello"]);
        Assert.Equal("a\nb\r\nc\nc\rd\nbot_kick\necho hello",m.ToString());
        var t=new ScriptText("first\r\n");
        t.Append(["a","b"]);
        Assert.Equal("first\r\na\r\nb\r\n",t.ToString());
        Assert.Null(ScriptText.Describe("sv_cheats 1;bot_stop 0").Number);
        Assert.Contains("落点",ScriptText.Describe("sv_grenade_trajectory_prac_pipreview 1").Title);
        Assert.DoesNotContain(Practice.Commands,c=>c.Name=="sv_grenade_trajectory");
    }

    [Fact]
    public void IdentifyByContentsAndResolveReferencesWithoutExecuting()
    {
        var root=Directory.CreateTempSubdirectory();
        var path=Path.Combine(root.FullName,"sandbox.cfg");
        var nested=Path.Combine(root.FullName,"extra one.cfg");
        try
        {
            File.WriteAllText(path,"sensitivity 2;bind w +forward");
            Assert.False(Practice.Detect(new(path,Origin.Custom)));
            string source="bot_stop 1;exec \"extra one\"; exec missing.cfg; //exec ignored\nexec ../outside";
            File.WriteAllText(path,source);
            File.WriteAllText(nested,"exec sandbox");
            Assert.True(Practice.Detect(new(path,Origin.Custom)));
            var refs=Practice.References(source,path,root.FullName).ToList();
            Assert.Equal(3,refs.Count);
            Assert.Contains("已找到",refs[0]);Assert.Contains("未在",refs[1]);Assert.Contains("未检查",refs[2]);
            Assert.Equal(source,File.ReadAllText(path));
        }
        finally{File.Delete(path);File.Delete(nested);root.Delete();}
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(2)]
    public void ScreenTransformIsInDevicePixels(double dpi)
    {
        var p=CrosshairScale.Compute(2560,1440,1280,960,true,960,8,2,4);
        var (x,y)=p.Transform(dpi,dpi,1);
        Assert.Equal(16,p.Length*x*dpi,6);Assert.Equal(12,p.Length*y*dpi,6);
        Assert.Equal(4,p.Thickness*x*dpi,6);Assert.Equal(3,p.Thickness*y*dpi,6);
        Assert.Equal(8,p.Gap*x*dpi,6);Assert.Equal(6,p.Gap*y*dpi,6);
        var fit=CrosshairScale.Compute(2560,1440,1280,960,false,960,8,2,4);
        Assert.Equal(1.5,fit.X);Assert.Equal(fit.X,fit.Y);
    }

    [Theory]
    [InlineData(1.5)]
    [InlineData(1.125)]
    [InlineData(0.75)]
    [InlineData(1.33333333)]
    public void SnapOppositeBarsToMatchingDevicePixels(double scale)
    {
        foreach(double thickness in new[]{1d,2d,3d,5d})
        {
            var center=CrosshairScale.Snap(-thickness/2,thickness,scale);
            var left=CrosshairScale.Snap(-11,8,scale);
            var right=CrosshairScale.Snap(3,8,scale);
            Assert.Equal(left.Size,right.Size);
            Assert.Equal(-right.Start,left.Start+left.Size,6);
            Assert.InRange(center.Size*scale,1,thickness*scale+0.5);
            foreach(var n in new[]{center.Start,center.Size,left.Start,left.Size,right.Start})
                Assert.Equal(Math.Round(n*scale),n*scale,6);
        }
    }

    [Fact]
    public void ScaleReferenceBeforeStretchAndEstimateLegacyIndividually()
    {
        var p=CrosshairScale.Compute(2560,1440,2560,1440,true,720,8,2,4);
        Assert.Equal(16,p.Length);Assert.Equal(4,p.Thickness);Assert.Equal(8,p.Gap);
        var old=CrosshairScale.Compute(1920,1080,1920,1080,true,1080,2.5,1,-3,true,true,true);
        Assert.Equal(6,old.Length);Assert.Equal(2,old.Thickness);Assert.Equal(2,old.Gap);
        var mixed=CrosshairScale.Compute(1920,1080,1280,960,true,960,7,1,-3,false,true,true);
        Assert.Equal(7,mixed.Length);Assert.Equal(2,mixed.Thickness);
        Assert.Equal(1,CrosshairScale.Compute(1920,1080,1280,720,true,1440,6,0,1).Thickness);
    }
}
