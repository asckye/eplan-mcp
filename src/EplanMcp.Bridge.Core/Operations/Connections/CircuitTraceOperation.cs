using EplanMcp.Contracts;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>
/// <see cref="OperationNames.CircuitTrace"/> (docs/tools/eplan_circuit_trace.md, ADR-0069). Reads every connection of
/// the project once, and the names of its terminal functions, then walks them in <see cref="CircuitTrace"/>. The start
/// is a name a connection end carries (a function, a terminal or a PLC channel); a shown tag one main function has is
/// accepted as well, as eplan_device_get takes it.
/// </summary>
public sealed class CircuitTraceOperation(IProjectCatalog catalog, IDeviceReader devices, IConnectionReader connections)
    : Operation<CircuitTraceArgs, CircuitTraceData>
{
    public override string Name => OperationNames.CircuitTrace;

    protected override CircuitTraceData Execute(CircuitTraceArgs args)
    {
        string device = Given(args.Device) ?? throw InvalidArgument("'device' is required: a device, terminal or PLC channel tag such as =A1-K1 or =A1-KF1:I0.0.");
        string mode = Given(args.Mode) ?? CircuitTraceModes.Signal;
        if (!CircuitTraceModes.All.Contains(mode, StringComparer.Ordinal))
        { throw InvalidArgument("'mode' must be signal, supply or both."); }
        if (args.MaxHops is < 1 or > CircuitTraceModes.MaxHops)
        { throw InvalidArgument($"'max_hops' must be between 1 and {CircuitTraceModes.MaxHops}."); }
        if (args.MaxNodes is < 1 or > CircuitTraceModes.MaxNodes)
        { throw InvalidArgument($"'max_nodes' must be between 1 and {CircuitTraceModes.MaxNodes}."); }

        OpenProject project = ProjectResolver.Resolve(catalog.ListOpenProjects(), args.Project);
        IReadOnlyList<ConnectionRecord> all = connections.ReadConnections(project.Path, null, null) ?? [];
        string start = Start(project.Path, all, device);
        var terminals = new HashSet<string>(
            (devices.ReadFunctions(project.Path, null, "Terminal") ?? []).Select(f => f.Name).Where(n => n.Length > 0), StringComparer.Ordinal);
        string? pin = args.Pin is null ? null : args.Pin.Trim();

        CircuitTraceData data = CircuitTrace.Run(all, terminals, start, pin, mode, args.MaxHops, args.MaxNodes);
        data.Project = project.Name;
        return data;
    }

    /// <summary>The name exactly as a connection end has it; else the full tag of the one main function showing it.</summary>
    private string Start(string projectPath, IReadOnlyList<ConnectionRecord> all, string device)
    {
        if (all.Any(c => string.Equals(c.StartDevice, device, StringComparison.Ordinal) || string.Equals(c.EndDevice, device, StringComparison.Ordinal)))
        { return device; }
        IReadOnlyList<FunctionName> mainFunctions = devices.ReadMainFunctionNames(projectPath);
        if (mainFunctions.Any(f => string.Equals(f.Name, device, StringComparison.Ordinal)))
        { return device; }
        return DeviceTags.FindByShownTag(mainFunctions, device, "device")
            ?? throw new BridgeErrorException(
                ErrorReason.DeviceNotFound,
                "No connection end or device in the project has this tag. Call eplan_device_list with 'tag_contains', or eplan_plc_get for a PLC channel's name.",
                retryable: false,
                new Dictionary<string, string> { ["device"] = device });
    }
}
