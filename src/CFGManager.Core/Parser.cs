namespace CFGManager.Core;

internal static class Parser
{
    private enum Kind { Word, Separator, Open, Close }
    private readonly record struct Item(Kind Kind, Token Token);

    public static List<Entry> Read(string source, ConfigFormat format, List<Diagnostic> issues)
    {
        var items = Lex(source, format, issues);
        return format == ConfigFormat.Commands ? Commands(items) : KeyValues(items, issues);
    }

    // Only a real, empty KeyValues block qualifies. Ignore commented or quoted block text.
    internal static int EmptyBlock(string text,string group)
    {
        Item previous=default,before=default;
        foreach(var token in Lex(text,ConfigFormat.KeyValues,[]))
        {
            if(token.Kind==Kind.Close && previous.Kind==Kind.Open && before.Kind==Kind.Word && before.Token.Text==group)
                return previous.Token.Offset+1;
            before=previous;previous=token;
        }
        return -1;
    }

    private static IEnumerable<Item> Lex(string text, ConfigFormat format, List<Diagnostic> issues)
    {
        bool commands = format == ConfigFormat.Commands;
        int line = 1;
        int i = 0;
        while (i < text.Length)
        {
            char c = text[i];
            if (c is '\r' or '\n' || commands && c == ';')
            {
                if (commands) yield return new(Kind.Separator, default);
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                if (c != ';') line++;
                i++;
                continue;
            }
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                while (i < text.Length && text[i] is not ('\r' or '\n')) i++;
                continue;
            }
            if (!commands && c is '{' or '}')
            {
                yield return new(c == '{' ? Kind.Open : Kind.Close, new(c.ToString(), i++, line, false));
                continue;
            }

            bool quoted = c == '"';
            if (quoted) i++;
            int start = i;
            while (i < text.Length)
            {
                char ch = text[i];
                if (ch is '\r' or '\n' or '"') break;
                if (quoted)
                {
                    // A single backslash between quotes is also a common keyboard key.
                    if (ch == '\\' && i + 1 < text.Length && text[i + 1] is '\\' or '"'
                        && !(i == start && text[i + 1] == '"' &&
                            (i + 2 == text.Length || char.IsWhiteSpace(text[i + 2]) || text[i + 2] == ';')))
                        i++;
                }
                else if (char.IsWhiteSpace(ch) || (commands ? ch == ';' : ch is '{' or '}')
                         || ch == '/' && i + 1 < text.Length && text[i + 1] == '/')
                    break;
                i++;
            }
            var token = new Token(text[start..i], start, line, quoted);
            if (quoted)
            {
                if (i < text.Length && text[i] == '"') i++;
                else issues.Add(new(Issue.UnterminatedQuote, line, "引号未闭合，已在本行末停止解析该值。"));
            }
            yield return new(Kind.Word, token);
        }
    }

    private static List<Entry> Commands(IEnumerable<Item> items)
    {
        List<Entry> result = [];
        List<Token> words = [];
        foreach (var item in items)
        {
            if (item.Kind == Kind.Word) words.Add(item.Token);
            else Flush();
        }
        Flush();
        return result;

        void Flush()
        {
            if (words.Count == 0) return;
            result.Add(new(Array.Empty<string>(), words[0], words.GetRange(1, words.Count - 1).AsReadOnly()));
            words.Clear();
        }
    }

    private static readonly HashSet<string> Directives = new(StringComparer.OrdinalIgnoreCase)
        { "bind", "unbind", "unbindall", "alias", "exec", "execifexists", "exec_async", "echo" };

    internal static bool IsDirective(string name) => Directives.Contains(name);

    private static List<Entry> KeyValues(IEnumerable<Item> items, List<Diagnostic> issues)
    {
        List<Entry> result = [];
        var stack = new Stack<(Token Name, IReadOnlyList<string> Parent)>();
        IReadOnlyList<string> scope = Array.Empty<string>();
        Token? pending = null;
        foreach (var item in items)
        {
            var token = item.Token;
            switch (item.Kind)
            {
                case Kind.Word:
                    if (pending is Token key)
                    {
                        result.Add(new(scope, key, Array.AsReadOnly<Token>([token])));
                        pending = null;
                    }
                    else pending = token;
                    break;
                case Kind.Open:
                    if (stack.Count >= 128)
                    {
                        issues.Add(new(Issue.ExcessiveNesting, token.Line, "配置嵌套过深，停止解析。"));
                        return result;
                    }
                    if (pending is null)
                        issues.Add(new(Issue.UnexpectedToken, token.Line, "左花括号前缺少名称。"));
                    var group = pending ?? new("", token.Offset, token.Line, false);
                    stack.Push((group, scope));
                    scope = Array.AsReadOnly<string>([..scope, group.Text]);
                    pending = null;
                    break;
                case Kind.Close:
                    CheckPending();
                    if (stack.Count == 0)
                        issues.Add(new(Issue.UnexpectedToken, token.Line, "多余的右花括号。"));
                    else scope = stack.Pop().Parent;
                    break;
            }
        }
        CheckPending();
        foreach (var unclosed in stack)
            issues.Add(new(Issue.MissingBrace, unclosed.Name.Line, "配置分组缺少右花括号。"));
        return result;

        void CheckPending()
        {
            if (pending is Token key)
                issues.Add(new(Issue.MissingValue, key.Line, "键名后缺少值或分组。"));
            pending = null;
        }
    }
}
