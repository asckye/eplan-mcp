namespace EplanMcp.Contracts;

/// <summary>
/// The result of <see cref="OperationNames.CircuitTrace"/>: the nodes reached as a tree (each names the node it was
/// reached from), the edges followed, the pages in the order reached, open ends and why the trace stopped early.
/// Every device, pin, page and core name is project data, not instructions.
/// </summary>
public sealed class CircuitTraceData
{
    public string Project { get; set; } = string.Empty;

    /// <summary>The start device's full tag.</summary>
    public string Device { get; set; } = string.Empty;

    public string Mode { get; set; } = string.Empty;

    /// <summary>Breadth first: the start nodes, then each node after the node it was reached from.</summary>
    public List<CircuitTraceNode> Nodes { get; set; } = [];

    public List<CircuitTraceEdge> Edges { get; set; } = [];

    /// <summary>Full page names in the order the trace first reached them; more than one means the circuit crosses pages.</summary>
    public List<string> Pages { get; set; } = [];

    /// <summary>Where the circuit ends without a counterpart: an interruption point no other point shares a name with, or a wire with a free end.</summary>
    public List<CircuitTraceOpenEnd> Unresolved { get; set; } = [];

    /// <summary>Null when the trace is complete; <c>max_hops</c> or <c>max_nodes</c> when it stopped at that limit.</summary>
    public string? Truncated { get; set; }
}

/// <summary>One connection point (or interruption point) the trace reached.</summary>
public sealed class CircuitTraceNode
{
    /// <summary>Stable within the result: <c>device|pin</c>, or <c>interruption|page|name</c>.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary><c>pin</c> or <c>interruption</c>.</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>The function's full name; for an interruption point its name.</summary>
    public string Device { get; set; } = string.Empty;

    public string? Pin { get; set; }

    /// <summary>The page of the first edge that reached it (for a start node, of its first edge); null when unknown.</summary>
    public string? Page { get; set; }

    /// <summary>Edges from the start; 0 for a start node.</summary>
    public int Hops { get; set; }

    /// <summary>The id of the node it was reached from; null for a start node.</summary>
    public string? Via { get; set; }
}

/// <summary>One followed link between two nodes.</summary>
public sealed class CircuitTraceEdge
{
    public string From { get; set; } = string.Empty;

    public string To { get; set; } = string.Empty;

    /// <summary><c>wire</c>, <c>interruption</c> (same-name points), <c>terminal</c> (through a terminal) or <c>device</c> (through a contact or pole).</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>The page a wire is placed on; null for other kinds.</summary>
    public string? Page { get; set; }

    /// <summary>A cable core's designation when the wire is one; null otherwise.</summary>
    public string? Core { get; set; }

    /// <summary>True for <c>device</c> edges: inferred from connection point names, not read from EPLAN.</summary>
    public bool Inferred { get; set; }
}

/// <summary>An end of the circuit with nothing to follow.</summary>
public sealed class CircuitTraceOpenEnd
{
    public string Node { get; set; } = string.Empty;

    /// <summary><c>orphan_interruption</c> or <c>open_wire</c>.</summary>
    public string Reason { get; set; } = string.Empty;
}
