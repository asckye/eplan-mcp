using System.Globalization;
using EplanMcp.Contracts;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>
/// The checked arguments of circuit.create.plan and circuit.create.execute (ADR-0071). The layout comes from
/// <see cref="CircuitPlanner"/>; the first terminal is checked as eplan_device_place checks it (page, part, symbol,
/// new strip), and the interruption points, corner and autoconnect breaks as eplan_connection_create checks them with
/// <c>generate:false</c>, in batches of 50. Motor feeders wait for the symbol facts the owner's next VM run verifies:
/// which function a part places, and its pole geometry before placement.
/// </summary>
internal sealed class CircuitCreateRequest
{
    private const int ConnectionBatch = 50;

    private CircuitCreateRequest(OpenProject project, PageScene scene, CircuitPlan plan, DevicePlaceRequest first, List<DevicePlaceArgs> terminals,
        List<JObject> connections, List<PlacementText> texts, string firstFingerprint)
    {
        Project = project;
        Scene = scene;
        Plan = plan;
        First = first;
        Terminals = terminals;
        Connections = connections;
        Texts = texts;
        _firstFingerprint = firstFingerprint;
    }

    private readonly string _firstFingerprint;

    public OpenProject Project { get; }

    public PageScene Scene { get; }

    public CircuitPlan Plan { get; }

    public DevicePlaceRequest First { get; }

    /// <summary>Every terminal as eplan_device_place would place it, the first creating the strip.</summary>
    public List<DevicePlaceArgs> Terminals { get; }

    /// <summary>The planned eplan_connection_create batches, each with its <c>symbols</c> for <see cref="IConnectionCreator.Prepare"/>.</summary>
    public List<JObject> Connections { get; }

    public List<PlacementText> Texts { get; }

    public string Page => Scene.Page.Page;

    public static CircuitCreateRequest Check(CircuitCreateArgs args, IProjectCatalog catalog, IPageReader pages, IDeviceRenamer names, IPartsDatabase parts,
        IDevicePlacer placer, IConnectionCreator creator)
    {
        if (args.Kind == CircuitPlanner.MotorFeeder)
        {
            throw new BridgeErrorException(ErrorReason.CapabilityMissing,
                "motor_feeder is planned (ADR-0071) but not yet drawable: which function each part places and its pole geometry before placement are verified on EPLAN first. Draw motor feeders with eplan_device_place and eplan_connection_create meanwhile.",
                retryable: false);
        }

        OpenProject project = WriteArguments.Writable(catalog, args.Project);
        PageScene scene = creator.Read(project.Path, args.Page?.Trim() ?? "");
        if (scene.PageType != "Circuit")
        { throw WriteArguments.Invalid([$"/page: '{scene.Page.Page}' is a {scene.PageType} page; a circuit block goes on a Circuit page."]); }

        CircuitPlan plan = CircuitPlanner.Plan(args, scene.Page.Placements, names.FunctionNames(project.Path), new CircuitSymbols());
        List<DevicePlaceArgs> terminals = [.. plan.Items.Where(i => i.Tool == "device_place").Select(i => Terminal(args.Project!, scene.Page.Page, i.Item))];
        DevicePlaceRequest first = DevicePlaceRequest.Check(terminals[0], catalog, pages, names, parts, placer);
        string firstFingerprint = DevicePlacePlanOperation.Create(terminals[0], first, creator).Fingerprint;
        List<JObject> connections = [];
        CircuitPlanItem[] nodes = [.. plan.Items.Where(i => i.Tool == "connection_create")];
        for (int at = 0; at < nodes.Length; at += ConnectionBatch)
        {
            var request = new JObject
            {
                ["project"] = args.Project,
                ["page"] = scene.Page.Page,
                ["generate"] = false,
                ["snap_to_grid"] = false,
                ["layout_guard"] = "warn",
                ["items"] = new JArray(nodes.Skip(at).Take(ConnectionBatch).Select(i => i.Item.DeepClone())),
            };
            JObject planned = ConnectionCreatePlanner.Plan(request.ToString(Formatting.None), scene, creator);
            planned["request"] = request;
            connections.Add(planned);
        }

        List<PlacementText> texts = [.. plan.Items.Where(i => i.Tool == "placement_create").Select(i => new PlacementText
        {
            Kind = "path_text",
            Position = i.Item["position"]!.ToObject<double[]>()!,
            Contents = i.Item["contents"]!.ToObject<Dictionary<string, string>>()!,
            HeightMm = -16002,
        })];
        return new CircuitCreateRequest(project, scene, plan, first, terminals, connections, texts, firstFingerprint);
    }

    /// <summary>A terminal's full name: the first terminal's checked strip with this terminal's number.</summary>
    public string TagOf(DevicePlaceArgs terminal) => First.Tag.Substring(0, First.Tag.LastIndexOf(':') + 1) + terminal.TerminalNumber;

    public string Fingerprint() => Operations.Fingerprint.Of(
        Plan.Items.Select(i => i.Tool + "|" + i.Role + "|" + i.Item.ToString(Formatting.None))
            .Concat(Connections.Select(c => (string?)c["fingerprint"] ?? ""))
            .Append(_firstFingerprint)
            .Append(Scene.Page.Placements.Count.ToString(CultureInfo.InvariantCulture)));

    /// <summary>The preview: per terminal one change, then the incoming and outgoing points and the autoconnect breaks.</summary>
    public List<PlannedChange> Changes()
    {
        var changes = new List<PlannedChange>();
        foreach (DevicePlaceArgs t in Terminals)
        {
            changes.Add(new()
            {
                Action = "create",
                Kind = "terminal",
                Name = TagOf(t),
                Property = "part",
                NewValue = string.Format(CultureInfo.InvariantCulture, "{0}; {1}/{2} variant {3} at ({4:0.##}, {5:0.##})", First.Part, t.Library, t.Symbol, t.SymbolVariant, t.X, t.Y),
            });
        }

        JObject[] items = [.. Plan.Items.Where(i => i.Tool == "connection_create").Select(i => i.Item)];
        changes.Add(Summary("interruption_point", items.Where(i => (string?)i["kind"] == "interruption_point").Select(i => (string)i["name"]!)));
        changes.Add(Summary("autoconnect_break", [items.Count(i => (string?)i["kind"] == "autoconnect_break").ToString(CultureInfo.InvariantCulture) + " breaks between or below the rows, before the one generation"]));
        if (Texts.Count > 0)
        { changes.Add(Summary("path_text", Texts.Select(t => string.Join(" / ", t.Contents.Values)))); }

        return changes;
    }

    private PlannedChange Summary(string kind, IEnumerable<string> values) => new() { Action = "create", Kind = kind, Name = Page, NewValue = string.Join(", ", values) };

    private static DevicePlaceArgs Terminal(string project, string page, JObject item) => new()
    {
        Project = project,
        Page = page,
        Part = (string?)item["part"],
        Library = (string?)item["library"],
        Symbol = (string?)item["symbol"],
        SymbolVariant = (int?)item["symbol_variant"],
        TerminalStrip = (string?)item["terminal_strip"],
        TerminalNumber = (string?)item["terminal_number"],
        TerminalStripPosition = item["terminal_strip_position"]?.ToObject<double[]>(),
        TerminalStripText = (string?)item["terminal_strip_text"],
        X = (double)item["x"]!,
        Y = (double)item["y"]!,
        LayoutGuard = "warn",
    };
}
