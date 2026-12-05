using EplanMcp.Contracts;
using EplanMcp.Host.Tools;

namespace EplanMcp.Host.Tests.Tools;

[Trait("Size", "Small")]
public sealed class ToolArgumentsTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("Line1", "Line1")]
    public void Optional_TreatsEmptyAsOmitted(string? value, string? expected)
    {
        Assert.Equal(expected, ToolArguments.Optional(value));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("concise", false)]
    [InlineData("detailed", true)]
    public void IsDetailed_AcceptsTheTwoFormatsAndNull(string? responseFormat, bool expected)
    {
        var violations = new List<string>();

        Assert.Equal(expected, ToolArguments.IsDetailed(responseFormat, violations));
        Assert.Empty(violations);
    }

    [Fact]
    public void IsDetailed_OtherValue_IsAViolation()
    {
        var violations = new List<string>();

        Assert.False(ToolArguments.IsDetailed("Detailed", violations));
        Assert.Equal(["'response_format' must be 'concise' or 'detailed'."], violations);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("zh_CN")]
    [InlineData("en_us")]
    [InlineData("??_??")]
    public void CheckLanguage_AcceptsOmittedAndLanguageCodes(string? language)
    {
        var violations = new List<string>();

        ToolArguments.CheckLanguage(language, violations);

        Assert.Empty(violations);
    }

    [Theory]
    [InlineData("zh")]
    [InlineData("zh-CN")]
    [InlineData("zh_CN;de_DE")]
    [InlineData("??_??;en_US")]
    [InlineData("en_US;??_??")]
    [InlineData("Chinese")]
    public void CheckLanguage_OtherShapes_AreAViolation(string language)
    {
        var violations = new List<string>();

        ToolArguments.CheckLanguage(language, violations);

        Assert.Contains("'language' must be a language code", Assert.Single(violations), StringComparison.Ordinal);
    }

    [Fact]
    public void PropertyResult_CleansNameAndValueAndKeepsNull()
    {
        List<PropertyResult>? results = PropertyResult.From(
            [new PropertyEntry { Id = 10000, Name = "Project‮name", Value = "Line\u00001" }, new PropertyEntry { Index = 2, Name = "UserProp", Value = "x" }]);

        Assert.Null(PropertyResult.From(null));
        Assert.NotNull(results);
        Assert.Equal((10000, (int?)null, "Projectname", "Line1"), (results[0].Id!.Value, results[0].Index, results[0].Name, results[0].Value));
        Assert.Equal(((int?)null, (int?)2), (results[1].Id, results[1].Index));
    }

    [Fact]
    public void PropertyResult_KeepsIdentifyingNameAndLabel_AndOmitsThemWhenNull()
    {
        List<PropertyResult> results = PropertyResult.From(
            [new PropertyEntry { Name = "[EES] version", IdentifyingName = "EES.Version‮", Value = "2026-1-001-3-03" }, new PropertyEntry { Id = 10310, Name = "Thermal design: Voltage", Value = "5", Label = "230 V" }])!;

        Assert.Equal(("EES.Version", (string?)null), (results[0].IdentifyingName, results[0].Label));
        Assert.Equal(((string?)null, "230 V"), (results[1].IdentifyingName, results[1].Label));
        string json = System.Text.Json.JsonSerializer.Serialize(results[1], HostJson.Options);
        Assert.Contains("\"label\":\"230 V\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("identifyingName", json, StringComparison.Ordinal);
    }
}
