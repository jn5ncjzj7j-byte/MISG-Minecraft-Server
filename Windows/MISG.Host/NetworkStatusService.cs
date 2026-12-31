using System.IO.Pipes;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace MISG.Host;

public static class NetworkStatusService
{
    private const string PlayitPipeName = "playitd-system";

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

    public static PlayitTunnelStatus GetPlayitTunnelStatus(int? localPort = null)
    {
        try
        {
            return GetPlayitTunnelAddressAsync(localPort).GetAwaiter().GetResult();
        }
        catch
        {
            return new PlayitTunnelStatus(false, null);
        }
    }

    private static async Task<PlayitTunnelStatus> GetPlayitTunnelAddressAsync(int? localPort)
    {
        using var pipe = new NamedPipeClientStream(".", PlayitPipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await pipe.ConnectAsync(1500);

        using var reader = new StreamReader(pipe, Encoding.UTF8, false, 4096, true);
        using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, true)
        {
            AutoFlush = true
        };

        var helloLine = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(2));
        if (string.IsNullOrWhiteSpace(helloLine))
            return new PlayitTunnelStatus(false, null);

        using var hello = JsonDocument.Parse(helloLine);
        var protocol = hello.RootElement.GetProperty("data").GetProperty("protocol");
        var ipcVersion = protocol.GetProperty("ipc_version").GetInt32();
        if (ipcVersion < 1)
            return new PlayitTunnelStatus(false, null);

        var supportsLifecycle = protocol.GetProperty("capabilities").EnumerateArray()
            .Any(item => string.Equals(item.GetString(), "lifecycle_state", StringComparison.Ordinal));
        if (!supportsLifecycle)
            return new PlayitTunnelStatus(false, null);

        var request = JsonSerializer.Serialize(new
        {
            ipc_version = ipcVersion,
            request_id = 1,
            request = new { type = "get_state" }
        });
        await writer.WriteLineAsync(request).WaitAsync(TimeSpan.FromSeconds(2));

        var responseLine = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(2));
        if (string.IsNullOrWhiteSpace(responseLine))
            return new PlayitTunnelStatus(false, null);

        using var responseDocument = JsonDocument.Parse(responseLine);
        var envelope = responseDocument.RootElement.GetProperty("data");
        if (envelope.GetProperty("request_id").GetInt32() != 1)
            return new PlayitTunnelStatus(false, null);

        var response = envelope.GetProperty("response");
        if (!string.Equals(response.GetProperty("type").GetString(), "state", StringComparison.Ordinal))
            return new PlayitTunnelStatus(false, null);

        var lifecycle = response.GetProperty("data");
        if (!string.Equals(lifecycle.GetProperty("state").GetString(), "running", StringComparison.Ordinal))
            return new PlayitTunnelStatus(false, null);

        var agentState = lifecycle.GetProperty("data");
        if (!agentState.TryGetProperty("tunnels", out var tunnels) || tunnels.ValueKind != JsonValueKind.Array)
            return new PlayitTunnelStatus(false, null);

        var activeTunnels = tunnels.EnumerateArray()
            .Where(tunnel =>
                !tunnel.TryGetProperty("is_disabled", out var disabled) || disabled.ValueKind != JsonValueKind.True)
            .Select(tunnel => new
            {
                Address = tunnel.TryGetProperty("display_address", out var address) ? address.GetString() : null,
                Destination = tunnel.TryGetProperty("destination", out var destination) ? destination.GetString() : null
            })
            .Where(tunnel => !string.IsNullOrWhiteSpace(tunnel.Address))
            .ToList();

        if (localPort is int expectedPort)
        {
            var matchingTunnel = activeTunnels.FirstOrDefault(tunnel => GetDestinationPort(tunnel.Destination) == expectedPort);
            if (matchingTunnel is not null)
                return new PlayitTunnelStatus(true, matchingTunnel.Address);
        }

        return new PlayitTunnelStatus(true, activeTunnels.FirstOrDefault()?.Address);
    }

    public sealed record PlayitTunnelStatus(bool IsAvailable, string? Address);

    private static int? GetDestinationPort(string? destination)
    {
        if (string.IsNullOrWhiteSpace(destination))
            return null;
        var separator = destination.LastIndexOf(':');
        if (separator < 0 || separator == destination.Length - 1)
            return null;
        return int.TryParse(destination[(separator + 1)..], out var port) && port is > 0 and <= 65535
            ? port
            : null;
    }
}
