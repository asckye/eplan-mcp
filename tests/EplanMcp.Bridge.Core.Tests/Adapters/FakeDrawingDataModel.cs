using Eplan.EplApi.Base;
using Eplan.EplApi.Base.Enums;
using Eplan.EplApi.DataModel.Graphics;

namespace Eplan.EplApi.DataModel;

internal class StorableObject
{
    public bool IsValid { get; set; } = true;
    public bool IsReadOnly { get; set; }
    public Project? Project { get; set; }
}

internal interface IWriteProtection
{
    public bool WriteProtected { get; }
}

internal class Placement(long oid, int type = 4) : StorableObject, IDisposable
{
    private Page _page = null!;
    private bool? _isPlaced;
    public Page Page { get { CheckNative?.Invoke(); return _page; } set { CheckNative?.Invoke(); _page = value; } }
    public bool IsPlaced { get { CheckNative?.Invoke(); return _isPlaced ?? _page is not null; } set { CheckNative?.Invoke(); _isPlaced = value; } }
    public Action? CheckNative { get; set; }
    private long _objectIdentifier = oid;
    public long ObjectIdentifier
    {
        get
        {
            CheckNative?.Invoke();
            return _objectIdentifier;
        }
        internal set => _objectIdentifier = value;
    }
    public string Prefix { get; set; } = "53";
    public int IdentifierType { get; set; } = type;
    public short DrawingOrder { get; set; } = 64;
    private PointD _location;
    public Exception? LocationError { get; set; }
    public PointD Location { get => LocationError is { } error ? throw error : _location; set => _location = value; }
    public virtual Pen Pen { get; set; }
    public Layer Layer { get; set; } = new() { Id = 0 };
    public int LayerId => Layer.Id;
    public Group? Group { get; set; }
    public PointD[] Bounds { get; set; } = [new(0, 0), new(10, 10)];
    public Exception? BoundsError { get; set; }
    // A85: newly created unplaced device functions use temporary IDs until commit.
    public string ToStringIdentifier() => $"{Prefix}/{IdentifierType}/{ObjectIdentifier}/{(this is Function { TemporaryIdentifier: true } ? 1 : 0)}";
    public PointD[] GetBoundingBox() => BoundsError is { } error ? throw error : Bounds;
    public void Remove() => Page.AllPlacements = Page.AllPlacements.Where(p => !ReferenceEquals(p, this)).ToArray();
    public void Dispose() => throw new InvalidOperationException("Borrowed placement must never be disposed.");
}

internal sealed class Block() : Placement(901)
{
    private string _name = "";
    public Exception? NameError { get; set; }
    public Exception? CountError { get; set; }
    public string Name { get => NameError is { } error ? throw error : _name; set => _name = value; }
    // A88: Block.Count excludes the optional symbol reference.
    public int Count => CountError is { } error ? throw error : SubPlacements.Count(member => member is not SymbolReference);
    public Exception? SubPlacementsError { get; set; }
    private Placement[] _subPlacements = [];
    public Placement[] SubPlacements { get => SubPlacementsError is { } error ? throw error : _subPlacements; private set => _subPlacements = value; }
    public void Create(Page page, Placement[] members)
    {
        // A88: Block.Create requires at least two members and allows at most one symbol reference.
        ArgumentOutOfRangeException.ThrowIfLessThan(members.Length, 2, nameof(members));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(members.Count(member => member is SymbolReference), 1, nameof(members));

        // A88/MacroGroupedPlacementTests: members acquire a shared new object number and block-relative locations.
        long memberId = page.AllPlacements.Concat(members).Append(this).Max(placement => placement.ObjectIdentifier) + 1;
        foreach (Placement member in members)
        {
            member.ObjectIdentifier = memberId;
            member.Location = new(member.Location.X - Location.X, member.Location.Y - Location.Y);
        }
        Page = page;
        SubPlacements = members;
        page.AllPlacements = [.. page.AllPlacements.Except(members), this];
    }
}

internal class Group(long oid, params Placement[] children) : Placement(oid)
{
    public Placement[] SubPlacements { get; protected set; } = children;
    public List<PointD> Moves { get; } = [];
    // M:Eplan.EplApi.DataModel.Group.Move: moves the whole group; the members keep their position relative to it.
    public void Move(PointD delta)
    {
        Moves.Add(delta);
        foreach (Placement member in SubPlacements)
        {
            if (member is Group inner)
            { inner.Move(delta); continue; }
            member.Location = new(member.Location.X + delta.X, member.Location.Y + delta.Y);
            if (member is Graphics.Line line)
            {
                line.StartPoint = new(line.StartPoint.X + delta.X, line.StartPoint.Y + delta.Y);
                line.EndPoint = new(line.EndPoint.X + delta.X, line.EndPoint.Y + delta.Y);
            }
        }
    }
}

internal interface IPropertyPlacementsContainer
{
    public PropertyPlacement[] PropertyPlacements { get; }
}

internal class SymbolReference(long oid) : GraphicalPlacement(oid, 17)
{
    public sealed class PropertyPlacementsSchema(string name) { public string Name { get; } = name; }
    public sealed class PropertyPlacementsSchemasList
    {
        public PropertyPlacementsSchema[] All { get; set; } = [];
        public Action<PropertyPlacementsSchema>? OnSelect { get; set; }
        private PropertyPlacementsSchema _selected = new("default");
        public PropertyPlacementsSchema Selected { get => _selected; set { _selected = value; OnSelect?.Invoke(value); } }
    }
    public PropertyPlacementsSchemasList PropertyPlacementsSchemas { get; } = new();
    private readonly BoxSymbolVariant _symbolVariant = new();
    public Exception? SymbolVariantReadError { get; set; }
    public BoxSymbolVariant SymbolVariant => SymbolVariantReadError is { } error ? throw error : _symbolVariant;
    public PinBase[] GraphicalConnectionPoints { get; set; } = [];
    public GraphicalConnection[] GraphicalConnections { get; set; } = [];
    public PropertyPlacement[] PropertyPlacements { get; set; } = [];
    public bool UseLocalPropertyPlacements { get; set; } = true;
    public int LocalCopies { get; private set; }
    public Action? BeforeLocalCopy { get; set; }
    public void SwitchLocalPropertyPlacements(bool useLocal)
    {
        Assert.True(useLocal);
        Assert.False(UseLocalPropertyPlacements);
        BeforeLocalCopy?.Invoke();
        PropertyPlacements = [.. PropertyPlacements.Select(p => new ContextPropertyPlacement(ObjectIdentifier, this)
        {
            IdentifierType = 17,
            Location = p.Location, Bounds = p is ContextPropertyPlacement ? p.Bounds : p.Bounds.Select(b => new PointD(b.X - Location.X, b.Y - Location.Y)).ToArray(), DisplayedId = p.DisplayedId,
            Height = p.Height, Justification = p.Justification, Pen = p.Pen, Layer = p.Layer, IsVisible = p.IsVisible,
            Display = p.Display, Contents = new(p.Contents.GetAsString()), Rotation = p.Rotation, IsDocked = p.IsDocked,
        })];
        UseLocalPropertyPlacements = true;
        LocalCopies++;
    }
    public static SymbolReference Create(object variant, Page page) => LocationBox.CreateBox(variant, page);
}

internal sealed class DynamicConnectionLine(long oid) : SymbolReference(oid);

internal sealed class PinBase
{
    public int Index { get; set; }
    public PointD Location { get; set; }
    public string Direction { get; set; } = "Right";
}

internal class FunctionBase(long oid) : SymbolReference(oid)
{
    private string _name = "+A1-K1";
    public int NameReads { get; private set; }
    public int NameWrites { get; private set; }
    public string Name
    {
        get { CheckNative?.Invoke(); NameReads++; return IsValid ? _name : throw new BaseException("S063001错误:无对象"); }
        set { CheckNative?.Invoke(); NameWrites++; _name = value; }
    }
}

internal partial class Function(long oid = 1) : FunctionBase(oid)
{
    public bool TemporaryIdentifier { get; set; }
    public bool AwaitingCommit { get; set; }
    private bool _main;
    public bool IsMainFunction { get { CheckNative?.Invoke(); return _main; } set { CheckNative?.Invoke(); _main = value; } }
    public int RemovedFromPage { get; private set; }
    /// <summary>Function.RemoveFromPage: the function leaves the page and stays in the project, not placed.</summary>
    public void RemoveFromPage() { CheckNative?.Invoke(); RemovedFromPage++; Remove(); IsPlaced = false; }
    private readonly FunctionPropertyList _properties = new();
    public FunctionPropertyList Properties { get { CheckNative?.Invoke(); return _properties; } }
    private MasterData.FunctionDefinition _definition = new();
    public MasterData.FunctionDefinition FunctionDefinition
    {
        get => _definition;
        set { _definition = value; FunctionCategory = value.FunctionCategory; }
    }
    public void Create(Page page, MasterData.SymbolVariant variant)
    {
        Page = page;
        UseLocalPropertyPlacements = false;
        SymbolVariant.Library = variant.SymbolLibraryName;
        SymbolVariant.Name = variant.SymbolName;
        SymbolVariant.Variant = variant.VariantNr;
        page.AllPlacements = [.. page.AllPlacements, this];
        // A13: page placement is immediate, but the finder sees the new function only after commit.
        Transaction.Current?.TrackCreatedFunction(this);
        if (this is EObjects.Terminal terminal)
        { EObjects.Terminal.OnCreate?.Invoke(terminal); }
    }
    public void SetSymbolVariant(MasterData.SymbolVariant variant, bool useLogicalDefinition)
    {
        Assert.False(useLogicalDefinition);
        SymbolVariant.Library = variant.SymbolLibraryName;
        SymbolVariant.Name = variant.SymbolName;
        SymbolVariant.Variant = variant.VariantNr;
    }
    public string? VisibleName { get; set; }
    private FunctionCategory _category = FunctionCategory.Terminal;
    public Exception? CategoryReadError { get; set; }
    public FunctionCategory FunctionCategory { get { if (CategoryReadError is { } error) { throw error; } return _category; } set => _category = value; }
    private ArticleReference[] _articleReferences = [];
    public ArticleReference[] ArticleReferences { get { CheckNative?.Invoke(); return _articleReferences; } set { CheckNative?.Invoke(); _articleReferences = value; } }
    public Function[] SubFunctions { get; set; } = [];
    public Function? ParentFunction { get; set; }
    private Pin[] _pins = [];
    public Exception? PinsReadError { get; set; }
    public Pin[] Pins { get => PinsReadError is { } error ? throw error : _pins; set => _pins = value; }
    public Action<Function>? OnAssign { get; set; }
    public void Assign(Function target) => OnAssign!(target);
}

internal sealed class PlotFrame(params Placement[] children)
{
    public Placement[] SubPlacements { get; } = children;
    public PointD Size { get; set; } = new(420, 297);
    /// <summary>The evaluation grid properties (A145); empty values by default, as a frame without a grid.</summary>
    public Dictionary<string, string> Grid { get; } = new(StringComparer.Ordinal);
    public Dictionary<int, string> RowHeights { get; } = [];
    public Dictionary<int, string> ColumnWidths { get; } = [];
    public PlotFramePropertyList Properties => new(this);
}

internal sealed class PlotFramePropertyList(PlotFrame frame) : IDisposable
{
    private PropertyValue Value(string name) => new(frame.Grid.TryGetValue(name, out string? text) ? text : string.Empty);
    public PropertyValue FRAME_EVALUATION_AREA_START_POINT_X => Value("x");
    public PropertyValue FRAME_EVALUATION_AREA_START_POINT_Y => Value("y");
    public PropertyValue FRAME_AREA_X => Value("width");
    public PropertyValue FRAME_AREA_Y => Value("height");
    public PropertyValue FRAME_POSITIONSIZE => new(string.Empty) { Items = frame.RowHeights };
    public PropertyValue FRAME_PATHSIZE => new(string.Empty) { Items = frame.ColumnWidths };
    public void Dispose() { }
}

internal sealed class Page : StorableObject, IWriteProtection, IDisposable
{
    public ReportBlock? ReportBlock { get; set; }
    public bool WriteProtected { get; set; }
    public DocumentTypeManager.DocumentType PageType { get; set; } = DocumentTypeManager.DocumentType.Circuit;
    public string Name { get; set; } = "+A1/1";
    private double _gridSize = 4;
    public Exception? GridError { get; set; }
    public double GridSize { get => GridError is { } error ? throw error : _gridSize; set => _gridSize = value; }
    public PointD StoredSize { get; set; } = new(420, 297);
    public Exception? SizeError { get; set; }
    public PointD Size => SizeError is { } error ? throw error : StoredSize;
    private PlotFrame? _frame;
    public Exception? FrameError { get; set; }
    public PlotFrame? PlotFrame { get => FrameError is { } error ? throw error : _frame; set => _frame = value; }
    private Placement[] _placements = [];
    public Func<Placement[]>? FindPlacements { get; set; }
    public Placement[] AllPlacements { get => FindPlacements?.Invoke() ?? _placements; set => _placements = value; }
    public Action? AfterGraphicCreate { get; set; }
    public void Dispose() => throw new InvalidOperationException("Borrowed page must never be disposed.");
}

internal sealed class Layer : IDisposable
{
    public int Id { get; set; }
    public string Name { get; set; } = "EPLAN100";
    public bool isPrinted { get; set; } = true;
    public MultiLangString Description { get; set; } = new();
    public void Dispose() { }
}
internal sealed class LayerTable { public Layer[] Layers { get; set; } = [new() { Id = 0 }, new() { Id = 3 }]; }

internal sealed class Project(params Page[] pages) : StorableObject
{
    public Action<int, string, FunctionPropertyList, FunctionPropertyList>? ParseName { get; set; }
    public void ParseNameAndProps(int category, string name, FunctionPropertyList parsed, FunctionPropertyList additional) => ParseName!(category, name, parsed, additional);
    public bool Locked { get; private set; }
    public void LockAllObjects() { EplanMcp.Bridge.Core.Tests.Adapters.FakeMoveNative.EndTransaction = EndTransaction; Locked = true; EplanMcp.Bridge.Core.Tests.Adapters.FakeMoveNative.Calls.Add("LockAll"); }
    public Action? EndTransaction { get; set; }
    public string ProjectFullName { get; set; } = "project";
    public Page[] Pages { get; } = pages;
    public LayerTable LayerTable { get; } = new();
    public string Display { get; set; } = "zh_CN;";
    public Exception? DisplayError { get; set; }
    public Function[] UnplacedFunctions { get; set; } = [];
    public bool RejectUnfilteredFunctions { get; set; }
    public bool OmitTerminalsFromFunctions { get; set; }
    public Func<FunctionsFilter?, Function[]>? FindFunctions { get; set; }
    public List<(string? Name, bool Exact, FunctionCategory? Category)> FunctionQueries { get; } = [];
    public MasterData.SymbolLibrary[] SymbolLibraries { get; set; } =
        [new() { Name = "SPECIAL", Symbols = [new() { Type = MasterData.Symbol.SymbolType.CableDefinitionLine, Variants = [new()] }, new() { Name = "TDEF", Variants = [new() { SymbolLibraryName = "SPECIAL", SymbolName = "TDEF" }] }] }];
    public MasterData.FunctionDefinitionLibrary FunctionDefinitionLibrary { get; } = new();
    public Func<Connection[]>? FindConnections { get; set; }
}

internal static class DocumentTypeManager
{
    public enum DocumentType { Circuit, CircuitSingleLine, Graphics, TableOfContents, Overview }
}

internal sealed class DMObjectsFinder(Project project) : IDisposable
{
    public EObjects.TerminalStrip[] GetTerminalStrips(object? filter) => [.. project.Pages.SelectMany(p => p.AllPlacements).OfType<EObjects.TerminalStrip>()];
    public EObjects.Terminal[] GetTerminals(FunctionsFilter? filter) =>
        [.. project.Pages.SelectMany(p => p.AllPlacements).Concat(project.UnplacedFunctions).OfType<EObjects.Terminal>()
            .Where(f => (filter?.Name is not { } name || (filter.ExactNameMatching ? f.Name == name : f.Name.StartsWith(name, StringComparison.Ordinal)))
                && (filter?.Page is null || f.Page == filter.Page))];
    public Function[] GetFunctions(FunctionsFilter? filter)
    {
        Assert.False(project.RejectUnfilteredFunctions && filter is null, "A whole-project function scan is forbidden for this read.");
        project.FunctionQueries.Add((filter?.Name, filter?.ExactNameMatching ?? false, filter?.FunctionCategory));
        if (project.FindFunctions is { } find)
        { return [.. find(filter).Where(f => !f.AwaitingCommit)]; }
        IEnumerable<Function> functions = project.Pages.SelectMany(p => p.AllPlacements).OfType<Function>().Concat(project.UnplacedFunctions);
        return [.. functions.Where(f => !f.AwaitingCommit && (filter?.Name is not { } name || (filter.ExactNameMatching ? f.Name == name : f.Name.StartsWith(name, StringComparison.Ordinal)))
            && (filter?.FunctionCategory is not { } category || f.FunctionCategory == category)
            && (filter?.Page is null || f.Page == filter.Page)
            && !(project.OmitTerminalsFromFunctions && f is EObjects.Terminal))];
    }
    public Connection[] GetConnections(object? filter) => project.FindConnections?.Invoke() ?? [];
    // A11: a full-name prefix matches page names case-sensitively.
    public Page[] GetPages(PagesFilter filter) => [.. project.Pages.Where(p => p.Name.StartsWith(filter.Name, StringComparison.Ordinal))];
    public void Dispose() { }
}

internal sealed class PagesFilter : IDisposable
{
    public string Name { get; set; } = string.Empty;
    public bool ExactNameMatching { get; set; }
    public void Dispose() { }
}

internal sealed class AnyPropertyId(int id) : IDisposable
{
    public int AsInt { get; } = id;
    public static implicit operator AnyPropertyId(int id) => new(id);
    public void Dispose() { }
}
