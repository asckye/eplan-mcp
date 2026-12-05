using System.Text.RegularExpressions;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>
/// The walk of <see cref="OperationNames.CircuitTrace"/> (ADR-0069), kept free of EPLAN so every topology is a Small
/// test. It reads nothing: the operation hands it every connection of the project and the names of its terminals.
/// Breadth first from the start pins; wires, same-name interruption points and terminals are always followed, contacts
/// and poles by mode, inferred from their connection point names.
/// </summary>
public static class CircuitTrace
{
    private static readonly Regex _pole = new("^([1-9])$", RegexOptions.CultureInvariant);
    private static readonly Regex _iecPole = new("^([LT])([1-3])$", RegexOptions.CultureInvariant);
    private static readonly Regex _numberedPole = new("^([1-6])([LT])([1-3])$", RegexOptions.CultureInvariant);
    private static readonly Regex _auxiliary = new("^([1-9])([1-9])$", RegexOptions.CultureInvariant);
    private const string InterruptionPrefix = "<interruption:";

    public static CircuitTraceData Run(
        IReadOnlyList<ConnectionRecord> connections, ISet<string> terminals, string device, string? pin, string mode, int maxHops, int maxNodes)
    {
        var graph = new Graph(connections, terminals, mode);
        var data = new CircuitTraceData { Device = device, Mode = mode };
        var reached = new Dictionary<string, CircuitTraceNode>(StringComparer.Ordinal);
        var followed = new HashSet<string>(StringComparer.Ordinal);
        var pages = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>();

        IEnumerable<string> starts = pin is null ? graph.PinsOf(device) : [Graph.PinId(device, pin)];
        foreach (string start in starts)
        {
            if (reached.Count >= maxNodes)
            { data.Truncated = "max_nodes"; break; }
            reached[start] = graph.Node(start, 0, null, graph.FirstPage(start));
            queue.Enqueue(start);
        }

        while (queue.Count > 0)
        {
            string current = queue.Dequeue();
            CircuitTraceNode node = reached[current];
            data.Nodes.Add(node);
            if (node.Page is { } here && pages.Add(here))
            { data.Pages.Add(here); }
            data.Unresolved.AddRange(graph.OpenEnds(current));
            foreach (Graph.Link link in graph.Links(current))
            {
                string key = string.CompareOrdinal(current, link.To) < 0 ? current + "\n" + link.To + "\n" + link.Kind : link.To + "\n" + current + "\n" + link.Kind;
                if (reached.ContainsKey(link.To))
                {
                    // A loop or the way back: the link is part of the circuit, the node is already there.
                    if (followed.Add(key))
                    { data.Edges.Add(link.Edge(current)); }
                    continue;
                }

                if (node.Hops >= maxHops)
                { data.Truncated ??= "max_hops"; continue; }
                if (reached.Count >= maxNodes)
                { data.Truncated = "max_nodes"; continue; }
                followed.Add(key);
                data.Edges.Add(link.Edge(current));
                reached[link.To] = graph.Node(link.To, node.Hops + 1, current, link.Page ?? node.Page);
                queue.Enqueue(link.To);
            }
        }

        return data;
    }

    /// <summary>The adjacency built once from the project's connections.</summary>
    private sealed class Graph
    {
        private readonly Dictionary<string, List<Link>> _links = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> _pins = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string?> _firstPage = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> _interruptions = new(StringComparer.Ordinal);
        private readonly Dictionary<string, (string Device, string? Pin, string Kind)> _names = new(StringComparer.Ordinal);
        private readonly HashSet<string> _openWires = new(StringComparer.Ordinal);

        public Graph(IReadOnlyList<ConnectionRecord> connections, ISet<string> terminals, string mode)
        {
            foreach (ConnectionRecord c in connections.Where(c => !c.Is3D))
            {
                string? a = End(c.StartDevice ?? c.StartInterruption, c.StartPin), b = End(c.EndDevice ?? c.EndInterruption, c.EndPin);
                if (a is not null)
                { if (!_firstPage.ContainsKey(a)) { _firstPage[a] = c.Page; } }
                if (b is not null)
                { if (!_firstPage.ContainsKey(b)) { _firstPage[b] = c.Page; } }
                if (a is null || b is null)
                {
                    if ((a ?? b) is { } known)
                    { _openWires.Add(known); }
                    continue;
                }

                Add(a, new Link(b, "wire", c.Page, c.Designation, false));
                Add(b, new Link(a, "wire", c.Page, c.Designation, false));
            }

            foreach (List<string> points in _interruptions.Values.Where(p => p.Count > 1))
            {
                foreach (string from in points)
                {
                    foreach (string to in points.Where(p => !string.Equals(p, from, StringComparison.Ordinal)))
                    { Add(from, new Link(to, "interruption", null, null, false)); }
                }
            }

            foreach (KeyValuePair<string, List<string>> device in _pins)
            {
                string[] pins = [.. device.Value.Distinct(StringComparer.Ordinal)];
                foreach (string[] group in Groups(device.Key, pins, terminals.Contains(device.Key), mode))
                {
                    string kind = terminals.Contains(device.Key) ? "terminal" : "device";
                    foreach (string from in group)
                    {
                        foreach (string to in group.Where(p => !string.Equals(p, from, StringComparison.Ordinal)))
                        { Add(PinId(device.Key, from), new Link(PinId(device.Key, to), kind, null, null, kind == "device")); }
                    }
                }
            }
        }

        public static string PinId(string device, string pin) => device + "|" + pin;

        public IEnumerable<string> PinsOf(string device) =>
            _pins.TryGetValue(device, out List<string>? pins) ? pins.Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal).Select(p => PinId(device, p)) : [];

        public string? FirstPage(string id) => _firstPage.TryGetValue(id, out string? page) ? page : null;

        public List<Link> Links(string id) => _links.TryGetValue(id, out List<Link>? links) ? links : [];

        public CircuitTraceNode Node(string id, int hops, string? via, string? page)
        {
            (string device, string? pin, string kind) = _names.TryGetValue(id, out var name) ? name : (id, null, "pin");
            return new CircuitTraceNode { Id = id, Kind = kind, Device = device, Pin = pin, Page = page, Hops = hops, Via = via };
        }

        public IEnumerable<CircuitTraceOpenEnd> OpenEnds(string id)
        {
            if (_openWires.Contains(id))
            { yield return new CircuitTraceOpenEnd { Node = id, Reason = "open_wire" }; }
            if (_names.TryGetValue(id, out var name) && name.Kind == "interruption" && _interruptions[name.Device].Count < 2)
            { yield return new CircuitTraceOpenEnd { Node = id, Reason = "orphan_interruption" }; }
        }

        private void Add(string from, Link link)
        {
            if (!_links.TryGetValue(from, out List<Link>? links))
            { _links[from] = links = []; }
            links.Add(link);
        }

        /// <summary>The node id of one connection end, registering its name; null for an end without a device.</summary>
        private string? End(string? device, string? pin)
        {
            if (string.IsNullOrEmpty(device))
            { return null; }
            if (device!.StartsWith(InterruptionPrefix, StringComparison.Ordinal) && Interruption(device) is { } point)
            {
                string id = "interruption|" + point.Page + "|" + point.Name;
                if (!_names.ContainsKey(id))
                {
                    _names[id] = (point.Name, null, "interruption");
                    if (!_interruptions.TryGetValue(point.Name, out List<string>? same))
                    { _interruptions[point.Name] = same = []; }
                    same.Add(id);
                }

                return id;
            }

            string pinName = pin ?? string.Empty;
            string pinId = PinId(device, pinName);
            if (!_names.ContainsKey(pinId))
            {
                _names[pinId] = (device, pinName, "pin");
                if (!_pins.TryGetValue(device, out List<string>? pins))
                { _pins[device] = pins = []; }
                pins.Add(pinName);
            }

            return pinId;
        }

        private static (string Page, string Name)? Interruption(string endpoint)
        {
            try
            {
                var parts = JArray.Parse(endpoint.Substring(InterruptionPrefix.Length, endpoint.Length - InterruptionPrefix.Length - 1));
                return parts.Count == 2 && (string?)parts[0] is { } page && (string?)parts[1] is { } name ? (page, name) : null;
            }
            catch (Newtonsoft.Json.JsonException)
            { return null; }
        }

        /// <summary>
        /// The pins of one device that are the same circuit: every pin of a terminal; by mode, the main poles
        /// (1/2, 3/4, L1/T1, 1L1/2T1 ...) and the auxiliary contacts sharing a tens digit (13/14, 11/12/14 ...).
        /// </summary>
        private static IEnumerable<string[]> Groups(string device, string[] pins, bool terminal, string mode)
        {
            if (terminal)
            {
                if (pins.Length > 1)
                { yield return pins; }
                yield break;
            }

            bool supply = mode is CircuitTraceModes.Supply or CircuitTraceModes.Both;
            bool signal = mode is CircuitTraceModes.Signal or CircuitTraceModes.Both;
            var groups = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (string pin in pins)
            {
                string? key = null;
                Match m;
                if (supply && (m = _pole.Match(pin)).Success)
                { key = "pole" + ((int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) + 1) / 2).ToString(System.Globalization.CultureInfo.InvariantCulture); }
                else if (supply && (m = _iecPole.Match(pin)).Success)
                { key = "pole" + m.Groups[2].Value; }
                else if (supply && (m = _numberedPole.Match(pin)).Success)
                { key = "pole" + m.Groups[3].Value; }
                else if (signal && (m = _auxiliary.Match(pin)).Success)
                { key = "aux" + m.Groups[1].Value; }
                if (key is null)
                { continue; }
                if (!groups.TryGetValue(key, out List<string>? group))
                { groups[key] = group = []; }
                group.Add(pin);
            }

            foreach (List<string> group in groups.Values.Where(g => g.Count > 1))
            { yield return [.. group]; }
        }

        public sealed class Link(string to, string kind, string? page, string? core, bool inferred)
        {
            public string To { get; } = to;
            public string Kind { get; } = kind;
            public string? Page { get; } = page;

            public CircuitTraceEdge Edge(string from) => new() { From = from, To = To, Kind = Kind, Page = Page, Core = core, Inferred = inferred };
        }
    }
}
