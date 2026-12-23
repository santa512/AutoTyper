using System.Globalization;
using System.Text;

namespace AutoTyper;

internal readonly record struct KeyboardIssue(int Start, int Length, string? Replacement);

internal static class KeyboardTextCheck
{
    // Use editor offsets, including CRLF, and review a whole emoji or combining sequence together.
    internal static List<KeyboardIssue> Find(string text, Func<char, bool> hasKey)
    {
        var issues = new List<KeyboardIssue>();
        var checkedKeys = new Dictionary<char, bool>();
        bool CanType(char key)
        {
            if (!checkedKeys.TryGetValue(key, out bool supported))
                checkedKeys[key] = supported = hasKey(key);
            return supported;
        }
        for (int i = 0; i < text.Length;)
        {
            int length = StringInfo.GetNextTextElementLength(text.AsSpan(i));
            char c = text[i];
            if (c is not ('\r' or '\n' or '\t'))
            {
                if (length > 1 || c is '–' or '—' or '―' or '‒' or '−'
                    || (c != ' ' && char.IsWhiteSpace(c))
                    || char.GetUnicodeCategory(c) is UnicodeCategory.Format or UnicodeCategory.Control
                    || !CanType(c))
                {
                    string? replacement = length == 1 ? ReplacementFor(c) : null;
                    if (replacement is not null && !replacement.All(CanType)) replacement = null;
                    issues.Add(new(i, length, replacement));
                }
            }
            i += length;
        }
        return issues;
    }

    private static string? ReplacementFor(char c) => c switch
    {
        '‐' or '‑' or '‒' or '–' or '—' or '―' or '−' or '•' => "-",
        '‘' or '’' or '‚' or '‛' or '′' => "'",
        '“' or '”' or '„' or '‟' or '″' => "\"",
        '…' => "...",
        '\u200B' or '\uFEFF' or '\u00AD' => "",
        >= '\uFF01' and <= '\uFF5E' => ((char)(c - 0xFEE0)).ToString(),
        _ when char.GetUnicodeCategory(c) == UnicodeCategory.SpaceSeparator && c != ' ' => " ",
        _ => null
    };

    internal static string FixAll(string text, IEnumerable<KeyboardIssue> issues)
    {
        var result = new StringBuilder(text.Length);
        int copied = 0;
        foreach (var issue in issues)
        {
            if (issue.Replacement is null) continue;
            result.Append(text, copied, issue.Start - copied).Append(issue.Replacement);
            copied = issue.Start + issue.Length;
        }
        return result.Append(text, copied, text.Length - copied).ToString();
    }
}
