using System.Text.Json;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MagentaPress.Data.Configurations;

/// <summary>
/// Helper to persist a List&lt;string&gt; property as a single JSON text column, with a
/// value comparer so EF change-tracking treats list edits correctly. Works on both
/// SQLite and SQL Server (plain nvarchar/text), avoiding provider-specific JSON mapping.
/// </summary>
public static class JsonConversionExtensions
{
    private static readonly JsonSerializerOptions Options = new();

    public static PropertyBuilder<List<string>> HasJsonListConversion(this PropertyBuilder<List<string>> builder)
    {
        builder.HasConversion(
            v => JsonSerializer.Serialize(v ?? new List<string>(), Options),
            v => string.IsNullOrWhiteSpace(v)
                ? new List<string>()
                : JsonSerializer.Deserialize<List<string>>(v, Options) ?? new List<string>());
        builder.Metadata.SetValueComparer(JsonListComparer.Instance);
        return builder;
    }
}
