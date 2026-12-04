using EplanMcp.Bridge.Core.Protocol;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>
/// Thresholds of the layout aesthetics notes (capability batch 2); a rule pack sets them with the review.layout keys,
/// otherwise the defaults apply. They only steer info notes, never errors or warnings.
/// </summary>
public sealed class ReviewAesthetics
{
    /// <summary>Content narrower than this share of the drawing area's width counts as narrow.</summary>
    public double ContentWidthPercent { get; set; } = 35;
    /// <summary>Narrow content whose centre lies further than this share of the width from the area's centre is lopsided.</summary>
    public double CentroidOffsetPercent { get; set; } = 30;
    /// <summary>A free text closer than this to a symbol, without touching it, is crowded.</summary>
    public double TextClearanceMm { get; set; } = 1;
}

/// <summary>
/// layout_aesthetics (capability batch 2, owner 2026-12-04): what makes a page look machine-made although every rule
/// holds. content_balance: everything pushed into one narrow strip of the drawing area. row_alignment: devices of one
/// kind that miss their row by a single grid step. text_crowding: a free text squeezed against a symbol. All are info:
/// the official pages are the reference (OfficialCorpusReviewTests) and only the corpus can say when one may be raised.
/// </summary>
internal static class AestheticChecks
{
    public static void Run(ReviewContext c)
    {
        if (!c.Enabled("layout_aesthetics") || !c.Schematic)
        { return; }
        ContentBalance(c);
        RowAlignment(c);
        TextCrowding(c);
    }

    private static bool Area(double[]? b) => b is { Length: 4 } && b.All(v => !double.IsNaN(v) && !double.IsInfinity(v)) && b[0] < b[2] && b[1] < b[3];

    private static void ContentBalance(ReviewContext c)
    {
        double[]? area = c.Scene.Page.DrawingArea;
        DrawingPlacement[] content = [.. c.Placements.Where(p => Area(p.Bounds) && (p.Properties.ContainsKey("name") || p.Kind == "Text"))];
        if (!Area(area) || content.Length < 3)
        { return; }
        double left = Math.Max(area![0], content.Min(p => p.Bounds![0])), right = Math.Min(area[2], content.Max(p => p.Bounds![2]));
        double width = area[2] - area[0];
        double share = Math.Max(0, right - left) / width * 100;
        double offset = ((left + right) / 2 - (area[0] + area[2]) / 2) / width * 100;
        if (share >= c.Aesthetics.ContentWidthPercent || Math.Abs(offset) <= c.Aesthetics.CentroidOffsetPercent)
        { return; }
        c.Add("content_balance", "info", [(left + right) / 2, (area[1] + area[3]) / 2], [],
            FormattableString.Invariant($"The drawing fills {share:0}% of the drawing area's width and sits {Math.Abs(offset):0}% {(offset < 0 ? "left" : "right")} of its centre; spread the circuits over the columns, as the official pages do."),
            "eplan_page_get", new() { ["project"] = c.Scene.Project.Name, ["page"] = c.Scene.Page.Page, ["include_drawings"] = true });
    }

    private static void RowAlignment(ReviewContext c)
    {
        double grid = c.Scene.Page.GridSize;
        if (grid <= 0 || c.Actual["devices"] is not JArray devices)
        { return; }
        foreach (IGrouping<string?, JToken> kind in devices.Where(d => d["position"] is JArray { Count: 2 } && d["locator"] is JObject).GroupBy(d => (string?)d["category"], StringComparer.Ordinal))
        {
            if (kind.Key is null)
            { continue; }
            double[] rows = [.. kind.Select(d => (double)d["position"]![1]!).Distinct().OrderBy(y => y)];
            // Rows exactly one grid step apart: a row that was meant to be one and was missed by a snap.
            double[] missed = [.. rows.Zip(rows.Skip(1), (a, b) => (a, b)).Where(r => Math.Abs(r.b - r.a - grid) < 1e-6).SelectMany(r => new[] { r.a, r.b }).Distinct()];
            if (missed.Length == 0)
            { continue; }
            JToken[] members = [.. kind.Where(d => missed.Any(y => Math.Abs((double)d["position"]![1]! - y) < 1e-6))];
            c.Add("row_alignment", "info", members[0]["position"]!.ToObject<double[]>()!, [.. members.Take(20).Select(d => d["locator"]!.ToObject<DrawingLocator>()!)],
                FormattableString.Invariant($"{members.Length} {kind.Key} devices sit in rows one grid step apart (y {string.Join(", ", missed)}); put devices of one kind in one row (up to 20 listed)."),
                "eplan_placement_update", new() { ["locator"] = members[0]["locator"]!.DeepClone() });
        }
    }

    private static void TextCrowding(ReviewContext c)
    {
        double clearance = c.Aesthetics.TextClearanceMm;
        if (clearance <= 0)
        { return; }
        DrawingPlacement[] symbols = [.. c.Placements.Where(p => p.Kind != "Text" && p.Properties.ContainsKey("name") && !LayoutGuard.Container(p) && Area(p.Bounds))];
        foreach (DrawingPlacement text in c.Placements.Where(p => p.Kind == "Text" && Area(p.Bounds)))
        {
            double[] a = text.Bounds!;
            DrawingPlacement? near = symbols.FirstOrDefault(s =>
            {
                double[] b = s.Bounds!;
                double dx = Math.Max(Math.Max(b[0] - a[2], a[0] - b[2]), 0), dy = Math.Max(Math.Max(b[1] - a[3], a[1] - b[3]), 0);
                // Touching or overlapping outlines are the overlaps check's; this note is about the gap.
                double gap = Math.Max(dx, dy);
                return gap > 1e-6 && gap < clearance - 1e-6;
            });
            if (near is null)
            { continue; }
            c.Add("text_crowding", "info", text.Location, [text.Locator, near.Locator],
                FormattableString.Invariant($"Text sits less than {clearance} mm from a symbol; leave at least {clearance} mm, or one grid step, between texts and symbols."),
                "eplan_placement_update", new() { ["locator"] = BridgeJson.FromObject(text.Locator) });
        }
    }
}
