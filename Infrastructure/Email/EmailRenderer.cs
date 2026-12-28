using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace MagentaPress.Infrastructure.Email;

/// <summary>
/// A tiny, dependency-free renderer for the Magenta email template kit. It supports exactly the
/// subset of Jinja2 those templates use:
///   {{ VAR }}            — HTML-escaped scalar substitution
///   {{ item.field }}     — field access on the current loop item
///   {% for item in ITEMS %} ... {% endfor %}   — one level of iteration over a list
///   {% if BRAND == "X" %} ... {% elif BRAND == "Y" %} ... {% endif %}   — brand switch
/// Values come from a string dictionary; ITEMS is a list of string dictionaries. Everything is
/// HTML-escaped on output except values whose key ends in "_HTML" (pre-sanitized markup). Missing
/// scalars render empty. This keeps the designer's HTML byte-for-byte intact.
/// </summary>
public static class EmailRenderer
{
    private static readonly Regex ForBlock = new(
        @"\{%\s*for\s+item\s+in\s+ITEMS\s*%\}(.*?)\{%\s*endfor\s*%\}",
        RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex IfBrand = new(
        @"\{%\s*if\s+BRAND\s*==\s*""([^""]*)""\s*%\}(.*?)(?:\{%\s*elif\s+BRAND\s*==\s*""([^""]*)""\s*%\}(.*?))?\{%\s*endif\s*%\}",
        RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex Var = new(@"\{\{\s*([A-Za-z0-9_\.]+)\s*\}\}", RegexOptions.Compiled);

    /// <summary>Render a template string with scalar vars and an optional ITEMS list.</summary>
    public static string Render(string template, IReadOnlyDictionary<string, string> vars,
        IReadOnlyList<IReadOnlyDictionary<string, string>>? items = null)
    {
        var brand = vars.TryGetValue("BRAND", out var b) ? b : "";

        // 1) Resolve {% if BRAND == ... %} / elif / endif using the BRAND value.
        template = IfBrand.Replace(template, m =>
        {
            var firstBrand = m.Groups[1].Value;
            var firstBody = m.Groups[2].Value;
            var hasElif = m.Groups[3].Success;
            var elifBrand = m.Groups[3].Value;
            var elifBody = m.Groups[4].Value;
            if (string.Equals(brand, firstBrand, StringComparison.Ordinal)) return firstBody;
            if (hasElif && string.Equals(brand, elifBrand, StringComparison.Ordinal)) return elifBody;
            return "";
        });

        // 2) Expand {% for item in ITEMS %} ... {% endfor %}.
        template = ForBlock.Replace(template, m =>
        {
            var body = m.Groups[1].Value;
            if (items is null || items.Count == 0) return "";
            var sb = new StringBuilder();
            foreach (var item in items)
                sb.Append(SubstituteScalars(body, item, vars, isItemScope: true));
            return sb.ToString();
        });

        // 3) Substitute the remaining top-level scalars.
        return SubstituteScalars(template, null, vars, isItemScope: false);
    }

    private static string SubstituteScalars(string text,
        IReadOnlyDictionary<string, string>? item,
        IReadOnlyDictionary<string, string> vars, bool isItemScope)
    {
        return Var.Replace(text, m =>
        {
            var key = m.Groups[1].Value;

            // item.field inside a loop
            if (key.StartsWith("item.", StringComparison.Ordinal))
            {
                if (item is null) return "";
                var field = key.Substring("item.".Length);
                return item.TryGetValue(field, out var iv) ? Escape(field, iv) : "";
            }

            // scalar var
            if (vars.TryGetValue(key, out var v)) return Escape(key, v);
            return "";
        });
    }

    // Values whose key ends with _HTML or _URL are not HTML-escaped (markup / attribute URLs);
    // everything else is escaped to prevent injection into the markup.
    private static string Escape(string key, string value)
    {
        if (key.EndsWith("_HTML", StringComparison.Ordinal)) return value;
        if (key.EndsWith("_URL", StringComparison.Ordinal) || key.EndsWith("url", StringComparison.Ordinal))
            return WebUtility.HtmlEncode(value); // still escape, URLs may contain & etc.
        return WebUtility.HtmlEncode(value);
    }
}
