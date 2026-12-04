using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace EplanMcp.Host.Addin;

/// <summary>
/// The variant of a running EPLAN, from its command line. EPLAN's shortcuts start it as <c>EPLAN.exe /Variant:"Electric P8"</c>,
/// and the Bridge reads its variant from that switch too (api-notes A1 and the environment notes): the registry entry of a
/// running instance names the licence, not the variant, so the command line is the one place that says it from outside.
/// A variant that was started is one with a licence, so it is the one worth registering (owner, 2026-12-04).
/// </summary>
internal static partial class EplanCommandLine
{
    /// <summary>
    /// The installed variant named by the <c>/Variant:</c> switch of <paramref name="commandLine"/>, under the folder's
    /// spelling; null when there is no switch or it names no installed variant (an EPLAN started without a shortcut).
    /// </summary>
    public static string? Variant(string? commandLine, IReadOnlyList<string> installed)
    {
        if (commandLine is null || Switch().Match(commandLine) is not { Success: true } match)
        {
            return null;
        }

        string named = (match.Groups["quoted"].Success ? match.Groups["quoted"].Value : match.Groups["bare"].Value).Trim();
        return installed.FirstOrDefault(v => v.Equals(named, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The command line of <paramref name="processId"/>, or null when it cannot be read: the process is gone, runs elevated
    /// while this one does not, or belongs to another user. Reads only; never used by tests.
    /// </summary>
    public static string? Of(int processId)
    {
        nint process = OpenProcess(QueryLimitedInformation, false, (uint)processId);
        if (process == 0)
        {
            return null;
        }

        try
        {
            int status = NtQueryInformationProcess(process, ProcessCommandLineInformation, 0, 0, out uint length);
            if (status != InfoLengthMismatch || length == 0)
            {
                return null;
            }

            nint buffer = Marshal.AllocHGlobal((int)length);
            try
            {
                if (NtQueryInformationProcess(process, ProcessCommandLineInformation, buffer, length, out _) != 0)
                {
                    return null;
                }

                // A UNICODE_STRING: Length in bytes, MaximumLength, then the pointer to the text right after it.
                ushort bytes = (ushort)Marshal.ReadInt16(buffer);
                nint text = Marshal.ReadIntPtr(buffer, nint.Size);
                return text == 0 ? null : Marshal.PtrToStringUni(text, bytes / 2);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        finally
        {
            CloseHandle(process);
        }
    }

    private const uint QueryLimitedInformation = 0x1000;
    private const int ProcessCommandLineInformation = 60;
    private const int InfoLengthMismatch = unchecked((int)0xC0000004);

    [GeneratedRegex("""/Variant:(?:"(?<quoted>[^"]*)"|(?<bare>\S+))""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Switch();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint processId);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint handle);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(nint process, int informationClass, nint information, uint length, out uint returnLength);
}
