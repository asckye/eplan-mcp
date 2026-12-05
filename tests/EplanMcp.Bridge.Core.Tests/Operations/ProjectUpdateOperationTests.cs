using EplanMcp.Bridge.Core.Operations;
using EplanMcp.Contracts;

namespace EplanMcp.Bridge.Core.Tests.Operations;

/// <summary>project.update.plan and project.update.execute against a fake project (ADR-0052).</summary>
[Trait("Size", "Small")]
public sealed class ProjectUpdateOperationTests
{
    private readonly FakeCatalog _catalog = new(new OpenProject { Name = "Line1", Path = @"D:\Scratch\Line1", Current = true });
    private readonly Properties _properties = new();
    private readonly FakeTransactions _transactions = new();

    [Fact]
    public void Plan_ListsOnlyWhatChanges_AndWritesNothing()
    {
        WritePlan plan = Plan(Args((10015, "ACME"), (10016, "Old street")));
        PlannedChange change = Assert.Single(plan.Changes);
        Assert.Equal(("update", "project", "10015", "Old name", "ACME"), (change.Action, change.Kind, change.Property, change.OldValue, change.NewValue));
        Assert.Empty(_properties.Written);
    }

    [Fact]
    public void Execute_WritesReadsBackAndCommitsOnce()
    {
        ProjectUpdateArgs args = Args((10015, "ACME"), (10011, "zh_CN@输送线;en_US@Line;"));
        args.Fingerprint = Plan(args).Fingerprint;
        ProjectUpdateData data = Execute(args);
        Assert.Equal(["10015", "10011"], data.Properties.Select(p => p.Property));
        Assert.Equal(["10015", "10011"], _properties.Written);
        Assert.Equal(1, _transactions.Calls.Count(c => c == "Commit"));
    }

    [Fact]
    public void Execute_LanguageOrderDoesNotCount()
    {
        _properties.Stored["10011"] = "en_US@Line;zh_CN@输送线;";
        ProjectUpdateArgs args = Args((10011, "zh_CN@输送线;en_US@Line;"));
        WritePlan plan = Plan(args);
        Assert.Empty(plan.Changes);
        args.Fingerprint = plan.Fingerprint;
        Assert.Empty(Execute(args).Properties);
        Assert.Empty(_transactions.Calls);
    }

    [Fact]
    public void Execute_DifferentReadBack_RollsBack()
    {
        ProjectUpdateArgs args = Args((10015, "ACME"));
        args.Fingerprint = Plan(args).Fingerprint;
        _properties.Stores = _ => "Something else";
        BridgeErrorException error = Assert.Throws<BridgeErrorException>(() => Execute(args));
        Assert.Equal(ErrorReason.EplanOperationFailed, error.Error.Reason);
        Assert.DoesNotContain("Commit", _transactions.Calls);
    }

    [Fact]
    public void Execute_ChangedSinceThePlan_IsStale()
    {
        ProjectUpdateArgs args = Args((10015, "ACME"));
        args.Fingerprint = Plan(args).Fingerprint;
        _properties.Stored["10015"] = "Changed by the engineer";
        Assert.Equal(ErrorReason.PlanStale, Assert.Throws<BridgeErrorException>(() => Execute(args)).Error.Reason);
        Assert.Empty(_properties.Written);
    }

    [Theory]
    [InlineData(10002)]
    [InlineData(10050)]
    [InlineData(10000)]
    public void Plan_PropertyOutsideTheList_IsDenied(int id) =>
        Assert.Equal(ErrorReason.PolicyDenied, Assert.Throws<BridgeErrorException>(() => Plan(Args((id, "x")))).Error.Reason);

    [Theory]
    [InlineData("ESS.Project.Control_Voltage")]
    [InlineData("EES.Project.Version")]
    [InlineData("EPLAN.Project.UserSupplementaryField1")]
    public void Plan_UserDefinedProperty_GoesByAnyIdentifyingName(string name)
    {
        var args = new ProjectUpdateArgs { Project = "Line1", Properties = [new() { Name = name, Value = "2026-1-001-3-03" }] };
        Assert.Equal(name, Assert.Single(Plan(args).Changes).Property);
    }

    [Theory]
    [InlineData("10310")]
    [InlineData("a\tb")]
    public void Plan_UnusableIdentifyingName_IsInvalid(string name) =>
        Assert.Equal(ErrorReason.InvalidArgument, Assert.Throws<BridgeErrorException>(() => Plan(new ProjectUpdateArgs { Project = "Line1", Properties = [new() { Name = name, Value = "x" }] })).Error.Reason);

    [Fact]
    public void Plan_TooLongIdentifyingName_IsInvalid() =>
        Assert.Equal(ErrorReason.InvalidArgument, Assert.Throws<BridgeErrorException>(() => Plan(new ProjectUpdateArgs { Project = "Line1", Properties = [new() { Name = new string('N', ProjectUpdateArgs.MaxNameLength + 1), Value = "x" }] })).Error.Reason);

    [Fact]
    public void Plan_NoIdAndNoName_IsDenied() =>
        Assert.Equal(ErrorReason.PolicyDenied, Assert.Throws<BridgeErrorException>(() => Plan(new ProjectUpdateArgs { Project = "Line1", Properties = [new() { Value = "x" }] })).Error.Reason);

    [Theory]
    [InlineData(10231, "Mr")]
    [InlineData(10239, "China")]
    [InlineData(10241, "+86 21 1234")]
    [InlineData(10034, "zh_CN@室内，干燥;en_US@Indoor, dry;")]
    public void Plan_CreatorAndAmbientProperties_AreListed(int id, string value) =>
        Assert.Equal((id.ToString(System.Globalization.CultureInfo.InvariantCulture), value), (Assert.Single(Plan(Args((id, value))).Changes).Property, Assert.Single(Plan(Args((id, value))).Changes).NewValue));

    [Theory]
    [InlineData(10310, "5", "5 (230 V)")]
    [InlineData(10310, "230 V", "5 (230 V)")]
    [InlineData(10310, "230v", "5 (230 V)")]
    [InlineData(10311, "50Hz", "1 (50 Hz)")]
    [InlineData(10311, "3", "3")]
    public void Plan_ThermalDesign_TakesCodeOrKnownLabel_AndShowsTheLabel(int id, string value, string shown)
    {
        PlannedChange change = Assert.Single(Plan(Args((id, value))).Changes);
        Assert.Equal(shown, change.NewValue);
        Assert.Equal("", change.OldValue);
    }

    [Theory]
    [InlineData("400 V")]
    [InlineData("-1")]
    [InlineData("zh_CN@230 V;")]
    public void Plan_ThermalDesign_UnknownLabel_IsInvalid(string value) =>
        Assert.Equal(ErrorReason.InvalidArgument, Assert.Throws<BridgeErrorException>(() => Plan(Args((10310, value)))).Error.Reason);

    [Fact]
    public void Plan_ThermalDesign_CodeEplanRefuses_IsInvalidBeforeAnyWrite()
    {
        _properties.Refused.Add("42");
        BridgeErrorException error = Assert.Throws<BridgeErrorException>(() => Plan(Args((10310, "42"))));
        Assert.Equal(ErrorReason.InvalidArgument, error.Error.Reason);
        Assert.Empty(_properties.Written);
    }

    [Fact]
    public void Plan_ThermalDesign_Empty_ClearsWithoutAskingEplan()
    {
        _properties.Stored["10310"] = "5";
        _properties.Refused.Add("");
        Assert.Equal("", Assert.Single(Plan(Args((10310, ""))).Changes).NewValue);
    }

    [Fact]
    public void Execute_ThermalDesign_StoresTheCode_AndReadsBackItsLabel()
    {
        ProjectUpdateArgs args = Args((10310, "230 V"), (10311, "1"));
        args.Fingerprint = Plan(args).Fingerprint;
        ProjectUpdateData data = Execute(args);
        Assert.Equal([("10310", "5", "230 V"), ("10311", "1", "50 Hz")], data.Properties.Select(p => (p.Property, p.Value, p.Label)));
        Assert.Equal("5", _properties.Stored["10310"]);
    }

    [Fact]
    public void Execute_PlainTextProperty_HasNoLabel()
    {
        ProjectUpdateArgs args = Args((10015, "5"));
        args.Fingerprint = Plan(args).Fingerprint;
        Assert.Null(Assert.Single(Execute(args).Properties).Label);
    }

    [Fact]
    public void Plan_BadArguments_AreInvalid()
    {
        Assert.Equal(ErrorReason.InvalidArgument, Assert.Throws<BridgeErrorException>(() => Plan(Args((10015, "a"), (10015, "b")))).Error.Reason);
        Assert.Equal(ErrorReason.InvalidArgument, Assert.Throws<BridgeErrorException>(() => Plan(Args((10015, "zh_CN@公司;")))).Error.Reason);
        Assert.Equal(ErrorReason.InvalidArgument, Assert.Throws<BridgeErrorException>(() => Plan(Args((10015, new string('x', 501))))).Error.Reason);
        Assert.Equal(ErrorReason.InvalidArgument, Assert.Throws<BridgeErrorException>(() => Plan(Args((10015, "a\nb")))).Error.Reason);
        Assert.Equal(ErrorReason.InvalidArgument, Assert.Throws<BridgeErrorException>(() => Plan(new ProjectUpdateArgs { Project = "Line1", Properties = [] })).Error.Reason);
    }

    [Fact]
    public void Plan_Translate_FillsOnlyMultilingualValuesInOneLanguage()
    {
        WritePlan plan = Plan(new ProjectUpdateArgs { Project = "Line1", Translate = true, Properties = [new() { Id = 10011, Value = "Line" }, new() { Id = 10015, Value = "ACME" }] });
        Assert.Equal(["zh_CN@Line;en_US@Line;", "ACME"], plan.Changes.Select(c => c.NewValue));
    }

    [Fact]
    public void Plan_EveryListedProperty_TakesAValueOfItsKind()
    {
        string Sample(ProjectPropertyKind kind) => kind switch
        {
            ProjectPropertyKind.Code => "1",
            ProjectPropertyKind.Number => "0.75",
            ProjectPropertyKind.Date => "2026-12-05",
            _ => "x",
        };
        foreach (int[] chunk in ProjectWritableProperties.Kinds.Keys.Chunk(50))
        {
            var args = new ProjectUpdateArgs { Project = "Line1", Properties = [.. chunk.Select(id => new ProjectPropertyValue { Id = id, Value = Sample(ProjectWritableProperties.Kinds[id]) })] };
            Assert.Equal(chunk.Length, Plan(args).Changes.Count);
        }
        Assert.Equal(89, ProjectWritableProperties.Kinds.Count);
    }

    [Theory]
    [InlineData(10026, "2026-12-05", "2026-12-05")]
    [InlineData(10028, "2026-01-31", "2026-01-31")]
    [InlineData(10161, " 2026-02-28 ", "2026-02-28")]
    [InlineData(10163, "", "")]
    [InlineData(10312, "0.75", "0.75")]
    [InlineData(10312, "0,5", "0.5")]
    [InlineData(10312, "-1.25", "-1.25")]
    public void Plan_DatesAndDecimals_AreStoredInvariant(int id, string given, string stored)
    {
        _properties.Stored[id.ToString(System.Globalization.CultureInfo.InvariantCulture)] = "old";
        Assert.Equal(stored, Assert.Single(Plan(Args((id, given))).Changes).NewValue);
    }

    [Theory]
    [InlineData(10026, "05.12.2026")]
    [InlineData(10028, "2026-13-01")]
    [InlineData(10161, "2026-12-05T10:00")]
    [InlineData(10312, "abc")]
    [InlineData(10312, "1e3")]
    [InlineData(10312, "zh_CN@1;")]
    public void Plan_MalformedDateOrDecimal_IsInvalid(int id, string value) =>
        Assert.Equal(ErrorReason.InvalidArgument, Assert.Throws<BridgeErrorException>(() => Plan(Args((id, value)))).Error.Reason);

    [Fact]
    public void Plan_EplanRefusesADate_IsInvalid()
    {
        _properties.Refused.Add("2026-12-05");
        Assert.Equal(ErrorReason.InvalidArgument, Assert.Throws<BridgeErrorException>(() => Plan(Args((10026, "2026-12-05")))).Error.Reason);
    }

    [Fact]
    public void Plan_UserDefinedPropertyEplanRefuses_IsDenied()
    {
        _properties.Refused.Add("V2");
        var args = new ProjectUpdateArgs { Project = "Line1", Properties = [new() { Name = "EES.Version", Value = "V2" }] };
        BridgeErrorException error = Assert.Throws<BridgeErrorException>(() => Plan(args));
        Assert.Equal(ErrorReason.PolicyDenied, error.Error.Reason);
        Assert.Contains("not accepted", error.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_ClosedProperties_AreDenied()
    {
        foreach (int id in new[] { 10901, 10027, 10010 })
        { Assert.Equal(ErrorReason.PolicyDenied, Assert.Throws<BridgeErrorException>(() => Plan(Args((id, "x")))).Error.Reason); }
    }

    private static ProjectUpdateArgs Args(params (int Id, string Value)[] values) =>
        new() { Project = "Line1", Properties = [.. values.Select(v => new ProjectPropertyValue { Id = v.Id, Value = v.Value })] };

    private WritePlan Plan(ProjectUpdateArgs args) => (WritePlan)new ProjectUpdatePlanOperation(_catalog, _properties, new FakeTranslator()).Execute(args)!;

    private ProjectUpdateData Execute(ProjectUpdateArgs args) => (ProjectUpdateData)new ProjectUpdateExecuteOperation(_catalog, _properties, new FakeTranslator(), _transactions).Execute(args)!;

    private sealed class Properties : IProjectProperties
    {
        public Dictionary<string, string> Stored { get; } = new() { ["10015"] = "Old name", ["10016"] = "Old street", ["10011"] = "" };
        public List<string> Written { get; } = [];
        public Func<string, string> Stores { get; set; } = value => value;
        public HashSet<string> Refused { get; } = [];
        public string? Refusal(string projectPath, string key, string value) => Refused.Contains(value) ? "not accepted" : null;
        public string Read(string projectPath, string key) => Stored.GetValueOrDefault(key, string.Empty);
        public void Write(string projectPath, string key, string value)
        {
            Written.Add(key);
            Stored[key] = Stores(value);
        }
    }
}
