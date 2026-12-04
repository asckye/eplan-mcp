using EplanMcp.Workbench.Commands;
using EplanMcp.Workbench.Status;

namespace EplanMcp.Workbench.Tests.Status;

/// <summary>
/// The add-in watch over a fake process list, a fake <c>addin-variants</c> and a clock that only moves when told. No
/// EPLAN is looked for and no Host is run.
/// </summary>
[Trait("Size", "Small")]
public sealed class AddinWatchTests
{
    private static readonly DateTimeOffset _start = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);
    private readonly Clock _clock = new(_start);
    private readonly List<EplanProcess> _eplans = [];
    private readonly List<RunningEplan> _running = [];
    private readonly List<string> _registered = [];
    private readonly List<AddinMissing> _missing = [];
    private readonly List<IReadOnlyList<string>> _due = [];
    private bool _busy;
    private bool _hostFails;
    private int _asked;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private AddinWatch Watch()
    {
        var watch = new AddinWatch(_ =>
        {
            _asked++;
            return _hostFails
                ? Task.FromException<AddinVariants>(new HostCommandException(HostFailure.TimedOut, "Timeout"))
                : Task.FromResult(new AddinVariants(2, ["CPM", "Electric P8", "Pro Panel"], [.. _registered], [.. _running]));
        }, () => [.. _eplans], () => _busy, _clock);
        watch.Missing += _missing.Add;
        watch.Due += _due.Add;
        return watch;
    }

    private void Runs(int id, string? variant, bool loaded, DateTimeOffset? started = null)
    {
        _eplans.Add(new(id, started ?? _clock.GetUtcNow()));
        _running.Add(new(id, variant, loaded));
    }

    [Fact]
    public async Task AnEplanOfAVariantWithoutRegistration_IsReportedAtOnce_AndOnlyOnce()
    {
        // The VM, 2026-12-04: Electric P8 started on a machine where nothing was registered yet.
        AddinWatch watch = Watch();
        Runs(5292, "Electric P8", loaded: false);

        await watch.TickAsync(Token);
        _clock.Advance(AddinWatch.Grace * 2);
        await watch.TickAsync(Token);

        Assert.Equal([new AddinMissing(5292, "Electric P8")], _missing);
        Assert.Equal(1, _asked);
    }

    [Fact]
    public async Task AnEplanOfARegisteredVariant_HasItsGraceBeforeItIsReported()
    {
        _registered.Add("Electric P8");
        AddinWatch watch = Watch();
        Runs(5292, "Electric P8", loaded: false);

        await watch.TickAsync(Token);
        _clock.Advance(AddinWatch.Grace - TimeSpan.FromSeconds(1));
        await watch.TickAsync(Token);
        Assert.Empty(_missing);
        Assert.Equal(1, _asked); // nothing more to learn before the grace ends

        _clock.Advance(TimeSpan.FromSeconds(1));
        await watch.TickAsync(Token);
        Assert.Equal([new AddinMissing(5292, "Electric P8")], _missing);
    }

    [Fact]
    public async Task AnEplanWithTheAddin_IsNeverReported_AndNotAskedAboutAgain()
    {
        _registered.Add("Pro Panel");
        AddinWatch watch = Watch();
        Runs(888, "Pro Panel", loaded: true);

        for (int i = 0; i < 5; i++)
        {
            await watch.TickAsync(Token);
            _clock.Advance(AddinWatch.Grace);
        }

        Assert.Empty(_missing);
        Assert.Equal(1, _asked);
    }

    [Fact]
    public async Task AnEplanOfUnknownVariant_IsReportedAfterItsGraceWithoutAVariant()
    {
        AddinWatch watch = Watch();
        Runs(4000, null, loaded: false, started: _start - AddinWatch.Grace);

        await watch.TickAsync(Token);

        Assert.Equal([new AddinMissing(4000, null)], _missing);
    }

    [Fact]
    public async Task WhileARegistrationRuns_TheEplanItStartsIsNoneOfTheWatchsBusiness()
    {
        AddinWatch watch = Watch();
        _busy = true;
        Runs(4000, "CPM", loaded: false);

        await watch.TickAsync(Token);
        _busy = false;
        _clock.Advance(AddinWatch.Grace);
        await watch.TickAsync(Token);

        Assert.Empty(_missing);
        Assert.Equal(0, _asked);
    }

    [Fact]
    public async Task AFailingHost_IsAskedAgainOnlyAfterTheRecheck()
    {
        AddinWatch watch = Watch();
        Runs(5292, "Electric P8", loaded: false);
        _hostFails = true;

        await watch.TickAsync(Token);
        await watch.TickAsync(Token);
        Assert.Equal(1, _asked);

        _hostFails = false;
        _clock.Advance(AddinWatch.Recheck);
        await watch.TickAsync(Token);
        Assert.Equal(2, _asked);
        Assert.Single(_missing);
    }

    [Fact]
    public async Task VariantsChosenForAfterClose_AreDueOnceEveryEplanIsClosed()
    {
        AddinWatch watch = Watch();
        int changes = 0;
        watch.PendingChanged += () => changes++;
        Runs(5292, "Electric P8", loaded: false);
        Runs(888, "Pro Panel", loaded: true);
        await watch.TickAsync(Token);

        watch.RegisterAfterClose("Electric P8");
        watch.RegisterAfterClose("electric p8");
        Assert.Equal(["Electric P8"], watch.Pending);

        _eplans.RemoveAt(0);
        await watch.TickAsync(Token);
        Assert.Empty(_due); // the other EPLAN still runs, and install-addin refuses while any does

        _eplans.Clear();
        _busy = true;
        await watch.TickAsync(Token);
        Assert.Empty(_due);

        _busy = false;
        await watch.TickAsync(Token);
        await watch.TickAsync(Token);
        Assert.Equal([["Electric P8"]], _due);
        Assert.Empty(watch.Pending);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void CancelPending_EmptiesTheList()
    {
        AddinWatch watch = Watch();
        watch.RegisterAfterClose("Electric P8");

        watch.CancelPending();

        Assert.Empty(watch.Pending);
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
