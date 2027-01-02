namespace MISG.Host;

public sealed record ServerBuildSelection(
    string Software,
    string MinecraftVersion,
    string BuildVersion,
    string Channel,
    string DownloadUrl,
    bool IsStable);
