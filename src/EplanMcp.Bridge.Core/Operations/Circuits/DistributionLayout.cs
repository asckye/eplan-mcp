using System.Globalization;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>
/// A potential distribution page (ADR-0071, drawing-rules section 3, official EES =GAB): one strip in an upper and an
/// optional lower row of QUATTRO terminals. Terminal 1 of a row is <c>X4_B_1</c> (one inlet, outlets at 0/4/8 mm), the
/// others <c>X4_B_2</c> (outlets at 0/4/8/12 mm), A123/A124; terminal 2 stands 12 mm right of terminal 1, each further
/// one 16 mm, so every pin is on the 4 mm grid and the saddle jumper points face each other. Upper row variant 0
/// (outlets down), lower row variant 6 (outlets up); outgoing points 8 mm from the outlets, named after them
/// (<c>XD2:1a</c>); an autoconnect break at every facing pin before the first generation (A122, A125).
/// </summary>
internal static class DistributionLayout
{
    private const int MaxOutputs = 39;
    private const double FirstPitch = 12, Pitch = 16, PinOffset = 2, PointOffset = 8;

    /// <summary>The 24 V row's highest y for a vertical entry: above it the label would cross the frame (drawing-rules section 3).</summary>
    private const double VerticalEntryMaxY = 248;

    public static void Plan(CircuitCreateArgs args, CircuitStyle style, int start, CircuitTags tags, CircuitPlan plan, List<string> violations)
    {
        CircuitDistribution? d = args.Distribution;
        if (d is null)
        {
            violations.Add("/distribution: required for potential_distribution.");
            return;
        }

        Row("upper", d.Upper, required: true, violations);
        Row("lower", d.Lower, required: false, violations);
        string? part = CircuitPlanner.Given(d.Part, style.DistributionPart);
        if (part is null)
        { violations.Add("/distribution/part: missing terminal part; find one with eplan_part_search, or set style.distribution_terminal.part in a plugin."); }

        string? strip = Strip(d.Strip, tags, violations);
        if (style.LowerRowY >= style.UpperRowY - 24 && d.Lower is not null)
        { violations.Add("Plugin rows: style.distribution.lower_row_y must lie at least 24 mm below style.distribution.upper_row_y."); }

        if (violations.Count > 0)
        { return; }

        int perRow = Math.Max(Terminals(d.Upper!.Outputs!.Value), d.Lower is null ? 0 : Terminals(d.Lower.Outputs!.Value)) + style.SparePerGroup;
        double x0 = CircuitPlanner.Centre(start);
        double[] xs = [.. Enumerable.Range(0, perRow).Select(i => TerminalX(x0, i))];
        double lastPin = xs[xs.Length - 1] + 12;
        if (lastPin > CircuitPlanner.Right - 4)
        {
            violations.Add(string.Format(CultureInfo.InvariantCulture,
                "/distribution: {0} terminals per row end at x = {1:0.#}, beyond column 10; start further left or split the outputs over two strips.", perRow, lastPin));
            return;
        }

        plan.Tags.Add(strip!);
        var name = CircuitTags.StripName(strip!);
        RowItems(plan, "upper", style.UpperRowY, upper: true, d.Upper, xs, numberFrom: 1, strip!, name, part!, style, d.StripText);
        if (d.Lower is not null)
        { RowItems(plan, "lower", style.LowerRowY, upper: false, d.Lower, xs, numberFrom: perRow + 1, strip!, name, part!, style, null); }

        if (CircuitPlanner.HasText(d.Text))
        { plan.Add("placement_create", "path_text", CircuitPlanner.PathText(x0, d.Text!)); }

        Breaks(plan, style, d.Lower is not null, xs);
        plan.Add("connection_generate", "generate", []);
        double bottom = (d.Lower is null ? style.UpperRowY - 18 : style.LowerRowY - PinOffset - PointOffset) - 4;
        plan.Regions.Add([x0 - 28, bottom, lastPin + 8, style.UpperRowY + 14]);
    }

    /// <summary>How many terminals feed <paramref name="outputs"/> points: 3 on terminal 1, 4 on each further one.</summary>
    internal static int Terminals(int outputs) => outputs <= 3 ? 1 : 1 + ((outputs - 3 + 3) / 4);

    internal static double TerminalX(double x0, int index) => index == 0 ? x0 : x0 + FirstPitch + (Pitch * (index - 1));

    /// <summary>The outlet x offsets of a terminal: three on terminal 1, four on the others.</summary>
    internal static double[] Outlets(int index) => index == 0 ? [0, 4, 8] : [0, 4, 8, 12];

    private static void Row(string row, CircuitDistributionRow? r, bool required, List<string> violations)
    {
        if (r is null)
        {
            if (required)
            { violations.Add($"/distribution/{row}: required."); }

            return;
        }

        if (string.IsNullOrWhiteSpace(r.Source))
        { violations.Add($"/distribution/{row}/source: give the incoming interruption point's name, the same as the outgoing point feeding this row."); }

        if (r.Outputs is not (>= 1 and <= MaxOutputs))
        { violations.Add($"/distribution/{row}/outputs: give 1 to {MaxOutputs} outgoing points."); }
    }

    private static string? Strip(string? given, CircuitTags tags, List<string> violations)
    {
        if (CircuitPlanner.Given(given) is { } strip)
        {
            if (tags.Taken(strip))
            { violations.Add($"/distribution/strip: '{strip}' is already used; strip numbers are unique in the whole project."); }

            tags.Use(strip);
            return strip;
        }

        return tags.Next("strip") ?? Missing(violations, "/distribution/strip: give the strip's tag; the letter-code system has no built-in letters.");
    }

    private static string? Missing(List<string> violations, string message)
    {
        violations.Add(message);
        return null;
    }

    private static void RowItems(CircuitPlan plan, string row, double y, bool upper, CircuitDistributionRow r, double[] xs, int numberFrom,
        string strip, string name, string part, CircuitStyle style, string? stripText)
    {
        int variant = upper ? 0 : 6;
        double outletY = upper ? y - PinOffset : y + PinOffset;
        int left = r.Outputs!.Value;
        for (int i = 0; i < xs.Length; i++)
        {
            int number = numberFrom + i;
            var terminal = new JObject
            {
                ["part"] = part,
                ["library"] = "IEC_symbol",
                ["symbol"] = i == 0 ? style.FirstSymbol : style.Symbol,
                ["symbol_variant"] = variant,
                ["terminal_strip"] = strip,
                ["terminal_number"] = number.ToString(CultureInfo.InvariantCulture),
                ["x"] = xs[i],
                ["y"] = y,
            };
            if (i == 0 && upper)
            {
                terminal["terminal_strip_position"] = CircuitPlanner.Point(xs[0] - 16, y);
                // A new strip needs a description (eplan_device_place); without one it is the strip's own name.
                terminal["terminal_strip_text"] = stripText is { Length: > 0 } ? stripText : name;
            }

            plan.Add("device_place", $"{row}.terminal{number}", terminal);
            double[] outlets = Outlets(i);
            for (int k = 0; k < outlets.Length && left > 0; k++, left--)
            {
                string point = name + ":" + number.ToString(CultureInfo.InvariantCulture) + (char)('a' + k);
                plan.Add("connection_create", $"{row}.output.{point}", upper
                    ? CircuitPlanner.Interruption(point, xs[i] + outlets[k], outletY - PointOffset, "Up", 3)
                    : CircuitPlanner.Interruption(point, xs[i] + outlets[k], outletY + PointOffset, "Down", 1));
            }
        }

        Entry(plan, row, y, upper, r.Source!.Trim(), xs[0]);
    }

    /// <summary>
    /// The row's incoming point at terminal 1's inlet. Owner 2026-12-05 (drawing-rules section 3): above y 248 a vertical
    /// label crosses the frame, so the upper row is fed from the left: BP variant 4, 12 mm left, and a corner 8 mm above
    /// the terminal. The lower row is fed from below (BP variant 5).
    /// </summary>
    private static void Entry(CircuitPlan plan, string row, double y, bool upper, string source, double x0)
    {
        if (!upper)
        {
            plan.Add("connection_create", $"{row}.source", CircuitPlanner.Interruption(source, x0, y - PinOffset - PointOffset, "Up", 5));
            return;
        }

        if (y > VerticalEntryMaxY)
        {
            double cornerY = y + PointOffset;
            plan.Add("connection_create", $"{row}.source.corner", CircuitPlanner.Node("corner", x0, cornerY, "Down", "Left"));
            plan.Add("connection_create", $"{row}.source", CircuitPlanner.Interruption(source, x0 - 12, cornerY, "Right", 4));
            return;
        }

        plan.Add("connection_create", $"{row}.source", CircuitPlanner.Interruption(source, x0, y + PinOffset + PointOffset, "Down", 7));
    }

    /// <summary>
    /// An autoconnect break at every outlet x, used or spare (A125): between the rows at their middle, or below the
    /// outgoing points of a single row, so that generation never joins facing pins. All of them precede the generation.
    /// </summary>
    private static void Breaks(CircuitPlan plan, CircuitStyle style, bool twoRows, double[] xs)
    {
        double y = twoRows ? Math.Round((style.UpperRowY + style.LowerRowY) / 2 / 4) * 4 : style.UpperRowY - PinOffset - PointOffset - 6;
        for (int i = 0; i < xs.Length; i++)
        {
            foreach (double dx in Outlets(i))
            { plan.Add("connection_create", "break." + (xs[i] + dx).ToString("0.##", CultureInfo.InvariantCulture), CircuitPlanner.Break(xs[i] + dx, y)); }
        }
    }
}
