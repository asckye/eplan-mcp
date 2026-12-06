using System.Text.Json;
using EplanMcp.Host.Safety;
using EplanMcp.Host.Tools;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace EplanMcp.Host.Tests.Tools;

/// <summary>The tool profiles of the MCP server standard, on the tools exactly as <c>serve</c> registers them.</summary>
[Trait("Size", "Small")]
[Collection(typeof(ToolBuildIsolation))]
public sealed class ToolProfileTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Instructions_ContextFirstOnlyWhenToolIsAvailable(bool includesContext)
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.ClearProviders());
        services.AddSingleton(new ToolProfileChoice(includesContext ? ToolProfile.Full : ToolProfile.Core));
        services.AddEplanMcp();
        using ServiceProvider provider = services.BuildServiceProvider();
        McpServerOptions options = provider.GetRequiredService<IOptions<McpServerOptions>>().Value;
        Assert.Equal(includesContext, options.ServerInstructions!.Contains(ServerInstructions.Plugins, StringComparison.Ordinal));
        Assert.InRange(options.ServerInstructions.Length, 1, 1200);
    }
    [Fact]
    public void Core_HoldsAtMost25ToolsThatAllExist()
    {
        string[] all = [.. Tools(ToolProfile.Full).Select(t => t.Name)];

        Assert.InRange(ToolProfiles.Core.Count, 1, ToolProfiles.CoreLimit);
        Assert.All(ToolProfiles.Core, name => Assert.Contains(name, all));
        Assert.DoesNotContain(ReportCreateTools.Tool, ToolProfiles.Core);
    }

    /// <summary>
    /// Owner 2026-11-17: core serves the main task. A client on core can read the project, find symbols and parts, draw a
    /// page, move and retext what it drew, review the page and look at it. The M4 list could not place a symbol.
    /// </summary>
    [Fact]
    public void Core_CanDrawReviewAndFixAPage()
    {
        string[] needed =
        [
            PageTools.GetTool, SymbolTools.Tool, PartTools.SearchTool, PageWriteTools.CreateTool, DeviceWriteTools.PlaceTool, MacroWriteTools.InsertTool,
            ConnectionCreateTools.Tool, PlacementCreateTools.Tool, ConnectionWriteTools.GenerateTool, PlacementUpdateTools.Tool, PropertySetTools.Tool,
            PageReviewTools.Tool, ImageExportTools.ImageTool,
        ];
        Assert.All(needed, name => Assert.Contains(name, ToolProfiles.Core));
    }

    [Fact]
    public void Core_HasNoDestructiveTool()
    {
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == PageOpenTools.Tool);
        Assert.DoesNotContain(Tools(ToolProfile.Core), t => t.Name == PageOpenTools.Tool);
        Assert.All(Tools(ToolProfile.Core), t => Assert.False(t.Annotations?.DestructiveHint, t.Name));
        Assert.DoesNotContain(Tools(ToolProfile.Core), t => t.Name == ListImportTools.ImportTool);
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == ListImportTools.ImportTool);
        Assert.DoesNotContain(Tools(ToolProfile.Core), t => t.Name == CableGenerateTools.GenerateTool);
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == CableGenerateTools.GenerateTool);
        Assert.DoesNotContain(Tools(ToolProfile.Core), t => t.Name == PlcImportTools.Tool);
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == PlcImportTools.Tool);
    }

    [Fact]
    public void Full_ListsEveryTool_AndCoreOnlyItsOwn()
    {
        Assert.Equal(ReviewedToolContract.Names, Tools(ToolProfile.Full).Select(t => t.Name).Order(StringComparer.Ordinal));
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == PlacementCreateTools.Tool);
        Assert.Contains(Tools(ToolProfile.Core), t => t.Name == PlacementCreateTools.Tool);
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == AssetTools.ReviewTool);
        Assert.DoesNotContain(Tools(ToolProfile.Core), t => t.Name == AssetTools.ReviewTool);
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == SymbolTools.Tool);
        Assert.Contains(Tools(ToolProfile.Core), t => t.Name == SymbolTools.Tool);
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == PdfCommentsImportTools.Tool);
        Assert.DoesNotContain(Tools(ToolProfile.Core), t => t.Name == PdfCommentsImportTools.Tool);
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == PropertySetTools.Tool);
        Assert.Contains(Tools(ToolProfile.Core), t => t.Name == PropertySetTools.Tool);
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == TranslationImportTools.Tool);
        Assert.DoesNotContain(Tools(ToolProfile.Core), t => t.Name == TranslationImportTools.Tool);
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == PageTextReplaceTools.Tool);
        Assert.DoesNotContain(Tools(ToolProfile.Core), t => t.Name == PageTextReplaceTools.Tool);
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == PropertyGetTools.Tool);
        Assert.DoesNotContain(Tools(ToolProfile.Core), t => t.Name == PropertyGetTools.Tool);
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == PropertySchemaTools.Tool);
        Assert.DoesNotContain(Tools(ToolProfile.Core), t => t.Name == PropertySchemaTools.Tool);
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == PlanTools.GetTool);
        Assert.DoesNotContain(Tools(ToolProfile.Core), t => t.Name == PlanTools.GetTool);
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == ProjectCreateTools.CreateTool);
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == ContextTools.GetTool);
        Assert.Contains(Tools(ToolProfile.Full), t => t.Name == WorkflowTools.PlanTool);
        Assert.DoesNotContain(Tools(ToolProfile.Core), t => t.Name == WorkflowTools.PlanTool);
        Assert.DoesNotContain(Tools(ToolProfile.Core), t => t.Name == ContextTools.GetTool);
        Assert.DoesNotContain(Tools(ToolProfile.Core), t => t.Name == ProjectCreateTools.CreateTool);
        Assert.Equal(ToolProfiles.Core.Order(StringComparer.Ordinal), Tools(ToolProfile.Core).Select(t => t.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Core_OffersUsageOnlyForItsOwnTools()
    {
        JsonElement names = Tools(ToolProfile.Core).Single(t => t.Name == UsageTools.UsageTool).InputSchema.GetProperty("properties").GetProperty("tool").GetProperty("enum");

        Assert.Equal(ToolProfiles.Core.Order(StringComparer.Ordinal), names.EnumerateArray().Select(n => n.GetString()!).Order(StringComparer.Ordinal));
        Assert.Equal(JsonValueKind.False, Tools(ToolProfile.Core).Single(t => t.Name == UsageTools.UsageTool).InputSchema.GetProperty("additionalProperties").ValueKind);
    }

    /// <summary>Full: five pack resources and five drawing references; drawing: only the drawing references (ADR-0070).</summary>
    [Theory]
    [InlineData("Full", 10, 5)]
    [InlineData("Drawing", 5, 5)]
    [InlineData("Core", 0, 0)]
    [InlineData("Discovery", 0, 0)]
    public void Resources_PackOnesInFullAndDrawingOnesInFullAndDrawing(string profile, int count, int drawing)
    {
        McpServerOptions options = Options(Enum.Parse<ToolProfile>(profile), out ServiceProvider provider);
        using (provider)
        {
            string[] uris = [.. (options.ResourceCollection ?? []).Select(r => r.ProtocolResourceTemplate.UriTemplate)];
            Assert.Equal(count, uris.Length);
            Assert.Equal(drawing, uris.Count(uri => uri.StartsWith(DrawingGuideResources.Root, StringComparison.Ordinal)));
        }
    }

    /// <summary>
    /// ADR-0070 (owner 2026-12-05): the drawing profile holds 38 to 46 tools (ADR-0071 adds eplan_circuit_create) and runs drawing, reviewing and the standards
    /// evaluations on its own: the listed tools, rule plugins found, installed and enabled, and no destructive tools but
    /// placement delete and PLC readdressing.
    /// </summary>
    [Fact]
    public void Drawing_Holds38To46ToolsForDrawingReviewingAndStandards()
    {
        Tool[] tools = Tools(ToolProfile.Drawing);
        Assert.InRange(tools.Length, 38, ToolProfiles.DrawingLimit);
        Assert.Equal(ToolProfiles.Drawing.Order(StringComparer.Ordinal), tools.Select(t => t.Name).Order(StringComparer.Ordinal));
        Assert.All(ToolProfiles.Core, name => Assert.Contains(name, ToolProfiles.Drawing));
        string[] needed =
        [
            PageReviewTools.Tool, ImageExportTools.ImageTool, MacroTools.GetTool, PlcReaddressTools.Tool, StructureTools.UpdateTool,
            ProjectWriteTools.UpdateTool, DrawingGuideTools.Tool, PackTools.ListTool, PackTools.GetTool, PluginLibraryTools.ListTool,
            PluginInstallTools.Tool, PluginEnableTools.Tool, DeviceTools.ListTool, ConnectionTools.ListTool,
        ];
        Assert.All(needed, name => Assert.Contains(name, ToolProfiles.Drawing));
        Assert.Equal([PlacementDeleteTools.Tool, PlcReaddressTools.Tool], tools.Where(t => t.Annotations?.DestructiveHint == true).Select(t => t.Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(PackStyleTools.Tool, ToolProfiles.Drawing);
    }

    [Fact]
    public void Drawing_OffersThePromptsWhoseToolsItOffers()
    {
        McpServerOptions options = Options(ToolProfile.Drawing, out ServiceProvider provider);
        using (provider)
        {
            Assert.Equal(["plc_io_check", "schematic_drawing"], (options.PromptCollection ?? []).Select(p => p.ProtocolPrompt.Name).Order(StringComparer.Ordinal));
        }
    }

    private static McpServerOptions Options(ToolProfile profile, out ServiceProvider provider)
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.ClearProviders());
        services.AddSingleton(new ToolProfileChoice(profile));
        services.AddSingleton(HostConfig.Defaults(HostDataLocations.FromEnvironment()) with { ActionRun = ActionRunSwitch.On, ApiTry = ActionRunSwitch.On, ActionTry = ActionRunSwitch.On });
        services.AddEplanMcp();
        provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<McpServerOptions>>().Value;
    }

    private static Tool[] Tools(ToolProfile profile)
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.ClearProviders());
        services.AddSingleton(new ToolProfileChoice(profile));
        services.AddSingleton(HostConfig.Defaults(HostDataLocations.FromEnvironment()) with { ActionRun = ActionRunSwitch.On, ApiTry = ActionRunSwitch.On, ActionTry = ActionRunSwitch.On });
        services.AddEplanMcp();
        using ServiceProvider provider = services.BuildServiceProvider();
        return [.. provider.GetRequiredService<IOptions<McpServerOptions>>().Value.ToolCollection!.Select(t => t.ProtocolTool)];
    }
}
