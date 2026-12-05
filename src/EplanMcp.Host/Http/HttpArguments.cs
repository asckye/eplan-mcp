using System.Globalization;
using System.Net;
using System.Net.Sockets;
using EplanMcp.Host.Tools;

namespace EplanMcp.Host.Http;

/// <summary>serve --http: the address, port, pinned EPLAN process and tool profile; null profile means config.json's httpProfile, else full (ADR-0070).</summary>
internal sealed record HttpArguments(IPAddress Address, int Port, int? ProcessId, ToolProfile? Profile = null)
{
    public static HttpArguments? Parse(string[] options)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < options.Length; i++)
        {
            string option = options[i];
            if (option == "--http" ? !values.TryAdd(option, string.Empty)
                : option is not ("--address" or "--port" or "--process" or "--profile") || ++i >= options.Length || !values.TryAdd(option, options[i]))
            {
                return null;
            }
        }

        return values.ContainsKey("--http") && values.TryGetValue("--address", out string? address)
            && IPAddress.TryParse(address, out IPAddress? ip) && ip.ToString() == address && ip.AddressFamily == AddressFamily.InterNetwork && !ip.Equals(IPAddress.Any)
            && int.TryParse(values.GetValueOrDefault("--port", "8766"), NumberStyles.None, CultureInfo.InvariantCulture, out int port) && port is > 0 and <= 65535
            && int.TryParse(values.GetValueOrDefault("--process", "0"), NumberStyles.None, CultureInfo.InvariantCulture, out int pid)
            && (!values.ContainsKey("--process") || pid > 0)
            && ParseProfile(values.GetValueOrDefault("--profile"), out ToolProfile? profile)
            ? new(ip, port, pid == 0 ? null : pid, profile) : null;
    }

    /// <summary>The HTTP profiles: full, drawing or core; discovery's dispatchers are for stdio clients only.</summary>
    internal static bool ParseProfile(string? value, out ToolProfile? profile)
    {
        profile = value switch { "full" => ToolProfile.Full, "drawing" => ToolProfile.Drawing, "core" => ToolProfile.Core, _ => null };
        return value is null || profile is not null;
    }
}
