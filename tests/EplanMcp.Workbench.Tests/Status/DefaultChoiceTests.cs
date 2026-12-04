using EplanMcp.Workbench.Commands;
using EplanMcp.Workbench.Status;

namespace EplanMcp.Workbench.Tests.Status;

/// <summary>
/// Which variants "Register" takes when the engineer ticked none (owner, 2026-12-04): never every installed variant,
/// since one without a licence stops at EPLAN's licence dialog (the VM: CPM first, then four refusals).
/// </summary>
[Trait("Size", "Small")]
public sealed class DefaultChoiceTests
{
    private static readonly string[] _installed = ["CPM", "Electric P8", "Preplanning", "Pro Panel", "View"];

    [Fact]
    public void RegisteredVariantsAndThoseOfARunningEplanWithoutTheAddin_AreChosen() => Assert.Equal(
        ["Electric P8", "View"],
        StatusView.DefaultChoice(new(2, _installed, ["View"], [new(1, "electric p8", false), new(2, "Pro Panel", true), new(3, null, false)])));

    [Fact]
    public void WithNothingRegisteredOrRunning_ElectricP8IsChosen() =>
        Assert.Equal(["Electric P8"], StatusView.DefaultChoice(new(2, _installed, [], [])));

    [Fact]
    public void WithoutElectricP8_ProPanelIsChosen() =>
        Assert.Equal(["Pro Panel"], StatusView.DefaultChoice(new(2, ["CPM", "Pro Panel"], [], [])));

    [Fact]
    public void WithNeither_NothingIsChosen() =>
        Assert.Empty(StatusView.DefaultChoice(new(2, ["CPM", "View"], [], [])));

    [Fact]
    public void ARegistrationForAVariantNoLongerInstalled_IsNotChosen() =>
        Assert.Equal(["Electric P8"], StatusView.DefaultChoice(new AddinVariants(2, ["Electric P8"], [], [new(1, "Fluid", false)])));
}
