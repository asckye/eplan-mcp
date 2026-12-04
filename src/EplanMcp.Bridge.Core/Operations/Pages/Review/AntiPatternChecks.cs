using System.Text.RegularExpressions;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>
/// filler_text (capability batch 2, owner 2026-12-04): a free text that stands in for drawing that was not done ("其余详见",
/// "省略", "TBD", a text cut off with "..."). An engineer draws the circuit or leaves it out; the drawing never says it
/// skipped something. Ranges such as "4...20 mA" are not cut off: only a trailing ellipsis counts.
/// A text that is only a pending-selection placeholder ("待定", "TBD", optionally after a short label such as
/// "电缆型号：待定") is not filler: drawing-rules §3 writes it for a sensor or cable not selected yet. It stays an info
/// note that points at the part search, so the placeholder is not forgotten once the part is chosen.
/// </summary>
internal static class FillerTextCheck
{
    public static void Run(ReviewContext c)
    {
        if (!c.Enabled("filler_text") || c.Actual["texts"] is not JArray texts)
        { return; }
        foreach (JToken text in texts)
        {
            if ((string?)text["text"] is not { } value || text["locator"] is not JObject locator)
            { continue; }
            if (IsPendingSelection(value))
            {
                c.Add("filler_text", "info", text["position"]?.ToObject<double[]>() ?? [], [locator.ToObject<DrawingLocator>()!],
                    $"Text \"{Short(value)}\" marks a part not selected yet (drawing-rules §3); replace it with the part once it is chosen.",
                    "eplan_part_search", new() { ["project"] = c.Scene.Project.Name });
                continue;
            }
            if (Marker(value) is not { } marker)
            { continue; }
            c.Add("filler_text", "warning", text["position"]?.ToObject<double[]>() ?? [], [locator.ToObject<DrawingLocator>()!],
                $"Text \"{Short(value)}\" says the drawing is left out ({marker}); draw that part, or delete the text when nothing is missing.",
                "eplan_placement_delete", new() { ["project"] = c.Scene.Project.Name, ["page"] = c.Scene.Page.Page, ["items"] = new JArray(locator.DeepClone()) });
        }
    }

    /// <summary>The filler marker the text contains, or null.</summary>
    internal static string? Marker(string text)
    {
        string trimmed = text.Trim();
        if (trimmed.EndsWith("…", StringComparison.Ordinal) || trimmed.EndsWith("...", StringComparison.Ordinal))
        { return "a trailing ellipsis"; }
        Match match = _filler.Match(trimmed);
        return match.Success ? "\"" + match.Value + "\"" : null;
    }

    /// <summary>
    /// True when the text is only a pending-selection placeholder, optionally after a short label: "待定", "TBD / 待定",
    /// "电缆型号：待定", "Type: TBD". A sentence around it ("其余待定", "Motors M2 to M6: TBD") is still filler.
    /// </summary>
    internal static bool IsPendingSelection(string text) => _pending.IsMatch(text.Trim());

    private static string Short(string text) => text.Length > 40 ? text.Substring(0, 40) + "..." : text;

    private static readonly Regex _pending = new(@"^(?:[\p{L}\p{N} ]{1,12}[:：]\s*)?(?:待定|待选型|TBD)(?:\s*/\s*(?:待定|TBD))?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex _filler = new(@"详见|见其他|其余|其它同|省略|从略|同上|以此类推|依此类推|等等|待定|待补|\b(?:TBD|TODO|etc\.|and so on|omitted|similar to above)(?!\w)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);
}

/// <summary>
/// orphan_interruption (capability batch 2): an interruption point whose name no other point in the project carries.
/// EPLAN connects only paired points (A65), so the wire ends there and cable cores across it get no connection;
/// the usual fix is the counterpart point with the same name, or renaming this point to match the one it should pair
/// with. Only equipment outside the project is drawn as a black box instead (drawing-rules §7).
/// </summary>
internal static class OrphanInterruptionCheck
{
    public static void Run(ReviewContext c)
    {
        // The reader reads every interruption point of the project for interruption_pairing; the orphan note rides on it.
        if (!c.Enabled("interruption_pairing") || c.Actual["interruptions"] is not JArray points)
        { return; }
        foreach (IGrouping<string?, JToken> group in points.GroupBy(p => (string?)p["name"], StringComparer.Ordinal))
        {
            if (group.Key is null || group.Count() != 1 || group.Single() is not { } point || (string?)point["page"] != c.Scene.Page.Page || point["locator"] is not JObject locator)
            { continue; }
            c.Add("orphan_interruption", "warning", point["position"]?.ToObject<double[]>() ?? [], [locator.ToObject<DrawingLocator>()!],
                $"Interruption point {group.Key} has no counterpart in the project, so EPLAN connects nothing across it; draw the other end as an interruption point with the same name, or rename this point to match its counterpart; only equipment outside the project is drawn as a black box (eplan_device_place).",
                "eplan_connection_create", new());
        }
    }
}
