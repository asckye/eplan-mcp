using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using EplanMcp.Contracts;
using EplanMcp.Host.Bridge;
using EplanMcp.Host.Packs;
using EplanMcp.Host.Safety;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace EplanMcp.Host.Tools;

/// <summary>
/// eplan_circuit_create (ADR-0071): one circuit block in one call and one undo step, laid out by the Bridge's planner from
/// the arguments and the plugin values (explicit &gt; cabinet/project &gt; cabinet type &gt; personal &gt; company &gt;
/// official EES). After the commit the page is reviewed once; the review only reports, it never takes the block back.
/// </summary>
[McpServerToolType]
internal sealed class CircuitTools
{
    public const string Tool = "eplan_circuit_create";

    internal static readonly TimeSpan Limit = TimeSpan.FromSeconds(300);

    private static readonly JsonSerializerOptions _snake = new(HostJson.Options) { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    [McpServerTool(
        Name = Tool,
        Title = "Draw a circuit block",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(CircuitCreateResult))]
    [Description(
        "Draws a potential distribution block (QUATTRO rows, named outgoing points, autoconnect breaks, one generation) on " +
        "a Circuit page in one undo step; parts are required, defaults come from plugins. motor_feeder is planned, not yet " +
        "drawable. Omit/true previews; false draws. Fields and an example: eplan_tool_usage.")]
    public static async Task<CallToolResult> CircuitCreateAsync(
        WritePipeline pipeline,
        IBridgeClient bridge,
        DrawingStyleReader styles,
        [Description("Open project")] string project,
        [Description("Circuit page")] string page,
        [Description("Block kind")][AllowedValues("potential_distribution", "motor_feeder")] string kind,
        [Description("Strip, part, upper/lower rows")] JsonElement? distribution = null,
        [Description("Motors, left to right")] JsonElement[]? motors = null,
        [Description("First column 1-10")][Range(1, 10)] int start_column = 1,
        [Description("Busbar leaves to the right")] bool busbar_out = true,
        [Description("Busbar carries N")] bool with_neutral = false,
        [Description(WriteToolDefaults.Description)] bool dry_run = WriteToolDefaults.Preview,
        IProgress<ProgressNotificationValue>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var violations = new List<string>();
        CircuitDistribution? parsedDistribution = Parse<CircuitDistribution>(distribution, "distribution", violations);
        List<CircuitMotor>? parsedMotors = motors is null ? null : [.. motors.Select((m, i) => Parse<CircuitMotor>(m, $"motors[{i}]", violations)!)];
        if (violations.Count > 0)
        { return ToolResults.InvalidArguments(violations); }

        (PluginResolution? resolution, _, BridgeError? error) = await styles.ResolveAsync(project, cancellationToken).ConfigureAwait(false);
        if (error is not null)
        { return ToolResults.Error(error); }

        CircuitStyle style = Style(resolution!);
        var args = new CircuitCreateArgs
        {
            Project = project,
            Page = page,
            Kind = kind,
            StartColumn = start_column,
            Distribution = parsedDistribution,
            Motors = parsedMotors,
            BusbarOut = busbar_out,
            WithNeutral = with_neutral,
            Style = style,
        };
        var request = new WriteRequest<CircuitCreateArgs, CircuitCreateArgs>(Tool, ToolTier.Write, OperationNames.CircuitCreatePlan, OperationNames.CircuitCreateExecute, args,
            plan => new CircuitCreateArgs
            {
                Project = plan.ProjectPath,
                Page = args.Page,
                Kind = args.Kind,
                StartColumn = args.StartColumn,
                Distribution = args.Distribution,
                Motors = args.Motors,
                BusbarOut = args.BusbarOut,
                WithNeutral = args.WithNeutral,
                Style = args.Style,
                Fingerprint = plan.Fingerprint,
            },
            dry_run, Limit, "Drawing the circuit block");
        WriteOutcome<CircuitCreateData> outcome;
        try
        {
            outcome = await pipeline.RunAsync<CircuitCreateArgs, CircuitCreateArgs, CircuitCreateData>(request, progress, cancellationToken).ConfigureAwait(false);
        }
        catch (BridgeCallException ex)
        {
            return ToolResults.Error(ex.Error);
        }

        var result = new CircuitCreateResult
        {
            Project = outcome.Plan.Project,
            Execution = outcome.Execution,
            DryRun = dry_run,
            Fingerprint = outcome.Plan.Fingerprint,
            Changes = [.. ResultShaper.CleanChanges(outcome.Plan.Changes)],
            Tags = outcome.Data?.Tags ?? [],
            Placed = outcome.Data?.Placed ?? [],
            Outputs = outcome.Data?.Outputs ?? [],
            Warning = outcome.Data?.Warning,
            Undo = dry_run ? null : "One Ctrl+Z in EPLAN takes the whole block back.",
            AuditId = outcome.AuditId,
            Recovered = outcome.Recovered,
            Hint = dry_run
                ? WriteToolDefaults.ExecutionHint
                : "Feed each consumer from its outgoing point with an incoming interruption point of the same name (eplan_connection_create).",
        };
        if (!dry_run && outcome.Data is not null)
        { result.Review = await ReviewAsync(bridge, outcome.Plan.ProjectPath, outcome.Data.Page, style.LetterCodes, cancellationToken).ConfigureAwait(false); }

        string summary = dry_run
            ? string.Create(CultureInfo.InvariantCulture, $"Dry run: would draw the {kind} block on {page} ({result.Changes.Count} changes). Nothing was changed.")
            : string.Create(CultureInfo.InvariantCulture, $"Drew the {kind} block on {page}: {string.Join(", ", result.Placed.Select(p => p.Value + " " + p.Key))}.");
        return ToolResults.Success(summary, result);
    }

    /// <summary>The plugin values the block uses; keys without a plugin value and without an official default stay null.</summary>
    internal static CircuitStyle Style(PluginResolution resolution)
    {
        string? Text(string key) => DrawingStyleReader.Value(resolution, key) is { ValueKind: JsonValueKind.String } v && v.GetString() is { Length: > 0 } s ? s : null;
        double? Number(string key) => DrawingStyleReader.Value(resolution, key) is { ValueKind: JsonValueKind.Number } v && v.TryGetDouble(out double d) ? d : null;
        var style = new CircuitStyle
        {
            LetterCodes = Text("style.letter_codes"),
            PagePrefix = DrawingStyleReader.Value(resolution, "style.device_tag.page_prefix") is { ValueKind: JsonValueKind.True },
            SparePerGroup = (int)(Number("style.distribution_terminal.spare_per_group") ?? 0),
            DistributionPart = Text("style.distribution_terminal.part"),
            PowerTerminalPart = Text("style.power_terminal.part"),
            PeTerminalPart = Text("style.pe_terminal.part"),
            PowerWireCrossSection = Number("style.power_wire.cross_section_mm2"),
        };
        style.UpperRowY = Number("style.distribution.upper_row_y") ?? style.UpperRowY;
        style.LowerRowY = Number("style.distribution.lower_row_y") ?? style.LowerRowY;
        style.FirstSymbol = Text("style.distribution_terminal.first_symbol") ?? style.FirstSymbol;
        style.Symbol = Text("style.distribution_terminal.symbol") ?? style.Symbol;
        style.Protection = Text("style.motor_feeder.protection") ?? style.Protection;
        style.FieldLocation = Text("style.field_location") ?? style.FieldLocation;
        style.PlcPointSymbol = Text("style.plc_point.symbol") ?? style.PlcPointSymbol;
        style.PlcPointVariant = (int)(Number("style.plc_point.variant") ?? style.PlcPointVariant);
        return style;
    }

    /// <summary>Owner 2026-12-05: one review of the drawn page, summarised; it reports only and never takes the block back.</summary>
    private static async Task<CircuitReviewSummary> ReviewAsync(IBridgeClient bridge, string project, string page, string? letterCodes, CancellationToken cancellationToken)
    {
        try
        {
            JsonObject data = await bridge.InvokeAsync<object, JsonObject>(OperationNames.PageReview,
                new { project, page, checks = (string[]?)null, expected = (JsonElement?)null, tolerance_mm = 0.5, letter_codes = letterCodes },
                TimeSpan.FromSeconds(20), null, cancellationToken).ConfigureAwait(false);
            JsonArray issues = data["issues"] as JsonArray ?? [];
            return new CircuitReviewSummary
            {
                Counts = issues.GroupBy(i => i?["severity"]?.GetValue<string>() ?? "").ToDictionary(g => g.Key, g => g.Count()),
                Issues = [.. issues.Take(5).Select(i => $"{i?["severity"]}: {i?["code"]}: {ResultShaper.CleanText(i?["message"]?.GetValue<string>() ?? "")}")],
            };
        }
        catch (BridgeCallException ex)
        {
            return new CircuitReviewSummary { Note = "The block is drawn; the review could not run: " + ex.Error.Message + " Call eplan_page_review." };
        }
    }

    private static T? Parse<T>(JsonElement? value, string name, List<string> violations)
        where T : class
    {
        if (value is null || value.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        { return null; }

        try
        { return value.Value.Deserialize<T>(_snake) ?? throw new JsonException("null"); }
        catch (JsonException)
        {
            violations.Add($"'{name}' must be an object with the fields eplan_tool_usage lists for eplan_circuit_create.");
            return null;
        }
    }
}

/// <summary>Output of <c>eplan_circuit_create</c>.</summary>
internal sealed class CircuitCreateResult
{
    [Description("The project.")]
    public string Project { get; set; } = string.Empty;

    [Description("not_started, committed or unknown (ADR-0010).")]
    public string Execution { get; set; } = string.Empty;

    [Description("True when this call only previewed the block.")]
    public bool DryRun { get; set; }

    [Description("The preview's fingerprint.")]
    public string Fingerprint { get; set; } = string.Empty;

    [Description("Terminals, interruption points, breaks and texts the block draws.")]
    public List<PlannedChange> Changes { get; set; } = [];

    [Description("New strip and device tags.")]
    public List<string> Tags { get; set; } = [];

    [Description("How many objects of each kind were drawn.")]
    public Dictionary<string, int> Placed { get; set; } = [];

    [Description("The outgoing interruption points, in order.")]
    public List<string> Outputs { get; set; } = [];

    [Description("One review of the drawn page: counts per severity and the first issues; it never undoes the block.")]
    public CircuitReviewSummary? Review { get; set; }

    [Description("Findings that did not stop the block.")]
    public string? Warning { get; set; }

    [Description("How to take the block back.")]
    public string? Undo { get; set; }

    [Description("The audit record's request ID.")]
    public string? AuditId { get; set; }

    [Description("True when the result was recovered after a lost reply.")]
    public bool Recovered { get; set; }

    [Description("What to do next.")]
    public string? Hint { get; set; }
}

/// <summary>The review summary of <see cref="CircuitCreateResult"/>.</summary>
internal sealed class CircuitReviewSummary
{
    [Description("Issues per severity.")]
    public Dictionary<string, int> Counts { get; set; } = [];

    [Description("The first five issues.")]
    public List<string> Issues { get; set; } = [];

    [Description("Why the review did not run, if it did not.")]
    public string? Note { get; set; }
}
