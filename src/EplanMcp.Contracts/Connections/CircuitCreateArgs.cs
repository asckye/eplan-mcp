namespace EplanMcp.Contracts;

/// <summary>
/// Arguments of circuit.create.plan and circuit.create.execute (ADR-0071): one circuit block, a potential distribution
/// page or motor feeders, drawn on an existing Circuit page in one transaction and one undo step.
/// </summary>
public sealed class CircuitCreateArgs
{
    /// <summary>Name or path of an open project.</summary>
    public string? Project { get; set; }

    /// <summary>Full name of the target page: an existing Circuit page.</summary>
    public string? Page { get; set; }

    /// <summary><c>potential_distribution</c> or <c>motor_feeder</c>.</summary>
    public string? Kind { get; set; }

    /// <summary>The first column the block takes, 1 to 10; default 1. Column centres are x = 32 + 40 (k - 1).</summary>
    public int? StartColumn { get; set; }

    /// <summary>The distribution strip and its rows; required for <c>potential_distribution</c>.</summary>
    public CircuitDistribution? Distribution { get; set; }

    /// <summary>The motors, left to right, 1 to 10; required for <c>motor_feeder</c>.</summary>
    public List<CircuitMotor>? Motors { get; set; }

    /// <summary>Whether the busbar leaves the page to the right through outgoing interruption points; default true.</summary>
    public bool? BusbarOut { get; set; }

    /// <summary>Whether the busbar carries N at y 272; default false.</summary>
    public bool? WithNeutral { get; set; }

    /// <summary>The plugin values the Host resolved (ADR-0070 precedence); not a model argument.</summary>
    public CircuitStyle? Style { get; set; }

    /// <summary>The fingerprint of the preview the execution must still match.</summary>
    public string? Fingerprint { get; set; }
}

/// <summary>A distribution strip of <see cref="CircuitCreateArgs"/>: one terminal strip, an upper and an optional lower row.</summary>
public sealed class CircuitDistribution
{
    /// <summary>The terminal strip, such as -XD2; default the project's next free strip of the letter codes.</summary>
    public string? Strip { get; set; }

    /// <summary>The strip definition's description, such as 24 V DC distribution.</summary>
    public string? StripText { get; set; }

    /// <summary>The terminal part; default style.distribution_terminal.part.</summary>
    public string? Part { get; set; }

    /// <summary>The upper row: the positive pole or L.</summary>
    public CircuitDistributionRow? Upper { get; set; }

    /// <summary>The lower row: 0 V or N; omitted for a single row.</summary>
    public CircuitDistributionRow? Lower { get; set; }

    /// <summary>Path function text of the block's first column, language code to text.</summary>
    public Dictionary<string, string>? Text { get; set; }
}

/// <summary>One row of a <see cref="CircuitDistribution"/>.</summary>
public sealed class CircuitDistributionRow
{
    /// <summary>The incoming interruption point's name, the same name as the outgoing point that feeds the row.</summary>
    public string? Source { get; set; }

    /// <summary>How many outgoing points the row feeds, 1 to 39.</summary>
    public int? Outputs { get; set; }
}

/// <summary>One motor of <see cref="CircuitCreateArgs"/>: its parts, optional tags and an optional control part.</summary>
public sealed class CircuitMotor
{
    /// <summary>Path function text of the motor's column, language code to text; required.</summary>
    public Dictionary<string, string>? Text { get; set; }

    public string? ProtectionPart { get; set; }

    /// <summary>The overload relay's part; required when style.motor_feeder.protection is breaker_overload.</summary>
    public string? OverloadPart { get; set; }

    public string? ContactorPart { get; set; }

    public string? MotorPart { get; set; }

    public string? CablePart { get; set; }

    /// <summary>The phase terminals' part; default style.power_terminal.part.</summary>
    public string? TerminalPart { get; set; }

    /// <summary>The PE terminal's part; default style.pe_terminal.part.</summary>
    public string? PeTerminalPart { get; set; }

    public string? ProtectionTag { get; set; }

    public string? OverloadTag { get; set; }

    public string? ContactorTag { get; set; }

    public string? MotorTag { get; set; }

    public string? StripTag { get; set; }

    public string? CableTag { get; set; }

    /// <summary>The DQ point, coil and 0 V return in their own column; omitted draws no control part.</summary>
    public CircuitMotorControl? Control { get; set; }
}

/// <summary>The control part of a <see cref="CircuitMotor"/>.</summary>
public sealed class CircuitMotorControl
{
    /// <summary>The PLC connection point, as eplan_device_place plc_connection_point takes it.</summary>
    public string? PlcPoint { get; set; }

    public string? PlcAddress { get; set; }

    /// <summary>The point's comment, such as zh_CN@...;en_US@...;.</summary>
    public string? PlcText { get; set; }

    /// <summary>The incoming 0 V interruption point's name, such as XD2:5a.</summary>
    public string? ZeroVolt { get; set; }
}

/// <summary>The plugin values a circuit block uses (ADR-0070, ADR-0071); the Host fills them from the resolved plugins.</summary>
public sealed class CircuitStyle
{
    public string? LetterCodes { get; set; }

    public bool PagePrefix { get; set; }

    public int SparePerGroup { get; set; }

    public double UpperRowY { get; set; } = 264;

    public double LowerRowY { get; set; } = 84;

    public string FirstSymbol { get; set; } = "X4_B_1";

    public string Symbol { get; set; } = "X4_B_2";

    public string? DistributionPart { get; set; }

    public string? PowerTerminalPart { get; set; }

    public string? PeTerminalPart { get; set; }

    public double? PowerWireCrossSection { get; set; }

    public string Protection { get; set; } = "motor_protection_switch";

    public string FieldLocation { get; set; } = "M";

    public string PlcPointSymbol { get; set; } = "PLC_CBOX_PLUG";

    public int PlcPointVariant { get; set; } = 2;
}

/// <summary>Result of circuit.create.execute: what the block drew, read back after the commit.</summary>
public sealed class CircuitCreateData
{
    public string Project { get; set; } = string.Empty;

    public string Page { get; set; } = string.Empty;

    public string Kind { get; set; } = string.Empty;

    /// <summary>The new device, strip and cable tags.</summary>
    public List<string> Tags { get; set; } = [];

    /// <summary>How many terminals, interruption points, autoconnect breaks and other items were placed.</summary>
    public Dictionary<string, int> Placed { get; set; } = [];

    /// <summary>The outgoing interruption points, in order, for the consumers to pair with.</summary>
    public List<string> Outputs { get; set; } = [];

    public string? Warning { get; set; }
}
