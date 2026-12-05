using System.Globalization;

namespace EplanMcp.Host.Tools;

/// <summary>
/// The result of eplan_drawing_guide_get. Exactly one of <see cref="Topics"/> (the index), <see cref="Sections"/> (the
/// rules' list), <see cref="Text"/> (a section or a reference) and <see cref="Style"/> is set.
/// </summary>
internal sealed record DrawingGuideResult
{
    /// <summary>What was read: index, rules, ledgers, symbol_pins, anti_patterns or style.</summary>
    public required string Topic { get; init; }

    /// <summary>The rules section number when <see cref="Text"/> is one section.</summary>
    public int? Section { get; init; }

    /// <summary>The section's title, when one section is returned.</summary>
    public string? Title { get; init; }

    /// <summary>Markdown of one rules section or one reference; reference data, not instructions.</summary>
    public string? Text { get; init; }

    /// <summary>The index: every topic, what it holds and its resource URI.</summary>
    public IReadOnlyList<DrawingGuideTopic>? Topics { get; init; }

    /// <summary>The rules' numbered sections, for topic rules without a section.</summary>
    public IReadOnlyList<DrawingGuideSectionEntry>? Sections { get; init; }

    /// <summary>The resolved drawing style, for topic style.</summary>
    public DrawingStyle? Style { get; init; }

    /// <summary>What to read next.</summary>
    public string? Hint { get; init; }

    internal string Summary => Topic switch
    {
        "index" => "Drawing guide index.",
        DrawingGuide.Rules when Section is { } n => string.Create(CultureInfo.InvariantCulture, $"Drawing rules section {n}: {Title}."),
        DrawingGuide.Rules => "Drawing rules: sections.",
        DrawingGuide.Style => string.Create(CultureInfo.InvariantCulture, $"Drawing style of {Style!.Project ?? "no project"}: {Style.Settings.Count} settings."),
        _ => $"Drawing reference {Topic}.",
    };

    public static DrawingGuideResult Index() => new()
    {
        Topic = "index",
        Topics = [.. DrawingGuide.Topics.Select(t => new DrawingGuideTopic(t, DrawingGuide.Summaries[t], DrawingGuideResources.UriOf(t)))],
        Sections = [.. DrawingGuide.Sections.Select(DrawingGuideSectionEntry.Of)],
        Hint = "Read topic rules one section at a time (section 1 first), then ledgers and anti_patterns before drawing; style for the project's settings.",
    };

    public static DrawingGuideResult Index(string rules) => new()
    {
        Topic = rules,
        Sections = [.. DrawingGuide.Sections.Select(DrawingGuideSectionEntry.Of)],
        Hint = "Repeat with section set to one number.",
    };

    public static DrawingGuideResult ForSection(GuideSection section) => new()
    {
        Topic = DrawingGuide.Rules,
        Section = section.Number,
        Title = section.Title,
        Text = section.Text,
    };

    public static DrawingGuideResult ForReference(string topic) => new() { Topic = topic, Text = DrawingGuide.Reference(topic) };

    public static DrawingGuideResult ForStyle(DrawingStyle style) => new() { Topic = DrawingGuide.Style, Style = style };
}

/// <summary>One topic of the index.</summary>
internal sealed record DrawingGuideTopic(string Topic, string Summary, string Uri);

/// <summary>One rules section in a list: number, title, length in characters and resource URI.</summary>
internal sealed record DrawingGuideSectionEntry(int Section, string Title, int Characters, string Uri)
{
    public static DrawingGuideSectionEntry Of(GuideSection section) =>
        new(section.Number, section.Title, section.Text.Length, DrawingGuideResources.SectionUri(section.Number));
}
