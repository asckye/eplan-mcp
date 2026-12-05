using System.Globalization;
using System.Text.RegularExpressions;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>
/// The letter codes of devices that have a standard symbol, per letter-code system (style.letter_codes, ADR-0070). A
/// black box carrying one of them stands in for a symbol the library has (blank_black_box, v1.4.0 batch 3).
/// </summary>
internal static class LetterCodes
{
    public const string Iec = "iec-81346-2";

    // IEC 81346-2 (2019 and 2009) by first letter; PH is a display or HMI (official EES: -PHA1), which has no standard
    // symbol and is drawn as a black box (owner 2026-12-05). B (sensors) and T (converters) are often external devices.
    private static readonly Dictionary<char, string> _iec = new()
    {
        ['M'] = "motor",
        ['S'] = "switch or push button",
        ['P'] = "indicator light",
        ['H'] = "indicator light",
        ['K'] = "relay or contactor",
        ['Q'] = "contactor or circuit breaker",
        ['F'] = "fuse or protective device",
        ['X'] = "terminal",
    };

    // NFPA 79 device designations, longest first so that PB wins over P.
    private static readonly (string Prefix, string Kind)[] _nfpa =
    [
        ("MTR", "motor"), ("PB", "push button"), ("SS", "selector switch"), ("LS", "limit switch"), ("PL", "pilot light"), ("LT", "pilot light"),
        ("CR", "control relay"), ("CB", "circuit breaker"), ("FU", "fuse"), ("OL", "overload relay"), ("TB", "terminal block"), ("M", "motor starter"),
    ];

    /// <summary>The kind of standard device the tag's letter code names, or null.</summary>
    public static string? StandardDevice(string? tag, string? system)
    {
        string letters = Letters(tag);
        if (letters.Length == 0)
        { return null; }
        if (system == "nfpa-79")
        { return _nfpa.FirstOrDefault(n => letters.StartsWith(n.Prefix, StringComparison.Ordinal)).Kind; }
        return letters.StartsWith("PH", StringComparison.Ordinal) ? null : _iec.TryGetValue(letters[0], out string? kind) ? kind : null;
    }

    /// <summary>The upper-case letters at the start of the tag's device segment (after its last '-').</summary>
    internal static string Letters(string? tag)
    {
        int dash = tag?.LastIndexOf('-') ?? -1;
        if (dash < 0)
        { return ""; }
        string device = tag!.Substring(dash + 1);
        int end = 0;
        while (end < device.Length && device[end] is >= 'A' and <= 'Z')
        { end++; }
        return device.Substring(0, end);
    }
}

/// <summary>
/// blank_black_box (v1.4.0 batch 3, owner 2026-12-05): a black box without a part and with nothing but device end
/// terminals inside, which stands in for a device. A173: official EES pages draw some switches, motors and lamps as
/// SPECIAL/DC black boxes, so the check never reports an error. Warning when the tag's letter code names a device with a
/// standard symbol (motor, switch, lamp, relay, breaker, fuse, terminal); info otherwise, since equipment outside the
/// project is drawn as a black box (drawing-rules §7) and only needs its part.
/// </summary>
internal static class BlankBlackBoxCheck
{
    public static void Run(ReviewContext c)
    {
        if (!c.Enabled("blank_black_box") || !c.Schematic || c.Actual["devices"] is not JArray devices)
        { return; }
        foreach (JToken box in devices.Where(d => IsBlackBox(d) && (bool?)d["main"] == true && (int?)d["parts"] == 0))
        {
            if (box["locator"] is not JObject locator || c.Scene.Page.Placements.FirstOrDefault(p => p.Locator.Oid == (long)locator["oid"]!) is not { } placement
                || placement.Bounds is not { Length: 4 } bounds || Holds(devices, box, bounds))
            { continue; }
            string? tag = (string?)box["tag"];
            string? kind = LetterCodes.StandardDevice(tag, c.LetterCodes);
            DrawingLocator[] objects = [locator.ToObject<DrawingLocator>()!];
            if (kind is not null)
            {
                c.Add("blank_black_box", "warning", placement.Location, objects,
                    $"Black box {tag} has no part and nothing inside, but its letter code names a {kind}; place the {kind} from its standard symbol (eplan_symbol_search) or from its part, not as an empty box.",
                    "eplan_symbol_search", new() { ["project"] = c.Scene.Project.Name, ["library"] = "IEC_symbol", ["kind"] = "function", ["text_contains"] = kind, ["language"] = "en_US" });
                continue;
            }
            c.Add("blank_black_box", "info", placement.Location, objects,
                $"Black box {tag} has no part; a black box stands only for equipment outside the project (drawing-rules §7). Assign its part, or place the device from its standard symbol.",
                "eplan_part_search", new() { ["project"] = c.Scene.Project.Name });
        }
    }

    private static bool IsBlackBox(JToken device) => (string?)device["category"] is "Blackbox" or "BlackBox"
        || (string?)device["library"] == "SPECIAL" && (string?)device["symbol"] == "DC";

    // A box with any other device inside (contacts, PLC points, terminals) is a device drawn in detail, not a blank box.
    private static bool Holds(JArray devices, JToken box, double[] b) => devices.Any(d => !ReferenceEquals(d, box)
        && (string?)d["category"] != "DeviceEndTerminal" && d["position"]?.ToObject<double[]>() is { Length: 2 } p
        && p[0] > b[0] && p[0] < b[2] && p[1] > b[1] && p[1] < b[3]);
}

/// <summary>
/// decoration (v1.4.0 batch 3): what a drawing does not need in its drawing area. title_text: a free text as high as a
/// title, a warning when it reads like one ("原理图", "schematic") and an info otherwise. note_frame: a free-standing
/// rectangle around nothing but a disclaimer or note ("仅供参考", "AI", "generated") is a warning; one that frames all the
/// content or most of the drawing area is an info. Only circuit pages, only objects on printed layers that are not
/// reference layers (owner 2026-12-05), never rectangles inside boxes or narrower than a millimetre.
/// </summary>
internal static class DecorationCheck
{
    public static void Run(ReviewContext c)
    {
        if (!c.Enabled("decoration") || c.Scene.PageType is not ("Circuit" or "CircuitSingleLine") || c.Scene.Page.DrawingArea is not { Length: 4 } area)
        { return; }
        DrawingPlacement[] texts = [.. c.Scene.Page.Placements.Where(p => p.Parent is null && p.Kind == "Text" && Printed(p) && Inside(p.Bounds, area))];
        Titles(c, texts);
        Frames(c, texts, area);
    }

    private static void Titles(ReviewContext c, DrawingPlacement[] texts)
    {
        foreach (DrawingPlacement text in texts)
        {
            if (!text.Properties.TryGetValue("height_mm", out string? raw) || !double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double height)
                || height < c.Aesthetics.TitleTextHeightMm || !text.Properties.TryGetValue("text", out string? value))
            { continue; }
            bool title = _title.IsMatch(value);
            c.Add("title_text", title ? "warning" : "info", text.Location, [text.Locator],
                FormattableString.Invariant($"Text \"{Short(value)}\" is {height:0.#} mm high{(title ? " and reads like a title" : "")}; the page's title belongs in the title block (page description), not in the drawing area. Delete it or use the normal text height."),
                "eplan_placement_delete", new() { ["project"] = c.Scene.Project.Name, ["page"] = c.Scene.Page.Page, ["items"] = new JArray(JObject.FromObject(text.Locator)) });
        }
    }

    private static void Frames(ReviewContext c, DrawingPlacement[] texts, double[] area)
    {
        DrawingPlacement[] symbols = [.. c.Scene.Page.Placements.Where(p => p.Parent is null && p.Properties.ContainsKey("name") && p.Bounds is { Length: 4 })];
        double areaSize = (area[2] - area[0]) * (area[3] - area[1]);
        foreach (DrawingPlacement frame in c.Scene.Page.Placements.Where(p => p.Parent is null && p.Kind == "Rectangle" && Printed(p) && Inside(p.Bounds, area)
            && !p.Properties.ContainsKey("layout_container_owner") && !p.Properties.ContainsKey("coordinate_space")))
        {
            double[] b = frame.Bounds!;
            if (b[2] - b[0] < 1 || b[3] - b[1] < 1)
            { continue; }
            DrawingPlacement[] inside = [.. symbols.Where(s => Within(s.Bounds!, b))];
            bool wires = c.Graphical.Any(s => s.Any(p => p[0] > b[0] && p[0] < b[2] && p[1] > b[1] && p[1] < b[3]));
            string[] notes = [.. texts.Where(t => Within(t.Bounds!, b) && t.Properties.ContainsKey("text")).Select(t => t.Properties["text"])];
            JObject delete = new() { ["project"] = c.Scene.Project.Name, ["page"] = c.Scene.Page.Page, ["items"] = new JArray(JObject.FromObject(frame.Locator)) };
            if (inside.Length == 0 && !wires && notes.Any(_note.IsMatch))
            {
                c.Add("note_frame", "warning", frame.Location, [frame.Locator],
                    $"A frame holds only the note \"{Short(notes.First(_note.IsMatch))}\"; a drawing carries no disclaimer or generated-by box. Delete the frame and its text.",
                    "eplan_placement_delete", delete);
                continue;
            }
            double share = (b[2] - b[0]) * (b[3] - b[1]) / areaSize * 100;
            if (symbols.Length >= 3 && inside.Length == symbols.Length || share > c.Aesthetics.FrameAreaPercent)
            {
                c.Add("note_frame", "info", frame.Location, [frame.Locator],
                    FormattableString.Invariant($"A free-standing rectangle {(inside.Length == symbols.Length && symbols.Length >= 3 ? "frames the whole drawing" : $"covers {share:0}% of the drawing area")}; the plot frame already borders the page. Delete it unless it marks a real enclosure (then use a location box)."),
                    "eplan_placement_delete", delete);
            }
        }
    }

    // Not printed, or on a layer of the plot frame or of reference graphics: the reader marks both (EplanPageReviewReader).
    private static bool Printed(DrawingPlacement p) => !p.Properties.TryGetValue("printed", out string? printed) || printed != "false";

    private static bool Inside(double[]? b, double[] area) => b is { Length: 4 } && b.All(v => !double.IsNaN(v) && !double.IsInfinity(v))
        && (b[0] + b[2]) / 2 > area[0] && (b[0] + b[2]) / 2 < area[2] && (b[1] + b[3]) / 2 > area[1] && (b[1] + b[3]) / 2 < area[3];

    private static bool Within(double[] inner, double[] outer) => inner[0] >= outer[0] && inner[2] <= outer[2] && inner[1] >= outer[1] && inner[3] <= outer[3];

    private static string Short(string text) => text.Length > 40 ? text.Substring(0, 40) + "..." : text;

    private static readonly Regex _title = new(@"原理图|电路图|电气图|系统图|示意图|总图|接线图|\b(?:schematic|diagram|circuit\s+drawing|wiring\s+diagram)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex _note = new(@"仅供参考|免责|注意|说明|自动生成|生成于|由.{0,8}生成|\bAI\b|\b(?:generated|disclaimer|for reference only|note)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);
}

/// <summary>
/// duplicate_plc_comment (v1.4.0 batch 3): one comment (function text, 20011) on PLC connection points of different
/// channels on one page. Points of one device that share a channel or a non-empty address (an analog channel's I+, I-
/// and M) are one channel (owner 2026-12-05). Empty comments, also multi-language ones with only empty languages, spare
/// marks and supply names are left out. Warning when the shared text is a placeholder (DI, 输入, I0.0, TBD); info
/// otherwise, since a two-channel E-stop's inputs carry one comment on purpose.
/// </summary>
internal static class DuplicatePlcCommentCheck
{
    public static void Run(ReviewContext c)
    {
        if (!c.Enabled("duplicate_plc_comment") || !c.Schematic || c.Actual["devices"] is not JArray devices)
        { return; }
        var channels = new List<(string Channel, string[] Texts, JToken Point)>();
        foreach (JToken point in devices.Where(d => (string?)d["category"] == "PLCTerminal" && d["comment"] is not null))
        {
            string[] texts = [.. TextLanguages.Texts((string?)point["comment"] ?? "").Select(t => t.Trim()).Where(t => t.Length > 0)];
            if (texts.Length == 0 || texts.All(t => _skip.IsMatch(t)))
            { continue; }
            channels.Add((Channel(point), texts, point));
        }
        foreach (var group in channels.GroupBy(p => Key(p.Texts), StringComparer.Ordinal))
        {
            var byChannel = group.GroupBy(p => p.Channel, StringComparer.Ordinal).ToArray();
            if (byChannel.Length < 2)
            { continue; }
            string[] texts = group.First().Texts;
            bool placeholder = texts.All(t => _placeholder.IsMatch(t) || group.Any(p => string.Equals((string?)p.Point["address"], t, StringComparison.OrdinalIgnoreCase)));
            DrawingLocator[] objects = [.. byChannel.Select(g => g.First().Point["locator"]?.ToObject<DrawingLocator>()).OfType<DrawingLocator>().Take(20)];
            c.Add("duplicate_plc_comment", placeholder ? "warning" : "info", group.First().Point["position"]?.ToObject<double[]>() ?? [], objects,
                $"{byChannel.Length} PLC channels on this page share the comment \"{texts[0]}\"{(placeholder ? ", which says nothing about the signal" : "")}; give each channel the function it carries (for example the device it reads; eplan_property_set, property 20011, on each point), or confirm that the channels belong together (two-channel safety inputs).",
                "eplan_property_set", new() { ["project"] = c.Scene.Project.Name });
        }
    }

    // One device's points that share a channel designation, or else a non-empty address, are one channel; a point
    // without either is a channel of its own.
    private static string Channel(JToken point)
    {
        string device = (string?)point["tag"] ?? "";
        if ((string?)point["channel"] is { Length: > 0 } channel)
        { return device + "\nchannel\n" + channel; }
        if ((string?)point["address"] is { Length: > 0 } address)
        { return device + "\naddress\n" + address; }
        return "point\n" + (string?)point["locator"]?["oid"];
    }

    private static string Key(string[] texts) => string.Join("\n", texts.Select(t => t.ToUpperInvariant()).OrderBy(t => t, StringComparer.Ordinal));

    // Spare marks and supply names repeat on every card.
    private static readonly Regex _skip = new(@"^(?:备用|预留|空|spare|reserve|reserved|n\.?\s?c\.?|free|frei|[0-9]*L\+|[0-9]*M|[+]?24\s?V(?:\s?DC)?|DC\s?24\s?V|0\s?V|GND|PE)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex _placeholder = new(@"^(?:%?[IQ][WBD]?\s?[0-9]+(?:\.[0-9]+)?|[DA][IO]\s?[0-9]*|(?:IN|OUT|input|output|signal|channel|comment)\s?[0-9]*|输入\s?[0-9]*|输出\s?[0-9]*|信号\s?[0-9]*|通道\s?[0-9]*|注释|备注|待定|TBD|[0-9]+)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);
}
