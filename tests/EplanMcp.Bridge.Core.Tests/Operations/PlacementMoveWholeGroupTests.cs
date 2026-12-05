using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Tests.Operations;

/// <summary>
/// Macro tool gap 2026-12-05 (砂型质量监控系统V2, =PHA+UC1&amp;EFS1/10): a TP700 macro picture is one Group holding a
/// function, its Block picture and its texts; eplan_placement_update refused every member. whole_group moves the outermost
/// group with one offset (official API Group.Move).
/// </summary>
[Trait("Size", "Small")]
public sealed class PlacementMoveWholeGroupTests
{
    private const string Group = "4/33981";

    private static MoveFixture Macro(out DrawingPlacement block, out DrawingPlacement pathText)
    {
        var f = new MoveFixture();
        f.Scene.PageType = "Circuit";
        f.Scene.Page.PageSize = [420, 297];
        Grouped(f.Root);
        block = MoveFixture.Placement(33985, 'e', [30, 30]);
        block.Kind = "Block";
        block.Locator.Type = 144;
        Grouped(block);
        pathText = MoveFixture.Placement(33990, 'f', [20, 40]);
        pathText.Kind = "PathText";
        Grouped(pathText);
        DrawingPlacement member = MoveFixture.Placement(33985, 'c', [0, 0]);
        member.Kind = "Line";
        member.Location = [];
        member.Locator.Type = 144;
        member.Bounds = null;
        member.Parent = block.Locator;
        member.Properties["coordinate_space"] = "block-relative; absolute geometry unverified";
        f.Scene.Page.Placements.AddRange([block, member, pathText, MoveFixture.Placement(7, '7', [200, 200])]);
        return f;
    }

    private static void Grouped(DrawingPlacement row)
    {
        row.Properties["grouped"] = "true";
        row.Properties["group"] = Group;
    }

    private static JObject Whole(DrawingLocator locator, double[] delta)
    {
        JObject move = MoveFixture.Move(locator, delta);
        move["whole_group"] = true;
        return move;
    }

    [Fact]
    public void GroupedMemberWithoutWholeGroup_NamesTheGroupAndTheWayOut()
    {
        MoveFixture f = Macro(out _, out _);
        BridgeErrorException error = Assert.Throws<BridgeErrorException>(() => f.Plan());
        Assert.Equal(ErrorReason.CapabilityMissing, error.Error.Reason);
        Assert.Contains("Function 17/1 is a member of group " + Group, error.Message, StringComparison.Ordinal);
        Assert.Contains("whole_group:true", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WholeGroup_MovesEveryMemberByTheAnchorsSnappedOffset()
    {
        MoveFixture f = Macro(out DrawingPlacement block, out DrawingPlacement pathText);
        // TP700 at x 28 to the page middle: 20 + 84 = 104 snaps to 105 on the 5 mm grid, so every member moves by 85.
        f.Request["moves"] = new JArray(Whole(f.Root.Locator, [84, 0]));
        JObject plan = f.Plan();
        JObject[] rows = [.. plan["moves"]!.Cast<JObject>()];
        Assert.Equal(3, rows.Length);
        Assert.All(rows, r => Assert.Equal(Group, (string?)r["group"]));
        Assert.All(rows, r => Assert.Equal(85, (double)r["after"]![0]! - (double)r["before"]![0]!));
        Assert.Contains(rows, r => (long)r["locator"]!["oid"]! == block.Locator.Oid && (int)r["locator"]!["type"]! == 144);
        Assert.Contains(rows, r => (long)r["locator"]!["oid"]! == pathText.Locator.Oid);
        Assert.DoesNotContain(rows, r => (long)r["locator"]!["oid"]! == 7);
        Assert.False((bool)plan["noOp"]!);
    }

    [Fact]
    public void WholeGroup_ATouchingInterruptionPointTakesTheGroupOffset()
    {
        MoveFixture f = Macro(out _, out _);
        f.Root.Location = [21, 20];
        DrawingPlacement point = MoveFixture.Placement(2, '9', [22, 20]);
        point.Kind = "InterruptionPoint";
        f.Scene.Page.Placements.Add(point);
        f.Scene.Pins.Add("17/1/0", new() { Location = [30, 20], Direction = "Right" });
        f.Scene.Pins.Add("17/2/0", new() { Location = [30, 20], Direction = "Left" });
        // Snapped alone the point would move by 83 (22 + 84 = 106 -> 105) and leave the group's pin, which moves by 84.
        f.Request["moves"] = new JArray(MoveFixture.Move(point.Locator, [84, 0]), Whole(f.Root.Locator, [84, 0]));
        JObject plan = f.Plan();
        Assert.All(plan["moves"]!, r => Assert.Equal(84, (double)r["after"]![0]! - (double)r["before"]![0]!));
    }

    [Fact]
    public void WholeGroup_OnAnUngroupedPlacement_IsRefused()
    {
        var f = new MoveFixture();
        f.Request["moves"] = new JArray(Whole(f.Root.Locator, [5, 5]));
        BridgeErrorException error = Assert.Throws<BridgeErrorException>(() => f.Plan());
        Assert.Equal(ErrorReason.InvalidArgument, error.Error.Reason);
        Assert.Contains("in no group", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WholeGroup_WithAMemberAlsoMovedOnItsOwn_IsRefused()
    {
        MoveFixture f = Macro(out DrawingPlacement block, out _);
        f.Request["moves"] = new JArray(MoveFixture.Move(block.Locator, [5, 0]), Whole(f.Root.Locator, [5, 0]));
        BridgeErrorException error = Assert.Throws<BridgeErrorException>(() => f.Plan());
        Assert.Contains("remove its own move", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WholeGroup_MustBeBoolean()
    {
        MoveFixture f = Macro(out _, out _);
        JObject move = Whole(f.Root.Locator, [5, 0]);
        move["whole_group"] = "yes";
        f.Request["moves"] = new JArray(move);
        Assert.Equal(ErrorReason.InvalidArgument, Assert.Throws<BridgeErrorException>(() => f.Plan()).Error.Reason);
    }

    [Fact]
    public void IndependentPathText_Moves()
    {
        var f = new MoveFixture();
        f.Scene.PageType = "Circuit";
        f.Root.Kind = "PathText";
        JObject plan = f.Plan();
        Assert.Equal([25, 25], plan["moves"]![0]!["after"]!.Values<double>());
        Assert.Null(plan["moves"]![0]!["group"]);
    }

    [Fact]
    public void UnsupportedKind_NamesTheKind()
    {
        var f = new MoveFixture();
        f.Scene.PageType = "Circuit";
        f.Root.Kind = "Arc";
        BridgeErrorException error = Assert.Throws<BridgeErrorException>(() => f.Plan());
        Assert.Contains("Arc 17/1 cannot be moved on its own", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnreadableGroupMembership_IsRefused()
    {
        var f = new MoveFixture();
        f.Scene.PageType = "Circuit";
        f.Root.Properties.Remove("grouped");
        Assert.Contains("unreadable", Assert.Throws<BridgeErrorException>(() => f.Plan()).Message, StringComparison.Ordinal);
    }
}
