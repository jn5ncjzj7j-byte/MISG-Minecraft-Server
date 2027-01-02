using System.Security.Cryptography;
using System.Drawing;
using System.Diagnostics;
using System.Text.Json;

namespace MISG.Host;

public sealed class ModrinthPackBrowserForm : Form
{
    private static readonly HttpClient Client = CreateClient();
    private readonly ServerProfile _profile;
    private readonly string _serverDirectory;
    private readonly bool _datapack;
    private readonly TextBox _search = new();
    private readonly Button _searchButton = new();
    private readonly Button _previousPage = new();
    private readonly Button _nextPage = new();
    private int _page;
    private readonly ListBox _results = new();
    private readonly ComboBox _versions = new();
    private readonly Button _install = new();
    private readonly Label _status = new();
    private readonly ProgressBar _progress = new();
    private readonly List<PackProject> _projects = new();
    private readonly Dictionary<string, Bitmap> _icons = new();
    private readonly HashSet<string> _iconLoads = new(StringComparer.Ordinal);
    private readonly Color _surface = Color.FromArgb(24, 30, 42);
    private readonly Color _muted = Color.FromArgb(155, 166, 188);

    public ModrinthPackBrowserForm(ServerProfile profile, string serverDirectory, bool datapack)
    {
        ResponsiveLayout.Enable(this);
        _profile = profile;
        _serverDirectory = serverDirectory;
        _datapack = datapack;
        Text = datapack ? "Modrinth Datapack Browser" : "Modrinth Resource Pack Browser";
        Size = new Size(1050, 700);
        MinimumSize = new Size(780, 560);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        BuildLayout();
        Shown += async (_, _) => await SearchAsync();
        FormClosed += (_, _) => { foreach (var icon in _icons.Values) icon.Dispose(); _icons.Clear(); };
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MISG-Minecraft-USB/1.0 (Modrinth integration)");
        return client;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22), RowCount = 4, ColumnCount = 1, BackColor = BackColor };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        Controls.Add(root);

        var heading = new Panel { Dock = DockStyle.Fill, BackColor = BackColor };
        heading.Controls.Add(new Label
        {
            Text = _datapack ? "Datapack Browser" : "Resource Pack Browser",
            Font = new Font("Segoe UI", 22, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(0, 2)
        });
        heading.Controls.Add(new Label
        {
            Text = "Modrinth API · Minecraft " + _profile.MinecraftVersion,
            Font = new Font("Segoe UI", 10),
            ForeColor = _muted,
            AutoSize = true,
            Location = new Point(2, 42)
        });
        root.Controls.Add(heading, 0, 0);

        var searchRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Padding = new Padding(0, 4, 0, 4) };
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        _search.Dock = DockStyle.Fill;
        _search.PlaceholderText = _datapack ? "Search datapacks..." : "Search resource packs...";
        _search.BackColor = _surface;
        _search.ForeColor = Color.White;
        _search.BorderStyle = BorderStyle.FixedSingle;
        _search.Font = new Font("Segoe UI", 11);
        _search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SearchAsync();
            }
        };
        searchRow.Controls.Add(_search, 0, 0);
        _searchButton.Text = "Search";
        _searchButton.Dock = DockStyle.Fill;
        _searchButton.Margin = new Padding(10, 0, 0, 0);
        _searchButton.BackColor = Color.FromArgb(105, 92, 255);
        _searchButton.ForeColor = Color.White;
        _searchButton.FlatStyle = FlatStyle.Flat;
        _searchButton.FlatAppearance.BorderSize = 0;
        _searchButton.Click += async (_, _) => await SearchAsync();
        searchRow.Controls.Add(_searchButton, 1, 0);
        _previousPage.Text = "‹";
        _previousPage.Dock = DockStyle.Fill;
        _previousPage.Enabled = false;
        _previousPage.Click += async (_, _) => { if (_page > 0) { _page--; await SearchAsync(); } };
        searchRow.Controls.Add(_previousPage, 2, 0);
        _nextPage.Text = "›";
        _nextPage.Dock = DockStyle.Fill;
        _nextPage.Enabled = false;
        _nextPage.Click += async (_, _) => { _page++; await SearchAsync(false); };
        searchRow.Controls.Add(_nextPage, 3, 0);
        root.Controls.Add(searchRow, 0, 1);

        var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        _results.Dock = DockStyle.Fill;
        _results.BackColor = _surface;
        _results.ForeColor = Color.White;
        _results.BorderStyle = BorderStyle.None;
        _results.Font = new Font("Segoe UI", 10);
        _results.DrawMode = DrawMode.OwnerDrawFixed;
        _results.ItemHeight = 82;
        _results.IntegralHeight = false;
        _results.DrawItem += DrawProject;
        _results.MouseDown += ResultsMouseDown;
        _results.SelectedIndexChanged += async (_, _) => await LoadVersionsAsync();
        content.Controls.Add(_results, 0, 0);

        var details = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18), BackColor = Color.FromArgb(19, 24, 34) };
        details.Controls.Add(new Label { Text = "Compatible versions", AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 12, FontStyle.Bold), Location = new Point(14, 18) });
        _versions.Location = new Point(14, 52);
        _versions.Size = new Size(310, 34);
        _versions.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _versions.DropDownStyle = ComboBoxStyle.DropDownList;
        _versions.BackColor = Color.White;
        _versions.ForeColor = Color.Black;
        _versions.SelectedIndexChanged += (_, _) => _install.Enabled = _versions.SelectedItem is PackVersion;
        details.Controls.Add(_versions);
        var hint = new Label
        {
            Text = _datapack
                ? "The selected ZIP will be installed into the selected world's datapacks folder."
                : "The selected Modrinth file URL and SHA-1 will be applied to server.properties so players can download it directly from Modrinth.",
            Location = new Point(14, 104),
            Size = new Size(310, 120),
            ForeColor = _muted,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        details.Controls.Add(hint);
        content.Controls.Add(details, 1, 0);
        root.Controls.Add(content, 0, 2);

        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(0, 8, 0, 0) };
        bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 12));
        _status.Text = "Ready";
        _status.Dock = DockStyle.Fill;
        _status.ForeColor = _muted;
        bottom.Controls.Add(_status, 0, 0);
        var actionRow = new Panel { Dock = DockStyle.Fill };
        _install.Text = _datapack ? "Install datapack" : "Apply resource pack";
        _install.Enabled = false;
        _install.Size = new Size(190, 38);
        _install.Location = new Point(0, 0);
        _install.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        _install.BackColor = Color.FromArgb(105, 92, 255);
        _install.ForeColor = Color.White;
        _install.FlatStyle = FlatStyle.Flat;
        _install.FlatAppearance.BorderSize = 0;
        _install.Click += async (_, _) => await InstallSelectedAsync();
        actionRow.Controls.Add(_install);
        _progress.Location = new Point(204, 8);
        _progress.Size = new Size(760, 20);
        _progress.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        actionRow.Controls.Add(_progress);
        bottom.Controls.Add(actionRow, 0, 1);
        root.Controls.Add(bottom, 0, 3);
    }

    private void DrawProject(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _results.Items.Count) return;
        var project = (PackProject)_results.Items[e.Index]!;
        using var background = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Color.FromArgb(55, 62, 88) : _surface);
        e.Graphics.FillRectangle(background, e.Bounds);
        var iconRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y + 8, 64, 64);
        using var placeholder = new SolidBrush(Color.FromArgb(48, 56, 75));
        e.Graphics.FillRectangle(placeholder, iconRect);
        if (_icons.TryGetValue(project.Id, out var icon)) e.Graphics.DrawImage(icon, iconRect);
        else { RequestIcon(project); using var brush = new SolidBrush(Color.White); using var font = new Font("Segoe UI", 21, FontStyle.Bold); e.Graphics.DrawString(project.Title.Length == 0 ? "?" : project.Title[..1].ToUpperInvariant(), font, brush, iconRect.X + 18, iconRect.Y + 12); }
        using var titleFont = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        using var bodyFont = new Font("Segoe UI", 8.5f);
        using var titleBrush = new SolidBrush(Color.White);
        using var bodyBrush = new SolidBrush(_muted);
        e.Graphics.DrawString(project.Title, titleFont, titleBrush, e.Bounds.X + 82, e.Bounds.Y + 10);
        var description = project.Description.Length > 120 ? project.Description[..117] + "..." : project.Description;
        e.Graphics.DrawString(description, bodyFont, bodyBrush, new RectangleF(e.Bounds.X + 82, e.Bounds.Y + 34, e.Bounds.Width - 92, 28));
        e.Graphics.DrawString(project.Downloads.ToString("N0") + " downloads", bodyFont, bodyBrush, e.Bounds.X + 82, e.Bounds.Y + 64);
        e.DrawFocusRectangle();
    }

    private async void RequestIcon(PackProject project)
    {
        if (string.IsNullOrWhiteSpace(project.IconUrl) || !_iconLoads.Add(project.Id)) return;
        try {
            if (!Uri.TryCreate(project.IconUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return;
            var bytes = await Client.GetByteArrayAsync(uri);
            using var stream = new MemoryStream(bytes); using var image = Image.FromStream(stream);
            var bitmap = new Bitmap(image, new Size(64, 64));
            if (IsDisposed) { bitmap.Dispose(); return; }
            _icons[project.Id] = bitmap;
            if (_results.IsHandleCreated) _results.BeginInvoke(() => _results.Invalidate());
        } catch { }
    }

    private void ResultsMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right) return;
        var index = _results.IndexFromPoint(e.Location);
        if (index < 0 || _results.Items[index] is not PackProject project) return;
        _results.SelectedIndex = index;
        var kind = _datapack ? "datapack" : "resourcepack";
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open description page", null, (_, _) => Process.Start(new ProcessStartInfo("https://modrinth.com/" + kind + "/" + Uri.EscapeDataString(project.Id)) { UseShellExecute = true }));
        menu.Show(_results, e.Location);
    }
    private async Task SearchAsync(bool resetPage = true)
    {
        if (resetPage)
            _page = 0;
        _searchButton.Enabled = false;
        _previousPage.Enabled = false;
        _nextPage.Enabled = false;
        _results.Items.Clear();
        _versions.Items.Clear();
        _install.Enabled = false;
        _projects.Clear();
        _status.Text = "Searching Modrinth...";
        try
        {
            var projectType = _datapack ? "datapack" : "resourcepack";
            var typeFacet = _datapack ? "all_project_types:" + projectType : "project_type:" + projectType;
            var facets = JsonSerializer.Serialize(new[]
            {
                new[] { typeFacet },
                new[] { "versions:" + _profile.MinecraftVersion }
            });
            var url = "https://api.modrinth.com/v2/search?query=" + Uri.EscapeDataString(_search.Text.Trim()) +
                      "&limit=50&offset=" + (_page * 50) + "&facets=" + Uri.EscapeDataString(facets);
            using var response = await Client.GetAsync(url);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var hits = document.RootElement.GetProperty("hits");
            foreach (var hit in hits.EnumerateArray())
            {
                var project = new PackProject(
                    hit.GetProperty("project_id").GetString() ?? "",
                    hit.GetProperty("title").GetString() ?? "Unknown",
                    hit.TryGetProperty("description", out var description) ? description.GetString() ?? "" : "",
                    hit.TryGetProperty("downloads", out var downloads) ? downloads.GetInt64() : 0,
                    hit.TryGetProperty("icon_url", out var icon) ? icon.GetString() ?? "" : "");
                _projects.Add(project);
                _results.Items.Add(project);
            }
            _status.Text = _projects.Count == 0 ? "No compatible projects found." : "Page " + (_page + 1) + " · Found " + _projects.Count + " compatible projects.";
            _previousPage.Enabled = _page > 0;
            _nextPage.Enabled = hits.GetArrayLength() == 50;
        }
        catch (Exception ex)
        {
            _status.Text = "Modrinth search failed: " + ex.Message;
        }
        finally
        {
            _searchButton.Enabled = true;
        }
    }

    private async Task LoadVersionsAsync()
    {
        _versions.Items.Clear();
        _install.Enabled = false;
        if (_results.SelectedItem is not PackProject project)
            return;
        try
        {
            var url = "https://api.modrinth.com/v2/project/" + Uri.EscapeDataString(project.Id) +
                      "/version?game_versions=" + Uri.EscapeDataString(JsonSerializer.Serialize(new[] { _profile.MinecraftVersion }));
            using var response = await Client.GetAsync(url);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (!ReferenceEquals(_results.SelectedItem, project))
                return;
            foreach (var version in document.RootElement.EnumerateArray())
            {
                if (!version.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array)
                    continue;
                var file = files.EnumerateArray().FirstOrDefault(item =>
                    item.TryGetProperty("primary", out var primary) && primary.ValueKind == JsonValueKind.True);
                if (file.ValueKind == JsonValueKind.Undefined)
                    file = files.EnumerateArray().FirstOrDefault();
                if (file.ValueKind == JsonValueKind.Undefined)
                    continue;
                var downloadUrl = file.TryGetProperty("url", out var urlElement) ? urlElement.GetString() ?? "" : "";
                if (!Uri.TryCreate(downloadUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                    continue;
                var fileName = file.TryGetProperty("filename", out var nameElement) ? nameElement.GetString() ?? "pack.zip" : "pack.zip";
                var sha1 = file.TryGetProperty("hashes", out var hashes) && hashes.TryGetProperty("sha1", out var hashElement)
                    ? hashElement.GetString() ?? ""
                    : "";
                var versionName = version.TryGetProperty("name", out var versionNameElement) ? versionNameElement.GetString() ?? "" : "";
                var versionId = version.TryGetProperty("id", out var versionIdElement) ? versionIdElement.GetString() ?? "" : "";
                _versions.Items.Add(new PackVersion(project.Id, project.Title, versionId, versionName, fileName, downloadUrl, sha1));
            }
            if (_versions.Items.Count > 0)
            {
                _versions.SelectedIndex = 0;
                _status.Text = project.Title + ": " + _versions.Items.Count + " compatible versions.";
            }
            else
            {
                _status.Text = "No downloadable version found for this Minecraft version.";
            }
        }
        catch (Exception ex)
        {
            _status.Text = "Could not load versions: " + ex.Message;
        }
    }

    private async Task InstallSelectedAsync()
    {
        if (_versions.SelectedItem is not PackVersion version)
            return;
        _install.Enabled = false;
        _searchButton.Enabled = false;
        try
        {
            if (_datapack)
                await InstallDatapackAsync(version);
            else
                ApplyResourcePack(version);
        }
        catch (Exception ex)
        {
            _status.Text = "Could not apply pack: " + ex.Message;
            MessageBox.Show(this, ex.Message, "Modrinth pack error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _install.Enabled = _versions.SelectedItem is PackVersion;
            _searchButton.Enabled = true;
        }
    }

    private async Task InstallDatapackAsync(PackVersion version)
    {
        var worldDirectory = BackupService.GetWorldPath(_profile, _serverDirectory);
        var datapacksDirectory = Path.Combine(worldDirectory, "datapacks");
        Directory.CreateDirectory(datapacksDirectory);
        var safeName = Path.GetFileName(version.FileName);
        if (string.IsNullOrWhiteSpace(safeName) || !safeName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The selected Modrinth file is not a ZIP datapack.");
        var destination = Path.Combine(datapacksDirectory, safeName);
        _status.Text = "Downloading " + version.ProjectName + "...";
        _progress.Value = 0;
        using var response = await Client.GetAsync(version.Url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var input = await response.Content.ReadAsStreamAsync())
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81920];
                int read;
                long total = 0;
                while ((read = await input.ReadAsync(buffer)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read));
                    total += read;
                    if (response.Content.Headers.ContentLength is long length && length > 0)
                        _progress.Value = (int)Math.Clamp(total * 100 / length, 0, 100);
                }
            }
            using (var archive = System.IO.Compression.ZipFile.OpenRead(temporary))
            {
                if (!archive.Entries.Any(entry => entry.FullName.EndsWith("pack.mcmeta", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("The downloaded ZIP does not contain pack.mcmeta and is not a valid Java datapack.");
            }
            File.Move(temporary, destination, true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
        _progress.Value = 100;
        _status.Text = "Installed " + version.ProjectName + " into the world datapacks folder. Run /reload or restart the server.";
    }

    private void ApplyResourcePack(PackVersion version)
    {
        if (string.IsNullOrWhiteSpace(version.Sha1) || version.Sha1.Length != 40 || version.Sha1.Any(character => !Uri.IsHexDigit(character)))
            throw new InvalidDataException("Modrinth did not provide a valid SHA-1 hash for this resource pack.");

        var path = Path.Combine(_serverDirectory, "server.properties");
        var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();
        SetProperty(lines, "resource-pack", version.Url);
        SetProperty(lines, "resource-pack-sha1", version.Sha1.ToLowerInvariant());
        if (!lines.Any(line => line.TrimStart().StartsWith("require-resource-pack=", StringComparison.OrdinalIgnoreCase)))
            SetProperty(lines, "require-resource-pack", "false");
        File.WriteAllLines(path, lines);
        _progress.Value = 100;
        _status.Text = "Applied " + version.ProjectName + " using its Modrinth download URL and SHA-1. Restart the server for players to receive it.";
        MessageBox.Show(this, "Resource pack URL and SHA-1 were saved to server.properties. Players can download the pack directly from Modrinth.", "Resource pack applied", MessageBoxButtons.OK, MessageBoxIcon.Information);
        DialogResult = DialogResult.OK;
        Close();
    }

    private static void SetProperty(List<string> lines, string key, string value)
    {
        var index = lines.FindIndex(line => line.TrimStart().StartsWith(key + "=", StringComparison.OrdinalIgnoreCase));
        var updated = key + "=" + value;
        if (index >= 0)
            lines[index] = updated;
        else
            lines.Add(updated);
    }

    private sealed record PackProject(string Id, string Title, string Description, long Downloads, string IconUrl)
    {
        public override string ToString() => Title + " · " + Downloads.ToString("N0") + " downloads";
    }

    private sealed record PackVersion(string ProjectId, string ProjectName, string VersionId, string VersionName, string FileName, string Url, string Sha1)
    {
        public override string ToString() => (string.IsNullOrWhiteSpace(VersionName) ? VersionId : VersionName) + " — " + FileName;
    }
}
