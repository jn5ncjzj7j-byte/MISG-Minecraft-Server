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
    private const string Repository = "jn5ncjzj7j-byte/MISG-Minecraft-Server";
    private const string PackageName = "MISG-Minecraft-USB-Windows-x64.zip";
    private static readonly HttpClient Client = CreateClient();
    private static readonly System.Windows.Forms.Timer Timer = new() { Interval = 6 * 60 * 60 * 1000 };
    private static readonly string StatePath = Path.Combine(AppContext.BaseDirectory, "config", "update-check.json");
    private static DateTimeOffset _nextCheckUtc = DateTimeOffset.MinValue;
    private static string? _etag;
    private static bool _checking;
    private static bool _backgroundErrorShown;
    private static string? _lastPromptedVersion;

    public static void Start()
    {
        LoadState();
        Timer.Tick += async (_, _) => await CheckAsync();
        Timer.Start();
        _ = CheckAsync();
    }

    private static async Task CheckAsync()
    {
        if (_checking || DateTimeOffset.UtcNow < _nextCheckUtc)
            return;

        _checking = true;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repository}/releases/latest");
            if (!string.IsNullOrWhiteSpace(_etag) &&
                System.Net.Http.Headers.EntityTagHeaderValue.TryParse(_etag, out var entityTag))
                request.Headers.IfNoneMatch.Add(entityTag);

            using var response = await Client.SendAsync(request);
            if (response.StatusCode == System.Net.HttpStatusCode.NotModified)
            {
                ScheduleNextCheck(TimeSpan.FromHours(24));
                return;
            }

            if (response.StatusCode is System.Net.HttpStatusCode.TooManyRequests or System.Net.HttpStatusCode.Forbidden)
            {
                ScheduleNextCheck(GetRateLimitDelay(response));
                return;
            }

            response.EnsureSuccessStatusCode();
            if (response.Headers.ETag is not null)
                _etag = response.Headers.ETag.ToString();
            ScheduleNextCheck(TimeSpan.FromHours(24));

            using var release = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = release.RootElement;
            if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean())
                return;

            var tag = root.GetProperty("tag_name").GetString() ?? string.Empty;
            if (!TryParseVersion(tag, out var remoteVersion))
                return;

            var localVersion = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0, 0);
            if (remoteVersion <= NormalizeVersion(localVersion) || tag == _lastPromptedVersion)
                return;

            _lastPromptedVersion = tag;
            using var prompt = new UpdatePromptForm(tag);
            if (prompt.ShowDialog() == DialogResult.OK)
                await DownloadAndLaunchAsync(root);
        }
        catch
        {
            ScheduleNextCheck(TimeSpan.FromHours(12));
        }
        finally
        {
            _checking = false;
        }
    }

    private static TimeSpan GetRateLimitDelay(HttpResponseMessage response)
    {
        if (response.Headers.RetryAfter?.Delta is TimeSpan retryDelay && retryDelay > TimeSpan.Zero)
            return retryDelay;
        if (response.Headers.RetryAfter?.Date is DateTimeOffset retryDate && retryDate > DateTimeOffset.UtcNow)
            return retryDate - DateTimeOffset.UtcNow;
        if (response.Headers.TryGetValues("X-RateLimit-Reset", out var resetValues) &&
            long.TryParse(resetValues.FirstOrDefault(), out var resetUnix))
        {
            var reset = DateTimeOffset.FromUnixTimeSeconds(resetUnix);
            if (reset > DateTimeOffset.UtcNow)
                return reset - DateTimeOffset.UtcNow;
        }
        return TimeSpan.FromHours(24);
    }

    private static void ScheduleNextCheck(TimeSpan delay)
    {
        if (delay < TimeSpan.FromHours(1))
            delay = TimeSpan.FromHours(1);
        _nextCheckUtc = DateTimeOffset.UtcNow.Add(delay);
        SaveState();
    }

    private static void LoadState()
    {
        try
        {
            if (!File.Exists(StatePath))
                return;
            using var state = JsonDocument.Parse(File.ReadAllText(StatePath));
            var root = state.RootElement;
            if (root.TryGetProperty("nextCheckUtc", out var next) &&
                next.ValueKind == JsonValueKind.String &&
                DateTimeOffset.TryParse(next.GetString(), out var parsed))
                _nextCheckUtc = parsed;
            if (root.TryGetProperty("etag", out var etag) && etag.ValueKind == JsonValueKind.String)
                _etag = etag.GetString();
        }
        catch
        {
            _nextCheckUtc = DateTimeOffset.MinValue;
            _etag = null;
        }
    }

    private static void SaveState()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
            var state = new { nextCheckUtc = _nextCheckUtc, etag = _etag };
            File.WriteAllText(StatePath, JsonSerializer.Serialize(state));
        }
        catch
        {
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

    private static bool TryParseVersion(string tag, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        var value = tag.Trim();
        if (!System.Text.RegularExpressions.Regex.IsMatch(value, @"^[vV]?(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$"))
            return false;
        return Version.TryParse(value.TrimStart('v', 'V'), out version);
    }

    private static Version NormalizeVersion(Version version)
    {
        return new Version(version.Major, Math.Max(0, version.Minor), Math.Max(0, version.Build), Math.Max(0, version.Revision));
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
$ErrorActionPreference = 'Stop'
$logDirectory = Join-Path $env:LOCALAPPDATA 'MISG\Logs'
New-Item -ItemType Directory -Path $logDirectory -Force | Out-Null
$logPath = Join-Path $logDirectory 'update.log'
$backup = Join-Path $Work 'backup'
$created = [System.Collections.Generic.List[string]]::new()
$protected = @('worlds', 'backups', 'logs', 'config', 'profiles', 'runtimes', 'downloads')
function Copy-WithRetry([string]$From, [string]$To) {
    $lastError = $null
    for ($attempt = 1; $attempt -le 5; $attempt++) {
        try {
            Copy-Item -LiteralPath $From -Destination $To -Force -ErrorAction Stop
            return
        }
        catch {
            $lastError = $_
            Start-Sleep -Milliseconds (300 * $attempt)
        }
    }
    throw $lastError
}
try {
    Wait-Process -Id $ProcessId -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Path $backup -Force | Out-Null
    $files = @(Get-ChildItem -LiteralPath $Source -File -Recurse -ErrorAction Stop)
    foreach ($file in $files) {
        $relative = $file.FullName.Substring($Source.Length).TrimStart([IO.Path]::DirectorySeparatorChar)
        $segments = $relative -split '[\\\\/]'
        if ($segments | Where-Object { $protected -contains $_.ToLowerInvariant() }) {
            throw "Update package contains protected server data path: $relative"
        }
        $target = Join-Path $Destination $relative
        if (Test-Path -LiteralPath $target -PathType Leaf) {
            $saved = Join-Path $backup $relative
            New-Item -ItemType Directory -Path (Split-Path -Parent $saved) -Force | Out-Null
            Copy-WithRetry $target $saved
        }
    }
    foreach ($file in $files) {
        $relative = $file.FullName.Substring($Source.Length).TrimStart([IO.Path]::DirectorySeparatorChar)
        $target = Join-Path $Destination $relative
        if (-not (Test-Path -LiteralPath $target)) {
            $created.Add($target)
        }
        New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
        Copy-WithRetry $file.FullName $target
    }
    Start-Process -FilePath $Executable -ErrorAction Stop
}
catch {
    $failure = $_
    "Update failed: $($failure.Exception.Message)" | Out-File -LiteralPath $logPath -Append -Encoding utf8
    try {
        foreach ($target in $created) {
            Remove-Item -LiteralPath $target -Force -ErrorAction SilentlyContinue
        }
        if (Test-Path -LiteralPath $backup) {
            Get-ChildItem -LiteralPath $backup -File -Recurse | ForEach-Object {
                $relative = $_.FullName.Substring($backup.Length).TrimStart([IO.Path]::DirectorySeparatorChar)
                $target = Join-Path $Destination $relative
                New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
                Copy-WithRetry $_.FullName $target
            }
        }
        "Rollback completed." | Out-File -LiteralPath $logPath -Append -Encoding utf8
    }
    catch {
        "Rollback failed: $($_.Exception.Message)" | Out-File -LiteralPath $logPath -Append -Encoding utf8
    }
    try {
        Start-Process -FilePath $Executable -ErrorAction Stop
    }
    catch {
        "Rollback relaunch failed: $($_.Exception.Message)" | Out-File -LiteralPath $logPath -Append -Encoding utf8
    }
    exit 1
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