using EplanMcp.Bridge.Core.Operations;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Tests.Operations;

/// <summary>Capability batch 2 (owner 2026-12-04): filler texts, orphan interruption points and the layout aesthetics notes.</summary>
public sealed partial class PageReviewRulesTests
{
    private static JObject Locator(long oid, int type = 13, string page = Page) => new() { ["project"] = "Line1", ["page"] = page, ["type"] = type, ["oid"] = oid, ["digest"] = new string('a', 64) };

    [Theory]
    [InlineData("其余回路详见第 5 页", true)]
    [InlineData("电机 M2–M6 省略", true)]
    [InlineData("同上", true)]
    [InlineData("Motors M2 to M6: TBD", true)]
    [InlineData("Remaining outputs etc.", true)]
    [InlineData("Feeder for M1, M2, M3...", true)]
    [InlineData("Feeder for M1…", true)]
    [InlineData("4...20 mA", false)]           // a range, not a cut-off text
    [InlineData("主电源 400 V AC", false)]
    [InlineData("Todos los motores", false)]  // "TODO" only as a whole word
    [InlineData("Spare", false)]
    [InlineData("其余待定", true)]             // a sentence around the placeholder is still filler
    [InlineData("待定，后续补画", true)]
    public void FillerTexts_AreAWarningWithADeleteFix(string text, bool reported)
    {
        _actual["texts"] = new JArray(new JObject { ["text"] = text, ["position"] = new JArray(40, 200), ["locator"] = Locator(7, 6) });
        JArray issues = Review("filler_text");
        if (!reported)
        {
            Assert.Empty(issues);
            return;
        }
        JToken issue = Assert.Single(issues);
        Assert.Equal(("filler_text", "warning"), ((string?)issue["code"], (string?)issue["severity"]));
        Assert.Equal("eplan_placement_delete", (string?)issue["fix"]!["tool"]);
        Assert.Equal((Page, 7L), ((string?)issue["fix"]!["args"]!["page"], (long)issue["fix"]!["args"]!["items"]![0]!["oid"]!));
    }

    [Theory]
    [InlineData("待定")]
    [InlineData("TBD / 待定")]
    [InlineData("电缆型号：待定")]
    [InlineData("Type: TBD")]
    [InlineData(" 待选型 ")]
    public void PendingSelectionPlaceholder_IsOnlyANoteTowardsThePartSearch(string text)
    {
        // drawing-rules §3: a sensor or cable not selected yet is labelled "待定"; that is allowed, not filler.
        _actual["texts"] = new JArray(new JObject { ["text"] = text, ["position"] = new JArray(40, 200), ["locator"] = Locator(7, 6) });
        JToken issue = Assert.Single(Review("filler_text"));
        Assert.Equal(("filler_text", "info"), ((string?)issue["code"], (string?)issue["severity"]));
        Assert.Equal("eplan_part_search", (string?)issue["fix"]!["tool"]);
    }

    [Theory]
    [InlineData(new[] { Page }, true)]                 // one point, on this page
    [InlineData(new[] { Page, "=F+A1/2" }, false)]     // paired across pages
    [InlineData(new[] { "=F+A1/2" }, false)]           // the orphan is on another page
    public void InterruptionWithoutCounterpart_IsAWarning(string[] pages, bool reported)
    {
        _actual["interruptions"] = new JArray(pages.Select((p, i) => new JObject
        { ["name"] = "24V", ["page"] = p, ["pageOrder"] = i, ["position"] = new JArray(380, 260), ["locator"] = p == Page ? Locator(i + 1, 13, p) : null }));
        JArray issues = Review("interruption_pairing");
        Assert.Equal(reported ? 1 : 0, issues.Count);
        if (reported)
        {
            Assert.Equal(("orphan_interruption", "warning"), ((string?)issues[0]!["code"], (string?)issues[0]!["severity"]));
            Assert.Contains("24V", (string?)issues[0]!["message"], StringComparison.Ordinal);
            // The usual fix is the counterpart point or a rename, not a black box.
            Assert.Equal("eplan_connection_create", (string?)issues[0]!["fix"]!["tool"]);
            Assert.Equal(Page, (string?)issues[0]!["fix"]!["args"]!["page"]);
        }
    }

    private void Symbols(params double[] lefts)
    {
        _scene.Page.DrawingArea = [0, 0, 400, 280];
        for (int i = 0; i < lefts.Length; i++)
        { Placement(i + 1, lefts[i], "Function", "-K" + (i + 1)).Bounds = [lefts[i], 100, lefts[i] + 8, 120]; }
    }

    [Theory]
    [InlineData(new double[] { 10, 30, 50 }, true)]      // 12% wide, far left
    [InlineData(new double[] { 180, 196, 212 }, false)]  // narrow but centred
    [InlineData(new double[] { 10, 200, 380 }, false)]   // spread over the page
    [InlineData(new double[] { 10, 30 }, false)]         // too little to judge
    public void ContentInANarrowStripToOneSide_IsANote(double[] lefts, bool reported)
    {
        Symbols(lefts);
        JArray issues = Review("layout_aesthetics");
        Assert.Equal(reported ? 1 : 0, issues.Count(i => (string?)i["code"] == "content_balance"));
        Assert.All(issues, i => Assert.Equal("info", (string?)i["severity"]));
    }

    [Fact]
    public void ContentBalance_FollowsTheRulePackThresholds()
    {
        Symbols(10, 30, 50);
        var lenient = new ReviewAesthetics { ContentWidthPercent = 10 };
        Assert.DoesNotContain(PageReviewRules.Check(_scene, _actual, new() { ["checks"] = new JArray("layout_aesthetics") }, lenient), i => (string?)i["code"] == "content_balance");
    }

    [Theory]
    [InlineData("Coil", 104, 60, true)]        // one grid step off a row of two: a missed row
    [InlineData("Coil", 96, 60, true)]         // below the row as well
    [InlineData("Coil", 108, 60, false)]       // two rows on purpose
    [InlineData("Coil", 100, 60, false)]       // in the row
    [InlineData("Coil", 104, 400, false)]      // far beside the row: another circuit
    [InlineData("Terminal", 104, 60, false)]   // connection objects stand in columns one step apart on official pages
    public void LoneDeviceOneGridStepOffARow_IsANote(string kind, double loneY, double loneX, bool reported)
    {
        _actual["devices"] = new JArray(
            new JObject { ["category"] = kind, ["position"] = new JArray(40, 100), ["locator"] = Locator(1) },
            new JObject { ["category"] = kind, ["position"] = new JArray(80, 100), ["locator"] = Locator(2) },
            new JObject { ["category"] = kind, ["position"] = new JArray(loneX, loneY), ["locator"] = Locator(3) });
        JToken[] notes = [.. Review("layout_aesthetics").Where(i => (string?)i["code"] == "row_alignment")];
        Assert.Equal(reported ? 1 : 0, notes.Length);
        if (reported)
        {
            Assert.Equal(3, notes[0]["objects"]!.Count());
            Assert.Equal(3, (long)notes[0]["objects"]![0]!["oid"]!);
        }
    }

    [Fact]
    public void TwoSingleDevicesOneGridApart_AreLeftAlone()
    {
        _actual["devices"] = new JArray(
            new JObject { ["category"] = "NoContact", ["position"] = new JArray(40, 100), ["locator"] = Locator(1) },
            new JObject { ["category"] = "NoContact", ["position"] = new JArray(80, 104), ["locator"] = Locator(2) });
        Assert.DoesNotContain(Review("layout_aesthetics"), i => (string?)i["code"] == "row_alignment");
    }

    [Theory]
    [InlineData(0.05, true)]
    [InlineData(0.5, false)]   // official texts sit 0.14 mm from symbols (A174)
    [InlineData(2, false)]
    [InlineData(0, false)]    // touching: the overlaps check's
    [InlineData(-1, false)]   // overlapping: the overlaps check's
    public void TextSqueezedAgainstASymbol_IsANote(double gap, bool reported)
    {
        Placement(1, 40, "Function", "-K1").Bounds = [36, 96, 44, 104];
        Placement(2, 60, "Text").Bounds = [44 + gap, 98, 60, 102];
        Assert.Equal(reported ? 1 : 0, Review("layout_aesthetics").Count(i => (string?)i["code"] == "text_crowding"));
    }

    [Fact]
    public void AestheticNotes_SkipModelViewPages()
    {
        Symbols(10, 30, 50);
        _scene.PageType = "ModelView";
        Assert.Empty(Review("layout_aesthetics"));
    }

    [Fact]
    public void RequestAesthetics_AreReportedWithTheirSource()
    {
        Symbols(10, 30, 50);
        JObject result = ReviewLayout("layout_aesthetics", new() { ["contentWidthPercent"] = 10, ["textClearanceMm"] = 200 });
        Assert.DoesNotContain(result["issues"]!, i => (string?)i["code"] == "content_balance");
        JToken layout = result["layout"]!;
        Assert.Equal((10.0, 30.0), ((double)layout["contentWidthPercent"]!, (double)layout["centroidOffsetPercent"]!));
        Assert.Equal(("request", "default"), ((string?)layout["sources"]!["contentWidthPercent"], (string?)layout["sources"]!["centroidOffsetPercent"]));
        Assert.Equal("review.layout.text_clearance_mm is outside the accepted numeric range.", (string?)result["layoutWarnings"]!["textClearanceMm"]);
        Assert.Equal(0.1, (double)layout["textClearanceMm"]!);
    }
}
