using EplanMcp.Contracts;
using EplanMcp.Host.Safety;
using Microsoft.Extensions.DependencyInjection;

namespace EplanMcp.Host.Tests.Safety;

/// <summary>Every row of ADR-0005's decision table, with both settings of M3 design Q5.</summary>
[Trait("Size", "Small")]
public sealed class PolicyEngineTests
{
    [Theory]
    [InlineData("Write", true, "Approve", false, "NeedsApproval")]
    [InlineData("Write", false, "Approve", false, "NeedsApproval")]
    [InlineData("Destructive", true, "Approve", false, "NeedsApproval")]
    [InlineData("Destructive", false, "Approve", false, "NeedsApproval")]
    [InlineData("Destructive", true, "Deny", false, "Deny")]
    [InlineData("Destructive", false, "Deny", false, "Deny")]
    [InlineData("Destructive", true, "Approve", true, "Deny")]
    [InlineData("Destructive", false, "Approve", true, "Deny")]
    public void TranslationWrites_AreNeverAutomaticallyAllowed(string tier, bool inScratch, string writes, bool server, string expected)
    {
        var config = new HostConfig(["C:\\Scratch"], OutsideScratchWrites.Approve) { MasterDataWrites = Enum.Parse<MasterDataWrites>(writes) };
        var target = new MasterDataTarget { Kind = MasterDataKinds.Translations, Database = @"$(md_translate)\Translate.db", Server = server };

        Assert.Equal(expected, PolicyEngine.Decide(Enum.Parse<ToolTier>(tier), inScratch, config, target).Verdict.ToString());
    }

    [Theory]
    [InlineData("Read", true, "Deny", "Allow")]
    [InlineData("Read", false, "Deny", "Allow")]
    [InlineData("Read", false, "Approve", "Allow")]
    [InlineData("Write", true, "Deny", "Allow")]
    [InlineData("Write", true, "Approve", "Allow")]
    [InlineData("Write", false, "Deny", "Deny")]
    [InlineData("Write", false, "Approve", "NeedsApproval")]
    [InlineData("Write", false, "Allow", "Allow")]
    [InlineData("Destructive", true, "Deny", "NeedsApproval")]
    [InlineData("Destructive", true, "Approve", "NeedsApproval")]
    [InlineData("Destructive", true, "Allow", "Allow")]
    [InlineData("Destructive", false, "Deny", "Deny")]
    [InlineData("Destructive", false, "Approve", "NeedsApproval")]
    [InlineData("Destructive", false, "Allow", "Allow")]
    [InlineData("Code", true, "Deny", "Deny")]
    [InlineData("Code", true, "Approve", "Deny")]
    [InlineData("Code", false, "Approve", "Deny")]
    [InlineData("Code", false, "Allow", "Deny")]
    [InlineData("Read", true, "Approve", "Allow")]
    [InlineData("Code", false, "Deny", "Deny")]
    public void Decide_FollowsTheDecisionTable(string tier, bool inScratch, string outside, string expected)
    {
        var config = new HostConfig(["C:\\Scratch"], Enum.Parse<OutsideScratchWrites>(outside));

        PolicyDecision decision = PolicyEngine.Decide(Enum.Parse<ToolTier>(tier), inScratch, config);

        Assert.Equal(expected, decision.Verdict.ToString());
        Assert.Equal(decision.Verdict == PolicyVerdict.Deny, decision.Message is not null);
    }

    /// <summary>
    /// ADR-0019: a write to system master data needs approval, in scratch too and without a project, unless approvals are
    /// off (writesOutsideScratch allow, owner 2026-12-03); it follows
    /// masterDataWrites, is refused for SQL Server, and a project it changes as well follows the project rules on top.
    /// </summary>
    [Theory]
    [InlineData("Destructive", true, "Approve", "Approve", false, "NeedsApproval")]
    [InlineData("Destructive", false, "Approve", "Approve", false, "NeedsApproval")]
    [InlineData("Write", true, "Approve", "Approve", false, "NeedsApproval")]
    [InlineData("Destructive", true, "Approve", "Deny", false, "Deny")]
    [InlineData("Destructive", true, "Deny", "Deny", false, "Deny")]
    [InlineData("Destructive", true, "Approve", "Approve", true, "Deny")]
    [InlineData("Destructive", false, "Deny", "Approve", false, "Deny")]
    [InlineData("Read", true, "Approve", "Deny", true, "Allow")]
    [InlineData("Destructive", false, "Allow", "Approve", false, "Allow")]
    [InlineData("Write", true, "Allow", "Approve", false, "Allow")]
    [InlineData("Destructive", true, "Allow", "Deny", false, "Deny")]
    [InlineData("Destructive", true, "Allow", "Approve", true, "Deny")]
    [InlineData("Code", true, "Approve", "Approve", false, "Deny")]
    public void Decide_MasterData_FollowsADR0019(string tier, bool inScratch, string outside, string masterData, bool server, string expected)
    {
        var config = new HostConfig(["C:\\Scratch"], Enum.Parse<OutsideScratchWrites>(outside)) { MasterDataWrites = Enum.Parse<MasterDataWrites>(masterData) };
        var target = new MasterDataTarget { Kind = MasterDataKinds.Parts, Database = server ? "SRV|Parts" : @"$(MD_PARTS)\EPLAN_parts.alk", Server = server };

        PolicyDecision decision = PolicyEngine.Decide(Enum.Parse<ToolTier>(tier), inScratch, config, target);

        Assert.Equal(expected, decision.Verdict.ToString());
        Assert.Equal(decision.Verdict == PolicyVerdict.Deny, decision.Message is not null);
    }

    [Fact]
    public void Decide_MasterData_SaysWhichPolicyRefused()
    {
        var target = new MasterDataTarget { Kind = MasterDataKinds.Parts, Database = "SRV|Parts", Server = true };

        Assert.Equal(PolicyEngine.MasterDataDenied, PolicyEngine.Decide(ToolTier.Destructive, true, new HostConfig(["C:\\Scratch"], OutsideScratchWrites.Approve) { MasterDataWrites = MasterDataWrites.Deny }, target).Message);
        Assert.Equal(PolicyEngine.MasterDataServerDenied, PolicyEngine.Decide(ToolTier.Destructive, true, new HostConfig(["C:\\Scratch"], OutsideScratchWrites.Approve), target).Message);
    }

    [Fact]
    public void TheOnlyApprovalChannelsInTheHost_AreTheEngineersWindows()
    {
        // ADR-0005, ADR-0011, ADR-0014: nothing in eplanmcp can approve a write by itself; the engineer answers in the
        // EPLAN dialog or the Workbench, and a test channel lives only in tests.
        Type[] channels = [.. typeof(PolicyEngine).Assembly.GetTypes().Where(t => typeof(IApprovalChannel).IsAssignableFrom(t) && !t.IsInterface)];

        Assert.Equal([typeof(EplanDialogChannel), typeof(WorkbenchChannel)], channels.OrderBy(t => t.Name, StringComparer.Ordinal));
    }

    [Fact]
    public void TheHostsServices_AskInTheWorkbenchFirstThenInTheEplanDialog()
    {
        // What serve composes, in the order the channels are tried (ADR-0014 decision 4): the Large tests' scripted
        // channel is registered only by their own in-process Host.
        var services = new ServiceCollection();
        services.AddEplanMcp();

        Assert.Equal([typeof(WorkbenchChannel), typeof(EplanDialogChannel)], services.Where(d => d.ServiceType == typeof(IApprovalChannel)).Select(d => d.ImplementationType));
    }

    [Fact]
    public void Decide_DenialMessages_NameThePolicyButNoWayAround()
    {
        var config = new HostConfig(["C:\\Scratch"], OutsideScratchWrites.Deny);

        string outside = PolicyEngine.Decide(ToolTier.Write, inScratch: false, config).Message!;
        string code = PolicyEngine.Decide(ToolTier.Code, inScratch: true, config).Message!;

        // the MCP server standard: POLICY_DENIED names the policy and never how to get around it.
        Assert.All([outside, code, PolicyEngine.MasterDataDenied, PolicyEngine.MasterDataServerDenied], m => Assert.Contains("safety policy", m, StringComparison.Ordinal));
        Assert.All([outside, code, PolicyEngine.MasterDataDenied, PolicyEngine.MasterDataServerDenied], m => Assert.DoesNotContain("config", m, StringComparison.OrdinalIgnoreCase));
    }
}
