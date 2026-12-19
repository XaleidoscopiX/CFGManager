using System.Text;

namespace CFGManager.Core.Tests;

public class SyntaxTests
{
    private static ConfigDocument Read(string text, ConfigFormat format = ConfigFormat.Commands)
        => ConfigDocument.Parse(Encoding.UTF8.GetBytes(text), format);

    [Fact]
    public void QuotedSeparatorsAndCommentsNeverSplitAliasOrComplexBind()
    {
        const string source = """
            // bind X "ignored";echo nope
            alias "demo" "echo \"hi\"; echo // ok"; bind "J" "+jump;demo" // ;alias nope
            bind "\" "demo"; clip_custom a b; echo "https://example.invalid"
            """;
        var doc = Read(source);
        Assert.True(doc.CanEdit);
        Assert.Equal(["alias", "bind", "bind", "clip_custom", "echo"], doc.Entries.Select(e => e.Name.Text));
        Assert.Equal("echo \\\"hi\\\"; echo // ok", doc.Entries[0].Arguments[1].Text);
        Assert.Equal("+jump;demo", doc.Entries[1].Arguments[1].Text);
        Assert.Equal("\\", doc.Entries[2].Arguments[0].Text);
        Assert.Equal(3, doc.Entries[3].Name.Line);
        Assert.Equal("https://example.invalid", doc.Entries[4].Arguments[0].Text);
        Assert.Equal(Encoding.UTF8.GetBytes(source), doc.ToBytes());
    }

    [Fact]
    public void DuplicateAssignmentsAreOrderedAndIndividuallyAddressable()
    {
        const string source = "volume 0.150; volume \"0.150\"// note\nvolume 0.150";
        var doc = Read(source);
        Assert.Equal(3, doc.Entries.Count);
        Assert.Equal("volume 0.150; volume \"0.2\"// note\nvolume 0.150",
            doc.WithScalar(1, "0.2").Source);
    }

    [Fact]
    public void UnclosedQuoteRecoversOnNextLineAndProtectsWholeDocument()
    {
        const string source = "echo ok\r\nbind \"J\" \"broken; next 1\rsensitivity 0.27";
        var doc = Read(source);
        Assert.False(doc.CanEdit);
        Assert.Equal(Issue.UnterminatedQuote, Assert.Single(doc.Diagnostics).Code);
        Assert.Equal(2, doc.Diagnostics[0].Line);
        Assert.Equal("sensitivity", doc.Entries[^1].Name.Text);
        Assert.Equal(3, doc.Entries[^1].Name.Line);
        Assert.Throws<InvalidOperationException>(() => doc.WithScalar(2, "1"));
        Assert.Equal(Encoding.UTF8.GetBytes(source), doc.ToBytes());
    }

    [Fact]
    public void ReadStructuredDataIncludingEmptyBlocksRepeatedKeysAndBackslash()
    {
        const string source = """
            "config" {
                empty {}
                "bindings" { "\" "echo x; echo y" "J" "" }
                convars { "custom$8" "0.004000" custom$8 1 // comment
                         "unknown" "{//}" }
            }
            """;
        var doc = Read(source, ConfigFormat.KeyValues);
        Assert.True(doc.CanEdit);
        Assert.Equal(5, doc.Entries.Count);
        Assert.Equal(["config", "bindings"], doc.Entries[0].Scope);
        Assert.Equal("\\", doc.Entries[0].Name.Text);
        Assert.Equal("", doc.Entries[1].Arguments[0].Text);
        Assert.Equal(["config", "convars"], doc.Entries[2].Scope);
        Assert.Equal("custom$8", doc.Entries[2].Name.Text);
        Assert.Equal("{//}", doc.Entries[4].Arguments[0].Text);
        Assert.Equal(source.Replace("custom$8 1", "custom$8 2"), doc.WithScalar(3, "2").Source);
    }

    [Fact]
    public void OnlyRequestedVideoFieldChanges()
    {
        const string video = "\"video.cfg\" { \"setting.defaultres\" \"1600\" \"DeviceID\" \"sample\" }";
        var doc = Read(video, ConfigFormat.KeyValues);
        Assert.Equal(video.Replace("1600", "1920"), doc.WithScalar(0, "1920").Source);
    }

    [Theory]
    [InlineData("root { orphan }", Issue.MissingValue)]
    [InlineData("root { k v", Issue.MissingBrace)]
    [InlineData("root { k \"oops\n}", Issue.UnterminatedQuote)]
    [InlineData("}", Issue.UnexpectedToken)]
    [InlineData("{ k v }", Issue.UnexpectedToken)]
    public void BrokenTreeIsReadOnly(string source, Issue type)
    {
        var doc = Read(source, ConfigFormat.KeyValues);
        Assert.False(doc.CanEdit);
        Assert.Contains(doc.Diagnostics, d => d.Code == type);
        Assert.Equal(Encoding.UTF8.GetBytes(source), doc.ToBytes());
    }

    [Fact]
    public void ExcessiveDepthFailsSafely()
    {
        var doc = Read(string.Concat(Enumerable.Repeat("k{", 2000)), ConfigFormat.KeyValues);
        Assert.False(doc.CanEdit);
        Assert.Equal(Issue.ExcessiveNesting, Assert.Single(doc.Diagnostics).Code);
    }
}
