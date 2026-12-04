using System.Text.Json;
using System.Text.Json.Nodes;
using EplanMcp.Host.Tools;
using EplanMcp.Packs;

namespace EplanMcp.Host.Tests.Tools;

/// <summary>M12 4.1: every builtin standard rule has a case that passes and a case that fails; the rest pin how scope treats empty values.</summary>
[Trait("Size", "Medium")]
public sealed class StandardRulePackTests
{
    private static readonly string[] _packs = ["iec-60204-1", "iec-81346"];
    private static readonly string[] _coveredRules =
    [
        "pe-green-yellow", "green-yellow-only-protective", "neutral-light-blue", "power-black", "dc-control-blue", "ac-control-red",
        "motor-letter", "coil-letter", "protection-letter", "switch-letter", "lamp-letter", "sensor-letter", "converter-letter", "plc-letter", "connector-letter", "cable-letter",
    ];

    public static TheoryData<string, string, string, RuleStatus> Wires => new()
    {
        { "pe-green-yellow", "PE", "GNYE", RuleStatus.Pass },
        { "pe-green-yellow", "PE", "RD", RuleStatus.Fail },
        { "pe-green-yellow", "PEN", "RD", RuleStatus.Fail },
        { "pe-green-yellow", "PE", "", RuleStatus.Unknown },
        { "pe-green-yellow", "L1", "RD", RuleStatus.NotApplicable },
        { "pe-green-yellow", "", "RD", RuleStatus.NotApplicable },
        { "green-yellow-only-protective", "PE", "GNYE", RuleStatus.Pass },
        { "green-yellow-only-protective", "L1", "GNYE", RuleStatus.Fail },
        { "green-yellow-only-protective", "L1", "BK", RuleStatus.NotApplicable },
        { "green-yellow-only-protective", "L1", "", RuleStatus.NotApplicable },
        { "neutral-light-blue", "N", "BU", RuleStatus.Pass },
        { "neutral-light-blue", "N", "BK", RuleStatus.Fail },
        { "neutral-light-blue", "NET", "BK", RuleStatus.NotApplicable },
        { "power-black", "L2", "BK", RuleStatus.Pass },
        { "power-black", "L2", "RD", RuleStatus.Fail },
        { "power-black", "L4", "RD", RuleStatus.NotApplicable },
        { "dc-control-blue", "24 V+", "BU", RuleStatus.Pass },
        { "dc-control-blue", "24V", "GY", RuleStatus.Fail },
        { "dc-control-blue", "0V", "GY", RuleStatus.Fail },
        { "dc-control-blue", "N", "GY", RuleStatus.NotApplicable },
        { "dc-control-blue", "0V", "BUWH", RuleStatus.Pass },
        // Owner sign-off 2026-11-10: N is blue only, orange excepted circuits included.
        { "neutral-light-blue", "N", "OG", RuleStatus.Fail },
        { "neutral-light-blue", "N", "BN", RuleStatus.Fail },
        { "power-black", "L1", "2", RuleStatus.Pass },
        { "ac-control-red", "230V AC", "RD", RuleStatus.Pass },
        { "ac-control-red", "~230V", "BK", RuleStatus.Fail },
        { "ac-control-red", "24V", "RD", RuleStatus.NotApplicable },
    };

    [Theory]
    [MemberData(nameof(Wires))]
    public async Task WireColourRules_FromThePotential(string rule, string potential, string colour, RuleStatus expected)
    {
        JsonObject wire = Row();
        wire["potentialName"] = potential;
        wire["colour"] = colour;
        Assert.Equal(expected, await EvaluateAsync("iec-60204-1", rule, new JsonObject { ["connections"] = new JsonArray(wire) }));
    }

    [Theory]
    [InlineData("pe-green-yellow", "A2", "PE", "GNYE", RuleStatus.Pass)]
    [InlineData("pe-green-yellow", "PE", "A1", "RD", RuleStatus.Fail)]
    [InlineData("pe-green-yellow", "PE1", "A1", "RD", RuleStatus.NotApplicable)]
    [InlineData("neutral-light-blue", "N", "A1", "BK", RuleStatus.Fail)]
    [InlineData("power-black", "T1", "U1", "BK", RuleStatus.Pass)]
    [InlineData("power-black", "T1", "U1", "RD", RuleStatus.Fail)]
    [InlineData("power-black", "A1", "A2", "RD", RuleStatus.NotApplicable)]
    public async Task WireColourRules_FromThePinsWithoutAPotential(string rule, string from, string to, string colour, RuleStatus expected)
    {
        JsonObject wire = Row();
        wire["from"] = new JsonObject { ["device"] = "-A", ["pin"] = from };
        wire["to"] = new JsonObject { ["device"] = "-B", ["pin"] = to };
        wire["potentialName"] = "";
        wire["colour"] = colour;
        Assert.Equal(expected, await EvaluateAsync("iec-60204-1", rule, new JsonObject { ["connections"] = new JsonArray(wire) }));
    }

    // Owner sign-off 2026-11-10: the functional colour rules skip cores of multicore cables; protective cores are still checked.
    [Theory]
    [InlineData("dc-control-blue", "24V", "BK", RuleStatus.NotApplicable)]
    [InlineData("neutral-light-blue", "N", "WH", RuleStatus.NotApplicable)]
    [InlineData("power-black", "L1", "BN", RuleStatus.NotApplicable)]
    [InlineData("pe-green-yellow", "PE", "BK", RuleStatus.Fail)]
    public async Task CableCores_SkipTheFunctionalColourRules(string rule, string potential, string colour, RuleStatus expected)
    {
        JsonObject wire = Row();
        wire["potentialName"] = potential;
        wire["colour"] = colour;
        var cable = new JsonObject { ["designation"] = "=BG+M-WG1", ["cores"] = new JsonArray(new JsonObject { ["locator"] = wire["locator"]!.DeepClone() }) };
        Assert.Equal(expected, await EvaluateAsync("iec-60204-1", rule, new JsonObject { ["connections"] = new JsonArray(wire), ["cables"] = new JsonArray(cable) }));
    }

    // The official EES IEC projects (2026-11-10): PE terminals, earthing strips and PE busbars; safety relay test outputs.
    [Theory]
    [InlineData("green-yellow-only-protective", "=MA1+UC1-XD1:PE", "2", "=MA1+M-11MA1", "", "GNYE", RuleStatus.Pass)]
    [InlineData("green-yellow-only-protective", "+S1-WE2", "1", "=GAA+S1-XD1:5", "1", "GNYE", RuleStatus.Pass)]
    [InlineData("green-yellow-only-protective", "=GAA+B1-QB1:1", "2", "=GAA+B1-XEA1:1", "1", "GNYE", RuleStatus.Pass)]
    [InlineData("green-yellow-only-protective", "-K1", "A1", "-X1:3", "1", "GNYE", RuleStatus.Fail)]
    [InlineData("power-black", "=KF+S1-K1", "T1", "=KF+S1-XD1:1", "1", "YE", RuleStatus.NotApplicable)]
    [InlineData("power-black", "-QA1", "T1", "-XD1:1", "1", "RD", RuleStatus.Fail)]
    public async Task WireColourRules_SeeTheDevicesAtTheEnds(string rule, string fromDevice, string fromPin, string toDevice, string toPin, string colour, RuleStatus expected)
    {
        JsonObject wire = Row();
        wire["from"] = new JsonObject { ["device"] = fromDevice, ["pin"] = fromPin };
        wire["to"] = new JsonObject { ["device"] = toDevice, ["pin"] = toPin };
        wire["potentialName"] = "";
        wire["colour"] = colour;
        Assert.Equal(expected, await EvaluateAsync("iec-60204-1", rule, new JsonObject { ["connections"] = new JsonArray(wire) }));
    }

    [Theory]
    [InlineData("motor-letter", "Motor", "=GAA+A1-MA1", "=GAA+A1-K1")]
    [InlineData("coil-letter", "Coil", "=GAA+A1-QA1", "=GAA+A1-M1")]
    [InlineData("coil-letter", "Coil", "=GAA+A1-KF2", "=GAA+A1-Y2")]
    [InlineData("protection-letter", "Overload", "=GAA+A1-FC1", "=GAA+A1-K1")]
    [InlineData("protection-letter", "CircuitBreaker", "=GAA+A1-Q1", "=GAA+A1-K1")]
    [InlineData("switch-letter", "Switch", "=GAA+A1-SG1", "=GAA+A1-K1")]
    [InlineData("switch-letter", "Switch", "=GAA+S1-QBA1", "=GAA+A1-K1")]
    [InlineData("lamp-letter", "SignalLamp", "=GAA+A1-PF1", "=GAA+A1-H1")]
    [InlineData("sensor-letter", "AnalogSensor", "=GAA+A1-BL1", "=GAA+A1-S1")]
    [InlineData("converter-letter", "Converter", "=GAA+A1-TA1", "=GAA+A1-U1")]
    [InlineData("plc-letter", "PLCBox", "=GAA+A1-KE1", "=GAA+A1-U1")]
    [InlineData("plc-letter", "PLCBox", "=PHA+S1-PHA1", "=GAA+A1-PF1")]
    [InlineData("connector-letter", "TerminalDefText", "=GAA+A1-XD1", "=GAA+A1-T1")]
    [InlineData("cable-letter", "Cable", "=GAA+A1-WD1", "=GAA+A1-C1")]
    public async Task LetterRules_PassTheClass_FailAnother_AndSkipOtherCategories(string rule, string category, string right, string wrong)
    {
        async Task<RuleStatus> Status(string tag, string kind, bool main = true)
        {
            JsonObject device = Row();
            device["tag"] = tag;
            device["category"] = kind;
            device["main"] = main;
            return await EvaluateAsync("iec-81346", rule, new JsonObject { ["devices"] = new JsonArray(device) });
        }
        Assert.Equal(RuleStatus.Pass, await Status(right, category));
        Assert.Equal(RuleStatus.Fail, await Status(wrong, category));
        Assert.Equal(RuleStatus.NotApplicable, await Status(wrong, "Topology"));
        Assert.Equal(RuleStatus.NotApplicable, await Status(wrong, category, main: false));
    }

    // The signed national packs, built in since 2026-12-04: one passing and one failing wire per rule.
    private static readonly (string Pack, string Rule, string Potential, string Colour, RuleStatus Expected)[] _national =
    [
        ("gb-t-5226-1", "pe-green-yellow", "PE", "GNYE", RuleStatus.Pass),
        ("gb-t-5226-1", "pe-green-yellow", "PE", "RD", RuleStatus.Fail),
        ("gb-t-5226-1", "green-yellow-only-protective", "PE", "GNYE", RuleStatus.Pass),
        ("gb-t-5226-1", "green-yellow-only-protective", "L1", "GNYE", RuleStatus.Fail),
        ("gb-t-5226-1", "neutral-light-blue", "N", "BU", RuleStatus.Pass),
        ("gb-t-5226-1", "neutral-light-blue", "N", "OG", RuleStatus.Fail),
        ("gb-t-5226-1", "power-black", "L1", "BK", RuleStatus.Pass),
        ("gb-t-5226-1", "power-black", "L1", "RD", RuleStatus.Fail),
        ("gb-t-5226-1", "ac-control-red", "230V AC", "OG", RuleStatus.Pass),
        ("gb-t-5226-1", "ac-control-red", "230V AC", "BU", RuleStatus.Fail),
        ("gb-t-5226-1", "dc-control-blue", "24V", "DBU", RuleStatus.Pass),
        ("gb-t-5226-1", "dc-control-blue", "24V", "RD", RuleStatus.Fail),
        ("nfpa-79", "egc-green", "PE", "GN", RuleStatus.Pass),
        ("nfpa-79", "egc-green", "PE", "BK", RuleStatus.Fail),
        ("nfpa-79", "green-only-grounding", "GND", "GN", RuleStatus.Pass),
        ("nfpa-79", "green-only-grounding", "L1", "GN", RuleStatus.Fail),
        ("nfpa-79", "grounded-white-grey", "N", "WH", RuleStatus.Pass),
        ("nfpa-79", "grounded-white-grey", "N", "BU", RuleStatus.Fail),
        ("nfpa-79", "white-grey-only-grounded", "N", "GY", RuleStatus.Pass),
        ("nfpa-79", "white-grey-only-grounded", "L1", "WH", RuleStatus.Fail),
        ("nfpa-79", "power-black", "L2", "BK", RuleStatus.Pass),
        ("nfpa-79", "power-black", "L2", "OG", RuleStatus.Fail),
        ("nfpa-79", "ac-control-red", "120V AC", "RD", RuleStatus.Pass),
        ("nfpa-79", "ac-control-red", "120V AC", "OG", RuleStatus.Fail),
        ("nfpa-79", "dc-control-blue", "24V", "BU", RuleStatus.Pass),
        ("nfpa-79", "dc-control-blue", "24V", "WHBU", RuleStatus.Fail),
        ("nfpa-79", "dc-zero-white-blue", "0V", "WHBU", RuleStatus.Pass),
        ("nfpa-79", "dc-zero-white-blue", "0V", "RD", RuleStatus.Fail),
        ("nom-001-sede", "egc-green", "GND", "GNYE", RuleStatus.Pass),
        ("nom-001-sede", "egc-green", "GND", "WH", RuleStatus.Fail),
        ("nom-001-sede", "green-only-grounding", "PE", "GNYE", RuleStatus.Pass),
        ("nom-001-sede", "green-only-grounding", "N", "GNYE", RuleStatus.Fail),
        ("nom-001-sede", "grounded-white-grey", "N", "GY", RuleStatus.Pass),
        ("nom-001-sede", "grounded-white-grey", "N", "BK", RuleStatus.Fail),
        ("nom-001-sede", "white-grey-only-grounded", "N", "WH", RuleStatus.Pass),
        ("nom-001-sede", "white-grey-only-grounded", "L1", "GY", RuleStatus.Fail),
    ];

    public static TheoryData<string, string, string, string, RuleStatus> NationalWires => new(_national);

    [Theory]
    [MemberData(nameof(NationalWires))]
    public async Task NationalWireColourRules_PassAndFail(string pack, string rule, string potential, string colour, RuleStatus expected)
    {
        JsonObject wire = Row();
        wire["potentialName"] = potential;
        wire["colour"] = colour;
        Assert.Equal(expected, await EvaluateAsync(pack, rule, new JsonObject { ["connections"] = new JsonArray(wire) }));
    }

    [Fact]
    public void EveryNationalRule_HasAPassingAndAFailingCase()
    {
        string[] packs = ["gb-t-5226-1", "nfpa-79", "nom-001-sede"];
        string[] names = [.. packs.SelectMany(pack => Directory.GetFiles(Path.Combine(Builtin(), pack, "knowledge", "rule"), "*.json").Select(file => pack + "/" + Path.GetFileNameWithoutExtension(file)))];
        Assert.Equal(18, names.Length);
        Assert.All(names, name =>
        {
            RuleStatus[] statuses = [.. _national.Where(c => c.Pack + "/" + c.Rule == name).Select(c => c.Expected)];
            Assert.Contains(RuleStatus.Pass, statuses);
            Assert.Contains(RuleStatus.Fail, statuses);
        });
    }

    [Fact]
    public void EveryRule_IsCoveredAboveOrNamedHere()
    {
        string[] names = [.. _packs.SelectMany(pack => Directory.GetFiles(Path.Combine(Builtin(), pack, "knowledge", "rule"), "*.json")).Select(Path.GetFileNameWithoutExtension)!];
        Assert.Equal(16, names.Length);
        Assert.All(names, name => Assert.Contains(name, _coveredRules));
    }

    private static JsonObject Row() => new() { ["locator"] = new JsonObject { ["oid"] = 1 } };

    private static async Task<RuleStatus> EvaluateAsync(string pack, string rule, JsonObject actual)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(Builtin(), pack, "knowledge", "rule", rule + ".json")));
        JsonElement spec = document.RootElement.GetProperty("spec");
        (RuleNode scope, RuleNode check) = RuleValidator.Validate(spec);
        var definition = new RuleDefinition(rule, "0.1.0", spec.GetProperty("scope").GetProperty("kind").GetString()!, scope, check);
        IReadOnlyList<RuleResult> results = await RuleInterpreters.Untimed().EvaluateAsync([definition], new PageReviewFacts(actual, new JsonObject()),
            new Dictionary<string, RuleValue>(), new Dictionary<string, RuleValue>(), TestContext.Current.CancellationToken);
        return Assert.Single(results).Status;
    }

    internal static string Builtin()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "EplanMcp.slnx")))
            { return Path.Combine(directory.FullName, "packaging", "plugin-libraries", "builtin"); }
        }
        throw new InvalidOperationException("EplanMcp.slnx not found above " + AppContext.BaseDirectory);
    }
}
