using System.Text.Json;
using EplanMcp.Host.Packs;
using EplanMcp.Host.Tools;

namespace EplanMcp.Host.Tests.Tools;

/// <summary>ADR-0071: the plugin values eplan_circuit_create passes to the planner.</summary>
[Trait("Size", "Small")]
public sealed class CircuitToolsTests
{
    private static PluginResolution Resolution(string values) =>
        new(JsonSerializer.Deserialize<JsonElement>(values), [], [], JsonSerializer.Deserialize<JsonElement>("[]"));

    [Fact]
    public void WithoutPlugins_OfficialDefaultsApplyAndPartsStayMissing()
    {
        var style = CircuitTools.Style(Resolution("[]"));

        Assert.Equal(264, style.UpperRowY);
        Assert.Equal(84, style.LowerRowY);
        Assert.Equal("X4_B_1", style.FirstSymbol);
        Assert.Equal("X4_B_2", style.Symbol);
        Assert.Null(style.DistributionPart);
        Assert.Null(style.PowerTerminalPart);
    }

    [Fact]
    public void PluginValues_WinOverTheOfficialDefaults()
    {
        var style = CircuitTools.Style(Resolution("""
            [{"key":"style.distribution_terminal.part","value":"PXC.3031254","winner":{"plugin":"company@1.0.0"}},
             {"key":"style.distribution.upper_row_y","value":240,"winner":{"plugin":"company@1.0.0"}}]
            """));

        Assert.Equal("PXC.3031254", style.DistributionPart);
        Assert.Equal(240, style.UpperRowY);
        Assert.Equal(84, style.LowerRowY);
    }
}
