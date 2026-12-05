using System.Globalization;
using EplanMcp.Contracts;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>The checked arguments of eplan_project_update and the stored values they would change (ADR-0052).</summary>
internal sealed class ProjectUpdateRequest
{
    private const int MaxLength = 500;
    private const int MaxProperties = 50;

    private ProjectUpdateRequest(OpenProject project, List<(string Key, string Before, string After)> all)
    {
        Project = project;
        All = all;
    }

    public OpenProject Project { get; }

    /// <summary>Every property of the call with its stored value now.</summary>
    public List<(string Key, string Before, string After)> All { get; }

    /// <summary>The properties whose value differs.</summary>
    public IEnumerable<(string Key, string Before, string After)> Changing => All.Where(p => !TextLanguages.SameValue(p.Before, p.After));

    public static ProjectUpdateRequest Check(ProjectUpdateArgs args, IProjectCatalog catalog, IProjectProperties properties, ITextTranslator translator)
    {
        var violations = new List<string>();
        WriteArguments.RequireProject(args.Project, violations);
        List<ProjectPropertyValue> given = args.Properties ?? [];
        if (given.Count < 1 || given.Count > MaxProperties)
        { violations.Add(FormattableString.Invariant($"'properties' must hold 1 to {MaxProperties} entries.")); }
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var denied = new List<string>();
        for (int i = 0; i < given.Count; i++)
        { CheckItem(given[i], FormattableString.Invariant($"/properties/{i}"), seen, violations, denied); }
        if (denied.Count > 0)
        { throw Denied(denied); }
        if (violations.Count > 0)
        { throw WriteArguments.Invalid(violations); }
        OpenProject project = WriteArguments.Writable(catalog, args.Project);
        string Value(ProjectPropertyValue p) => Stored(p, args.Translate, project.Path, translator);
        var all = given.Select(p => (Key(p), properties.Read(project.Path, Key(p)), Value(p))).ToList();
        CheckWithEplan(all, properties, project.Path);
        return new ProjectUpdateRequest(project, all);
    }

    /// <summary>The label of a stored value of <paramref name="key"/>, when it is a known code.</summary>
    public static string? Label(string key, string value) => ProjectWritableProperties.Label(Number(key), value);

    private static void CheckItem(ProjectPropertyValue item, string at, HashSet<string> seen, List<string> violations, List<string> denied)
    {
        bool named = item.Id == 0 && item.Name is { Length: > 0 };
        if (!named && !ProjectWritableProperties.Kinds.ContainsKey(item.Id))
        {
            denied.Add(at + "/id: this project property may not be set by number; eplan_tool_usage lists the ones that may, and user-defined properties go by identifying name.");
            return;
        }
        if (named && (item.Name!.Length > ProjectUpdateArgs.MaxNameLength || item.Name.Any(char.IsControl) || item.Name.All(char.IsDigit)))
        {
            violations.Add(at + "/name: give the identifying name as eplan_project_get detailed lists it (identifyingName), at most 200 characters.");
            return;
        }
        if (!seen.Add(Key(item)))
        { violations.Add(at + "/id: give each property once."); }
        if (item.Value is not { } value || value.Length > MaxLength || value.Any(char.IsControl))
        {
            violations.Add(at + "/value: supply text of at most 500 characters without controls; empty clears it.");
            return;
        }
        if (named)
        { return; }
        ProjectPropertyKind kind = ProjectWritableProperties.Kinds[item.Id];
        if (kind != ProjectPropertyKind.MultiLanguage && TextLanguages.IsSerialized(value))
        { violations.Add(at + "/value: this property holds one value, not one per language."); }
        else if (ProjectWritableProperties.Stored(item.Id, kind, value) is null)
        { violations.Add(at + "/value: this property takes " + ProjectWritableProperties.Expected(item.Id, kind) + "."); }
    }

    /// <summary>
    /// EPLAN's own definitions decide before anything is written: which codes, numbers and dates a property accepts, and
    /// whether a user-defined property may be set at all (read-only in the dialog, no longer used, or not a text).
    /// </summary>
    private static void CheckWithEplan(List<(string Key, string Before, string After)> all, IProjectProperties properties, string projectPath)
    {
        var invalid = new List<string>();
        var denied = new List<string>();
        foreach ((string key, _, string after) in all)
        {
            int? id = Number(key);
            bool typed = id is { } number && ProjectWritableProperties.Kinds[number] is not (ProjectPropertyKind.Text or ProjectPropertyKind.MultiLanguage);
            if ((id is null || (typed && after.Length > 0)) && properties.Refusal(projectPath, key, after) is { } refusal)
            { (id is null ? denied : invalid).Add(key + ": " + refusal); }
        }
        if (denied.Count > 0)
        { throw Denied(denied); }
        if (invalid.Count > 0)
        { throw WriteArguments.Invalid(invalid); }
    }

    private static BridgeErrorException Denied(List<string> reasons) =>
        new(ErrorReason.PolicyDenied, "This project property may not be set. " + string.Join(" ", reasons), retryable: false);

    private static string Stored(ProjectPropertyValue p, bool translate, string projectPath, ITextTranslator translator)
    {
        string value = p.Value!;
        if (p.Id != 0 && ProjectWritableProperties.Kinds[p.Id] is var kind && kind is not (ProjectPropertyKind.Text or ProjectPropertyKind.MultiLanguage))
        { return ProjectWritableProperties.Stored(p.Id, kind, value)!; }
        return translate && value.Length > 0 && !TextLanguages.IsSerialized(value) && (p.Id == 0 || ProjectWritableProperties.Multilingual(p.Id))
            ? translator.Translate(projectPath, value) : value;
    }

    private static int? Number(string key) => int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int id) ? id : null;

    private static string Key(ProjectPropertyValue p) => p.Id == 0 ? p.Name ?? string.Empty : p.Id.ToString(CultureInfo.InvariantCulture);

    public string StateFingerprint() => Fingerprint.Of(new[] { Project.Path }.Concat(All.SelectMany(p => new[] { p.Key, p.Before, p.After })));
}
