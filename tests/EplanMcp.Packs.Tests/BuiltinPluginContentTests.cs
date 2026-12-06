using System.Text.Json;
using EplanMcp.Packs.Knowledge;
using EplanMcp.Packs.Scanning;

namespace EplanMcp.Packs.Tests;

[Trait("Size", "Medium")]
public sealed class BuiltinPluginContentTests
{
    private static string Source => Path.Combine(Repository.Root, "packaging", "plugin-libraries", "builtin");
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GeneratedArchive_PassesVerifierAndContainsOnlyReviewedDefaults()
    {
        using var temporary = new TempFolder();
        string output = Path.Combine(temporary.Root, "library");
        await PluginLibraryBuilder.BuildAsync(Source, output, Cancel);
        PluginLibraryIndex index = PluginLibraryReader.Read(await File.ReadAllBytesAsync(Path.Combine(output, "library.json"), Cancel));
        PluginLibraryEntry entry = Assert.Single(index.Plugins, plugin => plugin.Id == "iec-base");
        Assert.Equal("builtin", index.Name);
        Assert.Equal(("iec-base", "1.2.0"), (entry.Id, entry.Version));
        Assert.Equal(PackKind.Standard, entry.Kind);
        Assert.Equal(["IEC 60617", "IEC 81346-2"], entry.Standards);
        string extracted = Path.Combine(temporary.Root, "extracted");
        PackCheckResult check = await PackArchive.ExtractAsync(Path.Combine(output, entry.File), extracted, PackLimits.Default, Cancel);
        Assert.True(check.Ok, string.Join("; ", check.Problems));
        Assert.Equal(entry.Digest, PackDigest.Compute(await File.ReadAllBytesAsync(Path.Combine(extracted, "pack.json"), Cancel)));
        PackManifest manifest = Assert.IsType<PackManifest>(check.Manifest);
        Assert.Equal(["defaults.strip_definition.symbol", "defaults.strip_definition.variant"], manifest.Provides);
        Assert.Empty(manifest.Rules);

        JsonElement schema = await SpecAsync(extracted, "config_schema", "defaults");
        // ADR-0070 and ADR-0071: sixteen style.* keys open to the personal layer; defaults are the official EES practice,
        // part keys have none.
        Assert.Equal(19, schema.GetProperty("items").EnumerateObject().Count());
        Assert.Equal("PLC_CBOX_PLUG", schema.GetProperty("items").GetProperty("style.plc_point.symbol").GetProperty("default").GetString());
        Assert.False(schema.GetProperty("items").GetProperty("style.distribution_terminal.part").TryGetProperty("default", out _));
        Assert.Equal(264, schema.GetProperty("items").GetProperty("style.distribution.upper_row_y").GetProperty("default").GetInt32());
        Assert.Contains("personal", schema.GetProperty("items").GetProperty("style.device_tag.page_prefix").GetProperty("allowedLayers").EnumerateArray().Select(layer => layer.GetString()));
        Assert.Equal("text", schema.GetProperty("items").GetProperty("defaults.interruption.symbol").GetProperty("type").GetString());
        JsonElement settings = (await SpecAsync(extracted, "config_layer", "defaults")).GetProperty("settings");
        Assert.Equal(3, settings.EnumerateObject().Count());
        Assert.Equal("TDEF", settings.GetProperty("defaults.strip_definition.symbol").GetProperty("default").GetString());
        Assert.Equal(0, settings.GetProperty("defaults.strip_definition.variant").GetProperty("default").GetInt32());
        Assert.Equal("BP", settings.GetProperty("defaults.interruption.symbol").GetProperty("default").GetString());

        JsonElement facts = await SpecAsync(extracted, "fact_set", "symbols");
        Assert.Equal("api-notes A83", facts.GetProperty("evidence").GetString());
        Assert.Equal(["BP", "BPIN", "BPOUT", "BPF", "TDEF", "PLCC", "PLCCP", "PLCCPOV", "PLCCPP"],
            facts.GetProperty("symbols").EnumerateArray().Select(symbol => symbol.GetProperty("name").GetString()));
    }

    // The signed GB, NFPA and Mexican wire-colour packs, built in since 2026-12-04 (owner): each passes the verifier
    // and carries only its own rules, with the sign-off of 2026-11-10 and the builtin provenance.
    [Theory]
    [InlineData("gb-t-5226-1", "GB/T 5226.1-2019", "ac-control-red,dc-control-blue,green-yellow-only-protective,neutral-light-blue,pe-green-yellow,power-black")]
    [InlineData("nfpa-79", "NFPA 79:2024", "ac-control-red,dc-control-blue,dc-zero-white-blue,egc-green,green-only-grounding,grounded-white-grey,power-black,white-grey-only-grounded")]
    [InlineData("nom-001-sede", "NOM-001-SEDE-2012", "egc-green,green-only-grounding,grounded-white-grey,white-grey-only-grounded")]
    public async Task SignedNationalWireColourPacks_BuildWithTheirRulesAndSignoff(string id, string standard, string rules)
    {
        using var temporary = new TempFolder();
        string output = Path.Combine(temporary.Root, "library");
        await PluginLibraryBuilder.BuildAsync(Source, output, Cancel);
        PluginLibraryEntry entry = Assert.Single(PluginLibraryReader.Read(await File.ReadAllBytesAsync(Path.Combine(output, "library.json"), Cancel)).Plugins, plugin => plugin.Id == id);
        Assert.Equal((PackKind.Standard, "1.0.0"), (entry.Kind, entry.Version));
        Assert.Equal([standard], entry.Standards);

        string extracted = Path.Combine(temporary.Root, "extracted");
        PackCheckResult check = await PackArchive.ExtractAsync(Path.Combine(output, entry.File), extracted, PackLimits.Default, Cancel);
        Assert.True(check.Ok, string.Join("; ", check.Problems));
        PackManifest manifest = Assert.IsType<PackManifest>(check.Manifest);
        Assert.Equal(["rules"], manifest.Provides);
        Assert.Equal(("signed", "2026-11-10"), (manifest.Signoff?.Status, manifest.Signoff?.SignedAt));
        Assert.Equal("EplanMcp builtin library builder", manifest.Provenance.CreatedBy);
        Assert.Equal(rules.Split(','), manifest.Rules.Select(rule => Path.GetFileNameWithoutExtension(rule.Path)).Order(StringComparer.Ordinal));
        Assert.All(manifest.Rules, rule => Assert.StartsWith("knowledge/rule/", rule.Path, StringComparison.Ordinal));
    }

    [Fact]
    public async Task RebuildingSameSource_ProducesIdenticalDigestAndArchive()
    {
        using var temporary = new TempFolder();
        string output = Path.Combine(temporary.Root, "library");
        await PluginLibraryBuilder.BuildAsync(Source, output, Cancel);
        byte[] firstIndex = await File.ReadAllBytesAsync(Path.Combine(output, "library.json"), Cancel);
        PluginLibraryEntry entry = Assert.Single(PluginLibraryReader.Read(firstIndex).Plugins, plugin => plugin.Id == "iec-base");
        byte[] firstArchive = await File.ReadAllBytesAsync(Path.Combine(output, entry.File), Cancel);
        await PluginLibraryBuilder.BuildAsync(Source, output, Cancel);
        Assert.Equal(firstIndex, await File.ReadAllBytesAsync(Path.Combine(output, "library.json"), Cancel));
        Assert.Equal(firstArchive, await File.ReadAllBytesAsync(Path.Combine(output, entry.File), Cancel));
    }

    private static async Task<JsonElement> SpecAsync(string root, string kind, string name)
    {
        byte[] bytes = await File.ReadAllBytesAsync(Path.Combine(root, "knowledge", kind, name + ".json"), Cancel);
        return JsonSerializer.SerializeToElement(KnowledgeDocument.Read(bytes).Spec, PackJson.Options);
    }
}
