using System.Globalization;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>
/// Motor feeders (ADR-0071, drawing-rules sections 2 and 3): per motor one main column, busbar (284 to 268) → protection
/// (248; breaker_overload adds the overload relay at 184) → contactor main contacts (212) → terminals (120) → cable
/// (96) → motor (64) in the +M box, path text at y 24. The middle pole of every device sits on the column centre, so
/// the poles line up for autoconnect; PE runs 8 mm right of the third pole. Owner 2026-12-05: the control part (DQ
/// point 240, coil 96, 0 V return) never shares the main column, and the coil's technical text (about 55 mm to its
/// left, drawing-rules section 7) needs a free column, so a motor with control takes three columns.
/// </summary>
internal static class MotorFeederLayout
{
    private const int MaxMotors = 10;
    private static readonly string[] _roles = ["protection", "contactor", "motor"];
    private static readonly (string Name, double Y)[] _bus = [("L1", 284), ("L2", 280), ("L3", 276), ("N", 272), ("PE", 268)];

    private static readonly Dictionary<string, double> _rows = new(StringComparer.Ordinal)
    {
        ["protection"] = 248,
        ["contactor"] = 212,
        ["overload"] = 184,
        ["motor"] = 64,
    };

    public static void Plan(CircuitCreateArgs args, CircuitStyle style, int start, CircuitTags tags, CircuitSymbols symbols, CircuitPlan plan, List<string> violations)
    {
        List<CircuitMotor> motors = args.Motors ?? [];
        if (motors.Count is < 1 or > MaxMotors)
        {
            violations.Add($"/motors: give 1 to {MaxMotors} motors.");
            return;
        }

        bool overload = style.Protection == "breaker_overload";
        bool busOut = args.BusbarOut ?? true;
        if (args.WithNeutral == true && !busOut)
        { violations.Add("/with_neutral: N only passes through the page; it needs busbar_out true."); }

        int columns = motors.Sum(m => m.Control is null ? 1 : 3);
        if (start + columns - 1 > CircuitPlanner.Columns)
        {
            violations.Add(string.Format(CultureInfo.InvariantCulture,
                "/motors: {0} motor(s) need {1} columns from column {2}, but the page has 10; a motor with control takes 3 (main, free for the coil text, control). Split them over pages.",
                motors.Count, columns, start));
        }

        double pitch = Pitch(symbols, overload, violations);
        for (int i = 0; i < motors.Count; i++)
        { Check(motors[i], i, style, overload, tags, violations); }

        if (violations.Count > 0)
        { return; }

        int column = start;
        var units = new List<(double Centre, double Pe)>();
        var cables = new List<string>();
        for (int i = 0; i < motors.Count; i++)
        {
            double cx = CircuitPlanner.Centre(column);
            units.Add((cx, Pe(cx, pitch)));
            cables.Add(Motor(plan, i + 1, motors[i], cx, pitch, style, overload, tags, symbols));
            if (motors[i].Control is { } control)
            { Control(plan, i + 1, motors[i], control, cx + 80, style, symbols); }

            plan.Regions.Add([cx - 20, 16, cx + (motors[i].Control is null ? 20 : 100), 292]);
            column += motors[i].Control is null ? 1 : 3;
        }

        Busbar(plan, units, pitch, busOut, args.WithNeutral == true);
        plan.Add("connection_generate", "generate", []);
        for (int i = 0; i < motors.Count; i++)
        { AfterGeneration(plan, i + 1, motors[i], cables[i], units[i].Centre, units[i].Pe, pitch, style); }
    }

    /// <summary>The PE line's x: 8 mm right of the third pole, on the 4 mm grid.</summary>
    internal static double Pe(double cx, double pitch) => Math.Ceiling((cx + pitch + 8) / 4) * 4;

    /// <summary>
    /// The common pole pitch of the devices: autoconnect only joins poles that line up, so every role must have three
    /// poles at one pitch, and PE must stay inside the column.
    /// </summary>
    private static double Pitch(CircuitSymbols symbols, bool overload, List<string> violations)
    {
        string[] roles = overload ? [.. _roles, "overload"] : _roles;
        var pitches = new List<(string Role, double Pitch)>();
        foreach (string role in roles)
        {
            if (!symbols.Poles.TryGetValue(role, out double[]? poles) || poles.Length != 3 || Math.Abs((poles[1] - poles[0]) - (poles[2] - poles[1])) > 0.01 || poles[1] - poles[0] <= 0)
            {
                violations.Add($"The {role} symbol has no three evenly spaced power poles; a motor feeder needs three-pole symbols.");
                continue;
            }

            pitches.Add((role, poles[1] - poles[0]));
        }

        if (pitches.Count > 1 && pitches.Any(p => Math.Abs(p.Pitch - pitches[0].Pitch) > 0.01))
        {
            violations.Add("The pole pitches differ, so the poles cannot line up: "
                + string.Join(", ", pitches.Select(p => p.Role + " " + p.Pitch.ToString("0.##", CultureInfo.InvariantCulture) + " mm")) + "; choose parts whose symbols share one pitch.");
        }

        double pitch = pitches.Count > 0 ? pitches[0].Pitch : 4;
        if (Pe(0, pitch) > 16)
        { violations.Add($"A pole pitch of {pitch.ToString("0.##", CultureInfo.InvariantCulture)} mm puts PE outside the 40 mm column."); }

        return pitch;
    }

    private static void Check(CircuitMotor m, int i, CircuitStyle style, bool overload, CircuitTags tags, List<string> violations)
    {
        string at = "/motors/" + i.ToString(CultureInfo.InvariantCulture);
        if (!CircuitPlanner.HasText(m.Text))
        { violations.Add($"{at}/text: give the column's path function text, language code to text."); }

        var missing = new List<string>();
        Need(missing, at + "/protection_part", m.ProtectionPart);
        Need(missing, at + "/contactor_part", m.ContactorPart);
        Need(missing, at + "/motor_part", m.MotorPart);
        Need(missing, at + "/cable_part", m.CablePart);
        Need(missing, at + "/terminal_part (or style.power_terminal.part)", m.TerminalPart, style.PowerTerminalPart);
        Need(missing, at + "/pe_terminal_part (or style.pe_terminal.part)", m.PeTerminalPart, style.PeTerminalPart);
        if (overload)
        { Need(missing, at + "/overload_part (style.motor_feeder.protection is breaker_overload)", m.OverloadPart); }

        if (missing.Count > 0)
        { violations.Add("Missing parts: " + string.Join(", ", missing) + ". Find them with eplan_part_search; a block never draws a device without its part."); }

        foreach ((string field, string? tag) in new[] { ("protection_tag", m.ProtectionTag), ("overload_tag", m.OverloadTag), ("contactor_tag", m.ContactorTag), ("motor_tag", m.MotorTag), ("strip_tag", m.StripTag), ("cable_tag", m.CableTag) })
        {
            if (CircuitPlanner.Given(tag) is { } given)
            {
                if (tags.Taken(given))
                { violations.Add($"{at}/{field}: '{given}' is already used."); }

                tags.Use(given);
            }
            else if (!tags.HasDefaults && (field != "overload_tag" || overload))
            { violations.Add($"{at}/{field}: give the tag; the letter-code system has no built-in letters."); }
        }

        if (m.Control is { } c && (string.IsNullOrWhiteSpace(c.PlcPoint) || string.IsNullOrWhiteSpace(c.ZeroVolt)))
        { violations.Add($"{at}/control: give plc_point and zero_volt (the incoming 0 V interruption point, such as XD2:5a)."); }
    }

    private static void Need(List<string> missing, string field, params string?[] values)
    {
        if (CircuitPlanner.Given(values) is null)
        { missing.Add(field); }
    }

    private static string Motor(CircuitPlan plan, int n, CircuitMotor m, double cx, double pitch, CircuitStyle style, bool overload, CircuitTags tags, CircuitSymbols symbols)
    {
        string at = "motor" + n.ToString(CultureInfo.InvariantCulture);
        string field = style.FieldLocation;
        string protection = Tag(plan, m.ProtectionTag, tags, "protection", null);
        string? overloadTag = overload ? Tag(plan, m.OverloadTag, tags, "overload", null) : null;
        string contactor = Tag(plan, m.ContactorTag, tags, "contactor", null);
        string motor = Tag(plan, m.MotorTag, tags, "motor", field);
        string strip = Tag(plan, m.StripTag, tags, "strip", null);
        string cable = Tag(plan, m.CableTag, tags, "cable", field);
        Device(plan, at + ".protection", protection, m.ProtectionPart!, cx, pitch, symbols, "protection");
        Device(plan, at + ".contactor", contactor, m.ContactorPart!, cx, pitch, symbols, "contactor");
        if (overloadTag is not null)
        { Device(plan, at + ".overload", overloadTag, m.OverloadPart!, cx, pitch, symbols, "overload"); }

        string terminalPart = CircuitPlanner.Given(m.TerminalPart, style.PowerTerminalPart)!;
        for (int pole = 0; pole < 3; pole++)
        {
            var terminal = new JObject
            {
                ["part"] = terminalPart,
                ["terminal_strip"] = strip,
                ["terminal_number"] = (pole + 1).ToString(CultureInfo.InvariantCulture),
                ["x"] = cx + ((pole - 1) * pitch),
                ["y"] = 120,
            };
            if (pole == 0)
            { terminal["terminal_strip_position"] = CircuitPlanner.Point(cx - 16, 120); }

            plan.Add("device_place", $"{at}.terminal{pole + 1}", terminal);
        }

        plan.Add("device_place", at + ".terminal_pe", new JObject
        {
            ["part"] = CircuitPlanner.Given(m.PeTerminalPart, style.PeTerminalPart),
            ["terminal_strip"] = strip,
            ["terminal_number"] = "PE",
            ["x"] = Pe(cx, pitch),
            ["y"] = 120,
        });
        plan.Add("device_place", at + ".field_box", new JObject
        {
            ["location_box"] = "+" + field,
            ["x"] = cx - 18,
            ["y"] = 108,
            ["corner_x"] = cx + 18,
            ["corner_y"] = 40,
        });
        Device(plan, at + ".motor", motor, m.MotorPart!, cx, pitch, symbols, "motor");
        plan.Add("placement_create", at + ".path_text", CircuitPlanner.PathText(cx, m.Text!));
        return cable;
    }

    private static string Tag(CircuitPlan plan, string? given, CircuitTags tags, string role, string? location)
    {
        string tag = CircuitPlanner.Given(given) ?? tags.Next(role, location)!;
        plan.Tags.Add(tag);
        return tag;
    }

    /// <summary>A three-pole device whose middle pole lands on the column centre.</summary>
    private static void Device(CircuitPlan plan, string role, string tag, string part, double cx, double pitch, CircuitSymbols symbols, string kind) =>
        plan.Add("device_place", role, new JObject
        {
            ["part"] = part,
            ["tag"] = tag,
            ["x"] = Math.Round(cx - pitch - symbols.Poles[kind][0], 2),
            ["y"] = _rows[kind],
        });

    /// <summary>
    /// The control column, two columns right of the main one: the DQ point (style.plc_point.*) at 240 with its pin on
    /// the centre, the coil at 96 joined to the contactor, and the 0 V return from A2 down to 84, then left to an
    /// incoming point (BP variant 4), all above the contact image at 68 (drawing-rules section 3).
    /// </summary>
    private static void Control(CircuitPlan plan, int n, CircuitMotor m, CircuitMotorControl control, double cc, CircuitStyle style, CircuitSymbols symbols)
    {
        string at = "motor" + n.ToString(CultureInfo.InvariantCulture);
        var point = new JObject
        {
            ["plc_connection_point"] = control.PlcPoint!.Trim(),
            ["symbol"] = style.PlcPointSymbol,
            ["symbol_variant"] = style.PlcPointVariant,
            ["x"] = Math.Round(cc - symbols.PlcPin, 2),
            ["y"] = 240,
        };
        if (CircuitPlanner.Given(control.PlcAddress) is { } address)
        { point["plc_address"] = address; }

        if (CircuitPlanner.Given(control.PlcText) is { } text)
        { point["plc_text"] = text; }

        plan.Add("device_place", at + ".plc_point", point);
        string contactor = plan.Items.First(i => i.Role == at + ".contactor").Item["tag"]!.ToString();
        plan.Add("device_place", at + ".coil", new JObject
        {
            ["tag"] = contactor,
            ["join_device"] = true,
            ["function"] = "coil",
            ["x"] = Math.Round(cc - symbols.CoilPin, 2),
            ["y"] = 96,
        });
        plan.Add("connection_create", at + ".zero_volt.corner", CircuitPlanner.Node("corner", cc, 84, "Up", "Left"));
        plan.Add("connection_create", at + ".zero_volt", CircuitPlanner.Interruption(control.ZeroVolt!.Trim(), cc - 12, 84, "Right", 4));
        plan.Add("placement_create", at + ".control.path_text", CircuitPlanner.PathText(cc, m.Text!));
    }

    /// <summary>
    /// The busbar over the block's main columns: incoming points on the left, a T node (TLRU variant 0, as official EES
    /// draws it) above every pole and PE, and outgoing points on the right, or corners at the last motor when the
    /// busbar ends here. N only passes through.
    /// </summary>
    private static void Busbar(CircuitPlan plan, List<(double Centre, double Pe)> units, double pitch, bool busOut, bool neutral)
    {
        double left = units[0].Centre - pitch - 4, right = units[units.Count - 1].Pe + 4;
        for (int b = 0; b < _bus.Length; b++)
        {
            (string name, double y) = _bus[b];
            if (name == "N" && !neutral)
            { continue; }

            plan.Add("connection_create", $"bus.{name}.in", CircuitPlanner.Interruption(name, left, y, "Right", 4));
            for (int u = 0; name != "N" && u < units.Count; u++)
            {
                double x = name == "PE" ? units[u].Pe : units[u].Centre + ((b - 1) * pitch);
                bool end = u == units.Count - 1 && !busOut;
                JObject node = end ? CircuitPlanner.Node("corner", x, y, "Left", "Down") : CircuitPlanner.Node("t_node", x, y, "Left", "Right", "Down");
                if (!end)
                { node["symbol_variant"] = 0; }

                plan.Add("connection_create", $"bus.{name}.{u + 1}", node);
            }

            if (busOut)
            { plan.Add("connection_create", $"bus.{name}.out", CircuitPlanner.Interruption(name, right, y, "Left", 0)); }
        }
    }

    /// <summary>
    /// What needs the generated wires: the cable definition across the three phases and PE at 96, cores 1 to 3 and GNYE
    /// by x, with its part; and, when a plugin gives style.power_wire.cross_section_mm2, a definition point on each
    /// phase between contactor and terminals.
    /// </summary>
    private static void AfterGeneration(CircuitPlan plan, int n, CircuitMotor m, string cable, double cx, double pe, double pitch, CircuitStyle style)
    {
        string at = "motor" + n.ToString(CultureInfo.InvariantCulture);
        var cores = new JArray();
        for (int pole = 0; pole < 3; pole++)
        { cores.Add(new JObject { ["x"] = cx + ((pole - 1) * pitch), ["label"] = (pole + 1).ToString(CultureInfo.InvariantCulture) }); }

        cores.Add(new JObject { ["x"] = pe, ["label"] = "GNYE", ["colour"] = "GNYE" });
        plan.Add("connection_create", at + ".cable", new JObject
        {
            ["kind"] = "cable_definition",
            ["points"] = new JArray(CircuitPlanner.Point(cx - pitch - 8, 96), CircuitPlanner.Point(pe + 4, 96)),
            ["designation"] = cable,
            ["core_count"] = 4,
            ["part"] = m.CablePart!.Trim(),
            ["cores"] = cores,
        });
        if (style.PowerWireCrossSection is { } section)
        {
            for (int pole = 0; pole < 3; pole++)
            {
                plan.Add("connection_create", $"{at}.definition{pole + 1}", new JObject
                {
                    ["kind"] = "definition_point",
                    ["position"] = CircuitPlanner.Point(cx + ((pole - 1) * pitch), 140),
                    ["cross_section"] = section.ToString("0.##", CultureInfo.InvariantCulture),
                });
            }
        }
    }
}
