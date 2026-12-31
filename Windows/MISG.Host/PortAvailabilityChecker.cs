using System.Net;
using System.Net.Sockets;

namespace MISG.Host;

public static class PortAvailabilityChecker
{
    public static void EnsureAvailable(ServerProfile profile, string directory)
    {
        if (profile.Edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase))
        {
            var ipv4Port = ReadPort(directory, "server-port", 19132);
            var ipv6Port = ReadPort(directory, "server-portv6", 19133);
            EnsureUdpPortAvailable(ipv4Port, "Bedrock IPv4");
            if (ipv6Port != ipv4Port)
                EnsureUdpPortAvailable(ipv6Port, "Bedrock IPv6");
            return;
        }

        var port = ReadPort(directory, "server-port", 25565);
        var listener = new TcpListener(IPAddress.Any, port);
        try
        {
            listener.Start();
        }
        catch (SocketException)
        {
            throw new InvalidOperationException("TCP port " + port + " is already in use. Change server-port in server.properties or stop the other application.");
        }
        finally
        {
            listener.Stop();
        }

        if (profile.BedrockCrossplayEnabled)
            EnsureUdpPortAvailable(19132, "Geyser");
    }

    private static void EnsureUdpPortAvailable(int port, string service)
    {
        using (var ipv4 = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
        {
            try
            {
                ipv4.Bind(new IPEndPoint(IPAddress.Any, port));
            }
            catch (SocketException)
            {
                throw new InvalidOperationException("UDP port " + port + " for " + service + " is already in use. Change the matching port in server.properties or stop the other application.");
            }
        }

        using var ipv6 = new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, ProtocolType.Udp);
        ipv6.DualMode = false;
        try
        {
            ipv6.Bind(new IPEndPoint(IPAddress.IPv6Any, port));
        }
        catch (SocketException ex) when (ex.SocketErrorCode is SocketError.AddressFamilyNotSupported or SocketError.ProtocolNotSupported)
        {
        }
        catch (SocketException)
        {
            throw new InvalidOperationException("UDP port " + port + " for " + service + " is already in use on IPv6. Change the matching port in server.properties or stop the other application.");
        }
    }

    private static int ReadPort(string directory, string key, int fallback)
    {
        var path = Path.Combine(directory, "server.properties");
        if (!File.Exists(path))
            return fallback;

        var line = File.ReadLines(path).FirstOrDefault(value =>
            value.TrimStart().StartsWith(key + "=", StringComparison.OrdinalIgnoreCase));
        if (line is null ||
            !int.TryParse(line[(line.IndexOf('=') + 1)..].Trim(), out var port) ||
            port is < 1 or > 65535)
            return fallback;

        return port;
    }
}
