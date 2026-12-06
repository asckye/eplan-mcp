using EplanMcp.Bridge.Core.Operations;
using EplanMcp.Contracts;

namespace EplanMcp.Bridge.Core.Tests.Operations;

/// <summary>ADR-0071 step 2: the checks of circuit.create around the planner, without EPLAN.</summary>
[Trait("Size", "Small")]
public sealed class CircuitCreateTests
{
    private static CircuitPlan DistributionPlan() => CircuitPlanner.Plan(new CircuitCreateArgs
    {
        Project = "Line1",
        Page = "=GAB+UC1/2",
        Kind = CircuitPlanner.Distribution,
        Distribution = new()
        {
            Strip = "-XD2",
            Part = "QUATTRO-PART",
            Upper = new() { Source = "XD1:1a", Outputs = 5 },
            Lower = new() { Source = "XD1:5a", Outputs = 5 },
        },
        Style = new CircuitStyle(),
    }, [], [], new CircuitSymbols());

    [Fact]
    public void ALineCrossingABreakAfterGeneration_TakesTheBlockBack()
    {
        CircuitPlan plan = DistributionPlan();
        double[] b = plan.Items.First(i => (string?)i.Item["kind"] == "autoconnect_break").Item["position"]!.ToObject<double[]>()!;

        BridgeErrorException error = Assert.Throws<BridgeErrorException>(() =>
            CircuitCreateExecuteOperation.CheckRows(plan, [[[b[0], b[1] + 20], [b[0], b[1] - 20]]]));

        Assert.Equal(ErrorReason.EplanOperationFailed, error.Error.Reason);
        Assert.Contains("joining the rows", error.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LinesThatStopAtTheBreaksOrRunElsewhere_Pass()
    {
        CircuitPlan plan = DistributionPlan();
        double[] b = plan.Items.First(i => (string?)i.Item["kind"] == "autoconnect_break").Item["position"]!.ToObject<double[]>()!;

        CircuitCreateExecuteOperation.CheckRows(plan, [[[b[0], b[1] + 20], [b[0], b[1] + 1]], [[b[0] + 2, b[1] + 20], [b[0] + 2, b[1] - 20]]]);
    }

    [Fact]
    public void MotorFeeder_IsRefusedUntilItsSymbolFactsAreVerified()
    {
        var args = new CircuitCreateArgs { Project = "Line1", Page = "=GAC+UC1/8", Kind = CircuitPlanner.MotorFeeder };

        BridgeErrorException error = Assert.Throws<BridgeErrorException>(() =>
            CircuitCreateRequest.Check(args, null!, null!, null!, null!, null!, null!));

        Assert.Equal(ErrorReason.CapabilityMissing, error.Error.Reason);
    }
}
