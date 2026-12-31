using System.Diagnostics;
using System.Globalization;

namespace MISG.Host;

public sealed class ServerMetrics
{
    public string GetSummary(Process process)
    {
        try
        {
            if (process.HasExited)
                return "Offline";
            process.Refresh();
            return "RAM Usage " + FormatBytes(process.WorkingSet64);
        }
        catch (InvalidOperationException)
        {
            return "Offline";
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return "RAM Usage unavailable";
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
