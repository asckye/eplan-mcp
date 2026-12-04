using System.Text.RegularExpressions;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>
/// filler_text (capability batch 2, owner 2026-12-04): a free text that stands in for drawing that was not done ("其余详见",
/// "省略", "TBD", a text cut off with "..."). An engineer draws the circuit or leaves it out; the drawing never says it
/// skipped something. Ranges such as "4...20 mA" are not cut off: only a trailing ellipsis counts.
/// </summary>
internal static class FillerTextCheck
{
    public static void Run(ReviewContext c)
    {
        if (!c.Enabled("filler_text") || c.Actual["texts"] is not JArray texts)
        { return; }
        foreach (JToken text in texts)
        {
            if ((string?)text["text"] is not { } value || Marker(value) is not { } marker || text["locator"] is not JObject locator)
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

    private static string Short(string text) => text.Length > 40 ? text.Substring(0, 40) + "..." : text;

    private static readonly Regex _filler = new(@"详见|见其他|其余|其它同|省略|从略|同上|以此类推|依此类推|等等|待定|待补|\b(?:TBD|TODO|etc\.|and so on|omitted|similar to above)(?!\w)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);
}

/// <summary>
/// orphan_interruption (capability batch 2): an interruption point whose name no other point in the project carries.
/// EPLAN connects only paired points (A65), so the wire ends there and cable cores across it get no connection;
/// drawing-rules §7 draws equipment outside the project as a black box instead.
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
                $"Interruption point {group.Key} has no counterpart in the project, so EPLAN connects nothing across it; draw the other end with the same name, or draw outside equipment as a black box.",
                "eplan_device_place", new() { ["project"] = c.Scene.Project.Name, ["page"] = c.Scene.Page.Page });
        }
    }
}
