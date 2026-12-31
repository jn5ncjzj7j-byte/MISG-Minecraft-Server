using System.Diagnostics;

namespace MISG.Host;

public static class PlayitAgentService
{
    private const string ServiceName = "playitd";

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

    public static bool ConnectIfInstalled()
    {
        if (!EnsureServiceRunning())
            return false;

        var agentPath = Path.Combine(PortablePaths.Root, "tools", "playit", "playit-gui.exe");
        if (!File.Exists(agentPath))
            return false;

        var processName = Path.GetFileNameWithoutExtension(agentPath);
        if (Process.GetProcessesByName(processName).Length == 0)
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = agentPath,
                WorkingDirectory = Path.GetDirectoryName(agentPath)!,
                UseShellExecute = true
            });
        }

        return true;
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
