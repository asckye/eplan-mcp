using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Nodes;
using EplanMcp.Contracts;
using EplanMcp.Host.Audit;
using EplanMcp.Host.Bridge;
using EplanMcp.Host.Exports;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace EplanMcp.Host.Tools;

/// <summary>
/// eplan_export_plc (docs/tools/eplan_export_plc.md): the PLC bus data export of EPLAN (plcservice/BUSDATAEXPORT,
/// verified in S26 and whitelisted for eplan_action_run) as its own export tool, so it needs neither the actionRun switch
/// nor the generic argument object. Export tier (ADR-0012): one file into a new folder the Host creates; OVERWRITE stays
/// 0 and the entry's fingerprint check and audit are the same as eplan_action_run's.
/// </summary>
[McpServerToolType]
internal sealed partial class PlcExportTools(IBridgeClient bridge, ExportFolders folders, HostDataLocations locations, ActionRunCatalog catalog, AuditLog audit, TimeProvider clock, ILoggerFactory logs)
{
    public const string Tool = "eplan_export_plc";
    public const string Entry = "plcservice/BUSDATAEXPORT";
    private const string DefaultName = "plc-data";

    [McpServerTool(
        Name = Tool,
        Title = "Export PLC data as AutomationML or PBF",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(PlcExportResult))]
    [Description(
        "Exports the PLC configuration of an EPLAN project as AutomationML (.aml, for TIA Portal and other tools) or PBF " +
        "(.pbf) into a new folder the server creates, and returns the file. No approval; never overwrites. A changed " +
        "project fingerprint is reported. Example: {\"configuration\": \"PLC1\", \"format\": \"aml\"}.")]
    public async Task<CallToolResult> ExportPlcAsync(
        IProgress<ProgressNotificationValue> progress,
        [Description("PLC configuration project name, as EPLAN's PLC navigator shows it; a wrong name lists the valid ones.")] string configuration,
        [AllowedValues("aml", "pbf")][Description("aml (default) or pbf.")] string format = "aml",
        [Description("File name only; the extension is added.")] string? file_name = null,
        [Description(ToolArguments.ProjectDescription)] string? project = null,
        CancellationToken cancellationToken = default)
    {
        var violations = new List<string>();
        if (string.IsNullOrWhiteSpace(configuration))
        { violations.Add("'configuration' is required: the PLC configuration project's name."); }
        if (format is not ("aml" or "pbf"))
        { violations.Add("'format' must be aml or pbf."); }
        string? fileName = ToolArguments.Optional(file_name);
        if (ExportFileName.Problem(fileName) is { } problem)
        { violations.Add("'file_name' " + problem); }
        if (violations.Count > 0)
        { return ToolResults.InvalidArguments(violations); }

        string extension = "." + format;
        var arguments = new JsonObject
        {
            ["CONFIGURATIONPROJECT"] = configuration,
            ["CONVERTERID"] = format == "pbf" ? "PlcDcXMLExchangerUniversal" : "PlcDcAMLExchangerGeneral",
            ["DESTINATIONFILE"] = ExportFileName.WithExtension(fileName, DefaultName, extension),
        };
        long started = clock.GetTimestamp();
        string failure = ErrorReason.Internal;
        bool audited = false;
        ExportOutcome? exported = null;
        try
        {
            (JsonObject rule, ActionRunArgs args) = catalog.Check(Entry, project, JsonSerializer.SerializeToElement(arguments));
            HandshakeResult? status = (await bridge.GetStatusAsync(cancellationToken).ConfigureAwait(false)).Handshake
                ?? throw new BridgeCallException(BridgeErrors.NotConnected());
            if (!Version.TryParse(status.Eplan.Version, out Version? version) || version.Major != 2026)
            { throw ActionRunCatalog.Denied("This EPLAN major version has not been verified."); }

            var adapter = new ActionExportBridge(bridge, args, locations);
            var runner = new ExportRunner(adapter, folders, clock, logs.CreateLogger<ExportRunner>());
            var job = new ExportJob(OperationNames.ActionRunPlan, OperationNames.ActionRun, new ExportArgs(), "Exporting PLC data")
            {
                SingleFile = extension,
                Limit = TimeSpan.FromSeconds(rule["seconds"]!.GetValue<int>()),
            };
            exported = await runner.RunAsync(job, progress, cancellationToken).ConfigureAwait(false);
            ActionRunData data = adapter.Data!;
            bool changed = data.After is not null && !data.Before.OrderBy(p => p.Key, StringComparer.Ordinal).SequenceEqual(data.After.OrderBy(p => p.Key, StringComparer.Ordinal));
            if (changed)
            {
                catalog.Disabled.TryAdd(Entry, 0);
                LogDisabled(logs.CreateLogger<PlcExportTools>());
            }
            JsonNode? file = adapter.Files.FirstOrDefault();
            var result = new PlcExportResult
            {
                Project = ResultShaper.CleanText(adapter.Plan!.Project) ?? string.Empty,
                Configuration = ResultShaper.CleanText(configuration) ?? string.Empty,
                Format = format,
                Directory = exported.Directory,
                File = file is null ? null : new PlcExportResult.FileEntry
                {
                    Path = file["path"]!.GetValue<string>(),
                    Bytes = file["bytes"]!.GetValue<long>(),
                    Sha256 = file["sha256"]!.GetValue<string>(),
                },
                ProjectChanged = changed,
                EplanMessages = [.. data.EplanMessages.Take(20).Select(m => ResultShaper.CleanText(m) ?? string.Empty)],
                Hint = changed
                    ? "EPLAN changed the project's data files while exporting; the export stays disabled until the Host restarts. Tell the engineer."
                    : "Import the file in TIA Portal (AML) or another engineering tool; the project was not changed.",
            };
            audited = true;
            await audit.AppendAsync(new JsonObject { ["type"] = "action_run", ["tool"] = Tool, ["entry"] = Entry, ["elapsedMs"] = clock.GetElapsedTime(started).TotalMilliseconds, ["result"] = JsonSerializer.SerializeToNode(result, HostJson.Options) }, CancellationToken.None).ConfigureAwait(false);
            return ToolResults.Success("Exported PLC data as " + format.ToUpperInvariant() + "; see 'directory'.", result);
        }
        catch (AuditUnavailableException)
        {
            if (exported is not null)
            { new ExportFolder(locations.Exports, exported.Directory).TryDelete(); }
            return ToolResults.Error(new BridgeError { Reason = ErrorReason.AuditUnavailable, Message = "The export audit could not be written; ask the engineer to check the audit directory." });
        }
        catch (BridgeCallException ex)
        {
            failure = ex.Error.Reason;
            return ToolResults.Error(ex.Error);
        }
        catch (OperationCanceledException) { failure = ErrorReason.Cancelled; throw; }
        finally
        {
            if (!audited)
            {
                try
                {
                    await audit.AppendAsync(new JsonObject { ["type"] = "action_run", ["tool"] = Tool, ["entry"] = Entry, ["elapsedMs"] = clock.GetElapsedTime(started).TotalMilliseconds, ["reason"] = failure }, CancellationToken.None).ConfigureAwait(false);
                }
                catch (AuditUnavailableException) { LogAuditFailure(logs.CreateLogger<PlcExportTools>()); }
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The PLC export changed the project's fingerprint and is disabled until this Host restarts; reverify it before reuse")]
    private static partial void LogDisabled(ILogger logger);
    [LoggerMessage(Level = LogLevel.Error, Message = "The PLC export failure/cancellation audit could not be written; inspect the audit directory")]
    private static partial void LogAuditFailure(ILogger logger);
}
