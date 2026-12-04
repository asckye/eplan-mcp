using System.Text.Json;

namespace EplanMcp.Host.Tests.ClientConfig;

/// <summary>
/// The metadata other ecosystems read, embedded at build time (ADR-0068): the MCP Registry draft and the skills.sh
/// discovery path. No network, registry or installed program is touched.
/// </summary>
[Trait("Size", "Small")]
public sealed class DistributionMetadataTests
{
    [Fact]
    public void RegistryDraft_NamesThisServerAtTheProductVersion()
    {
        using JsonDocument server = JsonDocument.Parse(Read("server.json"));
        JsonElement root = server.RootElement;

        Assert.Equal("https://static.modelcontextprotocol.io/schemas/2025-12-11/server.schema.json", root.GetProperty("$schema").GetString());
        Assert.Equal("io.github.asckye/eplan-mcp", root.GetProperty("name").GetString());
        Assert.Equal(HostInfo.Version, root.GetProperty("version").GetString());
        Assert.InRange(root.GetProperty("description").GetString()!.Length, 1, 100);
        Assert.Equal("https://github.com/asckye/eplan-mcp", root.GetProperty("repository").GetProperty("url").GetString());
        Assert.Equal("github", root.GetProperty("repository").GetProperty("source").GetString());

        // A draft: the release ZIP is no registry package type. Adding packages needs packaging/mcp-registry/README.md
        // and release-prep.ps1 (which expects one version field) updated with it.
        Assert.False(root.TryGetProperty("packages", out _));
        Assert.False(root.TryGetProperty("remotes", out _));
    }

    [Fact]
    public void SkillsDiscovery_PointsAtThePluginSkills()
    {
        using JsonDocument skills = JsonDocument.Parse(Read("skills.sh.json"));
        string[] paths = [.. skills.RootElement.GetProperty("paths").EnumerateArray().Select(p => p.GetString()!)];

        Assert.Equal(["./packaging/claude-plugin/eplan-mcp/skills"], paths);
        Assert.Contains(typeof(DistributionMetadataTests).Assembly.GetManifestResourceNames(), name => name.StartsWith("PluginSkill.", StringComparison.Ordinal) && name.EndsWith("SKILL.md", StringComparison.Ordinal));
    }

    private static string Read(string name)
    {
        using Stream stream = typeof(DistributionMetadataTests).Assembly.GetManifestResourceStream("Distribution." + name)
            ?? throw new InvalidOperationException("Missing distribution test resource: " + name);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
