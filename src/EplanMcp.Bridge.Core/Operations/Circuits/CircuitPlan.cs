using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>
/// What a circuit block draws (ADR-0071), in the order the execution writes it: each item in the vocabulary of the tool
/// that would draw it alone (<c>device_place</c>, <c>connection_create</c>, <c>placement_create</c>), one
/// <c>connection_generate</c> after every autoconnect break, then the items that need generated wires.
/// </summary>
public sealed class CircuitPlan(string kind, string page)
{
    public string Kind { get; } = kind;

    public string Page { get; } = page;

    public List<CircuitPlanItem> Items { get; } = [];

    /// <summary>The areas the block takes, [x0, y0, x1, y1]; nothing may be on the page there yet.</summary>
    public List<double[]> Regions { get; } = [];

    /// <summary>The tags the block gives new devices, strips and cables.</summary>
    public List<string> Tags { get; } = [];

    internal void Add(string tool, string role, JObject item) => Items.Add(new(tool, role, item));
}

/// <summary>One item of a <see cref="CircuitPlan"/>: the tool whose vocabulary it uses, its role in the block, its arguments.</summary>
public sealed class CircuitPlanItem(string tool, string role, JObject item)
{
    public string Tool { get; } = tool;

    /// <summary>Such as <c>motor1.contactor</c> or <c>upper.terminal2</c>.</summary>
    public string Role { get; } = role;

    public JObject Item { get; } = item;
}

/// <summary>
/// The symbol geometry a motor feeder aligns to: per device role (<c>protection</c>, <c>overload</c>,
/// <c>contactor</c>, <c>motor</c>) the x offsets of its three power poles from its insertion point, left to right,
/// and the x offsets of the coil's A1 and the PLC point's pin. The preview reads them from the parts' function
/// templates; the execution checks them again on the placed symbols.
/// </summary>
public sealed class CircuitSymbols
{
    public Dictionary<string, double[]> Poles { get; } = new(StringComparer.Ordinal);

    public double CoilPin { get; set; }

    public double PlcPin { get; set; }
}
