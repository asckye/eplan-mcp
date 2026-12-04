using EplanMcp.Bridge.Core.Operations;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Tests.Operations;

/// <summary>Owner 2026-12-04: terminals, strip definitions, corners and interruption points move without delete and replace.</summary>
[Trait("Size", "Small")]
public sealed class PlacementMoveScopeTests
{
    [Theory]
    [InlineData("Terminal")]
    [InlineData("TerminalStrip")]
    [InlineData("SymbolReference")]
    [InlineData("InterruptionPoint")]
    public void TerminalStripCornerAndInterruptionPoint_Move(string kind)
    {
        var f = new MoveFixture();
        f.Root.Kind = kind;
        JObject plan = f.Plan();
        Assert.Equal([25, 25], plan["moves"]![0]!["after"]!.Values<double>());
    }

    [Fact]
    public void ConnectionsLeavingThePage_DoNotBlockAMove()
    {
        var f = new MoveFixture();
        f.Connect();
        f.Scene.Logical.Add(new() { StartDevice = "17/2/0", EndDevice = InterruptionPointPlanning.Endpoint("P2", "X1:1a") });
        f.Scene.Logical.Add(new() { StartDevice = "17/2/0", EndDevice = "17/99/0" });
        f.Request["moves"]![0]!["delta_mm"] = new JArray(5, 0);

        JObject plan = f.Plan();

        Assert.Equal([25, 20], plan["graphicalChanges"]![0]!["after"]![0]!.Values<double>());
    }

    [Fact]
    public void UnreadPinOfAPlacementOnThePage_StillBlocksAMove()
    {
        var f = new MoveFixture();
        f.Connect();
        f.Scene.Logical.Add(new() { StartDevice = "17/2/7", EndDevice = null });
        f.Request["moves"]![0]!["delta_mm"] = new JArray(5, 0);

        BridgeErrorException error = Assert.Throws<BridgeErrorException>(() => f.Plan());

        Assert.Equal(ErrorReason.CapabilityMissing, error.Error.Reason);
    }

    [Fact]
    public void ContactMovedTogether_KeepsItsZeroLengthSegment()
    {
        MoveFixture f = Contact();
        DrawingPlacement point = f.Scene.Page.Placements.Single(p => p.Locator.Oid == 3);
        f.Request["moves"] = new JArray(MoveFixture.Move(f.Root.Locator, [5, 0]), MoveFixture.Move(point.Locator, [5, 0]));

        JObject plan = f.Plan();

        JToken contact = plan["graphicalChanges"]!.Single(c => c["pins"]!.Values<string>().SequenceEqual(["17/1/1", "17/3/0"]));
        Assert.Equal([[20.0, 20.0], [20.0, 20.0]], contact["before"]!.ToObject<double[][]>());
        Assert.Equal([[25.0, 20.0], [25.0, 20.0]], contact["after"]!.ToObject<double[][]>());
        JToken wire = plan["graphicalChanges"]!.Single(c => c["pins"]!.Values<string>().SequenceEqual(["17/1/0", "17/2/0"]));
        Assert.Equal([25, 20], wire["after"]![0]!.Values<double>());
    }

    [Fact]
    public void ContactPulledApart_IsRefusedNamingThePartner()
    {
        MoveFixture f = Contact();
        f.Request["moves"]![0]!["delta_mm"] = new JArray(5, 0);

        BridgeErrorException error = Assert.Throws<BridgeErrorException>(() => f.Plan());

        Assert.Equal(ErrorReason.InvalidArgument, error.Error.Reason);
        Assert.Contains("17/3", error.Error.Metadata!["violations"], StringComparison.Ordinal);
    }

    [Fact]
    public void ContactElsewhereOnThePage_DoesNotBlockAnUnrelatedMove()
    {
        MoveFixture f = Contact();
        DrawingPlacement other = MoveFixture.Placement(4, 'f', [60, 60]);
        f.Scene.Page.Placements.Add(other);
        f.Scene.Pins.Add("17/4/0", new() { Location = [60, 60], Direction = "Up" });
        f.Request["moves"] = new JArray(MoveFixture.Move(other.Locator, [5, 0]));

        JObject plan = f.Plan();

        Assert.Equal([65, 60], plan["moves"]![0]!["after"]!.Values<double>());
    }

    /// <summary>
    /// Live 2026-12-04: an interruption point set onto a terminal pin sits off the grid and its outline overlaps the terminal.
    /// Moved together by one delta, the pair is snapped once and their overlap, which predates the move, is not a conflict.
    /// </summary>
    [Fact]
    public void OffGridContactOverlappingItsPartner_MovesAsOneWithDefaultSnapAndGuard()
    {
        MoveFixture f = Contact(y: 19, bounds: [18, 17, 22, 19.5]);
        DrawingPlacement point = f.Scene.Page.Placements.Single(p => p.Locator.Oid == 3);
        f.Request["moves"] = new JArray(MoveFixture.Move(f.Root.Locator, [5, 0]), MoveFixture.Move(point.Locator, [5, 0]));

        JObject plan = f.Plan();

        Assert.Equal([25, 20], plan["moves"]!.Single(m => (long)m["locator"]!["oid"]! == 1 && m["parent"]!.Type == JTokenType.Null)["after"]!.Values<double>());
        Assert.Equal([25, 19], plan["moves"]!.Single(m => (long)m["locator"]!["oid"]! == 3)["after"]!.Values<double>());
    }

    [Fact]
    public void OffGridContact_PulledApartByDifferentDeltas_IsStillRefused()
    {
        MoveFixture f = Contact(y: 19, bounds: [18, 17, 22, 19.5]);
        DrawingPlacement point = f.Scene.Page.Placements.Single(p => p.Locator.Oid == 3);
        f.Request["moves"] = new JArray(MoveFixture.Move(f.Root.Locator, [5, 0]), MoveFixture.Move(point.Locator, [10, 0]));

        BridgeErrorException error = Assert.Throws<BridgeErrorException>(() => f.Plan());

        Assert.Contains("together", error.Error.Metadata!["violations"], StringComparison.Ordinal);
    }

    /// <summary>
    /// The root's pin 17/1/1 touches the interruption point 17/3 at (20,20) without a wire; its pin 17/1/0 is wired to 17/2/0.
    /// </summary>
    private static MoveFixture Contact(double y = 20, double[]? bounds = null)
    {
        var f = new MoveFixture();
        f.Connect();
        DrawingPlacement point = MoveFixture.Placement(3, 'e', [20, y]);
        point.Kind = "InterruptionPoint";
        point.Bounds = bounds ?? [18, 22, 22, 26];
        f.Scene.Page.Placements.Add(point);
        f.Scene.Pins.Add("17/1/1", new() { Location = [20, y], Direction = "Up" });
        f.Scene.Pins.Add("17/3/0", new() { Location = [20, y], Direction = "Down" });
        f.Scene.Graphical.Add([[20, y], [20, y]]);
        f.Scene.Graphical.Add([[20, y], [20, y]]);
        f.Scene.Logical.Add(new() { StartDevice = "17/1/1", EndDevice = InterruptionPointPlanning.Endpoint("P", "X1:1a") });
        return f;
    }
}
