using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Win32;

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

    public static string? FindInstalledAgentPath()
    {
        var candidates = new List<string>();
        var portableDirectory = Path.Combine(PortablePaths.Root, "tools", "playit");
        candidates.AddRange(new[]
        {
            Path.Combine(portableDirectory, "playit-gui.exe"),
            Path.Combine(portableDirectory, "playit.exe"),
            Path.Combine(portableDirectory, "playit-windows-x86_64.exe")
        });

        foreach (var programFiles in new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        }.Where(path => !string.IsNullOrWhiteSpace(path)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var bin = Path.Combine(programFiles, "playit_gg", "bin");
            candidates.AddRange(new[]
            {
                Path.Combine(bin, "playit-gui.exe"),
                Path.Combine(bin, "playit.exe"),
                Path.Combine(bin, "playit-windows-x86_64.exe"),
                Path.Combine(programFiles, "playit_gg", "playit-gui.exe"),
                Path.Combine(programFiles, "playit_gg", "playit.exe")
            });
        }

        candidates.AddRange(GetRegistryInstallPaths());
        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
            if (File.Exists(candidate))
                return Path.GetFullPath(candidate);

        foreach (var processName in new[] { "playit-gui", "playit" })
        {
            foreach (var process in Process.GetProcessesByName(processName))
            {
                try
                {
                    var path = process.MainModule?.FileName;
                    if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                        return Path.GetFullPath(path);
                }
                catch
                {
                }
                finally
                {
                    process.Dispose();
                }
            }
        }
        return null;
    }

    private static IEnumerable<string> GetRegistryInstallPaths()
    {
        var keys = new[]
        {
            (RegistryHive.LocalMachine, RegistryView.Registry64),
            (RegistryHive.LocalMachine, RegistryView.Registry32),
            (RegistryHive.CurrentUser, RegistryView.Registry64),
            (RegistryHive.CurrentUser, RegistryView.Registry32)
        };

        foreach (var (hive, view) in keys)
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var uninstall = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            if (uninstall is null)
                continue;

            foreach (var subKeyName in uninstall.GetSubKeyNames())
            {
                using var app = uninstall.OpenSubKey(subKeyName);
                var displayName = app?.GetValue("DisplayName") as string;
                if (string.IsNullOrWhiteSpace(displayName) || !displayName.Contains("playit", StringComparison.OrdinalIgnoreCase))
                    continue;

                var installLocation = app?.GetValue("InstallLocation") as string;
                if (!string.IsNullOrWhiteSpace(installLocation))
                {
                    yield return Path.Combine(installLocation, "playit-gui.exe");
                    yield return Path.Combine(installLocation, "playit.exe");
                    yield return Path.Combine(installLocation, "bin", "playit-gui.exe");
                    yield return Path.Combine(installLocation, "bin", "playit.exe");
                }

                var displayIcon = app?.GetValue("DisplayIcon") as string;
                if (!string.IsNullOrWhiteSpace(displayIcon))
                {
                    var iconPath = displayIcon.Trim().Trim('"');
                    var comma = iconPath.LastIndexOf(',');
                    if (comma > 0)
                        iconPath = iconPath[..comma].Trim('"');
                    if (Path.IsPathRooted(iconPath))
                        yield return iconPath;
                }
            }
        }
    }

    public static bool ConnectIfInstalled(int? localPort = null)
    {
        if (!EnsureServiceRunning())
            return false;

        var agentPath = FindInstalledAgentPath();
        if (string.IsNullOrWhiteSpace(agentPath))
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