using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace MISG.Host;

public sealed record BedrockDownloadResult(string ExecutablePath, string ExtractedDirectory, string Version, string Sha256);

public static class BedrockServerDownloader
{
    private const string LinksEndpoint = "https://net-secondary.web.minecraft-services.net/api/v1.0/download/links";
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromMinutes(15) };

    private const string ArchiveVersionsUrl = "https://raw.githubusercontent.com/Bedrock-OSS/BDS-Versions/main/versions.json";

    public static async Task<IReadOnlyList<string>> GetAvailableVersionsAsync(CancellationToken cancellationToken = default)
    {
        using var response = await Client.GetAsync(ArchiveVersionsUrl, cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var windows = document.RootElement.GetProperty("windows");
        var versions = windows.GetProperty("versions").EnumerateArray()
            .Select(item => item.GetString() ?? "")
            .Where(value => value.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (windows.TryGetProperty("stable", out var stableElement))
        {
            var stable = stableElement.GetString();
            if (!string.IsNullOrWhiteSpace(stable))
            {
                versions.RemoveAll(value => value.Equals(stable, StringComparison.OrdinalIgnoreCase));
                versions.Insert(0, stable);
            }
        }
        return versions;
    }

    public static async Task<BedrockDownloadResult> DownloadLatestAsync(string downloadsRoot, Action<string>? progress = null, CancellationToken cancellationToken = default)
    {
        var versions = await GetAvailableVersionsAsync(cancellationToken);
        if (versions.Count == 0)
            throw new InvalidOperationException("The Bedrock version archive did not return any Windows versions.");
        return await DownloadAsync(versions[0], downloadsRoot, progress, cancellationToken);
    }

    public static async Task<BedrockDownloadResult> DownloadAsync(string version, string downloadsRoot, Action<string>? progress = null, CancellationToken cancellationToken = default, Action<int>? percentProgress = null)
    {
        if (string.IsNullOrWhiteSpace(version) || version.Length > 32 ||
            version.Any(character => !(char.IsAsciiDigit(character) || character == '.')))
            throw new ArgumentException("Select a valid Bedrock server version.", nameof(version));

        var availableVersions = await GetAvailableVersionsAsync(cancellationToken);
        if (!availableVersions.Contains(version, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("The selected Bedrock version is not listed in the Windows version archive.");

        Directory.CreateDirectory(downloadsRoot);
        progress?.Invoke("Preparing the official Minecraft Bedrock server " + version + " download...");
        var url = "https://www.minecraft.net/bedrockdedicatedserver/bin-win/bedrock-server-" + Uri.EscapeDataString(version) + ".zip";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !uri.Host.Equals("www.minecraft.net", StringComparison.OrdinalIgnoreCase) ||
            !uri.AbsolutePath.StartsWith("/bedrockdedicatedserver/bin-win/bedrock-server-", StringComparison.OrdinalIgnoreCase) ||
            !uri.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The selected Bedrock download URL is invalid.");

        var extractedDirectory = Path.Combine(downloadsRoot, "bedrock-" + Guid.NewGuid().ToString("N"));
        var archivePath = Path.Combine(downloadsRoot, "bedrock-server-" + version + ".zip");
        Directory.CreateDirectory(extractedDirectory);
        try
        {
            progress?.Invoke("Downloading official Bedrock Dedicated Server " + version + "...");
            if (!File.Exists(archivePath))
                await ResumableHttpDownloader.DownloadAsync(Client, uri.ToString(), archivePath, progress, cancellationToken, percentProgress);

            string hash;
            await using (var stream = File.OpenRead(archivePath))
                hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken)).ToLowerInvariant();

            progress?.Invoke("Extracting Bedrock server files on the USB...");
            ZipFile.ExtractToDirectory(archivePath, extractedDirectory);
            var executable = Directory.EnumerateFiles(extractedDirectory, "bedrock_server.exe", SearchOption.AllDirectories).FirstOrDefault();
            if (executable is null)
                throw new InvalidDataException("The downloaded archive did not contain bedrock_server.exe.");
            File.WriteAllText(Path.Combine(extractedDirectory, "misg-download.sha256"), hash);
            progress?.Invoke("Downloaded the official Bedrock archive. SHA-256 recorded: " + hash);
            return new BedrockDownloadResult(executable, extractedDirectory, version, hash);
        }
        catch
        {
            if (Directory.Exists(extractedDirectory))
                Directory.Delete(extractedDirectory, true);
            throw;
        }
        finally
        {
            if (File.Exists(archivePath))
                File.Delete(archivePath);
        }
    }
}
