using System.Globalization;
using System.Text.RegularExpressions;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>
/// Default tags of a circuit block (ADR-0071): the letter codes of drawing-rules section 4 for the letter-code system
/// the plugins choose (style.letter_codes), numbered with the project's next free number. Only IEC 81346-2 has built-in
/// letters; other systems need explicit tags. Devices carry the page number when style.device_tag.page_prefix is set;
/// strips and cables never do, and their numbers are unique in the whole project.
/// </summary>
internal sealed class CircuitTags
{
    private static readonly Dictionary<string, string> _iec = new(StringComparer.Ordinal)
    {
        ["protection"] = "FC",
        ["overload"] = "FC",
        ["contactor"] = "QA",
        ["motor"] = "MA",
        ["strip"] = "XD",
        ["cable"] = "WD",
    };

    private static readonly Regex _numbered = new(@"^(?<prefix>.*?)(?<number>\d+)$", RegexOptions.CultureInvariant);

    private readonly HashSet<string> _names;
    private readonly HashSet<string> _full;
    private readonly string _system;
    private readonly string _pagePrefix;

    public CircuitTags(IEnumerable<string> existing, string? system, bool pagePrefix, string page)
    {
        _full = new(existing.Select(Normalize), StringComparer.OrdinalIgnoreCase);
        _names = new(_full.Select(Name), StringComparer.OrdinalIgnoreCase);
        _system = system ?? LetterCodes.Iec;
        _pagePrefix = pagePrefix ? PageNumber(page) : "";
    }

    /// <summary>Whether the letter-code system has built-in letters, so tags may be omitted.</summary>
    public bool HasDefaults => _system == LetterCodes.Iec;

    /// <summary>Whether a given tag is already a device of the project, or of this block.</summary>
    public bool Taken(string tag) => _full.Contains(Normalize(tag)) || _names.Contains(Name(Normalize(tag)));

    /// <summary>Records a given tag, so that a later default skips its number.</summary>
    public void Use(string tag)
    {
        _full.Add(Normalize(tag));
        _names.Add(Name(Normalize(tag)));
    }

    /// <summary>
    /// The next free tag of a role, such as <c>-8QA1</c>, <c>-XD3</c> or <c>+M-MA2</c> (field devices and cables carry
    /// <paramref name="location"/>); null when the letter-code system has no built-in letters.
    /// </summary>
    public string? Next(string role, string? location = null)
    {
        if (!HasDefaults || !_iec.TryGetValue(role, out string? letters))
        { return null; }

        string prefix = (role is "strip" or "cable" ? "" : _pagePrefix) + letters;
        int number = 1 + _names.Select(n => _numbered.Match(n)).Where(m => m.Success && string.Equals(m.Groups["prefix"].Value, prefix, StringComparison.OrdinalIgnoreCase))
            .Select(m => int.Parse(m.Groups["number"].Value, CultureInfo.InvariantCulture)).DefaultIfEmpty(0).Max();
        string tag = (location is { Length: > 0 } ? "+" + location : "") + "-" + prefix + number.ToString(CultureInfo.InvariantCulture);
        Use(tag);
        return tag;
    }

    /// <summary>A strip's name as interruption points carry it (drawing-rules section 4): <c>=GAB+UC1-XD2</c> gives <c>XD2</c>.</summary>
    public static string StripName(string strip) => Name(Normalize(strip));

    private static string Normalize(string tag) => tag.Trim();

    // The device name after the last '-', without a terminal or pin designation: =GAC+UC1-8QA1 and -XD1:3 give 8QA1 and XD1.
    private static string Name(string tag)
    {
        int dash = tag.LastIndexOf('-');
        string name = dash >= 0 ? tag.Substring(dash + 1) : tag;
        int colon = name.IndexOf(':');
        return colon >= 0 ? name.Substring(0, colon) : name;
    }

    private static string PageNumber(string page)
    {
        int slash = page.LastIndexOf('/');
        string number = (slash >= 0 ? page.Substring(slash + 1) : page).Trim();
        int dot = number.IndexOf('.');
        return dot >= 0 ? number.Substring(0, dot) : number;
    }
}
