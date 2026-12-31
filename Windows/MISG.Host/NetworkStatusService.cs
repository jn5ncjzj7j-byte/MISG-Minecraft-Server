using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace MISG.Host;

public static class NetworkStatusService
{
    private static readonly Regex TunnelAddressPattern = new(@"(?<![A-Za-z0-9.-])((?:[A-Za-z0-9-]+\.)+[A-Za-z]{2,}):(\d{2,5})(?!\d)", RegexOptions.Compiled);

    public static string? GetLocalAddress()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(item => item.OperationalStatus == OperationalStatus.Up &&
                    item.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                    item.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .SelectMany(item => item.GetIPProperties().UnicastAddresses)
                .Where(item => item.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !IPAddress.IsLoopback(item.Address) &&
                    !item.Address.ToString().StartsWith("169.254.", StringComparison.Ordinal))
                .Select(item => item.Address.ToString())
                .FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    public static int? GetServerPort(string directory, string edition)
    {
        var defaultPort = edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase) ? 19132 : 25565;
        if (string.IsNullOrWhiteSpace(directory))
            return defaultPort;

        var path = Path.Combine(directory, "server.properties");
        if (!File.Exists(path))
            return defaultPort;

        try
        {
            foreach (var line in File.ReadLines(path))
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("server-port=", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(trimmed[(trimmed.IndexOf('=') + 1)..], out var port) &&
                    port is > 0 and <= 65535)
                    return port;
            }
        }
        catch
        {
        }

        return defaultPort;
    }

    public static string? GetPlayitTunnelAddress()
    {
        var logDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "playit_gg",
            "logs");
        if (!Directory.Exists(logDirectory))
            return null;

        try
        {
            var latestLogs = Directory.EnumerateFiles(logDirectory, "*", SearchOption.TopDirectoryOnly)
                .Select(path => new FileInfo(path))
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .Take(5);

            foreach (var file in latestLogs)
            {
                var lines = File.ReadLines(file.FullName).Reverse().Take(2000);
                foreach (var line in lines)
                {
                    if (!line.Contains("tunnel", StringComparison.OrdinalIgnoreCase) &&
                        !line.Contains("connected", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var matches = TunnelAddressPattern.Matches(line);
                    if (matches.Count > 0)
                        return matches[^1].Value;
                }
            }
        }
        catch
        {
        }

        return null;
    }
}
