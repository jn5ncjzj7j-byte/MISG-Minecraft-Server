namespace MISG.Host;

public static class ScheduledBackupPolicy
{
    public static int NormalizeInterval(int hours) => Math.Clamp(hours, 1, 720);

    public static bool IsDue(string? lastRunUtc, int intervalHours, DateTimeOffset nowUtc)
    {
        if (!DateTimeOffset.TryParse(lastRunUtc, out var lastRun))
            return true;
        return nowUtc - lastRun >= TimeSpan.FromHours(NormalizeInterval(intervalHours));
    }
}
