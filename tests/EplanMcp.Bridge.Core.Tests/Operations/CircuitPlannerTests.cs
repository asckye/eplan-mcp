using EplanMcp.Bridge.Core.Operations;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Tests.Operations;

/// <summary>ADR-0071 (owner 2026-12-05): the offline layout of the two circuit blocks, including the owner's three layout rules.</summary>
[Trait("Size", "Small")]
public sealed class CircuitPlannerTests
{
    private const string Page = "=GAC+UC1/8";
    private static readonly string[] _terminals = ["terminal1", "terminal2", "terminal3", "terminal_pe"];

    private static CircuitSymbols Symbols(double[]? motor = null)
    {
        var symbols = new CircuitSymbols { CoilPin = 0, PlcPin = 0 };
        symbols.Poles["protection"] = [0, 4, 8];
        symbols.Poles["contactor"] = [2, 6, 10];
        symbols.Poles["overload"] = [0, 4, 8];
        symbols.Poles["motor"] = motor ?? [-4, 0, 4];
        return symbols;
    }

    private static CircuitCreateArgs Distribution(int upper = 5, int? lower = 5, CircuitStyle? style = null, string? part = "QUATTRO-PART") => new()
    {
        Project = "Line1",
        Page = Page,
        Kind = CircuitPlanner.Distribution,
        Distribution = new()
        {
            Strip = "-XD2",
            StripText = "24 V DC",
            Part = part,
            Upper = new() { Source = "XD1:1a", Outputs = upper },
            Lower = lower is null ? null : new() { Source = "XD1:5a", Outputs = lower },
        },
        Style = style ?? new CircuitStyle { SparePerGroup = 1 },
    };

    private static CircuitMotor Motor(bool control = false) => new()
    {
        Text = new() { ["en_US"] = "Conveyor" },
        ProtectionPart = "MPCB",
        ContactorPart = "CONTACTOR",
        MotorPart = "MOTOR",
        CablePart = "CABLE",
        TerminalPart = "ST4",
        PeTerminalPart = "ST4-PE",
        Control = control ? new() { PlcPoint = "=K1+UC1-KE3:4", PlcAddress = "Q0.0", ZeroVolt = "XD2:5a" } : null,
    };

    private static CircuitCreateArgs Feeders(int count, bool control = false, CircuitStyle? style = null) => new()
    {
        Project = "Line1",
        Page = Page,
        Kind = CircuitPlanner.MotorFeeder,
        Motors = [.. Enumerable.Range(0, count).Select(_ => Motor(control))],
        Style = style ?? new CircuitStyle { PagePrefix = true },
    };

    private static CircuitPlan Plan(CircuitCreateArgs args, IReadOnlyList<DrawingPlacement>? placements = null, IEnumerable<string>? tags = null, CircuitSymbols? symbols = null) =>
        CircuitPlanner.Plan(args, placements ?? [], tags ?? [], symbols ?? Symbols());

    private static string Refused(CircuitCreateArgs args, IReadOnlyList<DrawingPlacement>? placements = null, IEnumerable<string>? tags = null, CircuitSymbols? symbols = null)
    {
        BridgeErrorException error = Assert.Throws<BridgeErrorException>(() => Plan(args, placements, tags, symbols));
        Assert.Equal(ErrorReason.InvalidArgument, error.Error.Reason);
        return error.Error.Message;
    }

    private static JObject Item(CircuitPlan plan, string role) => plan.Items.Single(i => i.Role == role).Item;

    private static double[] At(JObject item) => item["position"]!.ToObject<double[]>()!;

    [Fact]
    public void Distribution_TwoRows_LaysOutTerminalsPointsAndBreaks()
    {
        CircuitPlan plan = Plan(Distribution());

        // 5 outputs need terminal 1 (3 outlets) and terminal 2 (4); one spare terminal per row from the plugins.
        Assert.Equal([1, 2, 3, 4, 5, 6], plan.Items.Where(i => i.Role.Contains(".terminal", StringComparison.Ordinal)).Select(i => (int)i.Item["terminal_number"]!));
        Assert.Equal([32.0, 44, 60], plan.Items.Where(i => i.Role.StartsWith("upper.terminal", StringComparison.Ordinal)).Select(i => (double)i.Item["x"]!));
        Assert.Equal(["X4_B_1", "X4_B_2", "X4_B_2"], plan.Items.Where(i => i.Role.StartsWith("lower.terminal", StringComparison.Ordinal)).Select(i => (string)i.Item["symbol"]!));
        Assert.All(plan.Items.Where(i => i.Role.StartsWith("lower.terminal", StringComparison.Ordinal)), i => Assert.Equal(6, (int)i.Item["symbol_variant"]!));
        Assert.Equal([16.0, 264], Item(plan, "upper.terminal1")["terminal_strip_position"]!.ToObject<double[]>()!);
        Assert.Equal("24 V DC", (string)Item(plan, "upper.terminal1")["terminal_strip_text"]!);

        string[] upper = [.. plan.Items.Where(i => i.Role.StartsWith("upper.output.", StringComparison.Ordinal)).Select(i => (string)i.Item["name"]!)];
        Assert.Equal(["XD2:1a", "XD2:1b", "XD2:1c", "XD2:2a", "XD2:2b"], upper);
        Assert.Equal(["XD2:4a", "XD2:4b", "XD2:4c", "XD2:5a", "XD2:5b"], plan.Items.Where(i => i.Role.StartsWith("lower.output.", StringComparison.Ordinal)).Select(i => (string)i.Item["name"]!));
        JObject first = Item(plan, "upper.output.XD2:1a"), last = Item(plan, "lower.output.XD2:5b");
        Assert.Equal([32.0, 254], At(first));
        Assert.Equal((3, "Up"), ((int)first["symbol_variant"]!, (string)first["direction"]!));
        Assert.Equal([48.0, 94], At(last));
        Assert.Equal((1, "Down"), ((int)last["symbol_variant"]!, (string)last["direction"]!));
    }

    [Fact]
    public void Distribution_BreaksAtEveryFacingPin_BeforeTheFirstGeneration()
    {
        CircuitPlan plan = Plan(Distribution());

        int generate = plan.Items.FindIndex(i => i.Tool == "connection_generate");
        int[] breaks = [.. plan.Items.Select((item, index) => (item, index)).Where(p => (string?)p.item.Item["kind"] == "autoconnect_break").Select(p => p.index)];
        Assert.Equal(1, plan.Items.Count(i => i.Tool == "connection_generate"));
        Assert.All(breaks, b => Assert.True(b < generate));
        Assert.True(plan.Items.Take(generate).All(i => i.Tool != "connection_create" || (string?)i.Item["kind"] != "cable_definition"));

        // Terminal 1 has outlets at 0/4/8, terminals 2 and 3 at 0/4/8/12: every facing pin, used or spare, gets one.
        double[] xs = [.. breaks.Select(b => At(plan.Items[b].Item)[0])];
        Assert.Equal([32.0, 36, 40, 44, 48, 52, 56, 60, 64, 68, 72], xs);
        Assert.All(breaks, b => Assert.InRange(At(plan.Items[b].Item)[1], 94 + 4, 254 - 4));
    }

    [Fact]
    public void Distribution_UpperRowNearTheFrame_IsFedFromTheLeft()
    {
        CircuitPlan plan = Plan(Distribution());

        JObject source = Item(plan, "upper.source");
        Assert.Equal([20.0, 272], At(source));
        Assert.Equal((4, "Right", "XD1:1a"), ((int)source["symbol_variant"]!, (string)source["direction"]!, (string)source["name"]!));
        JObject corner = Item(plan, "upper.source.corner");
        Assert.Equal([32.0, 272], At(corner));
        Assert.Equal(["Down", "Left"], corner["directions"]!.ToObject<string[]>()!);
        JObject lower = Item(plan, "lower.source");
        Assert.Equal([32.0, 74], At(lower));
        Assert.Equal((5, "Up"), ((int)lower["symbol_variant"]!, (string)lower["direction"]!));
    }

    [Fact]
    public void Distribution_UpperRowAtOrBelow248_IsFedFromAbove()
    {
        CircuitPlan plan = Plan(Distribution(style: new CircuitStyle { UpperRowY = 248 }));

        JObject source = Item(plan, "upper.source");
        Assert.Equal([32.0, 258], At(source));
        Assert.Equal((7, "Down"), ((int)source["symbol_variant"]!, (string)source["direction"]!));
        Assert.DoesNotContain(plan.Items, i => i.Role == "upper.source.corner");
    }

    [Fact]
    public void Distribution_SingleRow_BreaksBelowItsPoints()
    {
        CircuitPlan plan = Plan(Distribution(upper: 3, lower: null, style: new CircuitStyle()));

        Assert.Equal(3, plan.Items.Count(i => i.Role.StartsWith("upper.output.", StringComparison.Ordinal)));
        Assert.All(plan.Items.Where(i => (string?)i.Item["kind"] == "autoconnect_break"), i => Assert.Equal(248, At(i.Item)[1]));
        Assert.DoesNotContain(plan.Items, i => i.Role.StartsWith("lower.", StringComparison.Ordinal));
    }

    [Fact]
    public void Distribution_PartFromThePlugins_AndMissingPartIsRefused()
    {
        CircuitPlan plan = Plan(Distribution(part: null, style: new CircuitStyle { DistributionPart = "PLUGIN-QUATTRO" }));
        Assert.All(plan.Items.Where(i => i.Tool == "device_place"), i => Assert.Equal("PLUGIN-QUATTRO", (string)i.Item["part"]!));

        string message = Refused(Distribution(part: null, style: new CircuitStyle()));
        Assert.Contains("missing terminal part", message, StringComparison.Ordinal);
        Assert.Contains("eplan_part_search", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Distribution_DefaultStrip_TakesTheProjectsNextFreeNumber()
    {
        CircuitCreateArgs args = Distribution();
        args.Distribution!.Strip = null;

        CircuitPlan plan = Plan(args, tags: ["=GAB+UC1-XD1", "=GAB+UC1-XD3:2", "-8QA1"]);

        Assert.Equal("-XD4", (string)Item(plan, "upper.terminal1")["terminal_strip"]!);
        Assert.Contains(plan.Items, i => (string?)i.Item["name"] == "XD4:1a");
    }

    [Fact]
    public void Distribution_TakenStripAndTooManyOutputs_AreRefused()
    {
        Assert.Contains("'-XD2' is already used", Refused(Distribution(), tags: ["=GAB+UC1-XD2"]), StringComparison.Ordinal);

        CircuitCreateArgs args = Distribution(upper: 39, lower: 39);
        args.StartColumn = 8;
        Assert.Contains("beyond column 10", Refused(args), StringComparison.Ordinal);
        args.StartColumn = 1;
        Plan(args);
    }

    [Fact]
    public void ObjectsInTheBlocksArea_AreRefusedWithTheirLocators()
    {
        DrawingPlacement inside = new() { Kind = "Function", Locator = new() { Oid = 4711 }, Location = [40, 260], Bounds = [38, 258, 46, 266] };
        DrawingPlacement aside = new() { Kind = "Text", Locator = new() { Oid = 4712 }, Location = [300, 150], Bounds = [296, 148, 320, 154] };

        string message = Refused(Distribution(), placements: [inside, aside]);

        Assert.Contains("1 object(s) already lie where the block draws", message, StringComparison.Ordinal);
        Assert.Contains("oid 4711", message, StringComparison.Ordinal);
        Assert.DoesNotContain("oid 4712", message, StringComparison.Ordinal);
        Plan(Distribution(), placements: [aside]);
    }

    [Fact]
    public void MotorFeeder_LinesUpThePolesOnTheColumnCentre()
    {
        CircuitPlan plan = Plan(Feeders(2));

        Assert.Equal((28.0, 248.0), ((double)Item(plan, "motor1.protection")["x"]!, (double)Item(plan, "motor1.protection")["y"]!));
        Assert.Equal((26.0, 212.0), ((double)Item(plan, "motor1.contactor")["x"]!, (double)Item(plan, "motor1.contactor")["y"]!));
        Assert.Equal((32.0, 64.0), ((double)Item(plan, "motor1.motor")["x"]!, (double)Item(plan, "motor1.motor")["y"]!));
        Assert.Equal([28.0, 32, 36, 44], _terminals.Select(t => (double)Item(plan, "motor1." + t)["x"]!));
        Assert.Equal("PE", (string)Item(plan, "motor1.terminal_pe")["terminal_number"]!);
        Assert.Equal(68.0, (double)Item(plan, "motor2.protection")["x"]!);
        Assert.Equal([[12.0, 16, 52, 292], [52.0, 16, 92, 292]], plan.Regions);
        JObject box = Item(plan, "motor1.field_box");
        Assert.Equal(("+M", 14.0, 108.0, 50.0, 40.0), ((string)box["location_box"]!, (double)box["x"]!, (double)box["y"]!, (double)box["corner_x"]!, (double)box["corner_y"]!));
        Assert.Equal([32.0, 24], At(Item(plan, "motor1.path_text")));
    }

    [Fact]
    public void MotorFeeder_DefaultTags_FollowTheLetterCodesAndPagePrefix()
    {
        CircuitPlan plan = Plan(Feeders(2), tags: ["-8QA1", "=GAA+UC1-XD7", "+M-WD2"]);

        Assert.Equal(["-8FC1", "-8QA2", "+M-8MA1", "-XD8", "+M-WD3", "-8FC2", "-8QA3", "+M-8MA2", "-XD9", "+M-WD4"], plan.Tags);
        Assert.Equal("+M-WD3", (string)Item(plan, "motor1.cable")["designation"]!);
        Assert.Equal("-XD8", (string)Item(plan, "motor1.terminal1")["terminal_strip"]!);
    }

    [Fact]
    public void MotorFeeder_Busbar_BranchesAtEveryPoleAndPassesOn()
    {
        CircuitPlan plan = Plan(Feeders(2));

        Assert.Equal([24.0, 284], At(Item(plan, "bus.L1.in")));
        Assert.Equal((4, "Right"), ((int)Item(plan, "bus.L1.in")["symbol_variant"]!, (string)Item(plan, "bus.L1.in")["direction"]!));
        Assert.Equal([28.0, 284], At(Item(plan, "bus.L1.1")));
        Assert.Equal([36.0, 276], At(Item(plan, "bus.L3.1")));
        Assert.Equal([84.0, 268], At(Item(plan, "bus.PE.2")));
        Assert.Equal([88.0, 268], At(Item(plan, "bus.PE.out")));
        Assert.Equal("t_node", (string)Item(plan, "bus.L2.2")["kind"]!);
        Assert.Equal(0, (int)Item(plan, "bus.L2.2")["symbol_variant"]!);
        Assert.DoesNotContain(plan.Items, i => i.Role.StartsWith("bus.N", StringComparison.Ordinal));
    }

    [Fact]
    public void MotorFeeder_BusbarEndingHere_EndsInCorners()
    {
        CircuitCreateArgs args = Feeders(1);
        args.BusbarOut = false;

        CircuitPlan plan = Plan(args);

        Assert.Equal("corner", (string)Item(plan, "bus.L1.1")["kind"]!);
        Assert.DoesNotContain(plan.Items, i => i.Role.EndsWith(".out", StringComparison.Ordinal));
        args.WithNeutral = true;
        Assert.Contains("N only passes through", Refused(args), StringComparison.Ordinal);
    }

    [Fact]
    public void MotorFeeder_CableAfterGeneration_CrossesThePhasesAndPe()
    {
        CircuitPlan plan = Plan(Feeders(1, style: new CircuitStyle { PowerWireCrossSection = 2.5 }));

        int generate = plan.Items.FindIndex(i => i.Tool == "connection_generate");
        int cable = plan.Items.FindIndex(i => i.Role == "motor1.cable");
        Assert.True(cable > generate);
        JObject item = plan.Items[cable].Item;
        Assert.Equal([[20.0, 96], [48.0, 96]], item["points"]!.ToObject<double[][]>()!);
        Assert.Equal(["1", "2", "3", "GNYE"], item["cores"]!.Select(c => (string)c["label"]!));
        Assert.Equal([28.0, 32, 36, 44], item["cores"]!.Select(c => (double)c["x"]!));
        Assert.Equal("CABLE", (string)item["part"]!);
        Assert.Equal(3, plan.Items.Count(i => (string?)i.Item["kind"] == "definition_point" && plan.Items.IndexOf(i) > generate));
        Assert.Equal("2.5", (string)Item(plan, "motor1.definition1")["cross_section"]!);
    }

    [Fact]
    public void MotorFeeder_Control_TakesItsOwnColumnTwoToTheRight()
    {
        CircuitPlan plan = Plan(Feeders(2, control: true));

        JObject point = Item(plan, "motor1.plc_point");
        Assert.Equal((112.0, 240.0, "PLC_CBOX_PLUG", 2), ((double)point["x"]!, (double)point["y"]!, (string)point["symbol"]!, (int)point["symbol_variant"]!));
        Assert.Equal(("=K1+UC1-KE3:4", "Q0.0"), ((string)point["plc_connection_point"]!, (string)point["plc_address"]!));
        JObject coil = Item(plan, "motor1.coil");
        Assert.Equal(((string)Item(plan, "motor1.contactor")["tag"]!, true, 112.0, 96.0), ((string)coil["tag"]!, (bool)coil["join_device"]!, (double)coil["x"]!, (double)coil["y"]!));
        Assert.Equal([112.0, 84], At(Item(plan, "motor1.zero_volt.corner")));
        JObject zero = Item(plan, "motor1.zero_volt");
        Assert.Equal([100.0, 84], At(zero));
        Assert.Equal((4, "XD2:5a"), ((int)zero["symbol_variant"]!, (string)zero["name"]!));
        Assert.All(plan.Items.Where(i => i.Role.StartsWith("motor1.zero_volt", StringComparison.Ordinal)), i => Assert.True(At(i.Item)[1] > 68));

        // Motor 2 starts after main, coil-text and control columns: column 4.
        Assert.Equal(148.0, (double)Item(plan, "motor2.protection")["x"]!);
        Assert.Equal([12.0, 16, 132, 292], plan.Regions[0]);
        Assert.NotEqual((double)Item(plan, "motor1.contactor")["x"]!, (double)coil["x"]!);
    }

    [Fact]
    public void MotorFeeder_TooManyColumns_IsRefused()
    {
        Assert.Contains("need 12 columns", Refused(Feeders(4, control: true)), StringComparison.Ordinal);
        Plan(Feeders(3, control: true));
        Plan(Feeders(10));
        Assert.Contains("give 1 to 10 motors", Refused(Feeders(11)), StringComparison.Ordinal);
    }

    [Fact]
    public void MotorFeeder_MissingParts_AreListedAtOnce()
    {
        CircuitCreateArgs args = Feeders(1, style: new CircuitStyle { Protection = "breaker_overload" });
        args.Motors![0].ContactorPart = null;
        args.Motors[0].TerminalPart = null;

        string message = Refused(args);

        Assert.Contains("/motors/0/contactor_part", message, StringComparison.Ordinal);
        Assert.Contains("/motors/0/terminal_part (or style.power_terminal.part)", message, StringComparison.Ordinal);
        Assert.Contains("/motors/0/overload_part", message, StringComparison.Ordinal);
        Assert.Contains("eplan_part_search", message, StringComparison.Ordinal);
        Assert.DoesNotContain("/motors/0/motor_part", message, StringComparison.Ordinal);
    }

    [Fact]
    public void MotorFeeder_BreakerAndOverload_AddTheOverloadRow()
    {
        CircuitCreateArgs args = Feeders(1, style: new CircuitStyle { Protection = "breaker_overload" });
        args.Motors![0].OverloadPart = "OVERLOAD";

        CircuitPlan plan = Plan(args);

        Assert.Equal((184.0, "OVERLOAD", "-FC2"), ((double)Item(plan, "motor1.overload")["y"]!, (string)Item(plan, "motor1.overload")["part"]!, (string)Item(plan, "motor1.overload")["tag"]!));
    }

    [Fact]
    public void MotorFeeder_PolesThatCannotLineUp_AreRefused()
    {
        Assert.Contains("pole pitches differ", Refused(Feeders(1), symbols: Symbols(motor: [0, 8, 16])), StringComparison.Ordinal);
        Assert.Contains("no three evenly spaced power poles", Refused(Feeders(1), symbols: Symbols(motor: [0, 4])), StringComparison.Ordinal);
    }

    [Fact]
    public void OtherLetterCodes_NeedExplicitTags()
    {
        string message = Refused(Feeders(1, style: new CircuitStyle { LetterCodes = "nfpa-79" }));
        Assert.Contains("/motors/0/protection_tag: give the tag", message, StringComparison.Ordinal);
        Assert.DoesNotContain("overload_tag", message, StringComparison.Ordinal);

        CircuitCreateArgs args = Feeders(1, style: new CircuitStyle { LetterCodes = "nfpa-79" });
        CircuitMotor m = args.Motors![0];
        (m.ProtectionTag, m.ContactorTag, m.MotorTag, m.StripTag, m.CableTag) = ("-CB1", "-M1", "+M-MTR1", "-TB1", "+M-W1");
        Assert.Equal(["-CB1", "-M1", "+M-MTR1", "-TB1", "+M-W1"], Plan(args).Tags);
        Assert.Contains("'-CB1' is already used", Refused(args, tags: ["=A+B-CB1"]), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, "/kind")]
    [InlineData("motor_feeder", "/motors")]
    [InlineData("potential_distribution", "/distribution: required")]
    public void ShapeProblems_AreRefused(string? kind, string expected)
    {
        var args = new CircuitCreateArgs { Project = "Line1", Page = Page, Kind = kind };
        Assert.Contains(expected, Refused(args), StringComparison.Ordinal);
        args.StartColumn = 11;
        Assert.Contains("/start_column", Refused(args), StringComparison.Ordinal);
    }
}
