using Eplan.EplApi.Base;
using Eplan.EplApi.DataModel;
using Eplan.EplApi.DataModel.E3D;
using EplanMcp.Bridge.Core.Operations;

namespace EplanMcp.Bridge.Eplan.Adapters;

/// <summary>
/// Reads connections into plain records for connection.list. Main thread, inside the dispatcher's LockingStep; the
/// project is found by path (api-notes A11). S6 fetched all 2060 connections of the sample project in 21–30 ms and
/// compared their pages in 1–2 ms, so narrowing in memory is cheap. Only the objects this class creates are disposed,
/// as in the rest of the adapter layer.
/// </summary>
internal sealed class EplanConnectionReader : IConnectionReader
{
    public IReadOnlyList<ConnectionRecord>? ReadConnections(string projectPath, string? device, string? page, bool detailed = false)
    {
        MainThread.Assert();

        // Cross-section and wire number are language-independent values (S6: ??_??@1,5;), which GetStringToDisplay
        // shows the same in any language.
        TextLanguage language = EplanText.Language(null);
        using var finder = new DMObjectsFinder(EplanProjects.ByPath(projectPath));
        Page? target = null;
        if (page is not null)
        {
            target = EplanDeviceReader.FindPage(finder, page);
            if (target is null)
            {
                return null;
            }
        }

        IEnumerable<Connection> found = device is null ? EplanNativePreconditions.Valid(finder.GetConnections(null)).ToArray() : DeviceConnections(finder, device);
        if (target is not null)
        {
            // In memory by Connection.Page, as S6 found right (40 on =GAA+A1&EFS1/1): the obsolete ConnectionsFilter.Page
            // missed 5 of them. StorableObject overrides Equals, and S6 compared pages this way.
            found = found.Where(connection => target.Equals(PageOf(connection)));
        }

        return [.. found.Select(connection =>
        {
            ConnectionRecord record = Record(connection, language);
            if (detailed && record.Page is { } placedPage)
            { record.Locator = EplanConnectionCreator.ReadCableWire(projectPath, placedPage, connection).Locator; }
            return record;
        })];
    }

    /// <summary>
    /// The connections of the device's main function and of each auxiliary function: ConnectionsFilter.Function matches
    /// connections that start or end at that one function (EPLAN XML docs), and contacts and connection points are
    /// auxiliary functions with connections of their own. A connection between two of them is kept once; StorableObject
    /// overrides Equals and GetHashCode (reflection), and S6 deduplicated a page's connections this way (40 of 40).
    /// </summary>
    private static List<Connection> DeviceConnections(DMObjectsFinder finder, string tag) =>
        EplanDeviceReader.FindMain(finder, tag) is { } main ? FunctionConnections(finder, main.SubFunctions.Prepend(main)) : [];

    /// <summary>The connections that start or end at any of <paramref name="functions"/>, each once, in the order found.</summary>
    internal static List<Connection> FunctionConnections(DMObjectsFinder finder, IEnumerable<Function> functions)
    {
        var connections = new List<Connection>();
        var seen = new HashSet<Connection>();
        foreach (Function function in functions)
        {
            using var filter = new ConnectionsFilter();
            filter.Function = function;
            foreach (Connection connection in EplanNativePreconditions.Valid(finder.GetConnections(filter)).ToArray())
            {
                if (seen.Add(connection))
                {
                    connections.Add(connection);
                }
            }
        }

        return connections;
    }

    /// <summary>
    /// The page the connection is placed on; null when it is not placed, for a Connection3D (no page, S6), or when EPLAN
    /// cannot give it: the Page getter throws BaseException on failure (EPLAN XML docs), and one such connection must not
    /// fail the whole listing.
    /// </summary>
    internal static Page? PageOf(Connection connection)
    {
        if (connection is Connection3D)
        {
            return null;
        }

        try
        {
            return connection.Page;
        }
        catch (BaseException nativeFailure)
        {
            WriteExceptionDiagnostics.Report(nativeFailure);
            return null;
        }
    }

    /// <summary>
    /// A Connection3D throws NotSupportedException on StartPin and EndPin and has no page (S6), so only its properties are
    /// read. StartPin and EndPin are null on a side that is not connected (EPLAN XML docs).
    /// </summary>
    internal static ConnectionRecord Record(Connection connection, TextLanguage language)
    {
        // One property list per wrapper (api-notes: repeated Properties per wrapper is a known crash pattern); not disposed, as before.
        var properties = connection.Properties;
        var record = new ConnectionRecord
        {
            Is3D = connection is Connection3D,
            CrossSection = EplanText.Read(properties.CONNECTION_WIRECROSSSECTION, language),
            Colour = EplanText.Read(properties.CONNECTION_WIRENUMBER, language),
        };
        if (record.Is3D)
        {
            return record;
        }

        Pin? start = connection.StartPin;
        Pin? end = connection.EndPin;
        record.StartDevice = start?.ParentFunction?.Name;
        record.StartPin = PinName(start);
        record.EndDevice = end?.ParentFunction?.Name;
        record.EndPin = PinName(end);
        record.Page = PageOf(connection)?.Name;
        // ADR-0069: an end at an interruption point has no pin; circuit.trace pairs it with the same-name points.
        record.StartInterruption = start is null ? Interruption(connection.StartSymbolReference) : null;
        record.EndInterruption = end is null ? Interruption(connection.EndSymbolReference) : null;
        return record;
    }

    private static string? PinName(Pin? pin) => EplanPins.Name(pin);

    private static string? Interruption(SymbolReference? reference) =>
        reference is InterruptionPoint point && point.Page is { } page ? InterruptionPointPlanning.Endpoint(page.Name, point.Name) : null;
}
