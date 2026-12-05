using Eplan.EplApi.Base;
using Eplan.EplApi.Base.Enums;
using Eplan.EplApi.DataModel;
using Eplan.EplApi.DataModel.Graphics;
using EplanMcp.Bridge.Core.Operations;
using EplanMcp.Bridge.Core.Protocol;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Eplan.Adapters;

internal sealed partial class EplanPageReviewReader
{
    /// <summary>
    /// v1.4.0 batch 3: a black box's part count (blank_black_box) and a PLC connection point's comment, address and
    /// channel (duplicate_plc_comment), read only for the checks that use them. The comment is the raw value of 20011
    /// (<c>zh_CN@…;en_US@…;</c>), so the check sees every language; the property list is released here (A36, A110).
    /// </summary>
    internal static void StandInEvidence(Function function, JObject row, Func<string, bool> enabled)
    {
        try
        {
            if (enabled("blank_black_box") && (function.FunctionCategory == FunctionCategory.Blackbox || (string?)row["symbol"] == "DC" && (string?)row["library"] == "SPECIAL"))
            { row["parts"] = function.ArticleReferences.Length; }
            if (enabled("duplicate_plc_comment") && function.FunctionCategory == FunctionCategory.PLCTerminal)
            {
                using FunctionPropertyList properties = function.Properties;
                row["comment"] = Raw(properties.FUNC_TEXT);
                row["address"] = Raw(properties.FUNC_PLCADDRESS);
                row["channel"] = Raw(properties.FUNC_PLCCHANNEL_DESIGNATION_CALCULATED);
            }
        }
        catch (Exception ex) when (ex is BaseException or InvalidOperationException)
        { WriteExceptionDiagnostics.Report(ex); /* Unread evidence reports nothing: the checks skip rows without it. */ }
    }

    /// <summary>Batch 3 decoration: marks texts and rectangles on layers that are not printed, or that hold reference graphics.</summary>
    private static void MarkUnprinted(PageScene scene, Placement[] placed)
    {
        var layers = new Dictionary<int, bool>();
        Dictionary<long, GraphicalPlacement> graphics = placed.OfType<GraphicalPlacement>().GroupBy(g => g.ObjectIdentifier).ToDictionary(g => g.Key, g => g.First());
        foreach (DrawingPlacement p in scene.Page.Placements.Where(p => p.Parent is null && p.Kind is "Text" or "Rectangle"))
        {
            if (graphics.TryGetValue(p.Locator.Oid, out GraphicalPlacement? graphic) && !Printed(graphic, layers))
            { p.Properties["printed"] = "false"; }
        }
    }

    private static string Raw(PropertyValue value)
    {
        using (value)
        { return value.IsEmpty ? "" : value.ToString(); }
    }

    /// <summary>
    /// Whether a text or rectangle is printed and not reference graphics (owner 2026-12-05): its layer prints, and the
    /// layer's name or description does not name reference or plot-frame graphics. One read per layer and review.
    /// </summary>
    internal static bool Printed(GraphicalPlacement placement, Dictionary<int, bool> layers)
    {
        try
        {
            int id = placement.LayerId;
            if (!layers.TryGetValue(id, out bool printed))
            {
                using var layer = placement.Layer;
                using MultiLangString description = layer.Description;
                printed = layer.isPrinted && !_reference.IsMatch((layer.Name ?? "") + " " + description.GetStringToDisplay(ISOCode.Language.L_en_US) + " " + description.GetStringToDisplay(ISOCode.Language.L_zh_CN));
                layers[id] = printed;
            }
            return printed;
        }
        catch (Exception ex) when (ex is BaseException or InvalidOperationException)
        { WriteExceptionDiagnostics.Report(ex); return true; }
    }

    private static readonly System.Text.RegularExpressions.Regex _reference = new(@"reference|referenz|参考|plot\s?frame|图框", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    internal static JObject ConnectionRow(CableDefinitionPlanner.Wire wire, JToken? from, JToken? to, IEnumerable<long> definitionPoints,
        string crossSection = "", string potentialName = "", string potentialType = "") => new()
        {
            ["from"] = from,
            ["to"] = to,
            ["locator"] = BridgeJson.FromObject(wire.Locator),
            ["drawnPath"] = wire.Path is null ? JValue.CreateNull() : JArray.FromObject(wire.Path),
            ["position"] = new JArray(wire.Points.FirstOrDefault(p => p.Length == 2) ?? []),
            ["definitionPoints"] = new JArray(definitionPoints),
            ["label"] = wire.Label,
            ["colour"] = wire.Colour,
            ["crossSection"] = crossSection,
            ["potentialName"] = potentialName,
            ["potentialType"] = potentialType,
        };

    internal static JObject CableRow(string designation, DrawingLocator locator, IEnumerable<long> members, JArray connections, double[]? location = null, double[][]? points = null)
    {
        var ids = new HashSet<long>(members);
        return new JObject
        {
            ["designation"] = designation,
            ["locator"] = BridgeJson.FromObject(locator),
            ["position"] = location is null ? null : new JArray(location),
            ["points"] = points is null ? null : JArray.FromObject(points),
            ["cores"] = new JArray(connections.Where(c => ids.Contains((long)c["locator"]!["oid"]!)).Select(c => c.DeepClone())),
        };
    }
}
