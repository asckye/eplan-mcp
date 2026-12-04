using EplanMcp.Host.Addin;

namespace EplanMcp.Host.Tests.Addin;

/// <summary>The variant of a running EPLAN from its command line, as its shortcuts start it.</summary>
[Trait("Size", "Small")]
public sealed class EplanCommandLineTests
{
    private static readonly string[] _installed = ["CPM", "Electric P8", "Pro Panel"];

    [Theory]
    [InlineData("\"C:\\Program Files\\EPLAN\\Platform\\2026.0.3\\Bin\\EPLAN.exe\" /Variant:\"Electric P8\"", "Electric P8")]
    [InlineData("EPLAN.exe /variant:\"pro panel\" /Quiet", "Pro Panel")]
    [InlineData("EPLAN.exe /Variant:CPM", "CPM")]
    [InlineData("EPLAN.exe /Variant:\" Electric P8 \"", "Electric P8")]
    public void Variant_IsTheInstalledVariantTheSwitchNames(string commandLine, string expected) =>
        Assert.Equal(expected, EplanCommandLine.Variant(commandLine, _installed));

    [Theory]
    [InlineData(null)]
    [InlineData("\"C:\\Program Files\\EPLAN\\Platform\\2026.0.3\\Bin\\EPLAN.exe\"")]
    [InlineData("EPLAN.exe /Variant:\"Fluid\"")]
    [InlineData("EPLAN.exe /Variant:\"\"")]
    public void Variant_IsNullWithoutASwitchNamingAnInstalledVariant(string? commandLine) =>
        Assert.Null(EplanCommandLine.Variant(commandLine, _installed));
}

/// <summary>Reading a real process's command line through Windows; Medium, since it calls the operating system.</summary>
[Trait("Size", "Medium")]
public sealed class EplanCommandLineReadTests
{
    [Fact]
    public void Of_ReadsThisProcesssOwnCommandLine()
    {
        string? line = EplanCommandLine.Of(Environment.ProcessId);

        Assert.NotNull(line);
        Assert.Contains(Path.GetFileNameWithoutExtension(Environment.ProcessPath!), line, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Of_IsNullForAProcessThatIsNotThere() => Assert.Null(EplanCommandLine.Of(int.MaxValue - 1));
}
