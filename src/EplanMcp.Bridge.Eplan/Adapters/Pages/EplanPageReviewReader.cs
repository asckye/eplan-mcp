using Eplan.EplApi.DataModel;
using Eplan.EplApi.DataModel.EObjects;
using EplanMcp.Bridge.Core;
using EplanMcp.Bridge.Core.Diagnostics;
using EplanMcp.Bridge.Core.Operations;
using EplanMcp.Bridge.Core.Protocol;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Eplan.Adapters;

internal sealed partial class EplanPageReviewReader(IBridgeLog? log = null) : PageReviewOperation.IReader
{
    public (PageScene Scene, JObject Actual) Read(string project, string page, JObject request)
    {
        OpenProject target = ProjectResolver.Resolve(new EplanProjectCatalog().ListOpenProjects(), project);
        using var finder = new DMObjectsFinder(EplanProjects.ByPath(target.Path));
        Page[] pages = EplanNativePreconditions.Valid(finder.GetPages(null)).ToArray();
        Page native = pages.SingleOrDefault(p => string.Equals(p.Name, page, StringComparison.Ordinal)) ?? throw new BridgeErrorException(ErrorReason.PageNotFound, "Page not found; use eplan_page_list.");
        // Owner 2026-11-16: =EC1+A3&EFS1/1 (3870 objects) takes about 9 s to read. One log line per review says where it goes.
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var times = new List<string>();
        void Lap(string section)
        { times.Add(FormattableString.Invariant($"{section} {watch.ElapsedMilliseconds}")); watch.Restart(); }
        var scene = new EplanConnectionCreator(readSymbolBounds: false, allowReadOnly: true).Read(target.Path, page, [], Lap);
        // One read of the page's placements serves the lookups below; the wrappers stay inside this read.
        Placement[] placed = EplanNativePreconditions.Valid(native.AllPlacements).ToArray();
        var functions = new Dictionary<long, Function>();
        foreach (Function function in placed.OfType<Function>())
        { if (!functions.ContainsKey(function.ObjectIdentifier)) { functions.Add(function.ObjectIdentifier, function); } }
        // Local 2026 XML: DynamicConnectionLine.GetGraphics returns the line representation; native objects stay in this read. Large verifies it.
        foreach (DynamicConnectionLine line in placed.OfType<DynamicConnectionLine>())
        { if (line.GetGraphics() is global::Eplan.EplApi.DataModel.Graphics.Line graphic) { scene.Graphical.Add([[graphic.StartPoint.X, graphic.StartPoint.Y], [graphic.EndPoint.X, graphic.EndPoint.Y]]); } }
        bool Enabled(string check) => request["checks"] is not JArray checks || checks.Values<string>().Contains(check, StringComparer.Ordinal);
        if (Enabled("decoration"))
        { MarkUnprinted(scene, placed); }
        var actual = new JObject { ["devices"] = new JArray(), ["connections"] = new JArray(), ["cables"] = new JArray(), ["interruptions"] = new JArray(), ["texts"] = new JArray(), ["messages"] = new JArray() };
        foreach (DrawingPlacement p in scene.Page.Placements.Where(p => p.Parent is null))
        {
            OperationContext.Current.ThrowIfCancellationRequested();
            JObject Row() => new() { ["position"] = new JArray(p.Location), ["locator"] = BridgeJson.FromObject(p.Locator) };
            if (functions.TryGetValue(p.Locator.Oid, out Function? f) && f is not Cable)
            { JObject row = Row(); row["tag"] = f.Name; row["category"] = f.FunctionCategory.ToString(); row["main"] = f.IsMainFunction; row["library"] = f.SymbolVariant?.SymbolLibraryName; row["symbol"] = f.SymbolVariant?.SymbolName; row["symbol_variant"] = f.SymbolVariant?.VariantNr; row["pins"] = JObject.FromObject(f.Pins.ToDictionary(p => p.Index.ToString(System.Globalization.CultureInfo.InvariantCulture), p => EplanPins.Name(p) ?? "")); row["placement"] = BridgeJson.FromObject(p); StandInEvidence(f, row, Enabled); ((JArray)actual["devices"]!).Add(row); }
            if (p.Kind == "Text")
            { JObject row = Row(); row["text"] = p.Properties["text"]; row["angle"] = p.Properties.TryGetValue("angle", out string? angle) && double.TryParse(angle, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double degrees) ? degrees : null; ((JArray)actual["texts"]!).Add(row); }
        }
        Lap("devices");
        CableDefinitionPlanner.Inventory inventory = scene.ReadCables!();
        Lap("cableInventory");
        foreach (Connection c in EplanNativePreconditions.Valid(finder.GetConnections(null)).Where(c => EplanConnectionReader.PageOf(c)?.Name == page))
        {
            OperationContext.Current.ThrowIfCancellationRequested();
            static JToken? End(Pin? pin) => pin?.ParentFunction is { } f ? new JObject { ["device"] = f.Name, ["pin"] = EplanPins.Name(pin) ?? "" } : null;
            // Read before ReadCableWire, which disposes this wrapper's cached list: reading a disposed list corrupts EPLAN's heap (api-notes A36, A110).
            ConnectionPropertyList properties = c.Properties;
            static string Raw(PropertyValue value)
            { using (value) { return value.IsEmpty ? "" : value.ToString(); } }
            string crossSection = Raw(properties.CONNECTION_WIRECROSSSECTION), potentialName = Raw(properties.POTENTIAL_NAME), potentialType = Raw(properties.POTENTIAL_TYPE);
            // Batch 3: the wire number is CONNECTION_DESIGNATION (31011); 31004 holds colour codes in the sample project (S6).
            string wireNumber = Raw(properties.CONNECTION_DESIGNATION);
            CableDefinitionPlanner.Wire wire = inventory.Wires.FirstOrDefault(w => w.Locator.Oid == c.ObjectIdentifier) ?? EplanConnectionCreator.ReadCableWire(target.Path, page, c);
            wire.Path = wire.Points.Length == 2 && wire.Points.All(p => p.Length == 2) ? CableDefinitionPlanner.DrawnPath(scene, wire.Points[0], wire.Points[1]) : null;
            ((JArray)actual["connections"]!).Add(ConnectionRow(wire, End(c.StartPin), End(c.EndPin), c.ConnectionDefPoints.Select(p => p.ObjectIdentifier),
                crossSection, potentialName, potentialType));
            ((JObject)((JArray)actual["connections"]!).Last!)["wireNumber"] = wireNumber;
            GC.KeepAlive(c);
        }
        Lap("connections");
        foreach (Cable cable in placed.OfType<Cable>())
        {
            DrawingPlacement placement = scene.Page.Placements.First(p => p.Parent is null && p.Kind == "Cable" && p.Locator.Oid == cable.ObjectIdentifier);
            double[][]? points = null;
            try
            {
                // A55: the cable's logical area gives its definition line endpoints.
                var area = cable.GetLogicalArea();
                points = [[area.LowerLeft.X, area.LowerLeft.Y], [area.UpperRight.X, area.UpperRight.Y]];
            }
            catch (Exception ex) when (ex is global::Eplan.EplApi.Base.BaseException or InvalidOperationException)
            { WriteExceptionDiagnostics.Report(ex); }
            ((JArray)actual["cables"]!).Add(CableRow(cable.Name, placement.Locator, cable.CableConnections.Select(w => w.ObjectIdentifier), (JArray)actual["connections"]!, placement.Location, points));
        }
        Lap("cables");
        if (Enabled("interruption_pairing") || (request["expected"] as JObject)?["interruptions"] is not null)
        {
            foreach (InterruptionPoint p in EplanNativePreconditions.Valid(finder.GetInterruptionPoints(null)))
            { OperationContext.Current.ThrowIfCancellationRequested(); ((JArray)actual["interruptions"]!).Add(new JObject { ["name"] = p.Name, ["page"] = p.Page.Name, ["pageOrder"] = Array.FindIndex(pages, page => page.Name == p.Page.Name), ["position"] = new JArray(p.Location.X, p.Location.Y), ["locator"] = p.Page.Name == page ? BridgeJson.FromObject(scene.Page.Placements.First(d => d.Locator.Oid == p.ObjectIdentifier).Locator) : null }); }
        }
        if (Enabled("page_setup"))
        {
            // Batch 2 (owner 2026-11-16): frame and grid of every page of this page type, so an odd page stands out.
            static string? Frame(Page p)
            {
                try
                { return p.PlotFrame?.Name; }
                catch (Exception ex) when (ex is global::Eplan.EplApi.Base.BaseException or InvalidOperationException)
                { WriteExceptionDiagnostics.Report(ex); return null; }
            }
            var peers = new JArray();
            foreach (Page p in pages.Where(p => p.PageType == native.PageType))
            {
                OperationContext.Current.ThrowIfCancellationRequested();
                peers.Add(new JObject { ["page"] = p.Name, ["frame"] = Frame(p), ["grid"] = DrawingCoordinates.ApiToMillimetres(p.GridSize) });
            }
            actual["pageSetup"] = new JObject { ["type"] = native.PageType.ToString(), ["frame"] = Frame(native), ["grid"] = DrawingCoordinates.ApiToMillimetres(native.GridSize), ["peers"] = peers };
        }
        if (Enabled("eplan_messages"))
        {
            foreach (ProjectMessageRecord m in new EplanProjectMessageReader().ReadMessages(target.Path).Where(m => !m.Done && m.Page == page))
            { ((JArray)actual["messages"]!).Add(new JObject { ["text"] = m.Text, ["severity"] = m.Category == "Error" ? "error" : m.Category == "Warning" ? "warning" : "info", ["objects"] = new JArray(scene.Page.Placements.Where(p => p.Properties.TryGetValue("name", out string? name) && name == m.ObjectName).Select(p => BridgeJson.FromObject(p.Locator))) }); }
        }
        Lap("rest");
        log?.Write(BridgeLogLevel.Information, FormattableString.Invariant($"page_review read, ms: {string.Join("; ", times)}; placements {scene.Page.Placements.Count}; geometry steps: {EplanDrawingReader.LastProfile}"));
        return (scene, actual);
    }
}
