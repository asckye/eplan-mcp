using System.Globalization;
using EplanMcp.Bridge.Core.Protocol;
using EplanMcp.Contracts;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using static EplanMcp.Bridge.Core.Operations.ConnectionCreatePlanner;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>A55/S43: predict explicit cable membership and bounded staged execution.</summary>
public static class CableDefinitionPlanner
{
    public sealed class Inventory
    {
        public bool Complete { get; set; }
        public List<string> Names { get; set; } = [];
        public List<Wire> Wires { get; set; } = [];
    }
    public sealed class Wire
    {
        public DrawingLocator Locator { get; set; } = new();
        public double[][] Points { get; set; } = [];
        /// <summary>The drawn path through corner and T-node pins, when it differs from the two end points. It is not part
        /// of the locator digest, so listed and planned locators stay equal.</summary>
        [Newtonsoft.Json.JsonIgnore]
        public double[][]? Path { get; set; }
        public string[] Pins { get; set; } = [];
        public string? Cable { get; set; }
        public string? Label { get; set; }
        public string? Colour { get; set; }
        public string? CrossSection { get; set; }
    }
    public const string Colours = "BK BN RD OG YE GN BU VT GY WH PK TQ GNYE";

    /// <summary>The single drawn path between two pins through corner or T-node pin positions within their outlines; null when none or several.</summary>
    public static double[][]? DrawnPath(PageScene scene, double[] from, double[] to)
        => DrawnPath(scene, from, to, out _);

    /// <summary>Reports the paths found by the bounded search, which stops once uniqueness is disproved.</summary>
    public static double[][]? DrawnPath(PageScene scene, double[] from, double[] to, out int pathCount)
    {
        static string P(double[] p) => FormattableString.Invariant($"{p[0]:R},{p[1]:R}");
        // A75 live helper read: a T node's branch pin is offset from its two trunk pins.
        double[][][] nodes = scene.Page.Placements.Select(p => ConnectionNodeGeometry.PassThroughPins(p, scene.Pins))
            .Where(pins => pins.Length > 0).Select(pins => pins.Select(pin => pin.Location).GroupBy(P).Select(g => g.First()).ToArray()).ToArray();
        var nodePoints = new HashSet<string>(nodes.SelectMany(pins => pins).Select(P));
        IEnumerable<double[][]> joins = nodes.SelectMany(pins => pins.SelectMany((pin, i) => pins.Skip(i + 1).Select(other => new[] { pin, other })));
        // The same drawn segment may be listed twice; repeated entries are one route, not two.
        var edges = scene.Graphical.Concat(joins).SelectMany(s => new[] { (From: P(s[0]), To: s[1]), (From: P(s[1]), To: s[0]) })
            .GroupBy(e => e.From + "|" + P(e.To)).Select(g => g.First()).ToLookup(e => e.From, e => e.To);
        var paths = new List<double[][]>();
        void Walk(double[] at, List<double[]> trail)
        {
            if (paths.Count > 1)
            { return; }
            foreach (double[] next in edges[P(at)])
            {
                if (trail.Any(t => P(t) == P(next)))
                { continue; }
                if (P(next) == P(to))
                { paths.Add([.. trail, next]); continue; }
                if (nodePoints.Contains(P(next)))
                { Walk(next, [.. trail, next]); }
            }
        }
        Walk(from, [from]);
        pathCount = paths.Count;
        return paths.Count == 1 ? [.. paths[0]] : null;
    }

    /// <summary>Assigns the observed connection identity using the inventory's original evidence format.</summary>
    public static void Identify(Wire wire, string project, string page, string identifier)
    {
        // The digest includes the empty locator, never its own previous value.
        wire.Locator = new();
        wire.Locator = DrawingLocators.FromIdentifier(project, page, identifier, SnapshotCanonical.Sha256(JObject.FromObject(wire).ToString()));
    }

    public static bool SameName(string requested, string actual, string page) => DrawingNames.SameName(requested, actual, page);

    public static void VerifyCores(JObject plan, JArray actual, string page, JObject request)
    {
        JToken[] expected = plan["coreImpact"]!.ToArray();
        if (actual.Count != expected.Length)
        { throw new BridgeErrorException(ErrorReason.EplanOperationFailed, FormattableString.Invariant($"Cable core count readback: expected {expected.Length}; actual {actual.Count}.")); }
        var used = new HashSet<int>();
        foreach (JToken core in expected)
        {
            string Key(JToken pin) => FormattableString.Invariant($"{pin["locator"]!["type"]}/{pin["locator"]!["oid"]}/{pin["pin_index"]}");
            string[] pins = core["connection"]!["item_index"] is { } index
                ? [Key(request["items"]![(int)index]!["from"]!), Key(request["items"]![(int)index]!["to"]!)] : core["before"]!["pins"]!.Values<string>().Select(p => p!).ToArray();
            JToken? locator = core["connection"]!["locator"];
            // A149, Live 2026-11-08 (test project B copy 18 =BG/14): EPLAN reads the cores back in its own order (here by terminal designation), not
            // in the requested one, so each requested core is matched to the read core on its connection, then compared.
            int i = -1;
            for (int k = 0; k < actual.Count && i < 0; k++)
            {
                long oid = (long?)actual[k]["oid"] ?? 0;
                if (!used.Contains(k) && oid > 0 && (locator is not null ? oid == (long)locator["oid"]!
                    : new HashSet<string?>(actual[k]["pins"]!.Values<string>(), StringComparer.Ordinal).SetEquals(pins)))
                { i = k; }
            }
            if (i < 0)
            { throw new BridgeErrorException(ErrorReason.EplanOperationFailed, FormattableString.Invariant($"Core connection identity differs: expected pins {new JArray(pins)}, oid {locator?["oid"]}; no read core has that connection ({actual}).")); }
            used.Add(i);
            if (!new HashSet<string?>(actual[i]["pins"]!.Values<string>(), StringComparer.Ordinal).SetEquals(pins))
            { throw new BridgeErrorException(ErrorReason.EplanOperationFailed, FormattableString.Invariant($"Core connection identity differs: expected pins {new JArray(pins)}, oid {locator?["oid"]}; actual pins {actual[i]["pins"]}, oid {actual[i]["oid"]}.")); }
            foreach (string field in new[] { "designation", "type", "label", "colour" })
            {
                string? wanted = (string?)(field == "type" ? plan["cableDefinitions"]!.Single(d => (string?)d["designation"] == (string?)core["designation"])["type_text"] : core[field]);
                string? read = (string?)actual[i][field];
                if (field == "designation" ? !SameName(wanted!, read ?? "", page) : wanted != read)
                { throw new BridgeErrorException(ErrorReason.EplanOperationFailed, $"Cable core {field} readback: expected '{wanted}'; actual '{read ?? "<empty>"}'."); }
            }
        }
    }

    internal static string Add(JObject input, PageScene scene, JObject result, Func<JToken?, string, double[]> point)
    {
        var items = (JArray)input["items"]!;
        if (!items.Any(i => (string?)i["kind"] == "cable_definition"))
        { return ""; }
        return new Addition(input, scene, result, point).Run();
    }

    /// <summary>
    /// One call's cable definitions: the request is read item by item, every core is bound to exactly one wire of this
    /// call or of the inventory, and each definition line must cross exactly its own cores once.
    /// </summary>
    private sealed class Addition(JObject input, PageScene scene, JObject result, Func<JToken?, string, double[]> point)
    {
        private readonly JArray _items = (JArray)input["items"]!;
        private readonly JArray _definitions = new();
        private readonly JArray _impact = new();
        private readonly HashSet<(string, string)> _keys = [];
        private readonly HashSet<string> _assigned = new(StringComparer.Ordinal);
        private readonly HashSet<string> _names = new(StringComparer.Ordinal);
        private readonly List<(JObject Reference, double[][] Points, Wire? Before)> _candidates = [];

        public string Run()
        {
            ReadWires();
            for (int i = 0; i < _items.Count; i++)
            {
                if ((string?)_items[i]["kind"] == "cable_definition")
                { ReadDefinition(i); }
            }
            Inventory inventory = ReadInventory();
            BindCores(inventory);
            CheckCrossings();
            return Result(inventory);
        }

        private void ReadWires()
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if ((string?)_items[i]["kind"] != "wire")
                { continue; }
                double grid = scene.Page.GridSize;
                double[][] points = _items[i]["points"]!.Select(p => p.Select(v => DrawingCoordinates.Snap((double)v, grid, (bool?)input["snap_to_grid"] ?? true)).ToArray()).ToArray();
                string PinKey(JToken pin) => FormattableString.Invariant($"{pin["locator"]!["type"]}/{pin["locator"]!["oid"]}/{pin["pin_index"]}");
                string[] pins = [PinKey(_items[i]["from"]!), PinKey(_items[i]["to"]!)];
                if (!result["logicalAfterGenerate"]!.Any(g => g["pins"]!.Values<string>().OrderBy(p => p, StringComparer.Ordinal).SequenceEqual(pins.OrderBy(p => p, StringComparer.Ordinal)) && (bool?)g["potentialStartIsNull"] == false))
                { throw Missing("a wire item has no predicted logical connection"); }
                _candidates.Add((new JObject { ["item_index"] = i }, points, null));
            }
        }

        private void ReadDefinition(int i)
        {
            JToken item = _items[i];
            string at = "/items/" + i.ToString(CultureInfo.InvariantCulture);
            Members(item, at, "kind points designation type_text core_count cross_section_mm2 cores", "voltage cross_section_text core_labels_only");
            Require(item["core_labels_only"] is null || item["core_labels_only"]!.Type == JTokenType.Boolean, at + "/core_labels_only", "Supply a boolean.");
            if (item["cross_section_text"] is not null)
            { Text(item["cross_section_text"], at + "/cross_section_text", 32); }
            Require(item["points"] is JArray { Count: 2 }, at + "/points", "Supply the definition line's two points.");
            double[][] line = item["points"]!.Select((p, n) => point(p, at + "/points/" + n.ToString(CultureInfo.InvariantCulture))).ToArray();
            Require((line[0][0] == line[1][0]) != (line[0][1] == line[1][1]), at + "/points", "Supply a nonzero orthogonal definition line.");
            string designation = Text(item["designation"], at + "/designation", 128);
            int separator = designation.IndexOf('-');
            Require(designation[0] is '-' or '=' or '+' && separator >= 0 && separator + 1 < designation.Length && char.IsLetterOrDigit(designation[separator + 1]) && designation.All(c => char.IsLetterOrDigit(c) || "=+-_.".Contains(c)), at + "/designation", "Use an explicit literal cable designation, for example -W3.");
            Require(!_names.Any(n => SameName(n, designation, scene.Page.Page) || SameName(designation, n, scene.Page.Page)) && _names.Add(designation), at + "/designation", "Do not create the same cable twice.");
            Text(item["type_text"], at + "/type_text", 200);
            if (item["voltage"] is not null)
            { Text(item["voltage"], at + "/voltage", 64); }
            Require(item["core_count"]?.Type == JTokenType.Integer && (double)item["core_count"]! is >= 1 and <= 50, at + "/core_count", "Supply a declared count in 1..50.");
            Require(item["cross_section_mm2"]?.Type is JTokenType.Integer or JTokenType.Float && (double)item["cross_section_mm2"]! > 0, at + "/cross_section_mm2", "Supply a positive finite cross-section in mm2.");
            Require(item["cores"] is JArray { Count: >= 1 and <= 50 } cores && cores.Count <= (int)item["core_count"]!, at + "/cores", "Supply 1..50 cores without exceeding the declared count.");
            foreach (JToken core in (JArray)item["cores"]!)
            { ReadCore(item, at, designation, core); }
            var definition = (JObject)item.DeepClone();
            definition["cross_section_text"] = (string?)item["cross_section_text"] ?? CrossSections.Format((double)item["cross_section_mm2"]!);
            // Live T8b: EPLAN gives a cable no page structure (stored as +-W9), unlike devices; name it like a device on this page.
            definition["name"] = designation.StartsWith("-", StringComparison.Ordinal) ? DevicePlaceRequest.DeviceStructureOf(scene.Page.Page) + designation : designation;
            definition["points"] = JArray.FromObject(line);
            _definitions.Add(definition);
        }

        private void ReadCore(JToken item, string at, string designation, JToken core)
        {
            string path = at + "/cores/" + ((JArray)item["cores"]!).IndexOf(core).ToString(CultureInfo.InvariantCulture);
            Members(core, path, "connection label", "colour");
            string label = Text(core["label"], path + "/label", 32);
            Require(label.All(c => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '.' or '-')
                && (label[0] is >= 'A' and <= 'Z' or >= 'a' and <= 'z' || int.TryParse(label, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number >= 1 && number <= (int)item["core_count"]! && label == number.ToString(CultureInfo.InvariantCulture)), path + "/label", "Use a literal label or a canonical core number within the declared count.");
            Require(_keys.Add((designation, label)), path + "/label", "Duplicate cable designation + core label.");
            Require(core["colour"] is null || core["colour"]!.Type == JTokenType.String && Colours.Split(' ').Contains((string)core["colour"]!, StringComparer.Ordinal), path + "/colour", "Use a colour code: " + Colours + ".");
            Require(_impact.Count < 50, path, "At most 50 cores are allowed across the entire call.");
            Members(core["connection"], path + "/connection", core["connection"] is JObject connection && connection["item_index"] is not null ? "item_index" : "locator", "");
            if (core["connection"]!["item_index"] is { } reference)
            { Require(reference.Type == JTokenType.Integer && (double)reference >= 0 && (double)reference < _items.Count && (string?)_items[(int)reference]["kind"] == "wire", path + "/connection/item_index", "Reference a wire item in this call, including forward references."); }
            else
            {
                JToken locator = core["connection"]!["locator"]!;
                Members(locator, path + "/connection/locator", "project page type oid digest", "");
                Require(locator["project"]?.Type == JTokenType.String && locator["page"]?.Type == JTokenType.String && locator["type"]?.Type == JTokenType.Integer && (double)locator["type"]! is > 0 and <= int.MaxValue
                    && locator["oid"]?.Type == JTokenType.Integer && long.TryParse(locator["oid"]!.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out long oid) && oid > 0
                    && locator["digest"]?.Type == JTokenType.String && ((string)locator["digest"]!).Length == 64 && ((string)locator["digest"]!).All(c => c is >= 'a' and <= 'f' or >= '0' and <= '9'), path + "/connection/locator", "Use an observed connection locator with positive type/oid and lowercase SHA-256 digest.");
            }
            _impact.Add(new JObject { ["connection"] = core["connection"]!.DeepClone(), ["designation"] = designation, ["label"] = label, ["colour"] = core["colour"]?.DeepClone(), ["crossSectionMm2"] = item["cross_section_mm2"]!.DeepClone() });
        }

        private Inventory ReadInventory()
        {
            Inventory inventory = scene.ReadCables?.Invoke() ?? throw Missing("the cable inventory reader is unavailable");
            if (!inventory.Complete || inventory.Wires.Count > 10000)
            { throw Missing("the wire inventory is incomplete or too large"); }
            Require(!inventory.Names.Any(n => _names.Any(d => SameName(d, n, scene.Page.Page))), "/items", "A cable designation already exists; choose an explicit unused name.");
            _candidates.AddRange(inventory.Wires.Select(w => (new JObject { ["locator"] = BridgeJson.FromObject(w.Locator) }, w.Path ?? w.Points, (Wire?)w)));
            return inventory;
        }

        private void BindCores(Inventory inventory)
        {
            foreach (JToken row in _impact)
            {
                var matches = _candidates.Where(c => JToken.DeepEquals(c.Reference, row["connection"])).ToArray();
                // Live 2026-12-04: eplan_object_find hashes a connection's identity, eplan_connection_list and this inventory hash
                // its wire state, so the same wire came with two digests and the object_find one was refused as stale. The
                // wire is found by its identity; the plan fingerprint still binds the state it was planned on.
                if (matches.Length == 0 && row["connection"]?["locator"] is JObject given)
                {
                    matches = _candidates.Where(c => c.Before is { } w && SameWire(w.Locator, given)).ToArray();
                    if (matches.Length == 1)
                    { row["connection"] = matches[0].Reference.DeepClone(); }
                }
                if (matches.Length != 1)
                {
                    throw new BridgeErrorException(ErrorReason.PlanStale, FormattableString.Invariant(
                        $"The connection locator changed; read the page and re-plan (connection {row["connection"]?["locator"]?["oid"]}, {matches.Length} matches among {inventory.Wires.Count} inventory wires)."));
                }
                var selected = matches[0];
                Require(_assigned.Add(selected.Reference.ToString(Formatting.None)), "/items", "Assign each connection only once.");
                if (selected.Before is { } old && (HasCable(old.Cable) || old.Locator.Project != scene.Project.Path || old.Locator.Page != scene.Page.Page))
                {
                    BridgeErrorException missing = Missing("a selected connection already has a cable or lies on another project or page; metadata names them");
                    missing.Error.Metadata!["cable"] = old.Cable ?? string.Empty;
                    missing.Error.Metadata["connectionPage"] = old.Locator.Project + " / " + old.Locator.Page;
                    throw missing;
                }
                row["before"] = selected.Before is null ? JValue.CreateNull() : BridgeJson.FromObject(selected.Before);
            }
        }

        private void CheckCrossings()
        {
            string Segment(double[][] pair) => string.Join("|", pair.Select(p => new JArray(p).ToString(Formatting.None)).OrderBy(p => p, StringComparer.Ordinal));
            var knownSegments = new HashSet<string>(_candidates.SelectMany(w => w.Points.Zip(w.Points.Skip(1), (a, b) => Segment([a, b]))), StringComparer.Ordinal);
            var allSegments = scene.Graphical.Concat(result["graphicalAutoconnect"]!.ToObject<List<double[][]>>()!).ToArray();
            foreach (JToken definition in _definitions)
            {
                double[][] line = definition["points"]!.ToObject<double[][]>()!;
                var crossed = _candidates.Where(c => Crossings(line, c.Points) > 0).ToArray();
                JToken[] expected = _impact.Where(r => (string?)r["designation"] == (string?)definition["designation"]).Select(r => r["connection"]!).ToArray();
                if (crossed.Any(c => Crossings(line, c.Points) != 1) || crossed.Length != expected.Length || crossed.Any(c => !expected.Any(e => JToken.DeepEquals(e, c.Reference)))
                    || allSegments.Any(s => Crossings(line, s) > 0 && !knownSegments.Contains(Segment(s))))
                { throw Missing("the definition line does not cross exactly the planned cores once"); }
            }
        }

        private string Result(Inventory inventory)
        {
            result["cableDefinitions"] = _definitions;
            result["coreImpact"] = _impact;
            result["generation"] = "A55: wires -> generate -> definition line -> generate -> committed bind -> generate -> cores -> generate; failure undoes all confirmed commits.";
            result["undoSteps"] = 6 + (result["symbols"]!.Any() ? 1 : 0) + (result["graphicalAutoconnect"]!.Any() ? 1 : 0);
            return Fingerprint.Of(inventory.Names.Select(n => "name:" + n).Concat(inventory.Wires.Select(w => BridgeJson.FromObject(w).ToString(Formatting.None))));
        }
    }

    /// <summary>Live T8b: a connection without a cable reads its cable name as the bare separator "+".</summary>
    internal static bool HasCable(string? name) => name is not null && name.Trim('=', '+', '&', ' ').Length > 0;
    private static bool SameWire(DrawingLocator wire, JObject given) => (string?)given["project"] is { } project && ProjectResolver.SamePath(project, wire.Project)
        && (string?)given["page"] == wire.Page && (int?)given["type"] == wire.Type && (long?)given["oid"] == wire.Oid;
    private static int Crossings(double[][] line, double[][] points) => points.Zip(points.Skip(1), (a, b) =>
    {
        bool vertical = line[0][0] == line[1][0];
        if (Math.Min(a[0], b[0]) > Math.Max(line[0][0], line[1][0]) || Math.Max(a[0], b[0]) < Math.Min(line[0][0], line[1][0]) || Math.Min(a[1], b[1]) > Math.Max(line[0][1], line[1][1]) || Math.Max(a[1], b[1]) < Math.Min(line[0][1], line[1][1]))
        { return 0; }
        if (vertical == (a[0] == b[0]))
        { return 2; }
        double[] crossing = vertical ? [line[0][0], a[1]] : [a[0], line[0][1]];
        return line.Concat([a, b]).Any(p => p.SequenceEqual(crossing)) ? 2 : 1;
    }).Sum();
    private static string Text(JToken? token, string at, int limit)
    {
        Require(token?.Type == JTokenType.String && !string.IsNullOrWhiteSpace((string?)token) && ((string)token!).Length <= limit && !((string)token!).Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format), at, "Supply nonempty bounded text without controls.");
        return (string)token!;
    }
    private static BridgeErrorException Missing(string why) => new(ErrorReason.CapabilityMissing, "Read complete, unbranched same-page wire geometry and unused cable names; the definition line must cross exactly the explicit, unassigned cores once (" + why + ").", metadata: new Dictionary<string, string> { ["missing"] = "connection.create.cable.execute" });
}
