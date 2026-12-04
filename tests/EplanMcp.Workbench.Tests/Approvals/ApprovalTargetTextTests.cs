using EplanMcp.Host.Tests.Safety;
using EplanMcp.Workbench.Approvals;
using EplanMcp.Workbench.Protocol;
using TiaOpenness.Gui.Localization;

namespace EplanMcp.Workbench.Tests.Approvals;

/// <summary>
/// ADR-0064 on the Workbench side: the button words of a destructive question come from the Workbench's own vocabulary,
/// never from the Host; without known words the button names the tool. No typed confirmation since 2026-12-03 (owner).
/// </summary>
[Collection(WpfTestGroup.Name)]
[Trait("Size", "Small")]
public sealed class ApprovalTargetTextTests(WpfContext wpf)
{
    private readonly ManualTime _clock = new(Asks.Now);

    [Fact]
    public void TheButtonSaysWhatItDoes() => wpf.RunWithLanguage(AppLanguage.Chinese, () =>
    {
        Assert.Equal("删除页", Item(new ApprovalTarget("page", "=A1&EFS1/5", 1), "delete").ApproveLabel);
        Assert.Equal("重编号设备", Item(new ApprovalTarget("device", null, 12), "renumber").ApproveLabel);
    });

    [Fact]
    public void NoTarget_OrWordsThisWorkbenchDoesNotKnow_FallBackToTheTool() => wpf.RunWithLanguage(AppLanguage.Chinese, () =>
    {
        Assert.Equal("执行 eplan_page_delete", Item(null, null).ApproveLabel);
        Assert.Equal("执行 eplan_page_delete", Item(new ApprovalTarget("page", "=A1&EFS1/5", 1), "explode").ApproveLabel);
        Assert.Equal("删除对象", Item(new ApprovalTarget("rack", "R1", 1), "delete").ApproveLabel);
    });

    private QuestionItem Item(ApprovalTarget? target, string? action) =>
        new(new ApprovalQueue(_clock).Add(Asks.Write("r1", tier: QuestionTier.Destructive, tool: "eplan_page_delete") with { Target = target, Action = action })!, _clock);
}
