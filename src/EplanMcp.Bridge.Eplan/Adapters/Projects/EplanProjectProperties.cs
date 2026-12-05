using System.Globalization;
using Eplan.EplApi.Base;
using Eplan.EplApi.DataModel;
using EplanMcp.Bridge.Core;
using EplanMcp.Bridge.Core.Operations;
using EplanMcp.Contracts;

namespace EplanMcp.Bridge.Eplan.Adapters;

/// <summary>
/// The project properties of eplan_project_update (ADR-0052). Numbered ones are stored as their
/// <see cref="ProjectPropertyKind"/> says (EPLAN XML types); user-defined ones by identifying name, whose type their
/// definition gives.
/// </summary>
internal sealed class EplanProjectProperties : IProjectProperties
{
    public string Read(string projectPath, string key)
    {
        MainThread.Assert();
        Project project = EplanProjects.ByPath(projectPath);
        using ProjectPropertyList list = project.Properties;
        using AnyPropertyId id = Id(project, key);
        using PropertyValue value = list[id];
        if (value.IsEmpty)
        { return string.Empty; }
        switch (Kind(key, value))
        {
            case ProjectPropertyKind.Code:
                return value.ToInt().ToString(CultureInfo.InvariantCulture);
            case ProjectPropertyKind.Number:
                return value.ToDouble().ToString("R", CultureInfo.InvariantCulture);
            case ProjectPropertyKind.Date:
                return value.ToTime().ToString(ProjectWritableProperties.DateFormat, CultureInfo.InvariantCulture);
            case ProjectPropertyKind.Text:
                return value.ToString();
            default:
                using (MultiLangString text = value.ToMultiLangString())
                { return text.GetAsString(); }
        }
    }

    public void Write(string projectPath, string key, string value)
    {
        MainThread.Assert();
        try
        {
            Project project = EplanProjects.ByPath(projectPath);
            using ProjectPropertyList list = project.Properties;
            using AnyPropertyId id = Id(project, key);
            ProjectPropertyKind kind;
            using (PropertyValue current = list[id])
            { kind = Kind(key, current); }
            using PropertyValue stored = Value(kind, value);
            list[id] = stored;
        }
        catch (BaseException ex)
        {
            WriteExceptionDiagnostics.Report(ex);
            throw new BridgeErrorException(ErrorReason.EplanOperationFailed, "EPLAN did not set a project property, so nothing was committed.", ex);
        }
    }

    /// <summary>
    /// A user-defined property: its definition's flags (<c>GUIReadOnly</c>, <c>DoNotUse</c>, <c>IsDeprecated</c>) and type.
    /// A numbered code, number or date: <c>PropertyDefinition.ValidateValue</c> (EPLAN XML).
    /// </summary>
    public string? Refusal(string projectPath, string key, string value)
    {
        MainThread.Assert();
        Project project = EplanProjects.ByPath(projectPath);
        if (!int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out _))
        { return UserDefinedRefusal(project, key); }
        using ProjectPropertyList list = project.Properties;
        using AnyPropertyId id = Id(project, key);
        using PropertyValue current = list[id];
        using PropertyDefinition definition = current.Definition;
        using PropertyValue candidate = Value(Kind(key, current), value);
        return definition.ValidateValue(candidate) ? null : "EPLAN's definition of this property does not accept " + value + ".";
    }

    private static string? UserDefinedRefusal(Project project, string key)
    {
        UserDefinedPropertyDefinition definition = Definition(project, key);
        if (definition.GUIReadOnly)
        { return "its definition makes it read-only in the project properties dialog, so it is not written."; }
        if (definition.DoNotUse || definition.IsDeprecated)
        { return "its definition is no longer used in this project."; }
        using ProjectPropertyList list = project.Properties;
        using AnyPropertyId id = definition.Id;
        using PropertyValue current = list[id];
        using PropertyDefinition type = current.Definition;
        return type.Type is PropertyDefinition.PropertyType.String or PropertyDefinition.PropertyType.MultilangString
            ? null : "it holds a " + type.Type + " value; eplan_project_update writes only text user-defined properties.";
    }

    private static PropertyValue Value(ProjectPropertyKind kind, string value)
    {
        if (value.Length == 0 && kind is not (ProjectPropertyKind.Text or ProjectPropertyKind.MultiLanguage))
        { return new PropertyValue(); }
        switch (kind)
        {
            case ProjectPropertyKind.Code:
                return int.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);
            case ProjectPropertyKind.Number:
                return double.Parse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            case ProjectPropertyKind.Date:
                return DateTime.ParseExact(value, ProjectWritableProperties.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None);
            case ProjectPropertyKind.Text:
                return value;
            default:
                using (var text = new MultiLangString())
                {
                    if (TextLanguages.IsSerialized(value))
                    { text.SetAsString(value); }
                    else if (value.Length > 0)
                    { text.AddString(ISOCode.Language.L___, value); }
                    return text;
                }
        }
    }

    /// <summary>A number by <see cref="ProjectWritableProperties.Kinds"/>. A user-defined property is multi-language (A106) unless its definition says plain text.</summary>
    private static ProjectPropertyKind Kind(string key, PropertyValue value)
    {
        if (int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int number))
        { return ProjectWritableProperties.Kinds[number]; }
        using PropertyDefinition definition = value.Definition;
        return definition.Type == PropertyDefinition.PropertyType.String ? ProjectPropertyKind.Text : ProjectPropertyKind.MultiLanguage;
    }

    private static AnyPropertyId Id(Project project, string key) =>
        int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : Definition(project, key).Id;

    private static UserDefinedPropertyDefinition Definition(Project project, string key) =>
        project.UserDefinedPropertyDefinitions.FirstOrDefault(d => d.IdentifyingName == key)
            ?? throw new BridgeErrorException(ErrorReason.InvalidArgument, "The project has no user-defined property with this identifying name; eplan_project_get with detailed lists them in identifyingName.", retryable: false, new Dictionary<string, string> { ["property"] = key });
}
