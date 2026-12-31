using System.Text.Json;
using System.Text.Json.Nodes;
using EplanMcp.Bridge.Core.Operations;
using EplanMcp.Contracts;
using EplanMcp.Host.Tests.Safety;
using EplanMcp.Host.Tools;
using EplanMcp.Tests;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Host.Tests.Tools;

[Trait("Size", "Medium")]
[Collection(typeof(ToolBuildIsolation))]
public sealed class PageReviewContractTests
{
    private sealed class LayoutReader : PageReviewOperation.IReader
    {
        public (PageScene Scene, JObject Actual) Read(string project, string page, JObject request)
        {
            var scene = new PageScene { Page = new() { Page = page, GridSize = 4, PageSize = [80, 80] }, Project = new() { Name = project } };
            scene.Layout.MinimumTextHeightMm = 1;
            scene.ConfigLayoutMembers.Add("minimumTextHeightMm");
            return (scene, JObject.Parse("""{"devices":[],"connections":[],"interruptions":[],"messages":[],"texts":[],"cables":[]}"""));
        }
    }

    private static Tool RegisteredTool()
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.ClearProviders());
        services.AddEplanMcp();
        using ServiceProvider provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<McpServerOptions>>().Value.ToolCollection!.Single(t => t.ProtocolTool.Name == PageReviewTools.Tool).ProtocolTool;
    }

    [Fact]
    public async Task RegisteredReadTool_UsesFakeBridgeAndPublishedSchema()
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.ClearProviders());
        services.AddEplanMcp();
        await using ServiceProvider provider = services.BuildServiceProvider();
        Tool tool = provider.GetRequiredService<IOptions<McpServerOptions>>().Value.ToolCollection!.Single(t => t.ProtocolTool.Name == PageReviewTools.Tool).ProtocolTool;
        Assert.Equal((true, false, true, false), (tool.Annotations!.ReadOnlyHint, tool.Annotations.DestructiveHint, tool.Annotations.IdempotentHint, tool.Annotations.OpenWorldHint));
        Assert.Equal(["project", "page"], tool.InputSchema.GetProperty("required").EnumerateArray().Select(v => v.GetString()));
        Assert.False(tool.InputSchema.GetProperty("additionalProperties").GetBoolean());
        JsonElement properties = tool.InputSchema.GetProperty("properties");
        Assert.Equal(PageReviewTools.Checks, properties.GetProperty("checks").GetProperty("items").GetProperty("enum").EnumerateArray().Select(v => v.GetString()));
        Assert.Equal(0.5, properties.GetProperty("tolerance_mm").GetProperty("default").GetDouble());
        Assert.Equal(50, properties.GetProperty("limit").GetProperty("default").GetInt32());
        Assert.False(properties.GetProperty("expected").GetProperty("additionalProperties").GetBoolean());
        Assert.Contains(PageReviewTools.Tool, ToolProfiles.Core);
        Assert.InRange(ToolProfiles.Core.Count, 1, ToolProfiles.CoreLimit);
        Assert.NotNull(tool.OutputSchema);
        var bridge = new FakeBridgeClient();
        bridge.Handlers[OperationNames.PageReview] = _ => JsonNode.Parse("""{"project":"Resolved","page":"=F+A1/1","layout":{"parallelSpacingMm":null,"minimumTextHeightMm":0.5,"marginMm":10,"contentWidthPercent":25,"centroidOffsetPercent":30,"textClearanceMm":0.1,"titleTextHeightMm":5,"frameAreaPercent":40,"sources":{"parallelSpacingMm":"default","minimumTextHeightMm":"default","marginMm":"default","contentWidthPercent":"default","centroidOffsetPercent":"default","textClearanceMm":"default","titleTextHeightMm":"default","frameAreaPercent":"default"}},"issues":[],"actual":{"devices":[],"connections":[],"cables":[],"interruptions":[],"texts":[],"messages":[]}}""")!.AsObject();
        CallToolResult result = await PageReviewTools.ReviewAsync(bridge, new ManualTime(DateTimeOffset.UnixEpoch), "Line1", "=F+A1/1", cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(result.IsError == true);
        Assert.Equal("Resolved", result.StructuredContent!.Value.GetProperty("project").GetString());
        Assert.True(PropertyGetContractTests.Accepts(tool.OutputSchema.Value, result.StructuredContent.Value, tool.OutputSchema.Value));
        foreach (JsonElement required in tool.OutputSchema.Value.GetProperty("required").EnumerateArray())
        { Assert.True(result.StructuredContent.Value.TryGetProperty(required.GetString()!, out _)); }
        string[] expectedMembers =
        [
            "parallelSpacingMm",
            "minimumTextHeightMm",
            "marginMm",
            "contentWidthPercent",
            "centroidOffsetPercent",
            "textClearanceMm",
            "titleTextHeightMm",
            "frameAreaPercent",
        ];
        JsonElement layout = tool.OutputSchema.Value.GetProperty("properties").GetProperty("layout");
        Assert.False(layout.GetProperty("additionalProperties").GetBoolean());
        Assert.Equal([.. expectedMembers, "sources"], layout.GetProperty("required").EnumerateArray().Select(v => v.GetString()));
        JsonElement sources = layout.GetProperty("properties").GetProperty("sources");
        Assert.False(sources.GetProperty("additionalProperties").GetBoolean());
        Assert.Equal(expectedMembers, sources.GetProperty("required").EnumerateArray().Select(v => v.GetString()));
    }
    [Theory]
    [InlineData(ErrorReason.PageNotFound)]
    [InlineData(ErrorReason.ProjectNotOpen)]
    [InlineData(ErrorReason.EplanBusy)]
    [InlineData(ErrorReason.Timeout)]
    public async Task FakeBridgeFailures_PreserveReasonAndReadOnlyOutcome(string reason)
    {
        var bridge = new FakeBridgeClient { Failure = new() { Reason = reason, Message = "Use eplan_page_list and retry." } };
        CallToolResult result = await PageReviewTools.ReviewAsync(bridge, new ManualTime(DateTimeOffset.UnixEpoch), "Line1", "=F+A1/1", cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(result.IsError);
        using JsonDocument body = JsonDocument.Parse(((TextContentBlock)result.Content[0]).Text);
        JsonElement error = body.RootElement.GetProperty("error");
        Assert.Equal(reason, error.GetProperty("reason").GetString());
        Assert.Equal(JsonValueKind.Null, error.GetProperty("execution").ValueKind);
    }

    [Fact]
    public async Task BridgeLayoutOutput_MatchesPublishedOutputSchemaForDefaultConfigAndPluginSources()
    {
        Tool tool = RegisteredTool();
        JsonElement outputSchema = tool.OutputSchema!.Value;
        JsonElement layoutSchema = outputSchema.GetProperty("properties").GetProperty("layout");

        using var fixture = new PageReviewRulePackFixture();
        var operation = new PageReviewOperation(new LayoutReader());
        fixture.Bridge.Handlers[OperationNames.PageReview] = request =>
        {
            var result = (JObject)operation.Execute((object)JObject.Parse(JsonSerializer.Serialize(request)))!;
            return JsonNode.Parse(result.ToString())!.AsObject();
        };

        // Default + config sources, with parallelSpacingMm = null.
        JsonElement defaultResult = WriteToolHarness.Structured(await fixture.ReviewAsync(checks: ["overlaps"]));
        JsonElement defaultLayout = defaultResult.GetProperty("layout");
        Assert.Equal(JsonValueKind.Null, defaultLayout.GetProperty("parallelSpacingMm").ValueKind);
        Assert.Equal("default", defaultLayout.GetProperty("sources").GetProperty("parallelSpacingMm").GetString());
        Assert.Equal("config", defaultLayout.GetProperty("sources").GetProperty("minimumTextHeightMm").GetString());
        Assert.Equal("default", defaultLayout.GetProperty("sources").GetProperty("titleTextHeightMm").GetString());
        Assert.Equal("default", defaultLayout.GetProperty("sources").GetProperty("frameAreaPercent").GetString());
        Assert.True(PropertyGetContractTests.Accepts(outputSchema, defaultResult, outputSchema),
            $"Default/config output did not match OutputSchema: {defaultLayout.GetRawText()}");

        // Plugin sources overriding all layout thresholds (including non-null parallelSpacingMm and aesthetics/decoration keys).
        await PageReviewLayoutPluginFixture.InstallAsync(fixture.Locations, new()
        {
            ["review.layout.parallel_spacing_mm"] = 6,
            ["review.layout.minimum_text_height_mm"] = 1.8,
            ["review.layout.margin_mm"] = 8,
            ["review.layout.content_width_percent"] = 30,
            ["review.layout.centroid_offset_percent"] = 25,
            ["review.layout.text_clearance_mm"] = 0.5,
            ["review.layout.title_text_height_mm"] = 7,
            ["review.layout.frame_area_percent"] = 50,
        }, PageReviewRulePackFixture.Cancel);
        JsonElement pluginResult = WriteToolHarness.Structured(await fixture.ReviewAsync(checks: ["overlaps"]));
        JsonElement pluginLayout = pluginResult.GetProperty("layout");
        Assert.Equal(6.0, pluginLayout.GetProperty("parallelSpacingMm").GetDouble());
        string expectedPluginSource = "plugin:" + PageReviewLayoutPluginFixture.Id;
        foreach (PageReviewLayout.LayoutField field in PageReviewLayout.Fields)
        {
            Assert.Equal(expectedPluginSource, pluginLayout.GetProperty("sources").GetProperty(field.Member).GetString());
        }
        Assert.True(PropertyGetContractTests.Accepts(outputSchema, pluginResult, outputSchema),
            $"Plugin output did not match OutputSchema: {pluginLayout.GetRawText()}");

        // Closed schema still rejects unknown properties on layout and layout.sources.
        JsonObject extraLayout = JsonNode.Parse(defaultResult.GetProperty("layout").GetRawText())!.AsObject();
        extraLayout["unexpectedKey"] = 1;
        Assert.False(PropertyGetContractTests.Accepts(layoutSchema, JsonSerializer.SerializeToElement(extraLayout), outputSchema));

        JsonObject extraSource = JsonNode.Parse(defaultResult.GetProperty("layout").GetRawText())!.AsObject();
        extraSource["sources"]!["unexpectedKey"] = "default";
        Assert.False(PropertyGetContractTests.Accepts(layoutSchema, JsonSerializer.SerializeToElement(extraSource), outputSchema));
    }
}
