namespace EplanMcp.Host.Addin;

/// <summary>
/// The EPLAN processes install-addin looks at and starts. Production: <see cref="EplanProcesses"/>; tests fake EPLAN
/// completely, so no test ever starts EPLAN.exe.
/// </summary>
internal interface IEplanProcesses
{
    /// <summary>
    /// The process IDs of the EPLAN instances running in this Windows session. The registry entry EPLAN keeps for a
    /// running instance names the licence, not the variant (api-notes A1); only <see cref="CommandLine"/> may say it.
    /// </summary>
    public IReadOnlyList<int> Running();

    /// <summary>The command line of a running EPLAN, for its <c>/Variant:</c> switch (<see cref="EplanCommandLine"/>); null when it cannot be read.</summary>
    public string? CommandLine(int processId);

    /// <summary>Starts <paramref name="exe"/> with the raw <paramref name="arguments"/>; throws when it cannot.</summary>
    public IStartedEplan Start(string exe, string arguments);

    /// <summary>The EPLAN with <paramref name="processId"/> in this Windows session, to close it; null when there is none.</summary>
    public IStartedEplan? Attach(int processId);
}

/// <summary>An EPLAN install-addin started. Disposing it lets go of the process, which keeps running.</summary>
internal interface IStartedEplan : IDisposable
{
    public int Id { get; }

    public bool HasExited { get; }

    /// <summary>
    /// Forgets what was read about the process's windows. .NET's <c>Process</c> keeps the main window handle it first
    /// found, which early in EPLAN's start is the splash screen; a close request sent later without refreshing goes to
    /// that window and does nothing (live check, api-notes A23). Call it before every <see cref="CloseMainWindow"/>.
    /// </summary>
    public void Refresh();

    /// <summary>Asks EPLAN to close as the window's close button does; false when it has no enabled main window.</summary>
    public bool CloseMainWindow();

    /// <summary>Its visible top-level windows, for the closer to find what keeps EPLAN open (<see cref="HarmlessWindows"/>).</summary>
    public IReadOnlyList<EplanWindow> Windows();

    /// <summary>Asks one of its windows to close as that window's close button does; never forces anything.</summary>
    public void CloseWindow(EplanWindow window);
}
