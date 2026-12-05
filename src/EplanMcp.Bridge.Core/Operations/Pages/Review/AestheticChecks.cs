using EplanMcp.Bridge.Core.Protocol;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>
/// Thresholds of the layout aesthetics notes (capability batch 2), calibrated on 170 official EES schematic pages
/// (api-notes A174: 25 % width, 30 % offset, 0.1 mm; official text gaps cluster at 0.14 mm); a rule pack sets them with the review.layout keys,
/// otherwise the defaults apply. They only steer info notes, never errors or warnings.
/// </summary>
public sealed class ReviewAesthetics
{
    /// <summary>Content narrower than this share of the drawing area's width counts as narrow.</summary>
    public double ContentWidthPercent { get; set; } = 25;
    /// <summary>Narrow content whose centre lies further than this share of the width from the area's centre is lopsided.</summary>
    public double CentroidOffsetPercent { get; set; } = 30;
    /// <summary>A free text closer than this to a symbol, without touching it, is crowded.</summary>
    public double TextClearanceMm { get; set; } = 0.1;
    /// <summary>A free text in the drawing area at least this high is a title (decoration check, batch 3).</summary>
    public double TitleTextHeightMm { get; set; } = 5;
    /// <summary>A free-standing rectangle covering more than this share of the drawing area is a decorative border.</summary>
    public double FrameAreaPercent { get; set; } = 40;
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

    // Connection objects stand in columns one grid step apart on official pages (terminal strips, PLC points, connection
    // definition points, busbar texts): 45 of 170 official pages were noted before they were left out (api-notes A174).
    private static readonly HashSet<string> _connectionKinds = new(StringComparer.Ordinal)
    {
        "Terminal", "PLCTerminal", "Undefined", "BusBarDefText", "Busbar", "DeviceEndTerminal", "TerminalDefText", "OpenConnectionEnd",
        "Cable", "Shielding", "ElectroDistributor", "PLCBox", "Blackbox", "ProcessVesselTerminal",
    };

    private static void RowAlignment(ReviewContext c)
    {
        double grid = c.Scene.Page.GridSize;
        if (grid <= 0 || c.Actual["devices"] is not JArray devices)
        { return; }
        foreach (IGrouping<string?, JToken> kind in devices.Where(d => d["position"] is JArray { Count: 2 } && d["locator"] is JObject).GroupBy(d => (string?)d["category"], StringComparer.Ordinal))
        {
            if (kind.Key is null || _connectionKinds.Contains(kind.Key))
            { continue; }
            foreach (JToken[] note in MissedRows([.. kind], grid))
            {
                double x = Position(note[0])[0], y = Position(note[0])[1], row = Position(note[1])[1];
                c.Add("row_alignment", "info", [x, y], [.. note.Take(20).Select(d => d["locator"]!.ToObject<DrawingLocator>()!)],
                    FormattableString.Invariant($"A {kind.Key} device at y {y} sits one grid step from a row of {note.Length - 1} at y {row}; put it in that row (up to 20 listed)."),
                    "eplan_placement_update", new() { ["locator"] = note[0]["locator"]!.DeepClone() });
            }
        }
    }

    private static double[] Position(JToken device) => device["position"]!.ToObject<double[]>()!;

    /// <summary>
    /// A lone device one grid step above or below a row of at least two of its kind, within that row's width: a row that
    /// was meant to be one and was missed by a snap. Two single devices one step apart are left alone; official pages do that.
    /// Each result is the lone device followed by the row.
    /// </summary>
    private static IEnumerable<JToken[]> MissedRows(JToken[] kind, double grid)
    {
        IGrouping<double, JToken>[] rows = [.. kind.GroupBy(d => Position(d)[1]).OrderBy(r => r.Key)];
        for (int i = 0; i + 1 < rows.Length; i++)
        {
            if (Math.Abs(rows[i + 1].Key - rows[i].Key - grid) >= 1e-6)
            { continue; }
            (IGrouping<double, JToken> lone, IGrouping<double, JToken> row) = rows[i].Count() == 1 ? (rows[i], rows[i + 1]) : (rows[i + 1], rows[i]);
            if (lone.Count() != 1 || row.Count() < 2)
            { continue; }
            double x = Position(lone.First())[0];
            double[] xs = [.. row.Select(d => Position(d)[0])];
            if (x >= xs.Min() - 4 * grid && x <= xs.Max() + 4 * grid)
            { yield return [lone.First(), .. row]; }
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
