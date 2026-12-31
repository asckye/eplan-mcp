using System.Text.Json;
using System.Text.Json.Nodes;
using EplanMcp.Host.Packs;

namespace EplanMcp.Host.Tools;

internal sealed class PageReviewLayout
{
    internal readonly record struct LayoutField(string Key, string Member, bool Positive = false, bool Nullable = false);

    internal static readonly LayoutField[] Fields =
    [
        new("review.layout.parallel_spacing_mm", "parallelSpacingMm", Nullable: true),
        new("review.layout.minimum_text_height_mm", "minimumTextHeightMm", Positive: true),
        new("review.layout.margin_mm", "marginMm"),
        new("review.layout.content_width_percent", "contentWidthPercent"),
        new("review.layout.centroid_offset_percent", "centroidOffsetPercent"),
        new("review.layout.text_clearance_mm", "textClearanceMm"),
        new("review.layout.title_text_height_mm", "titleTextHeightMm", Positive: true),
        new("review.layout.frame_area_percent", "frameAreaPercent", Positive: true),
    ];

    private readonly Dictionary<string, string> _plugins = new(StringComparer.Ordinal);
    internal JsonObject Values { get; } = new();
    internal List<string> Warnings { get; } = [];
    /// <summary>style.letter_codes when a plugin or the schema default gives it; the Bridge assumes IEC 81346-2 otherwise.</summary>
    internal string? LetterCodes { get; private set; }

    internal static PageReviewLayout Read(PluginResolution resolution, bool scratch)
    {
        var layout = new PageReviewLayout();
        foreach (LayoutField field in Fields)
        {
            Add(field.Key, field.Member, field.Positive);
        }
        // ADR-0070 style key: blank_black_box reads letter codes in the project's system; a style value, so no sign-off.
        if (PluginConsumerDefaults.Value(resolution, "style.letter_codes") is { ValueKind: JsonValueKind.String } letters && letters.GetString() is "iec-81346-2" or "iec-81346-2-2009" or "nfpa-79")
        { layout.LetterCodes = letters.GetString(); }
        return layout;

        void Add(string key, string member, bool positive = false)
        {
            JsonElement? value = PluginConsumerDefaults.Value(resolution, key);
            string? identity = PluginConsumerDefaults.Plugins(resolution, key).FirstOrDefault();
            if (value is null && identity is null)
            { return; }
            if (identity is null)
            {
                layout.Warnings.Add($"{key} has no supplying plugin ID. Using the page configuration or default.");
                return;
            }
            if (value is not { ValueKind: JsonValueKind.Number } number || !number.TryGetDouble(out double mm)
                || mm is not (>= 0 and <= 100) || positive && mm == 0)
            {
                string range = positive ? "(0, 100]" : "[0, 100]";
                layout.Warnings.Add($"{identity}: {key} requires a number in {range}{(key.EndsWith("_mm", StringComparison.Ordinal) ? " mm" : "")}. Using the page configuration or default.");
                return;
            }
            string id = identity.Split('@')[0];
            if (!scratch && !resolution.Enabled.Any(p => $"{p.Id}@{p.Version}" == identity && p.Manifest?.Signoff?.Status == "signed"))
            {
                layout.Warnings.Add($"{identity}: {key} requires a signed plugin outside scratch projects. Using the page configuration or default.");
                return;
            }
            layout.Values[member] = mm;
            layout._plugins.Add(member, id);
        }
    }

    internal object Request(string project, string page, string[]? checks, JsonElement? expected, double tolerance_mm) =>
        Values.Count == 0 ? new { project, page, checks, expected, tolerance_mm, letter_codes = LetterCodes }
            : new { project, page, checks, expected, tolerance_mm, letter_codes = LetterCodes, layout = Values };

    internal void ApplySources(JsonObject data)
    {
        foreach ((string member, string id) in _plugins)
        {
            if (data["layout"]?["sources"]?[member]?.GetValue<string>() == "request")
            { data["layout"]!["sources"]![member] = "plugin:" + id; }
            if (data["layoutWarnings"]?[member] is JsonNode warning)
            { Warnings.Add($"{id}: {warning.GetValue<string>()} Using the page configuration or default."); }
        }
        data.Remove("layoutWarnings");
    }
}
