using EplanMcp.Contracts;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>
/// <see cref="OperationNames.DeviceUpdateExecute"/>: checks the arguments and the plan's fingerprint again, then renames
/// the main and every auxiliary function in one transaction and reads back; a tag EPLAN changed, or a function left
/// with the old tag, rolls the rename back (docs/tools/eplan_device_update.md, section 5; api-notes A13).
/// </summary>
public sealed class DeviceUpdateExecuteOperation(IProjectCatalog catalog, IDeviceReader reader, IDeviceRenamer renamer, ITransactionScopeFactory transactions,
    IPartsDatabase? parts = null, IDevicePartAssigner? assigner = null)
    : Operation<DeviceUpdateArgs, DeviceUpdateData>, IWriteOperation
{
    /// <summary>The tool whose undo step this is: EPLAN lists it as "AI: eplan_device_update".</summary>
    public const string Tool = "eplan_device_update";

    public override string Name => OperationNames.DeviceUpdateExecute;

    protected override DeviceUpdateData Execute(DeviceUpdateArgs args)
    {
        DeviceUpdateRequest request;
        try
        {
            if (string.IsNullOrEmpty(args.Fingerprint))
            {
                throw InvalidArgument("'fingerprint' is required: the one device.update.plan returned.");
            }

            request = DeviceUpdateRequest.Check(args, catalog, reader, renamer, parts, assigner);
            if (!string.Equals(request.StateFingerprint(), args.Fingerprint, StringComparison.Ordinal))
            {
                throw new BridgeErrorException(
                    ErrorReason.PlanStale,
                    "The device's functions changed, or the new tag came into use, after the plan was made, so nothing was renamed. Call eplan_device_update again for a new plan.",
                    retryable: false,
                    new Dictionary<string, string> { ["project"] = request.Project.Name });
            }

            request.CheckFree();
        }
        catch (BridgeErrorException ex)
        {
            throw WriteArguments.NotStarted(ex);
        }

        // A93: part transfer and template assignment need fresh transactions inside the same undo step; a further
        // part still needs the SafetyPoint (S063074 otherwise), and the first part already brought the templates.
        bool assignTemplates = request.Part is not null && request.Main!.Parts.Count == 0;
        // A167/test project B 2026-11-25: a part on a cable leaves its wires off the part's cores (check: more functions than the
        // part provides) until the part data is transferred, so the same call transfers it.
        bool cableCores = DeviceUpdateRequest.TransfersCableCores(request);
        ITransactionScopeFactory scope = request.UpdateFromParts || assignTemplates || cableCores ? assigner!.PartTransactions(request.Project.Path) : transactions;
        int assignedFunctions = 0;
        string? assignmentWarning = null;
        Committed<RenameReadBack> committed = TransactionRunner.Run(scope, Tool, () =>
        {
            RenameReadBack back = request.Rename ? renamer.Rename(request.Project.Path, request.Device.Tag, request.NewTag) : new RenameReadBack
            { MainName = request.ResultTag, VisibleName = request.Main?.VisibleName ?? string.Empty, Renamed = request.Device.Functions.Count };
            // A17: a kind that ignores a part of the tag gets a third name at once, and the open transaction can still take
            // it back. The old name alone proves nothing: wrappers can show it until the commit (A85).
            if (request.Rename && back.MainName != request.NewTag && back.MainName != request.Device.Tag
                && !(request.PointsOnly && DeviceUpdateRequest.BelongsTo(back.MainName, request.NewTag)))
            { throw Misnamed(request, back.MainName); }
            if (request.Part is { } part)
            {
                if (request.Position is int position)
                { assigner!.ReplacePart(request.Project.Path, request.Main!.Id, position, part.PartNumber, part.Variant!, request.Count); }
                else
                { assigner!.AddPart(request.Project.Path, request.Main!.Id, part.PartNumber, part.Variant!, request.Count); }
            }
            return back;
        }, verifyCommitted: back =>
        {
            if (request.Rename)
            { VerifyRename(request, back); }
            if (request.UpdateFromParts)
            {
                // A93: the second transaction stays inside the undo step.
                assigner!.TransferPartData(request.Project.Path, request.Main!.Id);
                if (!DeviceUpdateRequest.SameReferences(DeviceUpdateRequest.MainFunction(assigner, request.Project.Path, request.NewTag, includeTerminals: true).Parts,
                    request.Main.Parts))
                { throw InvalidArgument("EPLAN changed the part references while updating from them; the change was rolled back."); }
                return;
            }
            if (request.Part is null)
            { return; }
            // A79/A82: reacquire the target function and its ArticleReferences after commit.
            DevicePartTarget main = DeviceUpdateRequest.MainFunction(assigner!, request.Project.Path, request.NewTag, includeTerminals: !request.Rename);
            if (main.IsMain != request.Main!.IsMain || main.Category != request.Main.Category || !request.Rename && main.Id != request.Main!.Id || main.Name != request.ResultTag || !DeviceUpdateRequest.SameReferences(main.Parts, request.ExpectedReferences()))
            { throw InvalidArgument("The committed function or its part references did not match the plan; the change was rolled back."); }
            if (assignTemplates)
            { (assignedFunctions, assignmentWarning) = assigner!.AssignUnplacedFunctions(request.Project.Path, request.NewTag); }
            if (cableCores)
            { TransferCableCores(request, main.Id); }
        }, verifyRollback: () =>
        {
            if (request.Rename && renamer.ReadDevice(request.Project.Path, request.Device.Tag) is null)
            { throw new InvalidOperationException("The device's original tag was not restored."); }
            if (request.Main is not { } before)
            { return; }
            DevicePartTarget restored = DeviceUpdateRequest.MainFunction(assigner!, request.Project.Path, request.Device.Tag, includeTerminals: !request.Rename);
            if (restored.IsMain != before.IsMain || restored.Category != before.Category || !request.Rename && restored.Id != before.Id || restored.Name != before.Name || !DeviceUpdateRequest.SameReferences(restored.Parts, before.Parts))
            { throw new InvalidOperationException("The original function and part references were not restored."); }
        });
        string warning = LayoutGuard.Summary([committed.Warning, assignmentWarning]);
        return new DeviceUpdateData
        {
            Project = request.Project.Name,
            Tag = committed.Result.MainName,
            PreviousTag = request.PreviousTag,
            VisibleTag = DeviceTags.Shown(committed.Result.VisibleName),
            Functions = committed.Result.Renamed,
            Pages = [.. request.Pages.Take(DeviceUpdateRequest.MaxPages)],
            Part = request.Part?.PartNumber,
            Variant = request.Part?.Variant,
            ReplacedPart = request.OldPart is { } old ? new ReplacedPart { PartNumber = old.PartNumber, Variant = old.Variant, Count = old.Count } : null,
            AssignedFunctions = assignedFunctions,
            Warning = warning.Length == 0 ? null : warning,
        };
    }

    private void TransferCableCores(DeviceUpdateRequest request, string mainId)
    {
        assigner!.TransferPartData(request.Project.Path, mainId);
        if (!DeviceUpdateRequest.SameReferences(DeviceUpdateRequest.MainFunction(assigner, request.Project.Path, request.NewTag, includeTerminals: !request.Rename).Parts,
            request.ExpectedReferences()))
        { throw InvalidArgument("EPLAN changed the cable's part references while transferring the part data; the change was rolled back."); }
    }

    private void VerifyRename(DeviceUpdateRequest request, RenameReadBack back)
    {
        // PDF redraw 2026-11-06: without a higher-level function EPLAN stores +F1-21BG1 as =+F1-21BG1; the empty '=' is the same tag.
        DeviceNames? actual = renamer.ReadDevice(request.Project.Path, request.NewTag)
            ?? (DevicePlaceRequest.WithoutEmptyFunction(back.MainName) == request.NewTag ? renamer.ReadDevice(request.Project.Path, back.MainName) : null);
        if (actual is null)
        {
            throw Misnamed(request, back.MainName);
        }

        string[] expected = [.. request.Device.Functions.Select(f => Signature(f, request.NewTag + (f.Name.Length == 0 ? "" : f.Name.Substring(request.Device.Tag.Length))))
            .Concat(request.MergeTarget?.Functions.Select(f => Signature(f, f.Name)) ?? []).OrderBy(n => n, StringComparer.Ordinal)];
        string[] names = [.. actual.Functions.Select(f => Signature(f, f.Name.Length == 0 ? actual.Tag : f.Name)).OrderBy(n => n, StringComparer.Ordinal)];
        string Signature(DeviceNames.NamedFunction function, string name) => request.MergeTarget is null ? name
            : $"{name}\t{function.IsMain}\t{function.Category}\t{function.Page}";
        if (!expected.SequenceEqual(names, StringComparer.Ordinal)
            || renamer.FunctionNames(request.Project.Path).Any(n => DeviceUpdateRequest.BelongsTo(n, request.Device.Tag)))
        {
            throw ReadBack(
                $"After the rename, the functions did not match the plan or still carried '{request.Device.Tag}', so the change was rolled back. Ask the engineer to check the device in EPLAN.",
                request.NewTag,
                request.Device.Tag);
        }
        back.MainName = actual.Tag;
        back.VisibleName = actual.VisibleName;
        back.Renamed = request.Device.Functions.Count;
    }

    private static BridgeErrorException Misnamed(DeviceUpdateRequest request, string actual) => ReadBack(
        $"EPLAN named the device '{actual}' instead of '{request.NewTag}': devices of this kind do not use every part of the new tag, so nothing was renamed. Use the structure that similar devices have (eplan_device_list).",
        request.NewTag,
        actual);

    private static BridgeErrorException ReadBack(string message, string requested, string actual) =>
        new(ErrorReason.InvalidArgument, message, retryable: false, new Dictionary<string, string> { ["requested"] = requested, ["actual"] = actual });
}
