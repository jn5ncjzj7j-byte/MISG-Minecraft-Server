using System.Collections.Concurrent;
using System.Diagnostics;

namespace MISG.Host;

public static class PlayitAgentService
{
    private const string ServiceName = "playitd";
    private static readonly ConcurrentDictionary<int, byte> MonitoredProcesses = new();

    public static bool IsServiceInstalled()
    {
        using var process = CreateScProcess("query " + ServiceName);
        process.Start();
        process.WaitForExit(10000);
        if (!process.HasExited)
        {
            process.Kill(true);
            return false;
        }
        return process.ExitCode == 0;
    }

    public static bool IsServiceRunning()
    {
        using var process = CreateScProcess("query " + ServiceName);
        process.Start();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(10000);
        return process.ExitCode == 0 && output.Contains("RUNNING", StringComparison.OrdinalIgnoreCase);
    }

    public static bool EnsureServiceRunning()
    {
        if (!IsServiceInstalled())
            return false;

        if (IsServiceRunning())
            return true;

        using (var start = CreateScProcess("start " + ServiceName))
        {
            start.Start();
            start.WaitForExit(15000);
            if (!start.HasExited)
            {
                start.Kill(true);
                return false;
            }
        }

        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (IsServiceRunning())
                return true;
            Thread.Sleep(500);
        }

        return false;
    }

    public static bool ConnectIfInstalled(int? localPort = null)
    {
        if (!EnsureServiceRunning())
            return false;

        var agentPath = Path.Combine(PortablePaths.Root, "tools", "playit", "playit-gui.exe");
        if (!File.Exists(agentPath))
            return false;

        var processName = Path.GetFileNameWithoutExtension(agentPath);
        var process = Process.GetProcessesByName(processName).FirstOrDefault();
        if (process is null)
        {
            process = Process.Start(new ProcessStartInfo
            {
                FileName = agentPath,
                WorkingDirectory = Path.GetDirectoryName(agentPath)!,
                UseShellExecute = true
            });
        }

        if (process is null)
            return false;

        MonitorAndCloseWindowWhenConnected(process, localPort);
        return true;
    }

    private static void MonitorAndCloseWindowWhenConnected(Process process, int? localPort)
    {
        if (!MonitoredProcesses.TryAdd(process.Id, 0))
            return;

        _ = Task.Run(async () =>
        {
            try
            {
                var deadline = DateTime.UtcNow.AddMinutes(15);
                while (DateTime.UtcNow < deadline)
                {
                    await Task.Delay(TimeSpan.FromSeconds(2));
                    if (process.HasExited)
                        return;

                    var status = NetworkStatusService.GetPlayitTunnelStatus(localPort);
                    if (string.IsNullOrWhiteSpace(status.Address))
                        continue;

                    process.Refresh();
                    if (process.MainWindowHandle != IntPtr.Zero)
                        process.CloseMainWindow();
                    return;
                }
            }
            catch
            {
            }
            finally
            {
                MonitoredProcesses.TryRemove(process.Id, out _);
                process.Dispose();
            }
        });
    }

    private static Process CreateScProcess(string arguments) => new()
    {
        StartInfo = new ProcessStartInfo
        {
            FileName = "sc.exe",
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        }
    };
}
