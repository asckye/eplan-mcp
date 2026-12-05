using System.ComponentModel;

namespace EplanMcp.Packs;

/// <summary>
/// The configuration layers a pack carries (M6 design 4.3): <c>base</c> (a base pack only), <c>company</c>,
/// <c>personal</c> (style only, ADR-0070) and <c>cabinetTypes</c>. Project and cabinet values belong to one EPLAN project
/// and live in its workspace binding, never in a pack.
/// </summary>
[Description("The configuration layers a pack carries, from the widest: base (a base pack only), company, personal (style.* defaults only), cabinet types. Project and cabinet values live in the project's workspace binding, never in a pack.")]
public sealed record PackConfiguration
{
    public PackScope? Base { get; init; }

    public PackScope? Company { get; init; }

    /// <summary>One engineer's drawing style: defaults of style.* keys only, never constraints (ADR-0070).</summary>
    public PackScope? Personal { get; init; }

    public IReadOnlyList<PackScope> CabinetTypes { get; init; } = [];
}
