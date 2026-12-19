using System.Text;

namespace CFGManager.Core;

public enum ConfigFormat { Commands, KeyValues }
public enum TextFormat { Utf8, Utf8Bom, Utf16Le, Utf16Be, Unsupported }
public enum Issue
{
    UnsupportedEncoding, UnterminatedQuote, UnexpectedToken, MissingValue, MissingBrace,
    ExcessiveNesting, Legacy, Renamed, Removed, Unverified, MixedCrosshair, UnbindAll, UnboundMarker
}

public sealed record Diagnostic(Issue Code, int Line, string Message);

// Offsets refer to the unchanged .NET string. A token's range excludes its surrounding quotes.
// Text keeps source escapes verbatim. No token is ever executed or expanded.
public readonly record struct Token(string Text, int Offset, int Line, bool Quoted);

public sealed record Entry(IReadOnlyList<string> Scope, Token Name, IReadOnlyList<Token> Arguments);

public sealed class ConfigDocument
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly UnicodeEncoding Le = new(false, true, true);
    private static readonly UnicodeEncoding Be = new(true, true, true);
    private readonly byte[] original;
    private readonly Encoding? encoding;
    private readonly int prefixLength;

    public ConfigFormat Format { get; }
    public TextFormat EncodingKind { get; }
    public string Source { get; }
    public IReadOnlyList<Entry> Entries { get; }
    public IReadOnlyList<Diagnostic> Diagnostics { get; }
    public bool CanEdit { get; }

    public static ConfigDocument Parse(ReadOnlySpan<byte> bytes, ConfigFormat format)
    {
        if (!Enum.IsDefined(format))
            throw new ArgumentOutOfRangeException(nameof(format));
        return new ConfigDocument(bytes.ToArray(), format);
    }

    private ConfigDocument(byte[] bytes, ConfigFormat format)
    {
        original = bytes;
        Format = format;
        (EncodingKind, encoding, prefixLength) = Detect(bytes);
        try
        {
            Source = encoding.GetString(bytes.AsSpan(prefixLength));
            if (Source.Contains('\0'))
                throw new DecoderFallbackException();
        }
        catch (DecoderFallbackException)
        {
            EncodingKind = TextFormat.Unsupported;
            Source = "";
            Entries = Array.Empty<Entry>();
            Diagnostics = Array.AsReadOnly<Diagnostic>([
                new(Issue.UnsupportedEncoding, 1, "编码无法可靠识别或包含空字符，已保留原始字节并禁用编辑。")
            ]);
            return;
        }

        var issues = new List<Diagnostic>();
        var entries = Parser.Read(Source, format, issues);
        CanEdit = issues.Count == 0;
        Compatibility.Inspect(entries, format, issues);
        Entries = entries.AsReadOnly();
        Diagnostics = issues.AsReadOnly();
    }

    private static (TextFormat, Encoding, int) Detect(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(Encoding.UTF8.Preamble)) return (TextFormat.Utf8Bom, Utf8, 3);
        if (bytes.StartsWith(Le.Preamble)) return (TextFormat.Utf16Le, Le, 2);
        if (bytes.StartsWith(Be.Preamble)) return (TextFormat.Utf16Be, Be, 2);
        return (TextFormat.Utf8, Utf8, 0);
    }

    public byte[] ScriptBytes(string source)
    {
        if(!CanEdit||Format!=ConfigFormat.Commands)throw new InvalidOperationException("此配置不可编辑。");
        byte[] data=[..original.AsSpan(0,prefixLength),..encoding!.GetBytes(source)];
        if(data.Length>2_000_000)throw new InvalidOperationException("脚本超过 2 MB，未保存。");
        var parsed=Parse(data,Format);
        if(!parsed.CanEdit||parsed.Source!=source)throw new InvalidOperationException("请检查脚本引号、空字符和编码。未写入。");
        return data;
    }

    public byte[] ToBytes() => (byte[])original.Clone();

    // Use the occurrence index rather than a dictionary so duplicate assignments survive.
    public ConfigDocument WithScalar(int entryIndex, string value)
    {
        if (!CanEdit) throw new InvalidOperationException("文档含语法或编码异常，已禁止修改。");
        var entry = Entries[entryIndex];
        if (entry.Arguments.Count != 1 || !IsScalar(entry.Arguments[0].Text)
            || Compatibility.IsProtected(entry.Name.Text)
            || (Format == ConfigFormat.Commands && Parser.IsDirective(entry.Name.Text)))
            throw new InvalidOperationException("该条目不支持标量编辑。");
        if (!IsScalar(value)) throw new ArgumentException("仅允许有限数值或布尔值。", nameof(value));

        return Replace(entry.Arguments[0], value);
    }

    internal ConfigDocument Bind(int index, string action)
    {
        if (!CanEdit || !Bindings.Valid(action)) throw new InvalidOperationException("请使用单行绑键指令。");
        var entry = Entries[index];
        var first = entry.Arguments[Format==ConfigFormat.Commands?1:0];
        var last = entry.Arguments[^1];
        int start=first.Offset-(first.Quoted?1:0), end=last.Offset+last.Text.Length+(last.Quoted?1:0);
        string replacement="\""+Bindings.Escape(action)+"\"";
        bool clear=action==Bindings.Clear && Format==ConfigFormat.Commands;
        if(clear)
        {
            start=entry.Name.Offset-(entry.Name.Quoted?1:0);
            replacement="unbind \""+entry.Arguments[0].Text+"\"";
        }
        var text=Source[..start]+replacement+Source[end..];
        var next=new ConfigDocument([..original.AsSpan(0,prefixLength),..encoding!.GetBytes(text)],Format);
        if(!next.CanEdit || next.Entries.Count!=Entries.Count ||
           (!clear && next.Entries[index].Arguments[^1].Text!=Bindings.Escape(action)))
            throw new InvalidOperationException("绑键引号校验失败，原文未改动。");
        return next;
    }

    internal ConfigDocument Insert(string key, string value, string group)
    {
        if (!CanEdit || !(group=="bindings" ? Catalog.SafeKey(key) && Bindings.Valid(value) :
            Catalog.Fields.ContainsKey(Catalog.Normalize(key)) && IsScalar(value)))
            throw new InvalidOperationException("无法安全添加该设置。");
        string nl = Source.Contains("\r\n") ? "\r\n" : Source.Contains('\r') ? "\r" : "\n";
        if(group=="bindings")value=Bindings.Escape(value);
        string text;
        if (Format == ConfigFormat.Commands)
        {
            string prefix = Source.Length == 0 || Source[^1] is '\r' or '\n' ? "" : nl;
            string cmd = group == "bindings" ? $"bind \"{key}\"" : key;
            text = Source + prefix + cmd + " \"" + value + "\"" + nl;
        }
        else if(group=="bindings" && !Entries.Any(e=>e.Scope.LastOrDefault()==group))
        {
            int at=Parser.EmptyBlock(Source,group);
            if(at<0)throw new InvalidOperationException("未找到键位分组。");
            text=Source.Insert(at,nl+$"\t\t\"{key}\"\t\t\"{value}\""+nl);
        }
        else
        {
            var anchor = Entries.LastOrDefault(e => e.Scope.LastOrDefault() == group)
                ?? throw new InvalidOperationException("未找到安全的写入分组。");
            var token = anchor.Arguments[0];
            int at = token.Offset + token.Text.Length + (token.Quoted ? 1 : 0);
            // Keep a trailing comment attached to its original field.
            int end=Source.IndexOfAny(['\r','\n'],at);
            string tail=Source[at..(end<0?Source.Length:end)].TrimStart();
            if(end>=0 && (tail.Length==0 || tail.StartsWith("//",StringComparison.Ordinal)))
            {
                int next=end+(Source.AsSpan(end).StartsWith("\r\n")?2:1);
                text=Source.Insert(next,$"\t\t\"{key}\"\t\t\"{value}\""+nl);
            }
            else text = Source.Insert(at, nl + $"\t\t\"{key}\"\t\t\"{value}\"" + nl);
        }
        var doc = new ConfigDocument([.. original.AsSpan(0, prefixLength), .. encoding!.GetBytes(text)], Format);
        if (!doc.CanEdit || doc.Entries.Count != Entries.Count + 1)
            throw new InvalidOperationException("新增字段校验失败。");
        return doc;
    }

    private ConfigDocument Replace(Token token, string value)
    {
        if (token.Text == value) return this;
        int start = prefixLength + encoding!.GetByteCount(Source.AsSpan(0, token.Offset));
        int end = start + encoding.GetByteCount(token.Text);
        byte[] replacement = encoding.GetBytes(value);
        var result = new byte[original.Length - (end - start) + replacement.Length];
        original.AsSpan(0, start).CopyTo(result);
        replacement.CopyTo(result, start);
        original.AsSpan(end).CopyTo(result.AsSpan(start + replacement.Length));
        return new ConfigDocument(result, Format);
    }

    private static bool IsScalar(string value) =>
        value is "true" or "false" ||
        (!string.IsNullOrEmpty(value) && value.All(c => char.IsAsciiDigit(c) || c is '-' or '+' or '.' or 'e' or 'E')
            && double.TryParse(value, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var n) && double.IsFinite(n));
}
