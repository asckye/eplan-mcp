using EplanMcp.Bridge.Core.Operations;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Tests.Operations;

/// <summary>Owner 2026-12-04: touch panel -8PH1 has a placed main function and two duplicate unplaced functions.</summary>
[Trait("Size", "Small")]
public sealed class UnplacedFunctionSelectorTests
{
    [Fact]
    public void DuplicateWithoutOid_IsRefusedListingBothCandidates()
    {
        var world = new World(new JObject { ["tag"] = "-8PH1", ["pins"] = new JArray("X1", "P1") });
        BridgeError error = Assert.Throws<BridgeErrorException>(() => world.Plan()).Error;
        Assert.Equal((ErrorReason.InvalidArgument, ExecutionState.NotStarted), (error.Reason, error.Execution));
        Assert.Contains("matches 2 unplaced functions", error.Message, StringComparison.Ordinal);
        Assert.Contains("oid 2 ", error.Message, StringComparison.Ordinal);
        Assert.Contains("oid 3 ", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, world.Backups);
    }

    [Fact]
    public void OneDuplicateByOid_IsDeletedBesideThePlacedMainFunction()
    {
        var world = new World(new JObject { ["tag"] = "-8PH1", ["oid"] = 3 });
        WritePlan plan = world.Plan();
        JObject preview = JObject.Parse(plan.Details!["preview"]);
        Assert.Equal([3L], preview["items"]!.Select(i => (long)i["oid"]!));
        Assert.Equal(["-8PH1"], preview["unplaced"]!.Values<string>());
        Assert.Contains("oid 3", plan.Changes.Single().Name, StringComparison.Ordinal);

        JObject result = world.Execute(plan);

        Assert.Equal(ExecutionState.Committed, (string?)result["execution"]);
        Assert.Equal([1L, 2L, 4L], world.Rows.Select(r => r.Oid));
        Assert.Equal(1, world.Backups);
    }

    [Fact]
    public void PinsPickTheOnlyMatchingUnplacedFunction()
    {
        var world = new World(new JObject { ["tag"] = "-8PH1", ["pins"] = new JArray("X2", "P1") });
        world.Execute(world.Plan());
        Assert.Equal([1L, 2L, 3L], world.Rows.Select(r => r.Oid));
    }

    [Fact]
    public void OnlyPlacedMatch_IsRefusedWithItsPage()
    {
        var world = new World(new JObject { ["tag"] = "-8PH1", ["oid"] = 1 });
        BridgeError error = Assert.Throws<BridgeErrorException>(() => world.Plan()).Error;
        Assert.Equal(ErrorReason.InvalidArgument, error.Reason);
        Assert.Contains("on page =K3+B2&EFA2/1", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NoMatch_IsNotFoundAndListsTheUnplacedOnes()
    {
        var world = new World(new JObject { ["tag"] = "-8PH1", ["pins"] = new JArray("X9") });
        BridgeError error = Assert.Throws<BridgeErrorException>(() => world.Plan()).Error;
        Assert.Equal(ErrorReason.DeviceNotFound, error.Reason);
        Assert.Contains("oid 4 ", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SiblingChangedByTheDeletion_RollsBack()
    {
        var world = new World(new JObject { ["tag"] = "-8PH1", ["oid"] = 3 }) { ChangeSibling = true };
        WritePlan plan = world.Plan();
        BridgeError error = Assert.Throws<BridgeErrorException>(() => world.Execute(plan)).Error;
        Assert.Equal((ErrorReason.EplanOperationFailed, ExecutionState.RolledBack), (error.Reason, error.Execution));
        Assert.Contains("changed", error.Message, StringComparison.Ordinal);
        Assert.Equal(4, world.Rows.Count);
    }

    [Fact]
    public void SelectorsAndInputShape_AreValidatedBeforeReading()
    {
        var world = new World(new JObject { ["tag"] = "-8PH1", ["oid"] = 0, ["extra"] = 1 }, "x", new JObject { ["tag"] = "-8PH1", ["oid"] = 3 }, new JObject { ["tag"] = "-8PH1", ["oid"] = 3 });
        world.Input["unplaced"] = new JArray("-8PH1");
        BridgeError error = Assert.Throws<BridgeErrorException>(() => world.Plan()).Error;
        Assert.Equal(ErrorReason.InvalidArgument, error.Reason);
        foreach (string path in new[] { "/unplaced must be omitted with unplaced_functions", "/unplaced_functions/0 requires an object", "/unplaced_functions/1 requires an object", "/unplaced_functions/3 duplicates /unplaced_functions/2" })
        {
            Assert.Contains(path, error.Message, StringComparison.Ordinal);
        }
        Assert.Equal(0, world.Reads);
    }

    [Fact]
    public void SameFunctionSelectedTwice_IsRefused()
    {
        var world = new World(new JObject { ["tag"] = "-8PH1", ["oid"] = 4 }, new JObject { ["tag"] = "-8PH1", ["pins"] = new JArray("X2", "P1") });
        BridgeError error = Assert.Throws<BridgeErrorException>(() => world.Plan()).Error;
        Assert.Contains("/unplaced_functions/1 selects the same function", error.Message, StringComparison.Ordinal);
    }

    private sealed class World : IUnplacedFunctionRemover
    {
        public List<NamedFunctionRow> Rows { get; private set; } =
        [
            new() { Name = "-8PH1", Type = 4, Oid = 1, Category = "PLCBox", Main = true, Placed = true, Page = "=K3+B2&EFA2/1", Pins = [] },
            new() { Name = "-8PH1", Type = 4, Oid = 2, Category = "BusTerminal", Pins = ["X1", "P1"] },
            new() { Name = "-8PH1", Type = 4, Oid = 3, Category = "BusTerminal", Pins = ["X1", "P1"] },
            new() { Name = "-8PH1", Type = 4, Oid = 4, Category = "BusTerminal", Pins = ["X2", "P1"] },
        ];
        public FakeTransactions Transactions { get; } = new();
        public JObject Input { get; }
        public bool ChangeSibling { get; init; }
        public int Reads { get; private set; }
        public int Backups { get; private set; }

        public World(params JToken[] selectors)
        {
            Input = new() { ["project"] = "Name", ["unplaced_functions"] = new JArray(selectors) };
            Transactions.Snapshot = () =>
            {
                var saved = JArray.FromObject(Rows).ToObject<List<NamedFunctionRow>>()!;
                return () => Rows = saved;
            };
        }

        public IReadOnlyList<NamedFunctionRow> Find(string project, IReadOnlyList<string> tags)
        {
            Reads++;
            return JArray.FromObject(Rows.Where(row => tags.Any(tag => row.Name == tag || row.Name.StartsWith(tag + ":", StringComparison.Ordinal))))
                .ToObject<NamedFunctionRow[]>()!;
        }

        public Action Prepare(string project, IReadOnlyList<NamedFunctionRow> rows) => () =>
        {
            Rows.RemoveAll(row => rows.Any(target => row.Type == target.Type && row.Oid == target.Oid));
            if (ChangeSibling)
            { Rows[0].Main = false; }
        };

        private UnplacedFunctionDeleteOperation Operation(bool execute) =>
            new(new FakeCatalog(new OpenProject { Name = "Name", Path = "path" }), this, Transactions, execute, (_, _) => Backups++);

        public WritePlan Plan() => ((JObject)Operation(false).Execute(Input)!).ToObject<WritePlan>()!;

        public JObject Execute(WritePlan plan) => (JObject)Operation(true).Execute(new JObject
        {
            ["request"] = Input,
            ["fingerprint"] = plan.Fingerprint,
            ["projectPath"] = plan.ProjectPath
        })!;
    }
}
