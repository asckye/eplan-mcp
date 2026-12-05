using EplanMcp.Bridge.Core.Operations;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Tests.Operations;

/// <summary>v1.4.0 batch 3 (owner 2026-12-05): blank black boxes, decoration and duplicate PLC comments.</summary>
public sealed partial class PageReviewRulesTests
{
    private JObject BlackBox(long oid, string tag, int? parts = 0, bool main = true, string category = "Blackbox")
    {
        DrawingPlacement box = Placement(oid, 100, "Function", tag);
        box.Location = [100, 100];
        box.Bounds = [100, 100, 140, 120];
        var row = new JObject { ["tag"] = tag, ["category"] = category, ["main"] = main, ["library"] = "SPECIAL", ["symbol"] = "DC", ["position"] = new JArray(100, 100), ["locator"] = Locator(oid, 17) };
        if (parts is not null)
        { row["parts"] = parts; }
        ((JArray)_actual["devices"]!).Add(row);
        return row;
    }

    [Theory]
    [InlineData("=A1+B1-MA1", "iec-81346-2", "warning")]
    [InlineData("-SF2", "iec-81346-2", "warning")]
    [InlineData("-PF1", "iec-81346-2", "warning")]       // indicator light
    [InlineData("-PHA1", "iec-81346-2", "info")]          // HMI or display: no standard symbol (owner 2026-12-05)
    [InlineData("-KF1", "iec-81346-2-2009", "warning")]
    [InlineData("-XD1", "iec-81346-2", "warning")]
    [InlineData("-TA1", "iec-81346-2", "info")]           // a drive: external equipment may be a black box
    [InlineData("-BG1", "iec-81346-2", "info")]
    [InlineData("=A1+B1", "iec-81346-2", "info")]         // no device letters
    [InlineData("-PB1", "nfpa-79", "warning")]
    [InlineData("-CR3", "nfpa-79", "warning")]
    [InlineData("-VFD1", "nfpa-79", "info")]
    public void BlackBoxWithoutPartOrContent_IsGradedByItsLetterCode(string tag, string system, string severity)
    {
        BlackBox(1, tag);
        JArray issues = PageReviewRules.Check(_scene, _actual, new() { ["checks"] = new JArray("blank_black_box"), ["letter_codes"] = system });
        JToken issue = Assert.Single(issues);
        Assert.Equal(("blank_black_box", severity), ((string?)issue["code"], (string?)issue["severity"]));
        Assert.Equal(severity == "warning" ? "eplan_symbol_search" : "eplan_part_search", (string?)issue["fix"]!["tool"]);
    }

    [Fact]
    public void LetterCodes_DefaultToIec()
    {
        BlackBox(1, "-MA1");
        Assert.Equal("warning", (string?)Assert.Single(Review("blank_black_box"))["severity"]);
    }

    [Theory]
    [InlineData(1, true, "DeviceEndTerminal", false)]   // has a part
    [InlineData(null, true, "DeviceEndTerminal", false)] // part count not read: no evidence, no note
    [InlineData(0, false, "DeviceEndTerminal", false)]  // not the main function
    [InlineData(0, true, "NoContact", false)]          // a contact inside: drawn in detail
    [InlineData(0, true, "PLCTerminal", false)]
    [InlineData(0, true, "DeviceEndTerminal", true)]    // only its own connection points
    public void OnlyAnEmptyMainBlackBoxWithoutPart_IsReported(int? parts, bool main, string inner, bool reported)
    {
        BlackBox(1, "-MA1", parts, main);
        ((JArray)_actual["devices"]!).Add(new JObject { ["tag"] = "-MA1", ["category"] = inner, ["position"] = new JArray(110, 110), ["locator"] = Locator(2, 17) });
        Assert.Equal(reported ? 1 : 0, Review("blank_black_box").Count);
    }

    [Fact]
    public void BlackBoxes_AreNotReviewedOnModelViews()
    {
        BlackBox(1, "-MA1");
        _scene.PageType = "ModelView";
        Assert.Empty(Review("blank_black_box"));
    }

    private DrawingPlacement Text(long oid, string text, double height, double[] bounds, bool printed = true)
    {
        DrawingPlacement p = Placement(oid, bounds[0], "Text");
        p.Location = [bounds[0], bounds[1]];
        p.Bounds = bounds;
        p.Properties["text"] = text;
        p.Properties["height_mm"] = height.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (!printed)
        { p.Properties["printed"] = "false"; }
        return p;
    }

    private DrawingPlacement Rectangle(long oid, double[] bounds)
    {
        DrawingPlacement p = Placement(oid, bounds[0], "Rectangle");
        p.Location = [bounds[0], bounds[1]];
        p.Bounds = bounds;
        return p;
    }

    [Theory]
    [InlineData("电机控制原理图", 7, "warning")]
    [InlineData("Wiring diagram", 5, "warning")]
    [InlineData("主电源", 6, "info")]
    [InlineData("电机控制原理图", 3.5, null)]   // a normal text height
    public void TallFreeText_IsATitle(string text, double height, string? severity)
    {
        _scene.Page.DrawingArea = [0, 0, 400, 280];
        Text(1, text, height, [100, 200, 180, 210]);
        JArray issues = Review("decoration");
        if (severity is null)
        {
            Assert.Empty(issues);
            return;
        }
        JToken issue = Assert.Single(issues);
        Assert.Equal(("title_text", severity), ((string?)issue["code"], (string?)issue["severity"]));
        Assert.Equal("eplan_placement_delete", (string?)issue["fix"]!["tool"]);
    }

    [Theory]
    [InlineData("Circuit", true, true, true)]
    [InlineData("Graphic", true, true, false)]           // cover and graphics pages carry titles on purpose
    [InlineData("Circuit", false, true, false)]          // not printed, or a reference layer (owner 2026-12-05)
    [InlineData("Circuit", true, false, false)]          // in the title block, outside the drawing area
    public void Titles_OnlyCountOnPrintedCircuitPagesInTheDrawingArea(string pageType, bool printed, bool inArea, bool reported)
    {
        _scene.PageType = pageType;
        _scene.Page.DrawingArea = [0, 20, 400, 280];
        Text(1, "原理图", 8, inArea ? [100, 200, 160, 210] : [300, 2, 360, 12], printed);
        Assert.Equal(reported ? 1 : 0, Review("decoration").Count);
    }

    [Fact]
    public void TitleHeight_FollowsTheRulePack()
    {
        _scene.Page.DrawingArea = [0, 0, 400, 280];
        Text(1, "原理图", 6, [100, 200, 160, 210]);
        Assert.Empty(PageReviewRules.Check(_scene, _actual, new() { ["checks"] = new JArray("decoration") }, new ReviewAesthetics { TitleTextHeightMm = 7 }));
    }

    [Theory]
    [InlineData("本图由 AI 自动生成，仅供参考", "warning")]
    [InlineData("Generated drawing - for reference only", "warning")]
    [InlineData("24V DC 控制电源", null)]   // a framed label, not a disclaimer
    public void FrameAroundADisclaimer_IsAWarning(string note, string? severity)
    {
        _scene.Page.DrawingArea = [0, 0, 400, 280];
        Rectangle(1, [100, 150, 220, 180]);
        Text(2, note, 3.5, [110, 160, 200, 165]);
        JToken[] frames = [.. Review("decoration").Where(i => (string?)i["code"] == "note_frame")];
        Assert.Equal(severity is null ? 0 : 1, frames.Length);
        if (severity is not null)
        { Assert.Equal(severity, (string?)frames[0]["severity"]); }
    }

    [Fact]
    public void FrameWithASymbolInside_IsNotANoteFrame()
    {
        _scene.Page.DrawingArea = [0, 0, 400, 280];
        Rectangle(1, [100, 150, 220, 180]);
        Text(2, "注意：急停", 3.5, [110, 160, 150, 165]);
        Placement(3, 180, "Function", "-SF1").Bounds = [178, 160, 186, 170];
        Assert.DoesNotContain(Review("decoration"), i => (string?)i["code"] == "note_frame");
    }

    [Theory]
    [InlineData(new double[] { 2, 2, 398, 278 }, true)]      // borders the whole drawing area
    [InlineData(new double[] { 10, 10, 60, 60 }, false)]     // a small box beside the circuits
    [InlineData(new double[] { 100, 100, 100.5, 200 }, false)] // degenerate (a line)
    public void DecorativeBorder_IsANote(double[] bounds, bool reported)
    {
        _scene.Page.DrawingArea = [0, 0, 400, 280];
        for (int i = 0; i < 3; i++)
        { Placement(10 + i, 100 + i * 50, "Function", "-K" + i).Bounds = [100 + i * 50, 100, 108 + i * 50, 110]; }
        Rectangle(1, bounds);
        JToken[] frames = [.. Review("decoration").Where(i => (string?)i["code"] == "note_frame")];
        Assert.Equal(reported ? 1 : 0, frames.Length);
        Assert.All(frames, f => Assert.Equal("info", (string?)f["severity"]));
    }

    [Fact]
    public void RectanglesInsideBoxes_AreNotDecoration()
    {
        _scene.Page.DrawingArea = [0, 0, 400, 280];
        Rectangle(1, [2, 2, 398, 278]).Properties["layout_container_owner"] = "17/5";
        Assert.Empty(Review("decoration"));
    }

    private void PlcPoint(long oid, string? comment, string tag = "-KF1", string address = "", string channel = "")
    {
        var row = new JObject { ["tag"] = tag, ["category"] = "PLCTerminal", ["address"] = address, ["channel"] = channel, ["position"] = new JArray(oid * 10, 100), ["locator"] = Locator(oid, 17) };
        if (comment is not null)
        { row["comment"] = comment; }
        ((JArray)_actual["devices"]!).Add(row);
    }

    [Theory]
    [InlineData("DI", "warning")]
    [InlineData("zh_CN@输入;en_US@Input;", "warning")]
    [InlineData("I0.0", "warning")]
    [InlineData("急停按钮 -SF1", "info")]   // two-channel safety inputs share a comment on purpose
    public void SharedComment_IsGradedByWhetherItSaysAnything(string comment, string severity)
    {
        PlcPoint(1, comment, address: "%I0.0");
        PlcPoint(2, comment, address: "%I0.1");
        JToken issue = Assert.Single(Review("duplicate_plc_comment"));
        Assert.Equal(("duplicate_plc_comment", severity), ((string?)issue["code"], (string?)issue["severity"]));
        Assert.Equal(2, issue["objects"]!.Count());
    }

    [Fact]
    public void ACommentEqualToTheAddress_IsAPlaceholder()
    {
        PlcPoint(1, "%IX3.2", address: "%IX3.2");
        PlcPoint(2, "%IX3.2", address: "%IX3.3");
        Assert.Equal("warning", (string?)Assert.Single(Review("duplicate_plc_comment"))["severity"]);
    }

    [Theory]
    [InlineData("备用")]
    [InlineData("Spare")]
    [InlineData("L+")]
    [InlineData("2M")]
    [InlineData("zh_CN@;en_US@;")]   // a multi-language comment with only empty languages (owner 2026-12-05)
    [InlineData("")]
    public void SpareSupplyAndEmptyComments_AreNotDuplicates(string comment)
    {
        PlcPoint(1, comment, address: "%I0.0");
        PlcPoint(2, comment, address: "%I0.1");
        Assert.Empty(Review("duplicate_plc_comment"));
    }

    [Theory]
    [InlineData("-KF1", "%IW64", "", "-KF1", "%IW64", "", false)]     // an analog channel's I+, I- and M share the address
    [InlineData("-KF1", "", "AI0", "-KF1", "", "AI0", false)]         // one channel designation
    [InlineData("-KF1", "%IW64", "", "-KF2", "%IW64", "", true)]      // the same address on another device
    [InlineData("-KF1", "", "", "-KF1", "", "", true)]                // neither: two points, two channels
    public void PointsOfOneChannel_ShareTheirComment(string tagA, string addressA, string channelA, string tagB, string addressB, string channelB, bool reported)
    {
        PlcPoint(1, "Signal", tagA, addressA, channelA);
        PlcPoint(2, "Signal", tagB, addressB, channelB);
        Assert.Equal(reported ? 1 : 0, Review("duplicate_plc_comment").Count);
    }

    [Fact]
    public void PointsWithoutAReadComment_AreLeftOut()
    {
        PlcPoint(1, null, address: "%I0.0");
        PlcPoint(2, null, address: "%I0.1");
        Assert.Empty(Review("duplicate_plc_comment"));
    }

    [Theory]
    [InlineData("=A1+B1-MA1", "MA")]
    [InlineData("-PHA1", "PHA")]
    [InlineData("=A1+B1", "")]
    [InlineData("-1K2", "")]
    public void Letters_ComeFromTheDeviceSegment(string tag, string letters) => Assert.Equal(letters, LetterCodes.Letters(tag));
}
