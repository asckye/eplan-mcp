namespace EplanMcp.Contracts;

/// <summary>
/// Arguments of <see cref="OperationNames.CircuitTrace"/> (docs/tools/eplan_circuit_trace.md, ADR-0069): where a trace
/// starts and how far it may go. Null or blank strings mean not given.
/// </summary>
public sealed class CircuitTraceArgs
{
    /// <summary>Project name or path as eplan_project_list returns it; null means the project selected in EPLAN.</summary>
    public string? Project { get; set; }

    /// <summary>
    /// The start device as eplan_device_get takes it: a full tag, or a shown tag one device has. A PLC channel is the
    /// channel's own function name as eplan_plc_get lists it, such as <c>=A1-KF1:I0.0</c>.
    /// </summary>
    public string? Device { get; set; }

    /// <summary>One connection point of the start device; null starts from every connection point it has.</summary>
    public string? Pin { get; set; }

    /// <summary><c>signal</c>, <c>supply</c> or <c>both</c>; see <see cref="CircuitTraceModes"/>.</summary>
    public string? Mode { get; set; }

    /// <summary>The most edges between the start and any node, 1-100.</summary>
    public int MaxHops { get; set; } = CircuitTraceModes.DefaultHops;

    /// <summary>The most nodes in the result, 1-2000.</summary>
    public int MaxNodes { get; set; } = CircuitTraceModes.DefaultNodes;
}

/// <summary>
/// The trace modes (ADR-0069). Wires, same-name interruption points and terminals are always followed. signal also
/// crosses auxiliary contacts (13/14, 21/22, 11/12/14 ...), supply crosses main poles (1/2, 3/4, 5/6, L1/T1 ...), both
/// crosses either. Crossing a device is inferred from its connection point names and is marked so.
/// </summary>
public static class CircuitTraceModes
{
    public const string Signal = "signal";
    public const string Supply = "supply";
    public const string Both = "both";
    public const int DefaultHops = 20;
    public const int MaxHops = 100;
    public const int DefaultNodes = 200;
    public const int MaxNodes = 2000;
    public static readonly string[] All = [Signal, Supply, Both];
}
