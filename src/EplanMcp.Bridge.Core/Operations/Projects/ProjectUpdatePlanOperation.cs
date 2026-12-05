using EplanMcp.Contracts;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary><see cref="OperationNames.ProjectUpdatePlan"/>: one <c>update</c> per project property that would change. Reads only.</summary>
public sealed class ProjectUpdatePlanOperation(IProjectCatalog catalog, IProjectProperties properties, ITextTranslator translator) : Operation<ProjectUpdateArgs, WritePlan>
{
    public override string Name => OperationNames.ProjectUpdatePlan;

    protected override WritePlan Execute(ProjectUpdateArgs args)
    {
        ProjectUpdateRequest request = ProjectUpdateRequest.Check(args, catalog, properties, translator);
        return new WritePlan
        {
            Project = request.Project.Name,
            ProjectPath = request.Project.Path,
            Changes = [.. request.Changing.Select(p => new PlannedChange
            {
                Action = "update",
                Kind = "project",
                Name = request.Project.Name,
                Property = p.Key,
                OldValue = WithLabel(p.Key, p.Before),
                NewValue = WithLabel(p.Key, p.After),
            })],
            Fingerprint = request.StateFingerprint(),
        };
    }

    /// <summary>A coded value with its meaning, such as <c>5 (230 V)</c>, so the preview reads like the dialog.</summary>
    private static string WithLabel(string key, string value) => ProjectUpdateRequest.Label(key, value) is { } label ? value + " (" + label + ")" : value;
}
