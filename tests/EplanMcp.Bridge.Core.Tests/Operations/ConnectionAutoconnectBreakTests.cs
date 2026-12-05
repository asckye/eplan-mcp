using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Tests.Operations;

/// <summary>
/// Customer page =GAB+UC1&amp;EFS1/3, 2026-12-05: XD1 (24V) above, XD2 (0V) below, an existing SPECIAL/ACBP between each facing
/// pair, interruption points placed at the outlets with generate:true. EPLAN drew no line through the breaks; the prediction
/// must not expect one either, or the write rolls back.
/// </summary>
[Trait("Size", "Small")]
public sealed class ConnectionAutoconnectBreakTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Plan_ExistingAutoconnectBreakBetweenStrips_PredictsNoLineThroughIt(bool horizontal)
    {
        ConnectionCreateFixture fixture = Page(horizontal, withBreaks: true);
        JObject plan = fixture.Plan();
        Assert.Empty(plan["graphicalAutoconnect"]!);
        Assert.Empty(plan["logicalAfterGenerate"]!);
    }

    [Fact]
    public void Plan_SamePageWithoutBreaks_StillJoinsTheStrips()
    {
        JObject plan = Page(horizontal: false, withBreaks: false).Plan();
        Assert.Equal(3, plan["logicalAfterGenerate"]!.Count());
        Assert.Contains(plan["logicalAfterGenerate"]!, g => g["pins"]!.Values<string>().SequenceEqual(["17/10/0", "17/20/0"]));
    }

    [Fact]
    public void Plan_BreakPinsNotRead_PlacementStillCutsTheLine()
    {
        ConnectionCreateFixture fixture = Page(horizontal: false, withBreaks: true);
        foreach (string key in fixture.Scene.Pins.Keys.Where(k => k.StartsWith("30/", StringComparison.Ordinal)).ToArray())
        { fixture.Scene.Pins.Remove(key); }
        Assert.Empty(fixture.Plan()["graphicalAutoconnect"]!);
    }

    // XD1 at 264, XD2 at 84, breaks at 172 (mirrored onto x for the horizontal case); interruption points sit on the outlets.
    private static ConnectionCreateFixture Page(bool horizontal, bool withBreaks)
    {
        double[] At(double along, double across) => horizontal ? [across, along] : [along, across];
        var fixture = new ConnectionCreateFixture();
        fixture.Scene.Pins.Clear();
        fixture.Scene.Page.Placements.Clear();
        fixture.Scene.Page.PageSize = [420, 297];
        fixture.Symbols.AddRange(InterruptionPointFixture.BpVariants());
        foreach (SymbolSearchItem symbol in fixture.Symbols.Where(s => s.Name == "BP"))
        { fixture.Scene.SymbolBounds[FormattableString.Invariant($"BP/{symbol.Variant}")] = [-1, -1, 1, 1]; }
        string high = horizontal ? "Right" : "Up", low = horizontal ? "Left" : "Down";
        var items = new JArray();
        for (int i = 0; i < 3; i++)
        {
            double along = 100 + 20 * i;
            double[] top = At(along, 264), bottom = At(along, 84), middle = At(along, 172);
            fixture.AddPin(10 + i, top, low, [top[0] - 2, top[1] - 2, top[0] + 2, top[1] + 2]);
            fixture.AddPin(20 + i, bottom, high, [bottom[0] - 2, bottom[1] - 2, bottom[0] + 2, bottom[1] + 2]);
            if (withBreaks)
            {
                var locator = new DrawingLocator { Project = "scratch-project", Page = ConnectionCreateFixture.PageName, Type = 30, Oid = 500 + i, Digest = new string('a', 64) };
                fixture.Scene.Page.Placements.Add(new() { Locator = locator, Kind = "SymbolReference", Location = middle, Bounds = [middle[0], middle[1], middle[0], middle[1]], Properties = new() { ["symbol"] = "SPECIAL/ACBP/0" } });
                string[] directions = ["Up", "Down", "Left", "Right"];
                for (int pin = 0; pin < directions.Length; pin++)
                { fixture.Scene.Pins[FormattableString.Invariant($"30/{500 + i}/{pin}")] = new() { Location = middle, Direction = directions[pin] }; }
            }
            items.Add(new JObject { ["kind"] = "interruption_point", ["name"] = "24V" + i, ["direction"] = low, ["position"] = new JArray(top) });
            items.Add(new JObject { ["kind"] = "interruption_point", ["name"] = "0V" + i, ["direction"] = high, ["position"] = new JArray(bottom) });
        }
        fixture.Request["items"] = items;
        fixture.Request["layout_guard"] = "warn";
        return fixture;
    }
}
