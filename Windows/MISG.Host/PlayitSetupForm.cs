using System.Diagnostics;
using System.Drawing;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace MISG.Host;

public sealed class PlayitSetupForm : Form
{
    private const string ReleaseApi = "https://api.github.com/repos/playit-cloud/playit-agent/releases/latest";
    private const string InstallerAssetName = "playit-windows-x86_64-signed.msi";
    private const string GuiAssetName = "playit-gui-windows-x86_64-signed.exe";
    private static readonly HttpClient Client = CreateClient();
    private readonly Color _background = Color.FromArgb(14, 17, 24);
    private readonly Color _panel = Color.FromArgb(23, 28, 39);
    private readonly Color _accent = Color.FromArgb(105, 92, 255);
    private readonly Label _status = new();
    private readonly Button _setup = new();
    private string AgentPath => Path.Combine(PortablePaths.Root, "tools", "playit", "playit-gui.exe");

    public PlayitSetupForm()
    {
        ResponsiveLayout.Enable(this);
        MISG.Host.ResponsiveLayout.Enable(this);
        Text = "Playit Setup";
        Size = new Size(650, 450);
        MinimumSize = new Size(610, 420);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = _background;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        BuildLayout();
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MISG-Minecraft-USB/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    private void BuildLayout()
    {
        Controls.Add(new Label { Text = "Set up Playit for your server", Font = new Font("Segoe UI", 23, FontStyle.Bold), AutoSize = true, Location = new Point(28, 24) });
        Controls.Add(new Label { Text = "Install the official Playit background service and tray app.", ForeColor = Color.FromArgb(175, 185, 205), AutoSize = true, Location = new Point(31, 70) });
        var card = new Panel { Location = new Point(28, 112), Size = new Size(578, 190), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, BackColor = _panel };
        Controls.Add(card);
        card.Controls.Add(new Label { Text = "Playit background service", Font = new Font("Segoe UI", 15, FontStyle.Bold), AutoSize = true, Location = new Point(20, 18) });
        card.Controls.Add(new Label { Text = "MISG downloads the official signed Windows installer, verifies its SHA-256, and installs the playitd Windows service. Windows will ask for administrator approval. The service runs in the background; the tray app lets you sign in and manage tunnels.", ForeColor = Color.FromArgb(185, 195, 212), Location = new Point(22, 58), Size = new Size(530, 105) });
        _setup.Text = PlayitAgentService.FindInstalledAgentPath() is not null ? "Connect to Playit" : "Install service and connect";
        _setup.Location = new Point(28, 322);
        _setup.Size = new Size(245, 46);
        _setup.BackColor = _accent;
        _setup.ForeColor = Color.White;
        _setup.FlatStyle = FlatStyle.Flat;
        _setup.FlatAppearance.BorderSize = 0;
        _setup.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        _setup.Click += async (_, _) => await InstallAndLaunchAsync();
        Controls.Add(_setup);
        var close = new Button { Text = "Close", Location = new Point(476, 322), Size = new Size(130, 46), BackColor = Color.FromArgb(55, 62, 78), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.OK, Anchor = AnchorStyles.Right | AnchorStyles.Bottom };
        close.FlatAppearance.BorderSize = 0;
        Controls.Add(close);
        AcceptButton = close;
        _status.Text = PlayitAgentService.IsServiceRunning()
            ? "Playit background service is running."
            : PlayitAgentService.IsServiceInstalled()
                ? "Playit service is installed but not running."
                : "Ready · Windows 64-bit · Administrator approval required";
        _status.ForeColor = Color.FromArgb(155, 166, 188);
        _status.AutoSize = true;
        _status.Location = new Point(31, 390);
        _status.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        Controls.Add(_status);
    }

    private async Task InstallAndLaunchAsync()
    {
        _setup.Enabled = false;
        var temporaryDirectory = Path.Combine(Path.GetTempPath(), "MISG-Playit-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(temporaryDirectory);
            Directory.CreateDirectory(Path.GetDirectoryName(AgentPath)!);

            var installedAgentPath = PlayitAgentService.FindInstalledAgentPath();
            JsonElement installerAsset = default;
            JsonElement guiAsset = default;
            if (!PlayitAgentService.IsServiceInstalled() || installedAgentPath is null)
            {
                _status.Text = "Checking the latest official Playit release...";
                using var releaseResponse = await Client.GetAsync(ReleaseApi);
                releaseResponse.EnsureSuccessStatusCode();
                using var release = JsonDocument.Parse(await releaseResponse.Content.ReadAsStringAsync());
                var assets = release.RootElement.GetProperty("assets");
                installerAsset = FindAsset(assets, InstallerAssetName);
                guiAsset = FindAsset(assets, GuiAssetName);

                if (!PlayitAgentService.IsServiceInstalled())
                {
                    var installerPath = Path.Combine(temporaryDirectory, InstallerAssetName);
                    _status.Text = "Downloading the official Playit service installer...";
                    await DownloadAndVerifyAsync(installerAsset, installerPath);
                    _status.Text = "Waiting for Windows administrator approval...";
                    using var installer = Process.Start(new ProcessStartInfo
                    {
                        FileName = "msiexec.exe",
                        Arguments = $"/i \"{installerPath}\" /passive /norestart",
                        Verb = "runas",
                        UseShellExecute = true
                    }) ?? throw new InvalidOperationException("Windows could not start the Playit installer.");
                    await installer.WaitForExitAsync();
                    if (installer.ExitCode != 0 && installer.ExitCode != 3010)
                        throw new InvalidOperationException("The Playit installer exited with code " + installer.ExitCode + ".");
                }
            }

            _status.Text = "Checking the Playit background service...";
            if (!PlayitAgentService.IsServiceInstalled())
                throw new InvalidOperationException("The official installer completed, but the playitd Windows service was not found.");

            if (!PlayitAgentService.EnsureServiceRunning())
                throw new InvalidOperationException("The Playit background service is installed but could not be started. Check Windows Services and permissions.");

            if (installedAgentPath is null)
            {
                var guiTemporary = Path.Combine(temporaryDirectory, GuiAssetName);
                _status.Text = "Downloading the official Playit tray app...";
                await DownloadAndVerifyAsync(guiAsset, guiTemporary);
                File.Move(guiTemporary, AgentPath, true);
            }

            _status.Text = "Opening Playit setup...";
            if (!PlayitAgentService.ConnectIfInstalled())
                throw new InvalidOperationException("The Playit service is running, but its setup window could not be opened.");

            _status.Text = "Playit is open. Complete its setup or redeem the displayed code. The window will close after a tunnel address becomes available; the background service will keep running.";
            MessageBox.Show(this, "Complete Playit setup in the window that just opened. If Playit shows a setup or redeem code, finish that step first. Once a tunnel address is available, MISG will close the Playit window and leave its background service running.", "Finish Playit setup", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _status.Text = "Playit setup failed: " + ex.Message;
            MessageBox.Show(this, ex.Message, "Playit setup failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            try
            {
                if (Directory.Exists(temporaryDirectory))
                    Directory.Delete(temporaryDirectory, true);
            }
            catch
            {
            }
            if (!IsDisposed)
                _setup.Enabled = true;
        }
    }

    private static JsonElement FindAsset(JsonElement assets, string name)
    {
        var asset = assets.EnumerateArray().FirstOrDefault(item =>
            string.Equals(item.GetProperty("name").GetString(), name, StringComparison.Ordinal));
        if (asset.ValueKind == JsonValueKind.Undefined)
            throw new InvalidDataException("The latest Playit release does not contain " + name + ".");
        return asset;
    }

    private static async Task DownloadAndVerifyAsync(JsonElement asset, string destination)
    {
        var downloadUrl = asset.GetProperty("browser_download_url").GetString();
        if (!Uri.TryCreate(downloadUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            uri.Host != "github.com")
            throw new InvalidDataException("GitHub returned an invalid Playit download URL.");

        using var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        await using (var input = await response.Content.ReadAsStreamAsync())
        await using (var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None))
            await input.CopyToAsync(output);

        var expectedDigest = asset.TryGetProperty("digest", out var digestElement) ? digestElement.GetString() : null;
        if (string.IsNullOrWhiteSpace(expectedDigest) || !expectedDigest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The Playit release does not provide a SHA-256 digest for " + asset.GetProperty("name").GetString() + ".");

        await using var file = File.OpenRead(destination);
        var actual = Convert.ToHexString(await SHA256.HashDataAsync(file));
        if (!actual.Equals(expectedDigest[7..], StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The Playit download failed SHA-256 verification.");
    }
}
