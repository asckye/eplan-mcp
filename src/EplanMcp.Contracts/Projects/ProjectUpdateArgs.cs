namespace EplanMcp.Contracts;

/// <summary>Arguments of <see cref="OperationNames.ProjectUpdatePlan"/> and <see cref="OperationNames.ProjectUpdateExecute"/> (ADR-0052).</summary>
public sealed class ProjectUpdateArgs
{
    /// <summary>Longest identifying name of a user-defined project property a call accepts.</summary>
    public const int MaxNameLength = 200;

    /// <summary>Project name or path as eplan_project_list returns it; required for writes.</summary>
    public string? Project { get; set; }

    /// <summary>The properties to set, each once.</summary>
    public List<ProjectPropertyValue>? Properties { get; set; }

    /// <summary>Fills in the project's other languages from the translation database for multi-language values given in one language.</summary>
    public bool Translate { get; set; }

    /// <summary>Plan state fingerprint, required for execution.</summary>
    public string? Fingerprint { get; set; }
}

/// <summary>One property of <see cref="ProjectUpdateArgs"/>.</summary>
public sealed class ProjectPropertyValue
{
    /// <summary>The property ID, one of <see cref="ProjectWritableProperties.Kinds"/>; 0 when <see cref="Name"/> is given.</summary>
    public int Id { get; set; }

    /// <summary>A user-defined project property by identifying name, such as <c>ESS.Project.Control_Voltage</c>: any the project defines, as eplan_project_get detailed lists them in <c>identifyingName</c>.</summary>
    public string? Name { get; set; }

    /// <summary>The new value, at most 500 characters; empty clears it. A multi-language property also takes <c>zh_CN@text;en_US@text;</c>; a code, number or date takes the form its <see cref="ProjectPropertyKind"/> gives.</summary>
    public string? Value { get; set; }
}

/// <summary>Data of <see cref="OperationNames.ProjectUpdateExecute"/>.</summary>
public sealed class ProjectUpdateData
{
    public string Project { get; set; } = string.Empty;

    /// <summary>The properties that changed, read back.</summary>
    public List<ProjectPropertyChange> Properties { get; set; } = [];

    public string? Warning { get; set; }
}

/// <summary>One changed property of <see cref="ProjectUpdateData"/>.</summary>
public sealed class ProjectPropertyChange
{
    public string Property { get; set; } = string.Empty;
    public string Previous { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;

    /// <summary>What a coded value means, such as <c>230 V</c>; null otherwise.</summary>
    public string? Label { get; set; }
}
