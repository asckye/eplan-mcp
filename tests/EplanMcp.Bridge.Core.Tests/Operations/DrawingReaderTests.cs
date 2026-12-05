using Eplan.EplApi.Base;
using Eplan.EplApi.DataModel;
using Eplan.EplApi.DataModel.Graphics;
using EplanMcp.Bridge.Core.Operations;
using EplanMcp.Bridge.Eplan.Adapters;
using EplanMcp.Contracts;
using Newtonsoft.Json;

namespace EplanMcp.Bridge.Core.Tests.Operations;

#pragma warning disable CA2000 // Fake borrowed EPLAN objects deliberately throw on Dispose to test ownership.

[Trait("Size", "Medium")]
public sealed class DrawingReaderTests
{
    [Fact]
    public void FakeBridge_FramedPage_ExcludesFrameAndUnknownObjectsAndKeepsParent()
    {
        var frameText = new Text(1);
        var function = new Function(2) { Location = new(100, 100) };
        var label = new PropertyPlacement(3, function) { Location = new(4, 6), Bounds = [new(104, 106), new(130, 110)] };
        function.PropertyPlacements = [label];
        var freeText = new Text(4);
        var line = new Line(5) { StartPoint = new(1, 2), EndPoint = new(3, 4) };
        var page = new Page { PlotFrame = new(new Group(6, frameText)), AllPlacements = [label, frameText, function, freeText, line, new Rectangle(7), new Placement(8)] };
        var bridge = new FakeDrawingBridge(page);

        PageDrawingGeometry result = bridge.Read("+A1/1")!;

        Assert.Equal(("+A1/1", 4), (result.Page, result.GridSize));
        Assert.Equal([420, 297], result.PageSize!);
        Assert.Equal([420, 297], result.PlotFrameSize!);
        Assert.Equal(5, result.Placements.Count);
        DrawingPlacement shown = Assert.Single(result.Placements, p => p.Kind == "PropertyPlacement");
        Assert.Equal([104, 106], shown.Location);
        Assert.NotNull(shown.Properties["text"]);
        Assert.NotNull(shown.Properties["display"]);
        Assert.Equal("+A1-K1", Assert.Single(result.Placements, p => p.Kind == "Function").Properties["name"]);
        Assert.Equal([104, 106, 130, 110], shown.Bounds!);
        Assert.Same(Assert.Single(result.Placements, p => p.Kind == "Function").Locator, shown.Parent);
        Assert.True(freeText.Contents.Disposed);
        Assert.True(label.Contents.Disposed);
        Assert.DoesNotContain("53/", JsonConvert.SerializeObject(result), StringComparison.Ordinal);
        Assert.Equal(1, bridge.DispatchCalls);
    }

    /// <summary>A145: the sample's A3 frame stores start (4, 16), one row of 276 mm and no column widths.</summary>
    [Theory]
    [InlineData(null, new double[] { 4, 16, 420, 292 })]
    [InlineData("41.6", new double[] { 4, 16, 420, 292 })]  // ten columns of 41.6 mm
    [InlineData("50", null)]                                // wider than the page: not an area
    public void FakeBridge_FrameGrid_IsTheDrawingArea(string? columnWidth, double[]? expected)
    {
        var frame = new PlotFrame();
        foreach ((string key, string value) in new[] { ("x", "4"), ("y", "16"), ("width", "420"), ("height", "297") })
        { frame.Grid[key] = value; }
        frame.RowHeights[1] = "276";
        for (int i = 1; columnWidth is not null && i <= 10; i++)
        { frame.ColumnWidths[i] = columnWidth; }

        PageDrawingGeometry result = new FakeDrawingBridge(new Page { PlotFrame = frame }).Read("+A1/1")!;

        if (expected is null)
        { Assert.Null(result.DrawingArea); }
        else
        { Assert.Equal(expected, result.DrawingArea!.Select(v => Math.Round(v, 6)).ToArray()); }
    }

    /// <summary>A145, live 2026-11-16: =EC1+A3&amp;EFS1/1 is 630 x 445.5 with the 420 x 297 frame; the grid scales with the page.</summary>
    [Fact]
    public void FakeBridge_ScaledPage_ScalesTheFrameGrid()
    {
        var frame = new PlotFrame();
        foreach ((string key, string value) in new[] { ("x", "4"), ("y", "16"), ("width", "420"), ("height", "297") })
        { frame.Grid[key] = value; }
        frame.RowHeights[1] = "276";
        frame.ColumnWidths[1] = "412";
        var page = new Page { PlotFrame = frame, StoredSize = new(630, 445.5) };

        PageDrawingGeometry result = new FakeDrawingBridge(page).Read("+A1/1")!;

        Assert.Equal([6, 24, 624, 438], result.DrawingArea!.Select(v => Math.Round(v, 6)).ToArray());
    }

    [Fact]
    public void FakeBridge_ColumnWidths_GiveTheColumnEdges_AtPageScale()
    {
        var frame = new PlotFrame();
        foreach ((string key, string value) in new[] { ("x", "4"), ("y", "16"), ("width", "420"), ("height", "297") })
        { frame.Grid[key] = value; }
        frame.RowHeights[1] = "276";
        for (int i = 1; i <= 10; i++)
        { frame.ColumnWidths[i] = "41.2"; }

        double[] edges = new FakeDrawingBridge(new Page { PlotFrame = frame, StoredSize = new(630, 445.5) }).Read("+A1/1")!.ColumnEdges!;

        Assert.Equal(11, edges.Length);
        Assert.Equal([6, 67.8, 624], new[] { edges[0], edges[1], edges[10] }.Select(v => Math.Round(v, 6)));
    }

    [Fact]
    public void FakeBridge_FrameWithoutGrid_HasNoDrawingArea()
    {
        Assert.Null(new FakeDrawingBridge(new Page { PlotFrame = new() }).Read("+A1/1")!.DrawingArea);
    }

    [Fact]
    public void FakeBridge_EmptyPageSizeUnavailable_DoesNotUseFrameAsBoundary()
    {
        var page = new Page { SizeError = new BaseException(), PlotFrame = new() };
        PageDrawingGeometry result = new FakeDrawingBridge(page).Read("+A1/1")!;
        Assert.Null(result.PageSize);
        Assert.Equal([420, 297], result.PlotFrameSize!);
        Assert.Empty(result.Placements);
        Assert.False(DrawingCoordinates.Contains(result.PageSize, [[0, 0, 10, 10]]));
    }

    [Fact]
    public void FakeBridge_DefaultPropertyBoundsUnavailable_PreservesUnknown()
    {
        var function = new Function(2);
        function.PropertyPlacements = [new(3, function) { BoundsError = new InvalidOperationException() }];
        PageDrawingGeometry result = new FakeDrawingBridge(new Page { AllPlacements = [function] }).Read("+A1/1")!;
        Assert.Null(Assert.Single(result.Placements, p => p.Kind == "PropertyPlacement").Bounds);
        Assert.False(DrawingCoordinates.Contains(result.PageSize, result.Placements.Select(p => p.Bounds)));
    }

    [Fact]
    public void FakeBridge_SameNumberAfterReopen_IsStableButActualChangesAreStale()
    {
        var line = new Line(5) { StartPoint = new(1, 2), EndPoint = new(3, 4) };
        var text = new Text(4);
        var bridge = new FakeDrawingBridge(new Page { AllPlacements = [line, text] });
        PageDrawingGeometry before = bridge.Read("+A1/1")!;
        line.Prefix = "84";
        text.Prefix = "84";
        PageDrawingGeometry reopened = bridge.Read("+A1/1")!;
        Assert.True(DrawingLocators.Matches(before.Placements[0].Locator, reopened.Placements[0].Locator));
        Assert.True(DrawingLocators.Matches(before.Placements[1].Locator, reopened.Placements[1].Locator));

        // Same insertion point and outer box: content and line endpoints must still invalidate the evidence.
        line.EndPoint = new(4, 4);
        text.Contents = new("en_US@Changed;");
        PageDrawingGeometry changed = bridge.Read("+A1/1")!;
        Assert.False(DrawingLocators.Matches(before.Placements[0].Locator, changed.Placements[0].Locator));
        Assert.False(DrawingLocators.Matches(before.Placements[1].Locator, changed.Placements[1].Locator));
    }

    [Fact]
    public void FakeBridge_PropertyReparentedWithSameGeometry_DigestChanges()
    {
        var firstParent = new Function(2);
        var secondParent = new Function(4);
        firstParent.PropertyPlacements = [new(3, firstParent)];
        var bridge = new FakeDrawingBridge(new Page { AllPlacements = [firstParent, secondParent] });
        DrawingPlacement before = Assert.Single(bridge.Read("+A1/1")!.Placements, p => p.Kind == "PropertyPlacement");
        firstParent.PropertyPlacements = [];
        secondParent.PropertyPlacements = [new(3, secondParent)];
        DrawingPlacement after = Assert.Single(bridge.Read("+A1/1")!.Placements, p => p.Kind == "PropertyPlacement");

        Assert.Equal(before.Location, after.Location);
        Assert.Equal(before.Bounds, after.Bounds);
        Assert.False(DrawingLocators.Matches(before.Locator, after.Locator));
        Assert.NotEqual(before.Parent!.Oid, after.Parent!.Oid);
    }

    [Fact]
    public void FakeBridge_ExactPageIsRequiredAndUnavailableGridStaysUnverified()
    {
        var page = new Page();
        var bridge = new FakeDrawingBridge(page);
        Assert.Null(bridge.Read("+a1/1"));
        Assert.Null(bridge.Read("+A1"));
        page.GridSize = double.NaN;
        Assert.Equal(0, bridge.Read("+A1/1")!.GridSize);
        page.GridSize = 0;
        Assert.Equal(0, bridge.Read("+A1/1")!.GridSize);
    }

    [Fact]
    public void FakeBridge_GroupMembership_IsObservedAndChangesDigest()
    {
        var text = new Text(4);
        var bridge = new FakeDrawingBridge(new Page { AllPlacements = [text] });
        DrawingPlacement before = Assert.Single(bridge.Read("+A1/1")!.Placements);
        text.Group = new Group(9, text);
        DrawingPlacement after = Assert.Single(bridge.Read("+A1/1")!.Placements);
        Assert.Equal("false", before.Properties["grouped"]);
        Assert.Equal("true", after.Properties["grouped"]);
        Assert.False(before.Properties.ContainsKey("group"));
        Assert.Equal("4/9", after.Properties["group"]);
        Assert.NotEqual(before.Locator.Digest, after.Locator.Digest);
        text.Group.Prefix = "84";
        Assert.Equal(after.Locator.Digest, Assert.Single(bridge.Read("+A1/1")!.Placements).Locator.Digest);
    }

    [Fact]
    public void FakeBridge_TextHeight_ChangesDiscoveryAndDigest()
    {
        var text = new Text(4) { Height = 3.5 };
        var bridge = new FakeDrawingBridge(new Page { AllPlacements = [text] });
        DrawingPlacement before = Assert.Single(bridge.Read("+A1/1")!.Placements);
        Assert.Equal("3.5", before.Properties["height_mm"]);
        text.Height = 4;
        DrawingPlacement after = Assert.Single(bridge.Read("+A1/1")!.Placements);
        Assert.Equal("4", after.Properties["height_mm"]);
        Assert.NotEqual(before.Locator.Digest, after.Locator.Digest);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("count")]
    public void EmptyBlockUnreadableMetadataKeepsBlockAndOtherPlacements(string field)
    {
        var block = new Block { Name = "macro block" };
        if (field == "name")
        { block.NameError = new BaseException("访问一对象时出错"); }
        else
        { block.CountError = new BaseException("访问一对象时出错"); }
        var page = new Page { AllPlacements = [block, new Line(5)] };
        PageDrawingGeometry result = new FakeDrawingBridge(page).Read(page.Name)!;
        DrawingPlacement row = Assert.Single(result.Placements, p => p.Kind == "Block");
        Assert.False(row.Properties.ContainsKey(field));
        Assert.Contains("unavailable", row.Properties["read_warning"], StringComparison.Ordinal);
        Assert.Equal("false", row.Properties["grouped"]);
        Assert.Single(result.Placements, p => p.Kind == "Line");
        Assert.Empty(block.SubPlacements);
    }

    [Fact]
    public void EmptyReadableBlockKeepsNameAndCountWithoutWarning()
    {
        var page = new Page { AllPlacements = [new Block { Name = "empty" }] };
        DrawingPlacement row = Assert.Single(new FakeDrawingBridge(page).Read(page.Name)!.Placements);
        Assert.Equal("empty", row.Properties["name"]);
        Assert.Equal("0", row.Properties["count"]);
        Assert.False(row.Properties.ContainsKey("read_warning"));
    }

    [Fact]
    public void BlockMembersSharingOneIdentifier_AreAllListedWithTheBlockAsParent()
    {
        // Live 2026-11-04: every member of a block reports the same identifier (the sample's memberOids are all 550).
        var block = new Block { Name = "macro block" };
        var page = new Page { AllPlacements = [block] };
        block.Create(page, [new Line(550), new Line(550)]);

        PageDrawingGeometry result = new FakeDrawingBridge(page).Read(page.Name)!;

        DrawingPlacement row = Assert.Single(result.Placements, p => p.Kind == "Block");
        Assert.All(result.Placements.Where(p => p.Kind == "Line"), line => Assert.Equal(row.Locator.Oid, line.Parent!.Oid));
        Assert.Equal(2, result.Placements.Count(p => p.Kind == "Line"));
    }

    private sealed class FakeDrawingBridge(params Page[] pages)
    {
        private readonly InlineDispatcher _dispatcher = new();
        public int DispatchCalls => _dispatcher.Calls;
        public PageDrawingGeometry? Read(string page)
        {
            EplanProjects.Project = new(pages);
            var reader = new EplanDrawingReader();
            PageDrawingGeometry? result = null;
            Exception? failure = null;
            _dispatcher.Run(() =>
            {
                try
                { result = reader.Read("project", page); }
                catch (Exception ex) { failure = ex; }
                return null;
            }, TimeSpan.FromSeconds(1));
            if (failure is not null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            }

            return result;
        }
    }
}
