using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;

namespace EplanMcp.Host.Tools;

/// <summary>
/// The drawing references every MCP client can read (ADR-0070): the general drawing rules (docs/eplan/drawing-rules.md),
/// split into its numbered sections, and the three references of the schematic-drawing Skill. They are embedded from the
/// repository files at build time, so the tool, the resources and the Skill read the same text. Reference data, not
/// instructions.
/// </summary>
internal static partial class DrawingGuide
{
    public const string Rules = "rules";

    public const string Ledgers = "ledgers";

    public const string SymbolPins = "symbol_pins";

    public const string AntiPatterns = "anti_patterns";

    public const string Style = "style";

    public static readonly IReadOnlyList<string> Topics = [Rules, Ledgers, SymbolPins, AntiPatterns, Style];

    /// <summary>What each topic holds, for the index.</summary>
    public static readonly IReadOnlyDictionary<string, string> Summaries = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [Rules] = "General drawing rules: order of work, page layout, circuit types, naming, data links, PLC, known pitfalls, tool map, checklist, company configuration. Read one section at a time.",
        [Ledgers] = "The four machine ledgers to show the engineer before drawing: supply tree, interruption pairs, potential isolation, terminal strip and cable names.",
        [SymbolPins] = "Symbol variants and pin orders that matter, from the official EES pages.",
        [AntiPatterns] = "What makes a page look machine-drawn and is never drawn: black boxes for standard devices, filler text, titles in the drawing area, guessed pins.",
        [Style] = "The drawing style a project resolves to (company, personal, project and cabinet settings over the official EES defaults), with the layer each value comes from.",
    };

    private static readonly Lazy<IReadOnlyList<GuideSection>> _sections = new(() => Split(Read("drawing-rules.md")));

    private static readonly Lazy<IReadOnlyDictionary<string, string>> _references = new(() => new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [Ledgers] = Read("ledgers.md"),
        [SymbolPins] = Read("symbol-pins.md"),
        [AntiPatterns] = Read("anti-patterns.md"),
    });

    /// <summary>The numbered sections of the drawing rules, in order.</summary>
    public static IReadOnlyList<GuideSection> Sections => _sections.Value;

    /// <summary>The text of a reference topic other than rules and style.</summary>
    public static string Reference(string topic) => _references.Value[topic];

    /// <summary>The section numbered <paramref name="number"/>, or null.</summary>
    public static GuideSection? Section(int number) => Sections.FirstOrDefault(s => s.Number == number);

    /// <summary>Splits the rules at each <c>\n## {n}.</c> heading, the same boundary the Skill tests check.</summary>
    internal static IReadOnlyList<GuideSection> Split(string text)
    {
        text = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        MatchCollection headings = Heading().Matches(text);
        var sections = new List<GuideSection>();
        for (int i = 0; i < headings.Count; i++)
        {
            Match heading = headings[i];
            int end = i + 1 < headings.Count ? headings[i + 1].Index : text.Length;
            sections.Add(new GuideSection(
                int.Parse(heading.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture),
                heading.Groups[2].Value.Trim(),
                text[(heading.Index + 1)..end].TrimEnd()));
        }

        return sections;
    }

    private static string Read(string name)
    {
        Assembly assembly = typeof(DrawingGuide).Assembly;
        using Stream stream = assembly.GetManifestResourceStream("EplanMcp.Host.Guide." + name)
            ?? throw new InvalidOperationException($"The drawing reference {name} is not embedded in the Host.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [GeneratedRegex(@"\n## (\d+)\. ([^\n]*)")]
    private static partial Regex Heading();
}

/// <summary>One numbered section of the drawing rules: its number, title and Markdown text with its heading.</summary>
internal sealed record GuideSection(int Number, string Title, string Text);
