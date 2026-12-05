using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Nodes;
using EplanMcp.Contracts;
using EplanMcp.Host.Packs;
using EplanMcp.Packs;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace EplanMcp.Host.Tools;

/// <summary>
/// eplan_pack_style_set (docs/tools/eplan_pack_style_set.md, ADR-0070): writes a company or personal drawing style into
/// a development pack, which eplan_pack_build freezes and eplan_pack_enable enables. Style values are neither review
/// rules nor review.layout settings, so an unsigned style pack applies to every project, not only scratch ones.
/// </summary>
[McpServerToolType]
internal sealed class PackStyleTools
{
    public const string Tool = "eplan_pack_style_set";

    public const int MaxSettings = 50;

    [McpServerTool(
        Name = Tool,
        Title = "Set a pack's drawing style",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(PackStyleSetResult))]
    [Description(
        "Writes a company or personal drawing style (style.* keys; eplan_drawing_guide_get topic style lists them) into a " +
        "development pack, created if missing, replacing its previous style; then eplan_pack_build and eplan_pack_enable. " +
        "Personal sets only style, never rules or safety. Changes only EplanMcp's data. Example: {\"pack\": \"acme.style\", " +
        "\"layer\": \"company\", \"settings\": {\"style.device_tag.page_prefix\": true}}.")]
    public static async Task<CallToolResult> PackStyleSetAsync(
        PackLibrary packs,
        [Description("Pack id; created if missing")] string pack,
        [Description("company or personal")][AllowedValues("company", "personal")] string layer,
        [Description("style.* key to value")] JsonElement settings,
        [Description("Name of a new pack")] string? name = null,
        CancellationToken cancellationToken = default)
    {
        var violations = new List<string>();
        PackTools.CheckId(pack, violations);
        if (layer is not ("company" or "personal"))
        { violations.Add("'layer' must be company or personal."); }
        HashSet<string> keys = [.. DrawingStyleReader.OfficialDefaults.Select(d => d.Key)];
        if (settings.ValueKind != JsonValueKind.Object || !settings.EnumerateObject().Any() || settings.EnumerateObject().Count() > MaxSettings)
        { violations.Add($"'settings' must be an object of 1 to {MaxSettings} style keys and their values."); }
        else
        {
            violations.AddRange(settings.EnumerateObject().Where(s => !keys.Contains(s.Name))
                .Select(s => $"'settings.{ResultShaper.CleanText(s.Name)}' is not a style key; the keys are: {string.Join(", ", keys.Order(StringComparer.Ordinal))}."));
        }

        string? newName = ToolArguments.Optional(name)?.Trim();
        if (newName is not null && (newName.Length is 0 or > PackTools.MaxNameLength || newName.Any(char.IsControl)))
        { violations.Add($"'name' must have 1 to {PackTools.MaxNameLength} characters without control characters."); }
        if (violations.Count > 0)
        { return ToolResults.InvalidArguments(violations); }

        string requestId = Guid.NewGuid().ToString("N");
        JsonObject values = JsonNode.Parse(settings.GetRawText())!.AsObject();
        await packs.AuditAsync(requestId, Tool, "started", new JsonObject { ["pack"] = pack, ["layer"] = layer, ["settings"] = values.DeepClone() }, changed: false, cancellationToken).ConfigureAwait(false);
        DevPackChange change;
        try
        {
            change = await packs.Dev.SetStyleAsync(pack, newName ?? pack, layer, DrawingStyleReader.SchemaItems(), values, PackLibrary.CreatedBy, packs.Clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        }
        catch (DevPackException ex)
        {
            await packs.AuditFailedAsync(requestId, Tool, ex.Error.ToString(), cancellationToken).ConfigureAwait(false);
            PackProblem? value = ex.Error == DevPackError.Invalid ? ex.Problems.FirstOrDefault(p => p.Location.Contains("config_layer/style", StringComparison.Ordinal)) : null;
            return ToolResults.Error(value is null ? PackLibrary.Error(ex, pack) : new BridgeError
            {
                Reason = ErrorReason.PackInvalid,
                Message = $"A style value does not fit its key, so '{pack}' was not changed: {ResultShaper.CleanText(value.ToString())}. eplan_drawing_guide_get topic style shows each key's current value.",
                Metadata = PackLibrary.Problems(ex.Problems),
            });
        }

        bool changed = change.Created || change.Added.Count + change.Replaced.Count > 0;
        await packs.AuditAsync(requestId, Tool, "committed", new JsonObject { ["pack"] = pack, ["digest"] = change.Digest }, changed, cancellationToken).ConfigureAwait(false);
        var result = new PackStyleSetResult
        {
            Pack = pack,
            Layer = layer,
            Settings = values.Count,
            Created = change.Created,
            Changed = changed,
            Digest = change.Digest,
            Hint = $"Build it with eplan_pack_build {{\"pack\": \"{pack}\", \"version\": \"<next SemVer>\"}}, then enable that version with eplan_pack_enable.",
        };
        return ToolResults.Success(
            changed ? $"Wrote the {layer} style ({ToolResults.Count(values.Count, "setting")}) into development pack '{pack}'." : $"Development pack '{pack}' already has this {layer} style.",
            result);
    }
}

/// <summary>Output of eplan_pack_style_set.</summary>
internal sealed class PackStyleSetResult
{
    public string Pack { get; set; } = string.Empty;

    [Description("company or personal.")]
    public string Layer { get; set; } = string.Empty;

    [Description("How many style keys the layer sets.")]
    public int Settings { get; set; }

    [Description("The development pack was created.")]
    public bool Created { get; set; }

    [Description("False when the pack already had this style.")]
    public bool Changed { get; set; }

    [Description("The development pack's digest.")]
    public string Digest { get; set; } = string.Empty;

    public string Hint { get; set; } = string.Empty;
}
