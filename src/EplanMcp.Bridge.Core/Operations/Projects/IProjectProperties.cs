namespace EplanMcp.Bridge.Core.Operations;

/// <summary>Looks up a text in the translation database by the project's settings, implemented by the EPLAN adapter layer. Reads only.</summary>
public interface ITextTranslator
{
    /// <summary>The text as <c>zh_CN@text;en_US@text;</c>, with every language the database has.</summary>
    public string Translate(string projectPath, string text);
}

/// <summary>
/// Reads and sets a project's properties for eplan_project_update (ADR-0052), implemented by the EPLAN
/// adapter layer. Main thread only; <see cref="Write"/> only inside the write's transaction.
/// </summary>
public interface IProjectProperties
{
    /// <summary>The stored text of a property, given as its number or identifying name; empty when not set; a multi-language property as <c>zh_CN@text;en_US@text;</c>.</summary>
    public string Read(string projectPath, string key);

    /// <summary>Sets the property; EPLAN refusing it is EPLAN_OPERATION_FAILED.</summary>
    public void Write(string projectPath, string key, string value);

    /// <summary>
    /// Why EPLAN does not let the call set <paramref name="value"/>: for a numbered code, number or date, its property definition
    /// does not accept the value; for a user-defined property, its definition is read-only in the dialog, no longer used or
    /// not a text. Null when nothing stands against it. Reads only.
    /// </summary>
    public string? Refusal(string projectPath, string key, string value);
}
