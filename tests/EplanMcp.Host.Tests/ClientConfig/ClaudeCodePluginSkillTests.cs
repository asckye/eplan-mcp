using System.Text.Json;
using System.Text.RegularExpressions;

namespace EplanMcp.Host.Tests.ClientConfig;

/// <summary>
/// Every skill shipped with the Claude Code plugin, embedded at build time: names, tools, links and the repository facts it
/// cites must exist. No client settings, installed programs, or EPLAN are touched.
/// </summary>
[Trait("Size", "Small")]
public sealed partial class ClaudeCodePluginSkillTests
{
    private const string SkillPrefix = "PluginSkill.";
    private const string DocPrefix = "CitedDocs.";
    private const string RepoBlob = "https://github.com/asckye/eplan-mcp/blob/main/";

    private static readonly string[] _engineeringSkills = ["bom-readiness", "eplan-api-cookbook", "eplan-tia-sync", "plc-io-engineering", "profile-from-project", "project-review", "schematic-drawing"];

    private static readonly Lazy<Dictionary<string, string>> _skillFiles = new(() => typeof(ClaudeCodePluginSkillTests).Assembly
        .GetManifestResourceNames()
        .Where(n => n.StartsWith(SkillPrefix, StringComparison.Ordinal))
        .ToDictionary(n => n[SkillPrefix.Length..].Replace('\\', '/'), Read, StringComparer.Ordinal));

    public static TheoryData<string> Skills() => [.. SkillNames()];

    /// <summary>The skill's own files and its references: guides copied from docs are checked by the package tests.</summary>
    public static TheoryData<string> AuthoredFiles() => [.. _skillFiles.Value.Keys
        .Where(path => path.EndsWith("/SKILL.md", StringComparison.Ordinal) || path.Contains("/references/", StringComparison.Ordinal))
        .Order(StringComparer.Ordinal)];

    [Fact]
    public void Plugin_ShipsGettingStartedAndTheEngineeringSkills()
    {
        Assert.Equal([.. _engineeringSkills.Append("getting-started").Order(StringComparer.Ordinal)], SkillNames());
    }

    [Theory]
    [MemberData(nameof(Skills))]
    public void Skill_IsBilingual_EnglishInstructionsWithChineseTriggersAndSummary(string skill)
    {
        string text = _skillFiles.Value[skill + "/SKILL.md"];
        Match front = FrontMatter().Match(text);

        Assert.True(front.Success, skill + ": SKILL.md must start with a front matter block.");
        Assert.Equal(skill, front.Groups["name"].Value.Trim());
        string description = front.Groups["description"].Value.Trim();
        Assert.StartsWith("Use when", description, StringComparison.Ordinal);
        Assert.Matches(@" 触发词：.*\p{IsCJKUnifiedIdeographs}", description);
        Assert.Matches(@"\n# [^\n]+\n\n> 中文：\p{IsCJKUnifiedIdeographs}", text);

        // Instructions stay English (language policy for text the model follows); Chinese only in the two lines above.
        string instructions = string.Join('\n', text.Split('\n').Where(line => !line.StartsWith("description:", StringComparison.Ordinal) && !line.StartsWith("> 中文：", StringComparison.Ordinal)));
        Assert.DoesNotMatch(@"[\p{IsCJKUnifiedIdeographs}\p{IsHiragana}\p{IsKatakana}\p{IsHangulSyllables}]", instructions);
    }

    [Theory]
    [MemberData(nameof(AuthoredFiles))]
    public void SkillFile_OnlyNamesToolsFromTheCatalog(string path)
    {
        using JsonDocument catalog = JsonDocument.Parse(ReadResource("ClaudePlugin.tools.json"));
        HashSet<string> known = catalog.RootElement.GetProperty("tools").EnumerateArray()
            .Select(t => t.GetProperty("name").GetString()!).ToHashSet(StringComparer.Ordinal);

        Assert.All(ToolName().Matches(_skillFiles.Value[path]).Select(m => m.Value).Distinct(StringComparer.Ordinal), tool => Assert.Contains(tool, known));
    }

    [Theory]
    [MemberData(nameof(AuthoredFiles))]
    public void SkillFile_LinksResolveToShippedFilesOrCitedDocuments(string path)
    {
        string folder = path[..(path.Length - path.Split('/')[^1].Length)];
        foreach (Match link in Link().Matches(_skillFiles.Value[path]))
        {
            string target = link.Groups["target"].Value;
            if (target.StartsWith(RepoBlob, StringComparison.Ordinal))
            {
                Assert.True(Docs().ContainsKey(target[RepoBlob.Length..]), $"{path}: {target} is not a document the skills may cite.");
            }
            else
            {
                Assert.DoesNotContain("://", target, StringComparison.Ordinal);
                Assert.True(_skillFiles.Value.ContainsKey(Resolve(folder, target)), $"{path}: {target} is not shipped with the plugin.");
            }
        }
    }

    [Theory]
    [MemberData(nameof(AuthoredFiles))]
    public void SkillFile_CitesOnlyRecordedFacts(string path)
    {
        string text = _skillFiles.Value[path];
        string rules = Docs()["docs/eplan/drawing-rules.md"];
        string notes = Docs()["docs/eplan/api-notes.md"];
        string relations = Docs()["docs/eplan/data-relationships.md"];

        Assert.All(Section().Matches(text).Select(m => m.Groups[1].Value).Distinct(), n => Assert.Contains($"\n## {n}. ", rules, StringComparison.Ordinal));
        Assert.All(NoteId().Matches(text).Select(m => m.Value).Distinct(), id => Assert.Contains($"| {id} |", notes, StringComparison.Ordinal));
        Assert.All(RelationId().Matches(text).Select(m => m.Value).Distinct(), id => Assert.Contains($"\n## {id}. ", relations, StringComparison.Ordinal));
    }

    [Fact]
    public void SymbolPins_EveryRowNamesItsSource()
    {
        string[] rows = [.. _skillFiles.Value["schematic-drawing/references/symbol-pins.md"].Split('\n')
            .Where(line => line.StartsWith("| ", StringComparison.Ordinal))
            .Skip(1)];

        Assert.NotEmpty(rows);
        Assert.All(rows, row => Assert.Matches(@"\|\s*(§\d+|A\d+)[^|]*\|\s*$", row.TrimEnd('\r')));
    }

    private static string[] SkillNames() => [.. _skillFiles.Value.Keys
        .Where(path => path.EndsWith("/SKILL.md", StringComparison.Ordinal) && path.Count(c => c == '/') == 1)
        .Select(path => path[..path.IndexOf('/', StringComparison.Ordinal)])
        .Order(StringComparer.Ordinal)];

    private static Dictionary<string, string> Docs() => typeof(ClaudeCodePluginSkillTests).Assembly.GetManifestResourceNames()
        .Where(n => n.StartsWith(DocPrefix, StringComparison.Ordinal))
        .ToDictionary(n => n[DocPrefix.Length..], ReadResource, StringComparer.Ordinal);

    private static string Resolve(string folder, string target)
    {
        var parts = new List<string>(folder.Split('/', StringSplitOptions.RemoveEmptyEntries));
        foreach (string part in target.Split('#')[0].Split('/'))
        {
            if (part == "..")
            {
                parts.RemoveAt(parts.Count - 1);
            }
            else if (part != ".")
            {
                parts.Add(part);
            }
        }

        return string.Join('/', parts);
    }

    private static string Read(string resource) => ReadResource(resource).Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string ReadResource(string name)
    {
        using Stream stream = typeof(ClaudeCodePluginSkillTests).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException("Missing plugin test resource: " + name);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"\A---\n(?=(?:.*\n)*?name:(?<name>[^\n]*)\n)(?=(?:.*\n)*?description:(?<description>[^\n]*)\n)(?:.*\n)*?---\n", RegexOptions.CultureInvariant)]
    private static partial Regex FrontMatter();

    [GeneratedRegex(@"\beplan_[a-z][a-z0-9_]*\b", RegexOptions.CultureInvariant)]
    private static partial Regex ToolName();

    [GeneratedRegex(@"\]\((?<target>[^)\s]+)\)", RegexOptions.CultureInvariant)]
    private static partial Regex Link();

    [GeneratedRegex(@"§(\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex Section();

    [GeneratedRegex(@"(?<![\w-])A\d+(?![\w.-])", RegexOptions.CultureInvariant)]
    private static partial Regex NoteId();

    [GeneratedRegex(@"(?<![\w-])R\d+(?![\w.-])", RegexOptions.CultureInvariant)]
    private static partial Regex RelationId();
}
