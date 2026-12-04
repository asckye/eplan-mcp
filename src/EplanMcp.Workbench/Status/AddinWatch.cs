using System.Diagnostics;
using EplanMcp.Workbench.Commands;

namespace EplanMcp.Workbench.Status;

/// <summary>An EPLAN that is running without the add-in: its process and, when its command line says, its variant.</summary>
internal sealed record AddinMissing(int ProcessId, string? Variant);

/// <summary>An EPLAN process in this session and when it started (null when Windows would not say).</summary>
internal sealed record EplanProcess(int Id, DateTimeOffset? Started);

/// <summary>
/// Notices an EPLAN that runs without the add-in, and registers the add-in for its variant once every EPLAN is closed
/// (owner, 2026-12-04, after a VM where "register" took every installed variant and stopped at one without a licence).
/// The variant that was started is one with a licence, so it is the one to register; nobody has to guess.
/// <list type="bullet">
/// <item>Every <see cref="Poll"/> it lists the EPLAN processes itself (no Host run). It asks the Host's
/// <c>addin-variants</c> once about a new EPLAN and again once that EPLAN has run for <see cref="Grace"/>, at most every
/// <see cref="Recheck"/>: the Host reads each EPLAN's <c>/Variant:</c> switch, whether its Bridge pipe is up, and which
/// variants are registered.</item>
/// <item>An EPLAN whose pipe is up is settled. One without is reported once through <see cref="Missing"/>: at once when
/// its variant has no registration on record (the add-in cannot load), else after the grace (EPLAN may be slow to
/// start, or wait at a sign-in).</item>
/// <item><see cref="RegisterAfterClose"/> keeps a variant; once no EPLAN runs, <see cref="Due"/> hands them over to be
/// registered (install-addin refuses while any EPLAN runs).</item>
/// <item>While <c>busy</c> says a registration runs, the EPLAN it starts are none of the watch's business.</item>
/// </list>
/// </summary>
internal sealed class AddinWatch(Func<CancellationToken, Task<AddinVariants>> state, Func<IReadOnlyList<EplanProcess>> eplans, Func<bool> busy, TimeProvider time)
{
    public static readonly TimeSpan Poll = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan Recheck = TimeSpan.FromSeconds(15);

    /// <summary>Longer than install-addin's own wait for the add-in to load (two minutes).</summary>
    public static readonly TimeSpan Grace = TimeSpan.FromMinutes(3);

    private readonly Dictionary<int, DateTimeOffset> _seen = [];
    private readonly HashSet<int> _settled = [];
    private readonly HashSet<int> _askedAbout = [];
    private readonly List<string> _pending = [];
    private DateTimeOffset? _asked;
    private bool _ticking;

    /// <summary>An EPLAN found without the add-in, once per process.</summary>
    public event Action<AddinMissing>? Missing;

    /// <summary>No EPLAN runs any more and variants wait: register these (the list is cleared).</summary>
    public event Action<IReadOnlyList<string>>? Due;

    /// <summary>Raised when <see cref="Pending"/> changes.</summary>
    public event Action? PendingChanged;

    /// <summary>The variants to register once every EPLAN is closed.</summary>
    public IReadOnlyList<string> Pending => _pending;

    public void RegisterAfterClose(string variant)
    {
        if (!_pending.Contains(variant, StringComparer.OrdinalIgnoreCase))
        {
            _pending.Add(variant);
            PendingChanged?.Invoke();
        }
    }

    public void CancelPending()
    {
        if (_pending.Count > 0)
        {
            _pending.Clear();
            PendingChanged?.Invoke();
        }
    }

    /// <summary>One look; the caller runs it every <see cref="Poll"/>. Never throws for the Host: it looks again later.</summary>
    public async Task TickAsync(CancellationToken cancellationToken)
    {
        if (_ticking)
        {
            return;
        }

        _ticking = true;
        try
        {
            await LookAsync(cancellationToken).ConfigureAwait(true);
        }
        finally
        {
            _ticking = false;
        }
    }

    private async Task LookAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        IReadOnlyList<EplanProcess> running = eplans();
        foreach (int gone in _seen.Keys.Where(id => running.All(p => p.Id != id)).ToList())
        {
            _seen.Remove(gone);
            _settled.Remove(gone);
            _askedAbout.Remove(gone);
        }

        if (busy())
        {
            // A registration starts and closes EPLAN itself; what it leaves open, it reports on its own.
            foreach (EplanProcess eplan in running)
            {
                _seen[eplan.Id] = eplan.Started ?? now;
                _settled.Add(eplan.Id);
            }

            return;
        }

        if (running.Count == 0)
        {
            if (_pending.Count > 0)
            {
                string[] due = [.. _pending];
                _pending.Clear();
                PendingChanged?.Invoke();
                Due?.Invoke(due);
            }

            return;
        }

        foreach (EplanProcess eplan in running)
        {
            _seen.TryAdd(eplan.Id, eplan.Started ?? now);
        }

        // Asked once about a new EPLAN, then again only after its grace: before that nothing more can be said.
        if (!running.Any(p => !_settled.Contains(p.Id) && (!_askedAbout.Contains(p.Id) || now - _seen[p.Id] >= Grace)) || (_asked is { } asked && now - asked < Recheck))
        {
            return;
        }

        AddinVariants answer;
        try
        {
            _asked = now;
            answer = await state(cancellationToken).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is HostCommandException or OperationCanceledException)
        {
            return;
        }

        foreach (RunningEplan eplan in answer.Running)
        {
            if (_settled.Contains(eplan.ProcessId) || !_seen.TryGetValue(eplan.ProcessId, out DateTimeOffset started))
            {
                continue;
            }

            _askedAbout.Add(eplan.ProcessId);
            if (eplan.AddinLoaded)
            {
                _settled.Add(eplan.ProcessId);
            }
            else if (now - started >= Grace || (eplan.Variant is { } variant && !answer.Registered.Contains(variant, StringComparer.OrdinalIgnoreCase)))
            {
                _settled.Add(eplan.ProcessId);
                Missing?.Invoke(new(eplan.ProcessId, eplan.Variant));
            }
        }
    }

    /// <summary>The EPLAN.exe processes in this Windows session, with their start time where Windows gives it.</summary>
    public static IReadOnlyList<EplanProcess> Running()
    {
        using Process current = Process.GetCurrentProcess();
        Process[] processes = Process.GetProcessesByName("EPLAN");
        try
        {
            return [.. processes.Where(p => p.SessionId == current.SessionId).Select(p => new EplanProcess(p.Id, Started(p)))];
        }
        finally
        {
            foreach (Process process in processes)
            {
                process.Dispose();
            }
        }
    }

    private static DateTimeOffset? Started(Process process)
    {
        try
        {
            return new DateTimeOffset(process.StartTime);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            return null; // elevated or gone: counted from when the watch first saw it
        }
    }
}
