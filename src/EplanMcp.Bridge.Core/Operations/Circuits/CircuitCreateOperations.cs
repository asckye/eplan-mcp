using System.Globalization;
using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary><see cref="OperationNames.CircuitCreatePlan"/>: the checks of <see cref="CircuitCreateRequest"/> and what the block would draw.</summary>
public sealed class CircuitCreatePlanOperation(IProjectCatalog catalog, IPageReader pages, IDeviceRenamer names, IPartsDatabase parts, IDevicePlacer placer, IConnectionCreator creator)
    : Operation<CircuitCreateArgs, WritePlan>
{
    public override string Name => OperationNames.CircuitCreatePlan;

    protected override WritePlan Execute(CircuitCreateArgs args)
    {
        CircuitCreateRequest request = CircuitCreateRequest.Check(args, catalog, pages, names, parts, placer, creator);
        return new WritePlan
        {
            Project = request.Project.Name,
            ProjectPath = request.Project.Path,
            Fingerprint = request.Fingerprint(),
            Changes = request.Changes(),
        };
    }
}

/// <summary>
/// <see cref="OperationNames.CircuitCreateExecute"/> (ADR-0071): in one transaction whose undo step stays open after the
/// commit (the strip scope, A13), every terminal of the block, its interruption points, corner, autoconnect breaks and
/// path text are placed; after the commit the placements are read back, the page is generated once (A52/D5: generation
/// only sees committed placement) and the rows are checked: no autoconnect line may cross a break between them
/// (A122, A125). Any mismatch takes the whole block back.
/// </summary>
public sealed class CircuitCreateExecuteOperation(
    IProjectCatalog catalog, IPageReader pages, IDeviceRenamer names, IPartsDatabase parts, IDevicePlacer placer, IConnectionCreator creator,
    IConnectionGenerator generator, IPlacementTextWriter texts)
    : Operation<CircuitCreateArgs, CircuitCreateData>, IWriteOperation
{
    /// <summary>The tool whose undo step this is: EPLAN lists it as "AI: eplan_circuit_create".</summary>
    public const string Tool = "eplan_circuit_create";

    public override string Name => OperationNames.CircuitCreateExecute;

    protected override CircuitCreateData Execute(CircuitCreateArgs args)
    {
        CircuitCreateRequest request;
        IDeviceStripTransactions strips;
        try
        {
            if (string.IsNullOrEmpty(args.Fingerprint))
            { throw WriteArguments.Invalid(["/fingerprint: supply the one circuit.create.plan returned."]); }

            request = CircuitCreateRequest.Check(args, catalog, pages, names, parts, placer, creator);
            if (!string.Equals(request.Fingerprint(), args.Fingerprint, StringComparison.Ordinal))
            {
                throw new BridgeErrorException(ErrorReason.PlanStale,
                    "The page, the project's tags or the plugin values changed after the plan was made, so nothing was drawn. Call eplan_circuit_create again for a new plan.",
                    retryable: false, new Dictionary<string, string> { ["project"] = request.Project.Name });
            }

            strips = placer as IDeviceStripTransactions
                ?? throw new BridgeErrorException(ErrorReason.CapabilityMissing, "This Bridge cannot create terminal strips in a write transaction.");
        }
        catch (BridgeErrorException ex)
        { throw WriteArguments.NotStarted(ex); }

        string path = request.Project.Path, page = request.Page;
        var placed = new List<PlacedDevice>();
        Committed<CircuitCreateData> result = TransactionRunner.Run(strips.StripTransactions(path), Tool, () =>
        {
            foreach (DevicePlaceArgs terminal in request.Terminals)
            {
                PlacedDevice device = placer.Place(path, page, request.First.Part, request.First.Variant, terminal.X, terminal.Y, request.TagOf(terminal), terminal);
                if (device.OnPage == 0)
                { throw Failed($"EPLAN placed nothing for terminal {request.TagOf(terminal)}."); }

                placed.Add(device);
            }

            foreach (JObject batch in request.Connections)
            { creator.Prepare(path, page, (JArray)batch["symbols"]!)(); }

            if (request.Texts.Count > 0)
            { texts.CreateBatch(path, page, request.Texts); }

            return Data(request);
        }, verifyCommitted: data =>
        {
            foreach (PlacedDevice device in placed)
            { placer.ReadCommitted(path, device); }

            if (creator is IConnectionPlacementReadback readback)
            {
                foreach (JObject batch in request.Connections)
                { readback.VerifyCreatedSymbols(path, page, (JArray)batch["symbols"]!); }
            }

            generator.Generate(path, [page]);
            CheckRows(request.Plan, creator.Read(path, page).Graphical);
        });
        return result.Result;
    }

    /// <summary>
    /// A125: an autoconnect line that crosses the height of the breaks at a terminal's outlet joins the rows (a short
    /// circuit between 24 V and 0 V); the whole block is taken back.
    /// </summary>
    internal static void CheckRows(CircuitPlan plan, IReadOnlyList<double[][]> lines)
    {
        double[][] breaks = [.. plan.Items.Where(i => (string?)i.Item["kind"] == "autoconnect_break").Select(i => i.Item["position"]!.ToObject<double[]>()!)];
        foreach (double[] b in breaks)
        {
            double[][]? crossing = lines.FirstOrDefault(line => line.Zip(line.Skip(1), (p, q) => (p, q))
                .Any(s => Math.Abs(s.p[0] - b[0]) < 0.01 && Math.Abs(s.q[0] - b[0]) < 0.01 && Math.Min(s.p[1], s.q[1]) < b[1] && Math.Max(s.p[1], s.q[1]) > b[1]));
            if (crossing is not null)
            {
                throw Failed(string.Format(CultureInfo.InvariantCulture,
                    "After generation an autoconnect line crosses the break at ({0:0.##}, {1:0.##}), joining the rows; the block was taken back.", b[0], b[1]));
            }
        }
    }

    private static CircuitCreateData Data(CircuitCreateRequest request)
    {
        CircuitPlanItem[] items = [.. request.Plan.Items];
        return new CircuitCreateData
        {
            Project = request.Project.Name,
            Page = request.Page,
            Kind = request.Plan.Kind,
            Tags = [.. request.Plan.Tags],
            Placed = new()
            {
                ["terminals"] = request.Terminals.Count,
                ["interruption_points"] = items.Count(i => (string?)i.Item["kind"] == "interruption_point"),
                ["autoconnect_breaks"] = items.Count(i => (string?)i.Item["kind"] == "autoconnect_break"),
                ["corners"] = items.Count(i => (string?)i.Item["kind"] == "corner"),
                ["path_texts"] = request.Texts.Count,
            },
            Outputs = [.. items.Where(i => i.Role.IndexOf(".output.", StringComparison.Ordinal) >= 0).Select(i => (string)i.Item["name"]!)],
        };
    }

    private static BridgeErrorException Failed(string message) => new(ErrorReason.EplanOperationFailed, message, retryable: false);
}
