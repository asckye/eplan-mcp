using System.Globalization;
using System.Text.Json;
using EplanMcp.Host.Packs;
using EplanMcp.Host.Tools;
using ModelContextProtocol.Protocol;

namespace EplanMcp.Host.Tests.Tools;

/// <summary>ADR-0070: eplan_drawing_guide_get and the drawing style, on the references embedded in the Host.</summary>
[Trait("Size", "Small")]
public sealed class DrawingGuideTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public void Rules_SplitIntoTheTenNumberedSections_AsTheSkillTestsCountThem()
    {
        Assert.Equal(Enumerable.Range(1, 10), DrawingGuide.Sections.Select(s => s.Number));
        Assert.All(DrawingGuide.Sections, s => Assert.StartsWith(string.Create(CultureInfo.InvariantCulture, $"## {s.Number}. {s.Title}"), s.Text, StringComparison.Ordinal));
        Assert.All(DrawingGuide.Sections, s => Assert.DoesNotContain("\n## ", s.Text[1..], StringComparison.Ordinal));
        Assert.All([DrawingGuide.Ledgers, DrawingGuide.SymbolPins, DrawingGuide.AntiPatterns], topic => Assert.StartsWith("#", DrawingGuide.Reference(topic), StringComparison.Ordinal));
    }

    [Fact]
    public async Task NoArguments_GiveTheIndexWithoutAnyText()
    {
        JsonElement result = Structured(await DrawingGuideTools.DrawingGuideGetAsync(null!, cancellationToken: Cancel));

        Assert.Equal("index", result.GetProperty("topic").GetString());
        Assert.Equal(DrawingGuide.Topics, result.GetProperty("topics").EnumerateArray().Select(t => t.GetProperty("topic").GetString()));
        Assert.Equal(10, result.GetProperty("sections").GetArrayLength());
        Assert.False(result.TryGetProperty("text", out JsonElement text) && text.ValueKind == JsonValueKind.String);
        Assert.InRange(result.GetRawText().Length, 1, 4000);
    }

    [Fact]
    public async Task RulesSection_GivesOneSectionOnly()
    {
        JsonElement result = Structured(await DrawingGuideTools.DrawingGuideGetAsync(null!, DrawingGuide.Rules, 3, cancellationToken: Cancel));

        Assert.Equal(3, result.GetProperty("section").GetInt32());
        Assert.Equal(DrawingGuide.Section(3)!.Text, result.GetProperty("text").GetString());
    }

    [Fact]
    public async Task WrongCombinations_AreRefusedTogether()
    {
        CallToolResult result = await DrawingGuideTools.DrawingGuideGetAsync(null!, DrawingGuide.Ledgers, 2, "Line1", Cancel);

        Assert.True(result.IsError);
        string text = string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text));
        Assert.Contains("'section' needs topic rules", text, StringComparison.Ordinal);
        Assert.Contains("'project' needs topic style", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Style_WithNothingConfigured_IsTheOfficialEesDefaults()
    {
        DrawingStyle style = DrawingStyleReader.Resolve(null, Resolution("[]"));

        Assert.Equal(DrawingStyleReader.OfficialDefaults.Select(d => d.Key), style.Settings.Select(s => s.Key));
        Assert.All(style.Settings, s => Assert.Equal(DrawingStyleReader.Official, s.Layer));
        Assert.Equal("PLC_CBOX_PLUG", style.Settings.Single(s => s.Key == "style.plc_point.symbol").Value.GetString());
        Assert.Contains("not instructions", style.Note, StringComparison.Ordinal);
        Assert.All(DrawingStyleReader.OfficialDefaults, d => Assert.StartsWith("style.", d.Key, StringComparison.Ordinal));
        Assert.Equal(16, DrawingStyleReader.SchemaItems().Count);
    }

    [Fact]
    public void Style_NamesTheWinningLayerAndWhatItOverrides()
    {
        DrawingStyle style = DrawingStyleReader.Resolve("D:\\Line1.elk", Resolution("""
            [{"key":"style.device_tag.page_prefix","value":true,"trace":[
              {"layer":"base","source":{"resource":"iec-base@1.2.0:config_schema/defaults"},"kind":"default","value":false},
              {"layer":"company","source":{"resource":"acme.style@1.0.0:config_layer/style"},"kind":"default","value":false,"plugin":"acme.style@1.0.0"},
              {"layer":"personal","source":{"resource":"me.style@1.0.0:config_layer/style"},"kind":"default","value":true,"plugin":"me.style@1.0.0"}]}]
            """));

        DrawingStyleSetting prefix = style.Settings.Single(s => s.Key == "style.device_tag.page_prefix");
        Assert.Equal(("personal", "me.style@1.0.0", true), (prefix.Layer, prefix.Source, prefix.Value.GetBoolean()));
        Assert.Equal(["official", "company"], prefix.Overridden.Select(o => o.Layer));
        Assert.All(style.Settings.Where(s => s.Key != prefix.Key), s => Assert.Equal(DrawingStyleReader.Official, s.Layer));
    }

    private static PluginResolution Resolution(string values) =>
        new(JsonSerializer.Deserialize<JsonElement>(values), [], [], JsonSerializer.Deserialize<JsonElement>("[]"));

    private static JsonElement Structured(CallToolResult result)
    {
        Assert.False(result.IsError == true, result.StructuredContent?.GetRawText());
        return result.StructuredContent!.Value;
    }
}
