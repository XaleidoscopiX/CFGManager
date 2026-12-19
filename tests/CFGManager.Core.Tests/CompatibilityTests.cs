using System.Text;

namespace CFGManager.Core.Tests;

public class CompatibilityTests
{
    [Theory]
    [InlineData("cl_cmdrate", Issue.Removed)]
    [InlineData("CL_UPDATERATE", Issue.Removed)]
    [InlineData("net_graph", Issue.Removed)]
    [InlineData("zoom_sensitivity_ratio_mouse", Issue.Renamed)]
    [InlineData("cl_righthand", Issue.Legacy)]
    [InlineData("cl_crosshairgap", Issue.Legacy)]
    [InlineData("cl_crosshair_outlinethickness", Issue.Unverified)]
    public void RecognizeAndProtectOldFieldsInEitherFormat(string name, Issue issue)
    {
        foreach (var format in Enum.GetValues<ConfigFormat>())
        {
            string source = format == ConfigFormat.Commands
                ? $"// test\n{name} 1"
                : $"root {{ convars {{\n\"{name}\" \"1\" }} }}";
            var bytes = Encoding.UTF8.GetBytes(source);
            var doc = ConfigDocument.Parse(bytes, format);
            var diagnostic = Assert.Single(doc.Diagnostics);
            Assert.Equal(issue, diagnostic.Code);
            Assert.Equal(2, diagnostic.Line);
            Assert.Throws<InvalidOperationException>(() => doc.WithScalar(0, "2"));
            Assert.Equal(bytes, doc.ToBytes());
        }
    }

    [Fact]
    public void DetectMixedGenerationsWithoutConvertingEitherOrRoundingOtherValues()
    {
        const string source = "cl_crosshairsize 3.2500; cl_crosshair_length 9; cl_crosshairsize 4\n" +
            "zoom_sensitivity_ratio 1.0050003; volume 0.7330";
        var doc = ConfigDocument.Parse(Encoding.UTF8.GetBytes(source), ConfigFormat.Commands);
        Assert.Equal(2, doc.Diagnostics.Count(d => d.Code == Issue.MixedCrosshair));
        var changed = doc.WithScalar(4, "0.20");
        Assert.Equal(source.Replace("0.7330", "0.20"), changed.Source);
        Assert.Equal(doc.Diagnostics, changed.Diagnostics);
        Assert.Equal(source, doc.Source);
    }

    [Fact]
    public void IgnoreTextInCommentsAliasesAndUnknownCommands()
    {
        var doc = ConfigDocument.Parse("""
            alias "demo" "cl_cmdrate 11;unbindall"
            echo "cl_righthand"; // net_graph 1
            my_cl_crosshairsize 42
            cl_crosshair_length 7
            """u8, ConfigFormat.Commands);
        Assert.Empty(doc.Diagnostics);
        Assert.Throws<InvalidOperationException>(() => doc.WithScalar(0, "1"));
    }

    [Fact]
    public void FlagUnbindAllAndSimpleLegacyBindingsWithoutExecutingAnything()
    {
        var doc = ConfigDocument.Parse("unbindall;bind U +moveleft; bind Y \"<unbound>\"; bind P +sprint"u8,
            ConfigFormat.Commands);
        Assert.Equal([Issue.UnbindAll, Issue.Renamed, Issue.UnboundMarker], doc.Diagnostics.Select(d => d.Code));
        Assert.Equal("+moveleft", doc.Entries[1].Arguments[1].Text);
    }

    [Fact]
    public void DistinguishActionFromKeyNameInStructuredBindings()
    {
        var doc = ConfigDocument.Parse("demo { bindings { net_graph slot6 U +speed } }"u8,
            ConfigFormat.KeyValues);
        Assert.Equal(Issue.Renamed, Assert.Single(doc.Diagnostics).Code);
    }

    [Fact]
    public void RepeatedGroupNamesDoNotCreateConflictsAcrossBlocks()
    {
        var doc = ConfigDocument.Parse(
            "demo { profile { cl_crosshairgap 1 } profile { cl_crosshair_gap 7 } }"u8,
            ConfigFormat.KeyValues);
        Assert.Equal(Issue.Legacy, Assert.Single(doc.Diagnostics).Code);
    }

    [Fact]
    public void NestedBlocksDoNotHideConflictsWithinParent()
    {
        var doc = ConfigDocument.Parse(
            "demo { cl_crosshairgap 1 sub {} CL_CROSSHAIR_GAP 7 }"u8,
            ConfigFormat.KeyValues);
        Assert.Contains(doc.Diagnostics, issue => issue.Code == Issue.MixedCrosshair);
    }
}
