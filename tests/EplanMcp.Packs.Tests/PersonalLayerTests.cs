using System.Text.Json;
using System.Text.Json.Nodes;

namespace EplanMcp.Packs.Tests;

/// <summary>
/// ADR-0070: the personal layer sets only defaults of style.* keys, ranks above company and below cabinet type, and global
/// personal layers follow every global company layer whatever the enable order.
/// </summary>
[Trait("Size", "Small")]
public sealed class PersonalLayerTests
{
    private const string AllLayers = """["base","company","personal","cabinet_type","project","cabinet"]""";

    [Fact]
    public void GlobalPersonalStyle_WinsOverCompany_EvenWhenEnabledFirst()
    {
        ConfigMergeResult result = ConfigMerger.Merge([Schema("me.style"), Schema("acme.style")], [], ConfigMergerTests.Binding(), 0,
            [Layer("""{"style.prefix":{"default":true}}""", "personal", "me.style"), Layer("""{"style.prefix":{"default":false}}""", "company", "acme.style")]);

        Assert.True(result.Ok, result.Message);
        JsonElement value = result.Values.EnumerateArray().Single(v => v.GetProperty("key").GetString() == "style.prefix");
        Assert.True(value.GetProperty("value").GetBoolean());
        Assert.Equal("personal", value.GetProperty("trace").EnumerateArray().Last(t => t.GetProperty("kind").GetString() == "default").GetProperty("layer").GetString());
    }

    [Fact]
    public void BoundLayers_FollowCompanyPersonalCabinetType()
    {
        ConfigMergeResult ordered = ConfigMerger.Merge([Schema("acme.style")],
            [Layer("""{"style.prefix":{"default":false}}""", "company"), Layer("""{"style.prefix":{"default":true}}""", "personal"), Layer("""{"style.prefix":{"default":false}}""", "cabinet_type")],
            ConfigMergerTests.Binding(), 0);
        ConfigMergeResult reversed = ConfigMerger.Merge([Schema("acme.style")],
            [Layer("""{"style.prefix":{"default":true}}""", "personal"), Layer("""{"style.prefix":{"default":false}}""", "company")],
            ConfigMergerTests.Binding(), 0);

        Assert.True(ordered.Ok, ordered.Message);
        Assert.False(reversed.Ok);
        Assert.Contains("company, personal then cabinet_type", reversed.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"review.width":{"default":true}}""")]
    [InlineData("""{"defaults.symbol":{"default":true}}""")]
    [InlineData("""{"style.prefix":{"constraint":{"fixed":true}}}""")]
    public void Personal_SetsNoRulesSafetyOrConstraints(string settings)
    {
        PackFormatException error = Assert.Throws<PackFormatException>(() => ConfigValidator.ValidateSettings(Schema("me.style").Spec, Parse(settings), "personal"));

        Assert.Contains("the personal layer sets only defaults of style.* keys", error.Message, StringComparison.Ordinal);
        ConfigValidator.ValidateSettings(Schema("me.style").Spec, Parse(settings), "company");
    }

    [Fact]
    public void APack_MayCarryAPersonalLayer()
    {
        JsonElement schema = Schema("me.style").Spec;
        ConfigValidator.Layer(Parse("""{"layer":"personal","schema":"config_schema/style","settings":{"style.prefix":{"default":true}}}"""), _ => schema);

        Assert.Throws<PackFormatException>(() => ConfigValidator.Layer(Parse("""{"layer":"project","schema":"config_schema/style","settings":{}}"""), _ => schema));
    }

    private static ConfigDocument Schema(string pack)
    {
        JsonNode Item(string type) => new JsonObject { ["type"] = type, ["required"] = false, ["allowedLayers"] = JsonNode.Parse(AllLayers), ["default"] = false };
        var items = new JsonObject { ["style.prefix"] = Item("boolean"), ["review.width"] = Item("boolean"), ["defaults.symbol"] = Item("boolean") };
        return new(pack + "@1.0.0:config_schema/style", Manifests.Hash('a'), JsonSerializer.SerializeToElement(new JsonObject { ["items"] = items }));
    }

    private static ConfigDocument Layer(string settings, string layer, string pack = "acme.style") =>
        new(pack + "@1.0.0:config_layer/" + layer.Replace('_', '-'), Manifests.Hash('b'), Parse($$"""{"layer":"{{layer}}","schema":"config_schema/style","settings":{{settings}}}"""));

    private static JsonElement Parse(string json) => JsonSerializer.Deserialize<JsonElement>(json);
}
