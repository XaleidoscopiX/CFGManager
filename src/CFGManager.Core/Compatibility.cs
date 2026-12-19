using System.Text.Json;
using System.Text.Json.Serialization;

namespace CFGManager.Core;

internal static class Compatibility
{
    private sealed record Rule(Issue Code, string Message, string? CrosshairPeer);
    private static readonly Dictionary<string, Rule> Rules = Load();

    private static Dictionary<string, Rule> Load()
    {
        using var stream = typeof(Compatibility).Assembly.GetManifestResourceStream("Compatibility.json")
            ?? throw new InvalidOperationException("缺少内置兼容性词典。");
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter<Issue>() }
        };
        var data = JsonSerializer.Deserialize<Dictionary<string, Rule>>(stream, options)!;
        return new(data, StringComparer.OrdinalIgnoreCase);
    }

    internal static bool IsProtected(string name) => Rules.ContainsKey(name);

    internal static void Inspect(List<Entry> entries, ConfigFormat format, List<Diagnostic> issues)
    {
        // Each parsed block shares one scope instance, even in a file with repeated group names.
        var names = new Dictionary<IReadOnlyList<string>, HashSet<string>>(ReferenceEqualityComparer.Instance);
        foreach (var entry in entries)
        {
            if (!names.TryGetValue(entry.Scope, out var fields))
                names.Add(entry.Scope, fields = new(StringComparer.OrdinalIgnoreCase));
            fields.Add(entry.Name.Text);
        }
        foreach (var entry in entries)
        {
            var name = entry.Name;
            if (format == ConfigFormat.Commands)
            {
                if (name.Text.Equals("unbindall", StringComparison.OrdinalIgnoreCase))
                    issues.Add(new(Issue.UnbindAll, name.Line, "若执行此指令，将清空已有绑键。"));
                if (name.Text.Equals("bind", StringComparison.OrdinalIgnoreCase) && entry.Arguments.Count == 2)
                    CheckBinding(entry.Arguments[1]);
            }
            else if (string.Equals(entry.Scope.LastOrDefault(), "bindings", StringComparison.OrdinalIgnoreCase))
            {
                CheckBinding(entry.Arguments[0]);
                continue;
            }

            if (!Rules.TryGetValue(name.Text, out var rule)) continue;
            issues.Add(new(rule.Code, name.Line, rule.Message));
            if (rule.CrosshairPeer is string peer && names[entry.Scope].Contains(peer))
                issues.Add(new(Issue.MixedCrosshair, name.Line,
                    $"同时发现旧参数 {name.Text} 和新参数 {peer}，请核对实际生效项。已保留两者。"));
        }

        void CheckBinding(Token action)
        {
            if (action.Text.Equals("<unbound>", StringComparison.OrdinalIgnoreCase) && format==ConfigFormat.Commands)
                issues.Add(new(Issue.UnboundMarker, action.Line, "此键已标记为未绑定。"));
            else if (Rules.TryGetValue(action.Text, out var rule))
                issues.Add(new(rule.Code, action.Line, rule.Message));
        }
    }
}
