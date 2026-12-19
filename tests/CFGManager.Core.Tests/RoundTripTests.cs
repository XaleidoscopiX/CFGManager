using System.Text;

namespace CFGManager.Core.Tests;

public class RoundTripTests
{
    // Invented fixtures only. Never read Steam directories, environment data or player files.
    private const string Script = "// 示例 🐟\r\n  sensitivity\t\"0.70000000000013\" ; alias test \"echo ok; echo end\" // 备注\n" +
        "custom_widget\t123.00001000\rbind \"F12\" \"test\"";
    private const string Tree = "\"demo\" {\r\n\t\"convars\" { // 🏠\n" +
        "\"sensitivity\"  \"0.70000000000013\"  \r\"unknown$9\" \"123.00001000\" }\n}\r\n";

    [Theory]
    [InlineData(TextFormat.Utf8)]
    [InlineData(TextFormat.Utf8Bom)]
    [InlineData(TextFormat.Utf16Le)]
    [InlineData(TextFormat.Utf16Be)]
    public void SingleEditChangesOnlyChosenBytes(TextFormat kind)
    {
        Encoding enc = kind switch
        {
            TextFormat.Utf8 => new UTF8Encoding(false),
            TextFormat.Utf8Bom => Encoding.UTF8,
            TextFormat.Utf16Le => Encoding.Unicode,
            _ => Encoding.BigEndianUnicode
        };
        byte[] Encode(string s) => [..enc.GetPreamble(), ..enc.GetBytes(s)];
        foreach (var (text, format) in new[] { (Script, ConfigFormat.Commands), (Tree, ConfigFormat.KeyValues) })
        {
            var before = Encode(text);
            var document = ConfigDocument.Parse(before, format);
            Assert.Equal(kind, document.EncodingKind);
            Assert.True(document.CanEdit);
            Assert.Equal(before, document.ToBytes());
            Assert.Same(document, document.WithScalar(0, "0.70000000000013"));
            var edited = document.WithScalar(0, "0.12500");
            Assert.Equal(Encode(text.Replace("0.70000000000013", "0.12500")), edited.ToBytes());
            Assert.Equal("0.12500", edited.Entries[0].Arguments.Single().Text);
            Assert.Equal(before, document.ToBytes());
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \t \r\n")]
    [InlineData("// Only a comment\n")]
    [InlineData("\uFEFF")]
    public void EmptyDocumentsAreStable(string source)
    {
        foreach (var format in Enum.GetValues<ConfigFormat>())
        {
            var input = Encoding.UTF8.GetBytes(source);
            var doc = ConfigDocument.Parse(input, format);
            Assert.Empty(doc.Entries);
            Assert.Empty(doc.Diagnostics);
            Assert.Equal(input, doc.ToBytes());
        }
    }

    [Fact]
    public void BadEncodingOrBinaryStaysOpaque()
    {
        byte[][] invalid = [[0x81, 0xfe], [0, 0x61], [0xff, 0xfe, 0x32], [0xef, 0xbb, 0xbf, 0xc0]];
        foreach (var bytes in invalid)
        {
            var doc = ConfigDocument.Parse(bytes, ConfigFormat.Commands);
            Assert.Equal(Issue.UnsupportedEncoding, Assert.Single(doc.Diagnostics).Code);
            Assert.False(doc.CanEdit);
            Assert.Empty(doc.Entries);
            Assert.Throws<InvalidOperationException>(() => doc.WithScalar(0, "1"));
            Assert.Equal(bytes, doc.ToBytes());
        }
    }

    [Fact]
    public void CallerCannotOverwriteOriginalThroughInputOrOutput()
    {
        var input = "volume 0.27"u8.ToArray();
        var doc = ConfigDocument.Parse(input, ConfigFormat.Commands);
        input[0] = 0;
        doc.ToBytes()[1] = 0;
        Assert.Equal("volume 0.27"u8.ToArray(), doc.ToBytes());
    }

    [Theory]
    [InlineData("1;quit")]
    [InlineData("2\nexec test")]
    [InlineData("0\"")]
    [InlineData("1e99999")]
    [InlineData("1,2")]
    [InlineData("NaN")]
    [InlineData("")]
    public void RejectNonScalarReplacement(string replacement)
    {
        var doc = ConfigDocument.Parse("volume 0.37"u8, ConfigFormat.Commands);
        Assert.Throws<ArgumentException>(() => doc.WithScalar(0, replacement));
        Assert.Equal("volume 0.37", doc.Source);
    }

    [Fact]
    public void RandomBytesRoundTripWithoutDecodingLoss()
    {
        var random = new Random(42);
        foreach (var format in Enum.GetValues<ConfigFormat>())
        for (int i = 0; i < 250; i++)
        {
            var bytes = new byte[i];
            random.NextBytes(bytes);
            if (i % 2 == 0)
                for (int n = 0; n < i; n++) bytes[n] = (byte)"a ;/\n\r{}\"\\ \t0"[random.Next(13)];
            Assert.Equal(bytes, ConfigDocument.Parse(bytes, format).ToBytes());
        }
    }
}
