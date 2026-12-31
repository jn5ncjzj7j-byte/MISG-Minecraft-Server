using System.Diagnostics;
using System.Drawing;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace MISG.Host;

internal static class UpdateChecker
{
    private const string Repository = "jn5ncjzj7j-byte/MISG-Minecraft-USB";
    private const string PackageName = "MISG-Minecraft-USB-Windows-x64.zip";
    private static readonly HttpClient Client = CreateClient();
    private static readonly System.Windows.Forms.Timer Timer = new() { Interval = 60000 };
    private static bool _checking;
    private static string? _lastPromptedVersion;

    public static void Start()
    {
        Timer.Tick += async (_, _) => await CheckAsync();
        Timer.Start();
        _ = CheckAsync();
    }

    private static async Task CheckAsync()
    {
        if (_checking)
            return;

        _checking = true;
        try
        {
            using var response = await Client.GetAsync($"https://api.github.com/repos/{Repository}/releases/latest");
            response.EnsureSuccessStatusCode();
            using var release = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = release.RootElement;
            if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean())
                return;

            var tag = root.GetProperty("tag_name").GetString() ?? string.Empty;
            var remoteVersion = ParseVersion(tag);
            var localVersion = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0);
            if (remoteVersion <= localVersion || tag == _lastPromptedVersion)
                return;

            _lastPromptedVersion = tag;
            using var prompt = new UpdatePromptForm(tag);
            if (prompt.ShowDialog() == DialogResult.OK)
                await DownloadAndLaunchAsync(root);
        }
        catch
        {
        }
        finally
        {
            _checking = false;
        }
    }

    private static async Task DownloadAndLaunchAsync(JsonElement release)
    {
        var assets = release.GetProperty("assets").EnumerateArray().ToList();
        var package = assets.FirstOrDefault(item => item.GetProperty("name").GetString() == PackageName);
        var checksums = assets.FirstOrDefault(item => item.GetProperty("name").GetString() == "SHA256SUMS.txt");
        if (package.ValueKind == JsonValueKind.Undefined || checksums.ValueKind == JsonValueKind.Undefined)
            throw new InvalidDataException("The latest release is missing its package or checksum.");

        var work = Path.Combine(Path.GetTempPath(), "MISG-Update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        var archive = Path.Combine(work, PackageName);
        var checksumPath = Path.Combine(work, "SHA256SUMS.txt");
        var extract = Path.Combine(work, "package");

        await DownloadAsync(GetAssetUrl(package), archive);
        await DownloadAsync(GetAssetUrl(checksums), checksumPath);
        var checksumLine = (await File.ReadAllLinesAsync(checksumPath)).FirstOrDefault(line => line.EndsWith("  " + PackageName, StringComparison.Ordinal));
        var expected = checksumLine?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (string.IsNullOrWhiteSpace(expected) || expected.Length != 64)
            throw new InvalidDataException("The release checksum is invalid.");

        await using (var input = File.OpenRead(archive))
        {
            var actual = Convert.ToHexString(await SHA256.HashDataAsync(input)).ToLowerInvariant();
            if (!CryptographicOperations.FixedTimeEquals(Convert.FromHexString(actual), Convert.FromHexString(expected)))
                throw new InvalidDataException("The update package failed SHA-256 verification.");
        }

        ZipFile.ExtractToDirectory(archive, extract);
        var executable = Path.Combine(extract, "MISG.Host.exe");
        if (!File.Exists(executable))
            throw new InvalidDataException("The update package does not contain MISG.Host.exe.");

        var scriptPath = Path.Combine(work, "apply-update.ps1");
        await File.WriteAllTextAsync(scriptPath, UpdateScript);
        var currentExecutable = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "MISG.Host.exe");
        var start = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-ExecutionPolicy");
        start.ArgumentList.Add("Bypass");
        start.ArgumentList.Add("-File");
        start.ArgumentList.Add(scriptPath);
        start.ArgumentList.Add("-ProcessId");
        start.ArgumentList.Add(Environment.ProcessId.ToString());
        start.ArgumentList.Add("-Source");
        start.ArgumentList.Add(extract);
        start.ArgumentList.Add("-Destination");
        start.ArgumentList.Add(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
        start.ArgumentList.Add("-Executable");
        start.ArgumentList.Add(currentExecutable);
        start.ArgumentList.Add("-Work");
        start.ArgumentList.Add(work);
        Process.Start(start);
        Application.Exit();
    }

    private static async Task DownloadAsync(string url, string path)
    {
        using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        await using var source = await response.Content.ReadAsStreamAsync();
        await using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await source.CopyToAsync(target);
    }

    private static string GetAssetUrl(JsonElement asset)
    {
        var value = asset.GetProperty("browser_download_url").GetString();
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.Host != "github.com")
            throw new InvalidDataException("GitHub returned an invalid release download URL.");
        return uri.ToString();
    }

    private static Version ParseVersion(string tag)
    {
        var value = tag.TrimStart('v', 'V');
        return Version.TryParse(value, out var version) ? version : new Version(0, 0);
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MISG-Updater/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    private const string UpdateScript = """
param([int]$ProcessId, [string]$Source, [string]$Destination, [string]$Executable, [string]$Work)
try {
    Wait-Process -Id $ProcessId -ErrorAction SilentlyContinue
    $backup = Join-Path $Work 'backup'
    New-Item -ItemType Directory -Path $backup -Force | Out-Null
    $files = Get-ChildItem -LiteralPath $Source -File -Recurse
    foreach ($file in $files) {
        $relative = $file.FullName.Substring($Source.Length).TrimStart([IO.Path]::DirectorySeparatorChar)
        $target = Join-Path $Destination $relative
        $saved = Join-Path $backup $relative
        if (Test-Path -LiteralPath $target) {
            New-Item -ItemType Directory -Path (Split-Path -Parent $saved) -Force | Out-Null
            Copy-Item -LiteralPath $target -Destination $saved -Force
        }
    }
    try {
        foreach ($file in $files) {
            $relative = $file.FullName.Substring($Source.Length).TrimStart([IO.Path]::DirectorySeparatorChar)
            $target = Join-Path $Destination $relative
            New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
            Copy-Item -LiteralPath $file.FullName -Destination $target -Force
        }
    }
    catch {
        Get-ChildItem -LiteralPath $backup -File -Recurse | ForEach-Object {
            $relative = $_.FullName.Substring($backup.Length).TrimStart([IO.Path]::DirectorySeparatorChar)
            $target = Join-Path $Destination $relative
            New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
            Copy-Item -LiteralPath $_.FullName -Destination $target -Force
        }
        Start-Process -FilePath $Executable
        throw
    }
    Start-Process -FilePath $Executable
}
finally {
    Start-Sleep -Seconds 2
    Remove-Item -LiteralPath $Work -Recurse -Force -ErrorAction SilentlyContinue
}
""";
}

internal sealed class UpdatePromptForm : Form
{
    public UpdatePromptForm(string version)
    {
        Text = "MISG Update Available";
        ClientSize = new Size(430, 180);
        MinimumSize = new Size(430, 180);
        MaximumSize = new Size(430, 180);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = true;
        var message = new Label
        {
            Text = $"MISG {version} is available. Update now?",
            AutoSize = false,
            Location = new Point(24, 24),
            Size = new Size(380, 54),
            Font = new Font("Segoe UI", 11)
        };
        Controls.Add(message);
        var update = new Button { Text = "Update now", DialogResult = DialogResult.OK, Location = new Point(190, 105), Size = new Size(120, 36) };
        var later = new Button { Text = "Later", DialogResult = DialogResult.Cancel, Location = new Point(320, 105), Size = new Size(86, 36) };
        Controls.Add(update);
        Controls.Add(later);
        AcceptButton = update;
        CancelButton = later;
    }
}