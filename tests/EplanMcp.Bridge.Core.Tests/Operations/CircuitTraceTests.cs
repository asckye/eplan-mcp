using EplanMcp.Bridge.Core.Operations;
using EplanMcp.Contracts;

namespace EplanMcp.Bridge.Core.Tests.Operations;

/// <summary>ADR-0069: the walk of eplan_circuit_trace on hand-built topologies.</summary>
[Trait("Size", "Small")]
public sealed class CircuitTraceTests
{
    private const string P1 = "=A1&EFS1/1";
    private const string P2 = "=A1&EFS1/2";
    private static readonly HashSet<string> _noTerminals = new(StringComparer.Ordinal);

    private static ConnectionRecord Wire(string a, string pa, string b, string pb, string page = P1, string? core = null) =>
        new() { StartDevice = a, StartPin = pa, EndDevice = b, EndPin = pb, Page = page, Designation = core };

    private static ConnectionRecord ToPoint(string a, string pa, string page, string name) =>
        new() { StartDevice = a, StartPin = pa, EndInterruption = InterruptionPointPlanning.Endpoint(page, name), Page = page };

    private static CircuitTraceData Trace(IReadOnlyList<ConnectionRecord> wires, string device, string? pin, string mode = CircuitTraceModes.Signal,
        ISet<string>? terminals = null, int hops = CircuitTraceModes.DefaultHops, int nodes = CircuitTraceModes.DefaultNodes) =>
        CircuitTrace.Run(wires, terminals ?? _noTerminals, device, pin, mode, hops, nodes);

    private static string[] Reached(CircuitTraceData data) => [.. data.Nodes.Select(n => n.Id)];

    [Fact]
    public void SameNamePoints_CarryTheCircuitAcrossPages()
    {
        CircuitTraceData data = Trace([ToPoint("-K1", "13", P1, "24V:1"), ToPoint("-K2", "A1", P2, "24V:1")], "-K1", "13");

        Assert.Contains("-K2|A1", Reached(data));
        Assert.Equal([P1, P2], data.Pages);
        Assert.Contains(data.Edges, e => e.Kind == "interruption");
        CircuitTraceNode far = data.Nodes.Single(n => n.Id == "-K2|A1");
        Assert.Equal(3, far.Hops);
        Assert.Equal(P2, far.Page);
        Assert.Null(data.Truncated);
        Assert.Empty(data.Unresolved);
    }

    [Fact]
    public void Terminal_IsCrossedInEveryMode()
    {
        ConnectionRecord[] wires = [Wire("-K1", "14", "-X1:1", "1"), Wire("-X1:1", "2", "-M1", "U1")];
        var terminals = new HashSet<string>(StringComparer.Ordinal) { "-X1:1" };

        CircuitTraceData data = Trace(wires, "-K1", "14", CircuitTraceModes.Supply, terminals);

        Assert.Contains("-M1|U1", Reached(data));
        Assert.Contains(data.Edges, e => e.Kind == "terminal" && !e.Inferred);
    }

    [Fact]
    public void MainPole_IsCrossedBySupplyOnly_AndMarkedInferred()
    {
        ConnectionRecord[] wires = [Wire("-F1", "2", "-Q1", "1"), Wire("-Q1", "2", "-M1", "U1")];

        Assert.DoesNotContain("-M1|U1", Reached(Trace(wires, "-F1", "2", CircuitTraceModes.Signal)));
        CircuitTraceData supply = Trace(wires, "-F1", "2", CircuitTraceModes.Supply);
        Assert.Contains("-M1|U1", Reached(supply));
        Assert.Contains(supply.Edges, e => e.Kind == "device" && e.Inferred && e.From == "-Q1|1" && e.To == "-Q1|2");
    }

    [Theory]
    [InlineData("L1", "T1")]
    [InlineData("1L1", "2T1")]
    [InlineData("5", "6")]
    public void PoleNamings_ArePairedBySupply(string input, string output)
    {
        ConnectionRecord[] wires = [Wire("-F1", "2", "-Q1", input), Wire("-Q1", output, "-M1", "U1")];

        Assert.Contains("-M1|U1", Reached(Trace(wires, "-F1", "2", CircuitTraceModes.Supply)));
    }

    [Fact]
    public void AuxiliaryContact_IsCrossedBySignalOnly()
    {
        ConnectionRecord[] wires = [Wire("-S1", "14", "-K1", "13"), Wire("-K1", "14", "-K2", "A1")];

        Assert.Contains("-K2|A1", Reached(Trace(wires, "-S1", "14", CircuitTraceModes.Signal)));
        Assert.DoesNotContain("-K2|A1", Reached(Trace(wires, "-S1", "14", CircuitTraceModes.Supply)));
        Assert.Contains("-K2|A1", Reached(Trace(wires, "-S1", "14", CircuitTraceModes.Both)));
    }

    [Fact]
    public void ChangeoverContact_JoinsAllThreeSignalPins()
    {
        ConnectionRecord[] wires = [Wire("-K1", "11", "-X1", "1"), Wire("-K1", "12", "-H1", "X1"), Wire("-K1", "14", "-H2", "X1")];

        string[] reached = Reached(Trace(wires, "-X1", "1"));

        Assert.Contains("-H1|X1", reached);
        Assert.Contains("-H2|X1", reached);
    }

    [Fact]
    public void Coil_IsNeverCrossed()
    {
        ConnectionRecord[] wires = [Wire("-S1", "14", "-K1", "A1"), Wire("-K1", "A2", "-X2", "1")];

        Assert.DoesNotContain("-X2|1", Reached(Trace(wires, "-S1", "14", CircuitTraceModes.Both)));
    }

    [Fact]
    public void OrphanPointAndFreeWireEnd_AreReportedUnresolved()
    {
        ConnectionRecord[] wires = [ToPoint("-K1", "13", P1, "L+:9"), new() { StartDevice = "-K1", StartPin = "14", Page = P1 }];

        CircuitTraceData data = Trace(wires, "-K1", null, CircuitTraceModes.Both);

        Assert.Contains(data.Unresolved, u => u.Reason == "orphan_interruption" && u.Node == "interruption|" + P1 + "|L+:9");
        Assert.Contains(data.Unresolved, u => u.Reason == "open_wire" && u.Node == "-K1|14");
    }

    [Fact]
    public void Loop_EndsAndKeepsEachEdgeOnce()
    {
        ConnectionRecord[] wires = [Wire("-A", "1", "-B", "1"), Wire("-B", "1", "-C", "1"), Wire("-C", "1", "-A", "1")];

        CircuitTraceData data = Trace(wires, "-A", "1");

        Assert.Equal(3, data.Nodes.Count);
        Assert.Equal(3, data.Edges.Count);
        Assert.Null(data.Truncated);
    }

    [Fact]
    public void LongChain_StopsAtMaxHops()
    {
        ConnectionRecord[] wires = [.. Enumerable.Range(0, 10).Select(i => Wire("-N" + i, "1", "-N" + (i + 1), "1"))];

        CircuitTraceData data = Trace(wires, "-N0", "1", hops: 3);

        Assert.Equal(4, data.Nodes.Count);
        Assert.Equal(3, data.Nodes.Max(n => n.Hops));
        Assert.Equal("max_hops", data.Truncated);
    }

    [Fact]
    public void Star_StopsAtMaxNodes()
    {
        ConnectionRecord[] wires = [.. Enumerable.Range(0, 10).Select(i => Wire("-HUB", "1", "-L" + i, "1"))];

        CircuitTraceData data = Trace(wires, "-HUB", "1", nodes: 5);

        Assert.Equal(5, data.Nodes.Count);
        Assert.Equal("max_nodes", data.Truncated);
    }

    [Fact]
    public void NoPin_StartsFromEveryPinOfTheDevice_AndCableCoreIsKept()
    {
        ConnectionRecord[] wires = [Wire("-K1", "A1", "-X1", "1", core: "BK"), Wire("-K1", "A2", "-X1", "2")];

        CircuitTraceData data = Trace(wires, "-K1", null);

        Assert.Equal(["-K1|A1", "-K1|A2"], data.Nodes.Where(n => n.Hops == 0).Select(n => n.Id));
        Assert.Contains(data.Edges, e => e.Core == "BK");
        Assert.All(data.Nodes.Where(n => n.Hops > 0), n => Assert.NotNull(n.Via));
    }
}

/// <summary>ADR-0069: what circuit.trace reads and how it finds its start.</summary>
[Trait("Size", "Small")]
public sealed class CircuitTraceOperationTests
{
    private static readonly OpenProject _line1 = new() { Name = "Line1", Path = @"D:\Projects\Line1", Current = true };
    private readonly FakeDeviceReader _devices = new();
    private readonly FakeConnectionReader _connections = new();

    public CircuitTraceOperationTests()
    {
        _devices.Functions.AddRange(
        [
            new FunctionRecord { Name = "=A1-K1", VisibleName = "-K1", IsMain = true, Category = "Coil" },
            new FunctionRecord { Name = "=A1-X1:1", VisibleName = "-X1:1", IsMain = true, Category = "Terminal" },
        ]);
        _connections.Connections.AddRange(
        [
            new ConnectionRecord { StartDevice = "=A1-K1", StartPin = "A1", EndDevice = "=A1-X1:1", EndPin = "1", Page = "=A1/1" },
            new ConnectionRecord { StartDevice = "=A1-X1:1", StartPin = "2", EndDevice = "=A1-KF1:I0.0", EndPin = "", Page = "=A1/2" },
        ]);
    }

    private CircuitTraceData Run(CircuitTraceArgs args) =>
        (CircuitTraceData)new CircuitTraceOperation(new FakeCatalog(_line1), _devices, _connections).Execute(args)!;

    [Fact]
    public void ShownTag_StartsAtTheDevice_AndTerminalsComeFromTheirCategory()
    {
        CircuitTraceData data = Run(new CircuitTraceArgs { Device = "-K1", Pin = "A1" });

        Assert.Equal("Line1", data.Project);
        Assert.Equal("=A1-K1", data.Device);
        Assert.Equal(CircuitTraceModes.Signal, data.Mode);
        Assert.Contains(data.Nodes, n => n.Id == "=A1-KF1:I0.0|");
        Assert.Contains(data.Edges, e => e.Kind == "terminal");
        Assert.Contains(_connections.Reads, r => r.Device is null && r.Page is null);
        Assert.Contains(_devices.Reads, r => r.Category == "Terminal");
    }

    [Fact]
    public void PlcChannel_StartsByItsFunctionName()
    {
        CircuitTraceData data = Run(new CircuitTraceArgs { Device = "=A1-KF1:I0.0" });

        Assert.Contains(data.Nodes, n => n.Id == "=A1-K1|A1");
        Assert.Equal(["=A1/2", "=A1/1"], data.Pages);
    }

    [Theory]
    [InlineData(null, "signal", 20, 200, "'device' is required")]
    [InlineData("-K1", "power", 20, 200, "'mode'")]
    [InlineData("-K1", "both", 0, 200, "'max_hops'")]
    [InlineData("-K1", "both", 20, 2001, "'max_nodes'")]
    public void BadArguments_AreInvalid(string? device, string mode, int hops, int nodes, string message)
    {
        BridgeErrorException error = Assert.Throws<BridgeErrorException>(() => Run(new CircuitTraceArgs { Device = device, Mode = mode, MaxHops = hops, MaxNodes = nodes }));

        Assert.Equal(ErrorReason.InvalidArgument, error.Error.Reason);
        Assert.Contains(message, error.Error.Message + string.Join(" ", error.Error.Metadata?.Values.ToArray() ?? []), StringComparison.Ordinal);
    }

    [Fact]
    public void UnknownDevice_IsDeviceNotFound()
    {
        BridgeErrorException error = Assert.Throws<BridgeErrorException>(() => Run(new CircuitTraceArgs { Device = "-Q9" }));

        Assert.Equal(ErrorReason.DeviceNotFound, error.Error.Reason);
    }
}
