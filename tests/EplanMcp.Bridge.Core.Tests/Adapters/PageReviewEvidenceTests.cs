using EplanMcp.Bridge.Core.Operations;
using EplanMcp.Bridge.Eplan.Adapters;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Tests.Adapters;

[Trait("Size", "Small")]
public sealed class PageReviewEvidenceTests
{
    [Fact]
    public void ConnectionWithoutVerifiedRoute_DoesNotPresentEndpointChordAsDrawnPath()
    {
        var wire = new CableDefinitionPlanner.Wire { Points = [[120, 220], [120, 100]] };
        JObject connection = EplanPageReviewReader.ConnectionRow(wire, null, null, []);
        Assert.Equal(JTokenType.Null, connection["drawnPath"]!.Type);
    }

    [Theory]
    [InlineData("1.5", "PE", "6")]
    [InlineData("", "", "")]
    public void ConnectionReviewFields_PreserveRawTextAndEmptyStrings(string crossSection, string potentialName, string potentialType)
    {
        JObject connection = EplanPageReviewReader.ConnectionRow(new CableDefinitionPlanner.Wire(), null, null, [], crossSection, potentialName, potentialType);

        Assert.Equal(crossSection, (string?)connection["crossSection"]);
        Assert.Equal(potentialName, (string?)connection["potentialName"]);
        Assert.Equal(potentialType, (string?)connection["potentialType"]);
    }

    [Fact]
    public void AcceptanceCableWithMembers_SelectsOnlyItsConnections_UsingPublishedLocatorNames()
    {
        var wire = new CableDefinitionPlanner.Wire
        {
            Locator = new() { Project = "LargeWrite", Page = "=GAA+A1&EFS1/3", Type = 26, Oid = 42, Digest = new string('a', 64) },
            Points = [[120, 220], [120, 100]],
            Label = "1",
            Colour = "RD",
        };
        JObject connection = EplanPageReviewReader.ConnectionRow(wire, JObject.Parse("""{"device":"-A","pin":"1"}"""), JObject.Parse("""{"device":"-B","pin":"2"}"""), [7]);
        wire.Locator = new() { Oid = 43 };
        var rows = new JArray(connection, EplanPageReviewReader.ConnectionRow(wire, null, null, []));
        var locator = new DrawingLocator { Project = "LargeWrite", Page = "=GAA+A1&EFS1/3", Type = 23, Oid = 100, Digest = new string('b', 64) };
        JObject cable = EplanPageReviewReader.CableRow("+A1-W1", locator, [42, 42], rows);
        Assert.Equal(["project", "page", "type", "oid", "digest"], ((JObject)cable["locator"]!).Properties().Select(p => p.Name));
        JToken core = Assert.Single(cable["cores"]!);
        Assert.Equal(42, (long)core["locator"]!["oid"]!);
        Assert.Equal([7L], core["definitionPoints"]!.Values<long>());
        Assert.Equal("RD", (string?)core["colour"]);
        Assert.True(JToken.DeepEquals(connection, core));
        Assert.NotSame(connection, core);
        Assert.Equal(2, rows.Count);
        Assert.Empty(EplanPageReviewReader.CableRow("+A1-W2", locator, [], rows)["cores"]!);
    }
}

#pragma warning disable CA2000 // Native fakes represent page-owned objects, never disposed by the reader.
/// <summary>v1.4.0 batch 3: the evidence the stand-in checks read, and only when they run.</summary>
[Trait("Size", "Small")]
public sealed class PageReviewStandInEvidenceTests
{
    private static readonly string[] _all = ["blank_black_box", "duplicate_plc_comment"];

    private static JObject Read(global::Eplan.EplApi.DataModel.Function function, params string[] checks)
    {
        var row = new JObject { ["library"] = "SPECIAL", ["symbol"] = "DC" };
        EplanPageReviewReader.StandInEvidence(function, row, c => checks.Contains(c));
        return row;
    }

    [Fact]
    public void BlackBox_GetsItsPartCount()
    {
        var box = new global::Eplan.EplApi.DataModel.Function { FunctionCategory = global::Eplan.EplApi.Base.Enums.FunctionCategory.Blackbox };
        Assert.Equal(0, (int?)Read(box, _all)["parts"]);
        Assert.Null(Read(box, "duplicate_plc_comment")["parts"]);
    }

    [Fact]
    public void PlcPoint_GetsItsRawCommentAddressAndChannel()
    {
        var point = new global::Eplan.EplApi.DataModel.Function { FunctionCategory = global::Eplan.EplApi.Base.Enums.FunctionCategory.PLCTerminal };
        point.Properties.FUNC_TEXT = "zh_CN@输入;en_US@Input;";
        point.Properties.FUNC_PLCADDRESS = "%I0.0";
        JObject row = Read(point, _all);
        Assert.Equal(("zh_CN@输入;en_US@Input;", "%I0.0", ""), ((string?)row["comment"], (string?)row["address"], (string?)row["channel"]));
        Assert.Null(Read(point, "blank_black_box")["comment"]);
    }

    [Theory]
    [InlineData(true, "EPLAN100", "", true)]
    [InlineData(false, "EPLAN100", "", false)]
    [InlineData(true, "EPLAN560", "en_US@Graphic.Reference;", false)]
    public void Layers_ThatDoNotPrintOrHoldReferences_AreNotPrinted(bool printed, string name, string description, bool expected)
    {
        var layer = new global::Eplan.EplApi.DataModel.Layer { Id = 7, Name = name, isPrinted = printed, Description = new global::Eplan.EplApi.Base.MultiLangString(description) };
        var placement = new global::Eplan.EplApi.DataModel.Graphics.GraphicalPlacement(1) { Layer = layer };
        var layers = new Dictionary<int, bool>();
        Assert.Equal(expected, EplanPageReviewReader.Printed(placement, layers));
        layer.isPrinted = !printed;
        Assert.Equal(expected, EplanPageReviewReader.Printed(placement, layers));   // one read per layer and review
    }
}
#pragma warning restore CA2000
