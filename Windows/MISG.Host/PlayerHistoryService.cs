using System.Text.Json;
using System.Text.RegularExpressions;

namespace MISG.Host;

public sealed record PlayerHistoryEntry(DateTimeOffset Timestamp, string Player, string Event);

public static class PlayerHistoryService
{
    private static readonly Regex EventPattern = new("^(?<player>.+?) (?<event>joined|left) the game$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static void RecordOutput(ServerProfile profile, string line, string root)
    {
        var marker = line.LastIndexOf("]:", StringComparison.Ordinal);
        if (marker < 0 || marker + 2 >= line.Length)
            return;
        var match = EventPattern.Match(line[(marker + 2)..].Trim());
        if (!match.Success)
            return;
        var player = match.Groups["player"].Value.Trim();
        if (player.Length == 0)
            return;
        var entry = new PlayerHistoryEntry(DateTimeOffset.Now, player, match.Groups["event"].Value.ToLowerInvariant());
        var directory = Path.Combine(root, "data", "logs");
        Directory.CreateDirectory(directory);
        var path = GetPath(profile, root);
        File.AppendAllText(path, JsonSerializer.Serialize(entry) + Environment.NewLine);
    }

    public static List<PlayerHistoryEntry> Load(ServerProfile profile, string root)
    {
        var path = GetPath(profile, root);
        if (!File.Exists(path))
            return new List<PlayerHistoryEntry>();
        var entries = new List<PlayerHistoryEntry>();
        foreach (var line in File.ReadLines(path))
        {
            try
            {
                var entry = JsonSerializer.Deserialize<PlayerHistoryEntry>(line, Options);
                if (entry is not null)
                    entries.Add(entry);
            }
            catch
            {
            }
        }
        return entries.OrderByDescending(entry => entry.Timestamp).ToList();
    }

    private static string GetPath(ServerProfile profile, string root) =>
        Path.Combine(root, "data", "logs", "player-history-" + profile.Id + ".jsonl");
}
