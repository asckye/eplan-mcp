using System.Text.Json;
using EplanMcp.Contracts;
using EplanMcp.Host.Audit;
using EplanMcp.Host.Exports;
using EplanMcp.Host.Tests.Safety;
using EplanMcp.Host.Tools;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;

namespace EplanMcp.Host.Tests.Tools;

/// <summary>eplan_export_plc: the whitelisted PLC bus data export through the existing export flow.</summary>
[Trait("Size", "Medium")]
[Collection(typeof(ToolBuildIsolation))]
public sealed class PlcExportToolTests : IDisposable
{
    private readonly WriteToolHarness _harness = new(new FakeApprovalChannel("eplan_dialog", null));
    private readonly ActionRunCatalog _catalog = new();
    private readonly RecordedProgress _progress = new();
    private bool _changed;
    private ActionRunArgs? _ran;

    public PlcExportToolTests()
    {
        _harness.Bridge.Handlers[OperationNames.ActionRunPlan] = value =>
        {
            var args = (ActionRunArgs)value!;
            WritePlan plan = _harness.Plan([new() { Action = "run", Kind = "action", Name = args.Entry }]);
            plan.Details = new() { ["actionRun"] = JsonSerializer.Serialize(Data(args, after: false), HostJson.Options) };
            return plan;
        };
        _harness.Bridge.Handlers[OperationNames.ActionRun] = value =>
        {
            _ran = (ActionRunArgs)value!;
            string file = _ran.Parameters.Single(p => p.Name == "DESTINATIONFILE").Value;
            File.WriteAllBytes(Path.Combine(_ran.Directory!, file), [1, 2, 3]);
            return Data(_ran, after: true);
        };
    }

    public void Dispose() => _harness.Dispose();

    private PlcExportTools Tool() => new(_harness.Bridge, new ExportFolders(_harness.Locations, TimeProvider.System), _harness.Locations, _catalog,
        new AuditLog(_harness.Locations.Audit, TimeProvider.System), TimeProvider.System, NullLoggerFactory.Instance);

    private Task<CallToolResult> Run(string configuration = "PLC1", string format = "aml", string? fileName = null) =>
        Tool().ExportPlcAsync(_progress, configuration, format, fileName, "Line1", TestContext.Current.CancellationToken);

    private ActionRunData Data(ActionRunArgs args, bool after)
    {
        var state = new Dictionary<string, string> { ["count:functions"] = "2876", ["file:Line1.edb"] = "100\t2026-12-05T00:00:00Z" };
        var last = new Dictionary<string, string>(state);
        if (_changed)
        { last["file:Line1.edb"] = "101\t2026-12-05T00:00:01Z"; }
        return new ActionRunData { Target = _harness.ProjectPath, Parameters = args.Parameters, Before = state, After = after ? last : null };
    }

    [Theory]
    [InlineData("aml", "PlcDcAMLExchangerGeneral", "plc-data.aml")]
    [InlineData("pbf", "PlcDcXMLExchangerUniversal", "plc-data.pbf")]
    public async Task Format_PicksTheVerifiedConverter_AndExportsOneFile(string format, string converter, string file)
    {
        JsonElement data = WriteToolHarness.Structured(await Run(format: format));

        Assert.Equal(converter, _ran!.Parameters.Single(p => p.Name == "CONVERTERID").Value);
        Assert.Equal("PLC1", _ran.Parameters.Single(p => p.Name == "CONFIGURATIONPROJECT").Value);
        Assert.Equal("plcservice/BUSDATAEXPORT", _ran.Entry);
        Assert.Equal(file, data.GetProperty("file").GetProperty("path").GetString());
        Assert.Equal(3, data.GetProperty("file").GetProperty("bytes").GetInt64());
        Assert.False(data.GetProperty("projectChanged").GetBoolean());
        Assert.StartsWith(Path.Combine(_harness.Locations.Exports, "Line1") + Path.DirectorySeparatorChar, data.GetProperty("directory").GetString(), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(_harness.Bridge.Writes);
        Assert.Single(Directory.GetFiles(_harness.Locations.Audit, "*.jsonl"));
    }

    [Fact]
    public async Task FileName_GetsTheFormatsExtension()
    {
        JsonElement data = WriteToolHarness.Structured(await Run(fileName: "Line1-plc"));

        Assert.Equal("Line1-plc.aml", data.GetProperty("file").GetProperty("path").GetString());
    }

    [Fact]
    public async Task ChangedFingerprint_IsReported_AndDisablesTheExport()
    {
        _changed = true;

        JsonElement data = WriteToolHarness.Structured(await Run());

        Assert.True(data.GetProperty("projectChanged").GetBoolean());
        int called = _harness.Bridge.Invocations;
        Assert.Equal(ErrorReason.PolicyDenied, WriteToolHarness.Error(await Run()).GetProperty("reason").GetString());
        Assert.Equal(called, _harness.Bridge.Invocations);
    }

    [Theory]
    [InlineData("", "aml", null, "'configuration'")]
    [InlineData("PLC1", "csv", null, "'format'")]
    [InlineData("PLC1", "aml", "..\\x", "'file_name'")]
    public async Task BadArguments_CallNothing(string configuration, string format, string? fileName, string message)
    {
        JsonElement error = WriteToolHarness.Error(await Run(configuration, format, fileName));

        Assert.Equal(ErrorReason.InvalidArgument, error.GetProperty("reason").GetString());
        Assert.Contains(message, error.GetRawText(), StringComparison.Ordinal);
        Assert.Empty(_harness.Bridge.Calls);
    }

    [Fact]
    public async Task OtherEplanMajorVersion_ExecutesNothing()
    {
        _harness.Bridge.Status.Handshake!.Eplan.Version = "2025.0.3";

        Assert.Equal(ErrorReason.PolicyDenied, WriteToolHarness.Error(await Run()).GetProperty("reason").GetString());
        Assert.Empty(_harness.Bridge.Calls);
    }
}
