using System.Globalization;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>
/// The offline layout of a circuit block (ADR-0071): from the arguments, the plugin values, the objects already on the
/// page, the project's tags and the symbols' pole geometry it computes every item the block draws, or reports every
/// argument problem at once. It calls no EPLAN API, so the whole layout is tested without EPLAN.
/// </summary>
public static class CircuitPlanner
{
    public const string Distribution = "potential_distribution";
    public const string MotorFeeder = "motor_feeder";
    public const int Columns = 10;

    /// <summary>The leftmost and rightmost x a block may draw at: the outer edges of columns 1 and 10 (drawing-rules section 2).</summary>
    public const double Left = 12, Right = 412;

    /// <summary>Column k's centre, k from 1: x = 32 + 40 (k - 1).</summary>
    public static double Centre(int column) => 32 + (40 * (column - 1));

    /// <summary>Plans the block, or throws INVALID_ARGUMENT with every violation.</summary>
    public static CircuitPlan Plan(CircuitCreateArgs args, IReadOnlyList<DrawingPlacement> placements, IEnumerable<string> tags, CircuitSymbols symbols)
    {
        var violations = new List<string>();
        CircuitStyle style = args.Style ?? new CircuitStyle();
        string page = args.Page?.Trim() ?? "";
        if (page.Length == 0)
        { violations.Add("/page: give the full name of an existing Circuit page."); }

        int start = args.StartColumn ?? 1;
        if (start is < 1 or > Columns)
        { violations.Add("/start_column: give a column from 1 to 10."); }

        var names = new CircuitTags(tags, style.LetterCodes, style.PagePrefix, page);
        var plan = new CircuitPlan(args.Kind ?? "", page);
        if (violations.Count == 0)
        {
            switch (args.Kind)
            {
                case Distribution:
                    DistributionLayout.Plan(args, style, start, names, plan, violations);
                    break;
                case MotorFeeder:
                    MotorFeederLayout.Plan(args, style, start, names, symbols, plan, violations);
                    break;
                default:
                    violations.Add($"/kind: give {Distribution} or {MotorFeeder}.");
                    break;
            }
        }

        if (violations.Count == 0)
        { violations.AddRange(Conflicts(plan, placements)); }

        return violations.Count > 0 ? throw WriteArguments.Invalid(violations) : plan;
    }

    /// <summary>
    /// Owner 2026-12-05: a block draws only where the page is empty. Every object whose outline (or, without one, its
    /// insertion point) lies in one of the block's regions is a conflict; the first 20 are listed with their locators.
    /// </summary>
    internal static IEnumerable<string> Conflicts(CircuitPlan plan, IReadOnlyList<DrawingPlacement> placements)
    {
        DrawingPlacement[] hits = [.. placements.Where(p => plan.Regions.Any(r => Overlaps(p, r)))];
        if (hits.Length == 0)
        { yield break; }

        yield return string.Format(CultureInfo.InvariantCulture,
            "{0} object(s) already lie where the block draws ({1}); choose free columns with start_column, or move them first: {2}",
            hits.Length, string.Join("; ", plan.Regions.Select(Format)),
            string.Join(", ", hits.Take(20).Select(h => $"{h.Kind} oid {h.Locator.Oid.ToString(CultureInfo.InvariantCulture)} at {Format(h.Location)}")));
    }

    private static bool Overlaps(DrawingPlacement p, double[] r) => p.Bounds is { Length: 4 } b
        ? b[0] < r[2] && b[2] > r[0] && b[1] < r[3] && b[3] > r[1]
        : p.Location is { Length: >= 2 } l && l[0] > r[0] && l[0] < r[2] && l[1] > r[1] && l[1] < r[3];

    internal static string Format(double[] values) => "[" + string.Join(", ", values.Select(v => v.ToString("0.##", CultureInfo.InvariantCulture))) + "]";

    /// <summary>A position item, [x, y] rounded to 0.01 mm.</summary>
    internal static JArray Point(double x, double y) => [Math.Round(x, 2), Math.Round(y, 2)];

    /// <summary>A path function text at a column's centre, y 24 (drawing-rules section 2).</summary>
    internal static JObject PathText(double x, Dictionary<string, string> contents) => new()
    {
        ["kind"] = "path_text",
        ["position"] = Point(x, 24),
        ["contents"] = JObject.FromObject(contents),
    };

    /// <summary>An interruption point at its pin, with the BP variant that matches the side its wire leaves (A122).</summary>
    internal static JObject Interruption(string name, double x, double y, string direction, int variant, string? arrangement = null)
    {
        var point = new JObject
        {
            ["kind"] = "interruption_point",
            ["name"] = name,
            ["position"] = Point(x, y),
            ["direction"] = direction,
            ["symbol"] = "BP",
            ["symbol_variant"] = variant,
        };
        if (arrangement is not null)
        { point["property_arrangement"] = arrangement; }

        return point;
    }

    internal static JObject Node(string kind, double x, double y, params string[] directions) => new()
    {
        ["kind"] = kind,
        ["position"] = Point(x, y),
        ["directions"] = new JArray(directions),
    };

    internal static JObject Break(double x, double y) => new() { ["kind"] = "autoconnect_break", ["position"] = Point(x, y) };

    internal static bool HasText(Dictionary<string, string>? text) => text is { Count: > 0 } && text.Values.All(v => !string.IsNullOrWhiteSpace(v));

    internal static string? Given(params string?[] values) => values.Select(v => v?.Trim()).FirstOrDefault(v => v is { Length: > 0 });
}
