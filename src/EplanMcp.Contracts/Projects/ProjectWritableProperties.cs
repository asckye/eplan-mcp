using System.Globalization;

namespace EplanMcp.Contracts;

/// <summary>How eplan_project_update takes and stores the value of a project property (EPLAN XML: <c>ProjectPropertyList</c> types).</summary>
public enum ProjectPropertyKind
{
    /// <summary><c>System.String</c>.</summary>
    Text,

    /// <summary><c>MultiLangString</c>; also takes <c>zh_CN@text;en_US@text;</c>.</summary>
    MultiLanguage,

    /// <summary><c>System.Int64</c> holding a code the dialog shows as text (<see cref="ProjectWritableProperties.Coded"/>).</summary>
    Code,

    /// <summary><c>System.Double</c>; taken with a point or a comma, stored as an invariant number.</summary>
    Number,

    /// <summary><c>System.DateTime</c>; taken and read back as <c>YYYY-MM-DD</c>.</summary>
    Date,
}

/// <summary>
/// The project properties eplan_project_update may set by number (ADR-0052; the 2026-12-05 survey of all 705 Project
/// properties, api-notes A175). No tool or configuration can add entries.
/// </summary>
public static class ProjectWritableProperties
{
    /// <summary>Each property a call may set by number, with how its value is taken.</summary>
    public static readonly IReadOnlyDictionary<int, ProjectPropertyKind> Kinds = Build();

    /// <summary>
    /// The <see cref="ProjectPropertyKind.Code"/> properties, with the text EPLAN's project properties dialog shows for a
    /// code where it was seen (A175). EPLAN's own property definition decides which codes are valid; these labels only translate.
    /// </summary>
    public static readonly IReadOnlyDictionary<int, IReadOnlyDictionary<int, string>> Coded = new Dictionary<int, IReadOnlyDictionary<int, string>>
    {
        [10310] = new Dictionary<int, string> { [5] = "230 V" },
        [10311] = new Dictionary<int, string> { [1] = "50 Hz" },
    };

    /// <summary>The date format of <see cref="ProjectPropertyKind.Date"/> values.</summary>
    public const string DateFormat = "yyyy-MM-dd";

    private static Dictionary<int, ProjectPropertyKind> Build()
    {
        var kinds = new Dictionary<int, ProjectPropertyKind>();
        void Add(ProjectPropertyKind kind, params int[] ids)
        {
            foreach (int id in ids)
            { kinds.Add(id, kind); }
        }
        void Range(ProjectPropertyKind kind, int first, int last)
        {
            for (int id = first; id <= last; id++)
            { kinds.Add(id, kind); }
        }

        // Title block and technical data (10011-10042).
        Add(ProjectPropertyKind.MultiLanguage, 10011, 10014, 10030, 10031, 10032, 10033, 10034, 10035, 10036, 10037, 10038);
        Add(ProjectPropertyKind.Text, 10013, 10015, 10016, 10017, 10020, 10025, 10039, 10040, 10041, 10042);
        Add(ProjectPropertyKind.Date, 10026, 10028);

        // Customer (10100-10117), end customer (10130-10147) and creator (10230-10247); the last of each is multi-language.
        Range(ProjectPropertyKind.Text, 10100, 10116);
        Add(ProjectPropertyKind.MultiLanguage, 10117);
        Range(ProjectPropertyKind.Text, 10130, 10146);
        Add(ProjectPropertyKind.MultiLanguage, 10147);
        Range(ProjectPropertyKind.Text, 10230, 10246);
        Add(ProjectPropertyKind.MultiLanguage, 10247);

        // Approval, thermal design and the AutomationML structure above the project.
        Add(ProjectPropertyKind.Text, 10160, 10162);
        Add(ProjectPropertyKind.Date, 10161, 10163);
        Add(ProjectPropertyKind.Code, 10310, 10311);
        Add(ProjectPropertyKind.Number, 10312);
        Range(ProjectPropertyKind.Text, 10950, 10954);
        return kinds;
    }

    /// <summary>Whether a numbered property holds one text per language.</summary>
    public static bool Multilingual(int id) => Kinds.TryGetValue(id, out ProjectPropertyKind kind) && kind == ProjectPropertyKind.MultiLanguage;

    /// <summary>
    /// The value as it is stored for a property of <paramref name="kind"/>: a code for a known label, an invariant number,
    /// the date as given; null when it is not a value of that kind. Empty stays empty (it clears the property).
    /// </summary>
    public static string? Stored(int id, ProjectPropertyKind kind, string value)
    {
        if (value.Length == 0 || kind is ProjectPropertyKind.Text or ProjectPropertyKind.MultiLanguage)
        { return value; }
        string text = value.Trim();
        switch (kind)
        {
            case ProjectPropertyKind.Code:
                return Code(id, text)?.ToString(CultureInfo.InvariantCulture);
            case ProjectPropertyKind.Number:
                return double.TryParse(text.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double number)
                    ? number.ToString("R", CultureInfo.InvariantCulture) : null;
            default:
                return DateTime.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _) ? text : null;
        }
    }

    /// <summary>What a value of <paramref name="kind"/> must look like, for error messages.</summary>
    public static string Expected(int id, ProjectPropertyKind kind) => kind switch
    {
        ProjectPropertyKind.Code => "an integer code or a known label"
            + (Coded.TryGetValue(id, out IReadOnlyDictionary<int, string>? labels) ? " (" + string.Join(", ", labels.Select(l => l.Key.ToString(CultureInfo.InvariantCulture) + " = " + l.Value)) + ")" : string.Empty),
        ProjectPropertyKind.Number => "a decimal number such as 0.75",
        ProjectPropertyKind.Date => "a date as YYYY-MM-DD",
        _ => "text",
    };

    /// <summary>The known label of a stored code, such as <c>230 V</c> for 10310 = 5; null when the property is not coded or the code has no known label.</summary>
    public static string? Label(int? id, string value) =>
        id is { } number && Coded.TryGetValue(number, out IReadOnlyDictionary<int, string>? labels)
            && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int code)
            && labels.TryGetValue(code, out string? label) ? label : null;

    private static int? Code(int id, string text)
    {
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int code))
        { return code; }
        if (!Coded.TryGetValue(id, out IReadOnlyDictionary<int, string>? labels))
        { return null; }
        string plain = text.Replace(" ", string.Empty);
        foreach (KeyValuePair<int, string> known in labels)
        {
            if (string.Equals(known.Value.Replace(" ", string.Empty), plain, StringComparison.OrdinalIgnoreCase))
            { return known.Key; }
        }
        return null;
    }
}
