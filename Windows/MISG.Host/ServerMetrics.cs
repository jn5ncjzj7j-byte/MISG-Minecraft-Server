using System.Diagnostics;
using System.Globalization;
using System.Management;

namespace MISG.Host;

public sealed class ServerMetrics
{
    private readonly object _sync = new();
    private TimeSpan _lastCpuTime;
    private DateTime _lastSampleUtc;
    private int _lastProcessId = -1;

    public string GetSummary(Process process)
    {
        try
        {
            if (process.HasExited)
                return "RAM Usage —  ·  CPU Usage —";

            process.Refresh();
            var ram = FormatBytes(process.WorkingSet64);
            var cpu = GetCpuUsage(process);
            var gpu = GetGpuUsage(process.Id);
            var values = new List<string> { "RAM Usage " + ram, "CPU Usage " + cpu };
            if (gpu is not null)
                values.Add("GPU Usage " + gpu);
            return string.Join("  ·  ", values);
        }
        catch (InvalidOperationException)
        {
            return "RAM Usage —  ·  CPU Usage —  ·  GPU Usage —";
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return "RAM Usage unavailable  ·  CPU Usage —";
        }
    }

    private string GetCpuUsage(Process process)
    {
        var now = DateTime.UtcNow;
        var cpuTime = process.TotalProcessorTime;
        lock (_sync)
        {
            if (_lastProcessId != process.Id || _lastSampleUtc == DateTime.MinValue)
            {
                _lastProcessId = process.Id;
                _lastCpuTime = cpuTime;
                _lastSampleUtc = now;
                return "—";
            }

            var elapsed = (now - _lastSampleUtc).TotalMilliseconds;
            var cpuElapsed = (cpuTime - _lastCpuTime).TotalMilliseconds;
            _lastCpuTime = cpuTime;
            _lastSampleUtc = now;
            if (elapsed <= 0)
                return "—";

            var usage = Math.Clamp(cpuElapsed / elapsed / Environment.ProcessorCount * 100d, 0d, 100d);
            return usage.ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }
    }

    private static string? GetGpuUsage(int processId)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine");
            using var results = searcher.Get();
            var maximumUsage = 0d;
            var found = false;
            var processToken = "pid_" + processId.ToString(CultureInfo.InvariantCulture);
            foreach (ManagementObject item in results)
            {
                using (item)
                {
                    var name = item["Name"]?.ToString() ?? "";
                    if (!name.Contains(processToken, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (double.TryParse(item["UtilizationPercentage"]?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var usage))
                    {
                        maximumUsage = Math.Max(maximumUsage, usage);
                        found = true;
                    }
                }
            }

            return found
                ? Math.Clamp(maximumUsage, 0d, 100d).ToString("0.0", CultureInfo.InvariantCulture) + "%"
                : null;
        }
        catch
        {
            return null;
        }
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 0)
            return "unavailable";

        string[] units = ["B", "KB", "MB", "GB", "TB", "PB"];
        var value = (double)bytes;
        var unitIndex = 0;

        while (value >= 1024 && unitIndex < units.Length - 1)
        {
            value /= 1024;
            unitIndex++;
        }

        var precision = unitIndex >= 3 ? "0.##" : "0";
        return value.ToString(precision, CultureInfo.InvariantCulture) + " " + units[unitIndex];
    }
}
