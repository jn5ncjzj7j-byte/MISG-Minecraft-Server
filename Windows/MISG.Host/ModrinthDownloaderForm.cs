using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using SkiaSharp;

namespace MISG.Host;

public sealed class ModrinthDownloaderForm : Form
{
    private static readonly HttpClient Client = CreateClient();
    private readonly ServerProfile _profile;
    private readonly string _serverDirectory;
    private readonly TextBox _search = new();
    private readonly Button _searchButton = new();
    private readonly Button _previousPage = new();
    private readonly Button _nextPage = new();
    private readonly Label _pageLabel = new();
    private int _page;
    private readonly ListBox _results = new();
    private readonly ComboBox _versions = new();
    private readonly Button _install = new();
    private readonly Button _updatesButton = new();
    private readonly Label _status = new();
    private readonly ProgressBar _progress = new();
    private readonly Label _progressPercent = new();
    private readonly bool _plugins;
    private string Loader => _plugins ? "paper" : _profile.ServerSoftware.ToLowerInvariant();
    private readonly Dictionary<string, Bitmap> _icons = new();
    private readonly HashSet<string> _iconLoads = new(StringComparer.Ordinal);
    private readonly HashSet<string> _iconFailures = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _iconLoadLimiter = new(4);
    private readonly HashSet<string> _installedProjectIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly Color _surface = Color.FromArgb(24, 30, 42);
    private readonly Color _muted = Color.FromArgb(155, 166, 188);

    public ModrinthDownloaderForm(ServerProfile profile, string serverDirectory)
    {
        ResponsiveLayout.Enable(this);
        MISG.Host.ResponsiveLayout.Enable(this);
        _profile = profile;
        _serverDirectory = serverDirectory;
        _plugins = profile.ServerSoftware.Equals("Paper", StringComparison.OrdinalIgnoreCase) || profile.ServerSoftware.Equals("Purpur", StringComparison.OrdinalIgnoreCase);
        RefreshInstalledProjects();
        Text = _plugins ? "Modrinth Plugin Downloader" : "Modrinth Mod Downloader";
        Size = new Size(1120, 760);
        MinimumSize = new Size(820, 620);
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
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MISG-Minecraft-USB/1.0 (Modrinth integration)");
        return client;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), RowCount = 4, ColumnCount = 1, BackColor = BackColor };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        Controls.Add(root);

        var header = new Panel { Dock = DockStyle.Fill, BackColor = BackColor };
        header.Controls.Add(new Label { Text = _plugins ? "Plugin Browser" : "Mod Browser", Font = new Font("Segoe UI", 23, FontStyle.Bold), ForeColor = Color.White, AutoSize = true, Location = new Point(0, 2) });
        header.Controls.Add(new Label { Text = $"Discover projects for Minecraft {_profile.MinecraftVersion} · {(_plugins ? "Paper-compatible" : Loader)} · Ctrl/Shift-click to select multiple", Font = new Font("Segoe UI", 10), ForeColor = _muted, AutoSize = true, Location = new Point(2, 43) });
        _updatesButton.Text = "Check installed updates";
        _updatesButton.Location = new Point(820, 14);
        _updatesButton.Size = new Size(250, 38);
        _updatesButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _updatesButton.BackColor = Color.FromArgb(55, 62, 78);
        _updatesButton.ForeColor = Color.White;
        _updatesButton.FlatStyle = FlatStyle.Flat;
        _updatesButton.FlatAppearance.BorderSize = 0;
        _updatesButton.Click += async (_, _) => await CheckInstalledUpdatesAsync();
        header.Controls.Add(_updatesButton);
        root.Controls.Add(header, 0, 0);

        var searchRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Padding = new Padding(0, 5, 0, 5) };
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        _search.Dock = DockStyle.Fill;
        _search.Font = new Font("Segoe UI", 12);
        _search.PlaceholderText = "  Search mods, performance, maps, minimaps...";
        _search.BackColor = _surface;
        _search.ForeColor = Color.White;
        _search.BorderStyle = BorderStyle.FixedSingle;
        _search.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await SearchAsync(); } };
        searchRow.Controls.Add(_search, 0, 0);
        _searchButton.Text = "Search";
        _searchButton.Dock = DockStyle.Fill;
        _searchButton.Margin = new Padding(10, 0, 0, 0);
        _searchButton.BackColor = Color.FromArgb(105, 92, 255);
        _searchButton.ForeColor = Color.White;
        _searchButton.FlatStyle = FlatStyle.Flat;
        _searchButton.FlatAppearance.BorderSize = 0;
        _searchButton.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        _searchButton.Click += async (_, _) => await SearchAsync();
        searchRow.Controls.Add(_searchButton, 1, 0);
        _previousPage.Text = "‹";
        _previousPage.Dock = DockStyle.Fill;
        _previousPage.Enabled = false;
        _previousPage.Click += async (_, _) => { if (_page > 0) { _page--; await SearchAsync(false); } };
        searchRow.Controls.Add(_previousPage, 2, 0);
        _nextPage.Text = "›";
        _nextPage.Dock = DockStyle.Fill;
        _nextPage.Enabled = false;
        _nextPage.Click += async (_, _) => { _page++; await SearchAsync(false); };
        searchRow.Controls.Add(_nextPage, 3, 0);
        root.Controls.Add(searchRow, 0, 1);

        var resultsPanel = new Panel { Dock = DockStyle.Fill, BackColor = _surface, Padding = new Padding(12) };
        _results.Dock = DockStyle.Fill;
        _results.BackColor = _surface;
        _results.ForeColor = Color.White;
        _results.BorderStyle = BorderStyle.None;
        _results.Font = new Font("Segoe UI", 10);
        _results.DrawMode = DrawMode.OwnerDrawFixed;
        _results.SelectionMode = SelectionMode.MultiExtended;
        _results.ItemHeight = 94;
        _results.IntegralHeight = false;
        _results.DrawItem += DrawProjectItem;
        _results.MouseDown += ResultsMouseDown;
        _results.SelectedIndexChanged += async (_, _) =>
        {
            if (_results.SelectedItems.Count > 1)
            {
                _versions.Items.Clear();
                _versions.Enabled = false;
                _install.Text = _plugins ? "Install selected plugins" : "Install selected mods";
                _install.Enabled = true;
                _status.Text = _results.SelectedItems.Count + " projects selected. The latest compatible versions will be installed.";
                return;
            }

            _versions.Enabled = true;
            _install.Text = _plugins ? "Install plugin" : "Install mod";
            await LoadVersionsAsync();
        };
        resultsPanel.Controls.Add(_results);
        root.Controls.Add(resultsPanel, 0, 2);

        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(0, 10, 0, 0) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        _versions.Dock = DockStyle.Fill;
        _versions.DropDownStyle = ComboBoxStyle.DropDownList;
        _versions.BackColor = _surface;
        _versions.ForeColor = Color.White;
        bottom.Controls.Add(_versions, 0, 0);
        _install.Text = _plugins ? "Install plugin" : "Install mod";
        _install.Dock = DockStyle.Fill;
        _install.Margin = new Padding(10, 0, 0, 0);
        _install.BackColor = Color.FromArgb(105, 92, 255);
        _install.ForeColor = Color.White;
        _install.FlatStyle = FlatStyle.Flat;
        _install.FlatAppearance.BorderSize = 0;
        _install.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        _install.Enabled = false;
        _install.Click += async (_, _) => await InstallSelectedAsync();
        bottom.Controls.Add(_install, 1, 0);
        _status.Text = $"Ready · Minecraft {_profile.MinecraftVersion} · {(_plugins ? "Paper plugins" : "Fabric mods")}";
        _status.ForeColor = _muted;
        _status.Dock = DockStyle.Fill;
        _status.TextAlign = ContentAlignment.MiddleLeft;
        bottom.Controls.Add(_status, 0, 1);
        bottom.SetColumnSpan(_status, 2);
        var progressPanel = new Panel { Dock = DockStyle.Fill, Visible = false };
        _progress.Dock = DockStyle.Fill;
        _progress.Margin = new Padding(0, 4, 78, 4);
        progressPanel.Controls.Add(_progress);
        _progressPercent.Text = "0%";
        _progressPercent.ForeColor = _muted;
        _progressPercent.TextAlign = ContentAlignment.MiddleRight;
        _progressPercent.Dock = DockStyle.Right;
        _progressPercent.Width = 64;
        progressPanel.Controls.Add(_progressPercent);
        bottom.Controls.Add(progressPanel, 0, 2);
        bottom.SetColumnSpan(progressPanel, 2);
        root.Controls.Add(bottom, 0, 3);
    }

    private void ResultsMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right)
            return;
        var index = _results.IndexFromPoint(e.Location);
        if (index < 0 || _results.Items[index] is not ModrinthProject project)
            return;
        _results.SelectedIndex = index;
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open description page", null, (_, _) =>
            Process.Start(new ProcessStartInfo("https://modrinth.com/project/" + Uri.EscapeDataString(project.Id)) { UseShellExecute = true }));
        menu.Show(_results, e.Location);
    }

    private void RefreshInstalledProjects()
    {
        _installedProjectIds.Clear();
        foreach (var addon in LoadInstalledAddons())
        {
            if (addon.Loader.Equals(Loader, StringComparison.OrdinalIgnoreCase) && IsAddonFilePresent(addon))
                _installedProjectIds.Add(addon.ProjectId);
        }
    }

    private bool IsProjectInstalled(string projectId) => _installedProjectIds.Contains(projectId);

    private void DrawProjectItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _results.Items.Count)
            return;
        var project = (ModrinthProject)_results.Items[e.Index]!;
        var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        var installed = IsProjectInstalled(project.Id);
        using var background = new SolidBrush(selected ? Color.FromArgb(55, 62, 88) : installed ? Color.FromArgb(24, 58, 43) : _surface);
        e.Graphics.FillRectangle(background, e.Bounds);
        var iconRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 15, 64, 64);
        using var placeholder = new SolidBrush(Color.FromArgb(48, 56, 75));
        e.Graphics.FillRectangle(placeholder, iconRect);
        if (_icons.TryGetValue(project.Id, out var icon))
            e.Graphics.DrawImage(icon, iconRect);
        else
        {
            RequestProjectIcon(project);
            using var initialBrush = new SolidBrush(Color.White);
            using var initialFont = new Font("Segoe UI", 22, FontStyle.Bold);
            var initial = string.IsNullOrWhiteSpace(project.Title) ? "?" : project.Title[..1].ToUpperInvariant();
            var size = e.Graphics.MeasureString(initial, initialFont);
            e.Graphics.DrawString(initial, initialFont, initialBrush, iconRect.X + (iconRect.Width - size.Width) / 2, iconRect.Y + (iconRect.Height - size.Height) / 2);
        }
        using var titleBrush = new SolidBrush(installed ? Color.FromArgb(116, 235, 158) : Color.White);
        using var descriptionBrush = new SolidBrush(_muted);
        using var metaBrush = new SolidBrush(Color.FromArgb(133, 145, 169));
        using var titleFont = new Font("Segoe UI", 11, FontStyle.Bold);
        using var bodyFont = new Font("Segoe UI", 9);
        e.Graphics.DrawString(project.Title, titleFont, titleBrush, e.Bounds.X + 88, e.Bounds.Y + 12);
        var description = project.Description.Length > 150 ? project.Description[..147] + "..." : project.Description;
        e.Graphics.DrawString(description, bodyFont, descriptionBrush, new RectangleF(e.Bounds.X + 88, e.Bounds.Y + 39, e.Bounds.Width - 105, 32));
        e.Graphics.DrawString(installed ? $"✓ Downloaded · {project.Downloads:N0} downloads" : $"{project.Downloads:N0} downloads", bodyFont, installed ? titleBrush : metaBrush, e.Bounds.X + 88, e.Bounds.Y + 72);
        e.DrawFocusRectangle();
    }

    private async Task SearchAsync(bool resetPage = true)
    {
        if (resetPage)
            _page = 0;
        _searchButton.Enabled = false;
        _previousPage.Enabled = false;
        _nextPage.Enabled = false;
        _status.ForeColor = _muted;
        _status.Text = "Searching Modrinth...";
        _results.Items.Clear();
        _versions.Items.Clear();
        _install.Enabled = false;
        try
        {
            var projectType = _plugins ? "plugin" : "mod";
            var loader = Loader;
            var facets = JsonSerializer.Serialize(new[]
            {
                new[] { $"project_type:{projectType}" },
                new[] { $"versions:{_profile.MinecraftVersion}" },
                new[] { $"categories:{loader}" }
            });
            var url = "https://api.modrinth.com/v2/search?query=" +
                      Uri.EscapeDataString(_search.Text.Trim()) +
                      "&limit=50&offset=" + (_page * 50) + "&facets=" + Uri.EscapeDataString(facets);
            using var response = await Client.GetAsync(url);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var hits = document.RootElement.GetProperty("hits");
            foreach (var hit in hits.EnumerateArray())
            {
                var item = new ModrinthProject(
                    hit.GetProperty("project_id").GetString() ?? "",
                    hit.GetProperty("title").GetString() ?? "Unknown project",
                    hit.TryGetProperty("description", out var description) ? description.GetString() ?? "" : "",
                    hit.TryGetProperty("downloads", out var downloads) ? downloads.GetInt64() : 0,
                    hit.TryGetProperty("icon_url", out var iconUrl) ? iconUrl.GetString() ?? "" : "");
                _results.Items.Add(item);
            }
            _status.Text = _results.Items.Count == 0
                ? "No compatible results. Try another search or check the loader and game version."
                : $"Page {_page + 1} · Found {_results.Items.Count} compatible projects.";
            _previousPage.Enabled = _page > 0;
            _nextPage.Enabled = hits.GetArrayLength() == 50;
        }
        catch (Exception ex)
        {
            _status.Text = "Search failed: " + ex.Message;
        }
        finally
        {
            _searchButton.Enabled = true;
        }
    }

    private void RequestProjectIcon(ModrinthProject project)
    {
        if (_icons.ContainsKey(project.Id) || _iconFailures.Contains(project.Id) || !_iconLoads.Add(project.Id))
            return;

        _ = LoadProjectIconAsync(project);
    }

    private async Task LoadProjectIconAsync(ModrinthProject project)
    {
        Bitmap? bitmap = null;
        try
        {
            await _iconLoadLimiter.WaitAsync();
            try
            {
                var iconUrl = project.IconUrl;
                if (string.IsNullOrWhiteSpace(iconUrl) || !Uri.TryCreate(iconUrl, UriKind.Absolute, out var iconUri) || iconUri.Scheme != Uri.UriSchemeHttps)
                {
                    using var metadataResponse = await Client.GetAsync("https://api.modrinth.com/v2/project/" + Uri.EscapeDataString(project.Id));
                    metadataResponse.EnsureSuccessStatusCode();
                    using var metadata = JsonDocument.Parse(await metadataResponse.Content.ReadAsStringAsync());
                    iconUrl = metadata.RootElement.TryGetProperty("icon_url", out var metadataIcon) ? metadataIcon.GetString() ?? "" : "";
                }
                if (!Uri.TryCreate(iconUrl, UriKind.Absolute, out var validIconUri) || validIconUri.Scheme != Uri.UriSchemeHttps)
                    throw new InvalidDataException("No valid project icon URL was provided.");
                using var response = await Client.GetAsync(validIconUri, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength is long length && length > 2 * 1024 * 1024)
                    throw new InvalidDataException("The project icon is larger than the allowed image size.");

                await using var stream = await response.Content.ReadAsStreamAsync();
                using var buffer = new MemoryStream();
                var chunk = new byte[81920];
                int read;
                while ((read = await stream.ReadAsync(chunk)) > 0)
                {
                    if (buffer.Length + read > 2 * 1024 * 1024)
                        throw new InvalidDataException("The project icon is larger than the allowed image size.");
                    await buffer.WriteAsync(chunk.AsMemory(0, read));
                }
                using var decoded = SKBitmap.Decode(buffer.ToArray()) ?? throw new InvalidDataException("The project icon could not be decoded.");
                using var resized = decoded.Resize(new SKImageInfo(64, 64), SKFilterQuality.Medium) ?? throw new InvalidDataException("The project icon could not be resized.");
                using var image = SKImage.FromBitmap(resized);
                using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
                using var png = new MemoryStream(encoded.ToArray());
                using var source = System.Drawing.Image.FromStream(png);
                bitmap = new Bitmap(source);
            }
            finally
            {
                _iconLoadLimiter.Release();
            }

            if (IsDisposed || !IsHandleCreated)
                return;

            _icons[project.Id] = bitmap;
            bitmap = null;
            _results.Invalidate();
        }
        catch
        {
        }
        finally
        {
            bitmap?.Dispose();
            if (!IsDisposed && !_icons.ContainsKey(project.Id))
                _iconFailures.Add(project.Id);
            _iconLoads.Remove(project.Id);
        }
    }

    private async Task LoadVersionsAsync()
    {
        _install.Enabled = false;
        _versions.Items.Clear();
        if (_results.SelectedItem is not ModrinthProject project)
            return;
        try
        {
            var loader = Loader;
            var url = "https://api.modrinth.com/v2/project/" + Uri.EscapeDataString(project.Id) +
                      "/version?game_versions=" + Uri.EscapeDataString(JsonSerializer.Serialize(new[] { _profile.MinecraftVersion })) +
                      "&loaders=" + Uri.EscapeDataString(JsonSerializer.Serialize(new[] { loader }));
            using var response = await Client.GetAsync(url);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (_results.SelectedItems.Count != 1 || !ReferenceEquals(_results.SelectedItem, project))
                return;
            foreach (var version in document.RootElement.EnumerateArray())
            {
                var files = version.GetProperty("files");
                var file = files.EnumerateArray().FirstOrDefault(f =>
                    f.TryGetProperty("primary", out var primary) && primary.GetBoolean());
                if (file.ValueKind == JsonValueKind.Undefined)
                    file = files.EnumerateArray().FirstOrDefault();
                if (file.ValueKind == JsonValueKind.Undefined)
                    continue;
                var item = ParseModrinthFile(version, project.Id, project.Title);
                if (item is not null)
                    _versions.Items.Add(item);
            }
            if (_versions.Items.Count > 0)
            {
                _versions.SelectedIndex = 0;
                _install.Enabled = true;
                _status.Text = $"{project.Title}: {_versions.Items.Count} compatible file versions.";
            }
            else
            {
                _status.Text = "No downloadable files matched this Minecraft version and loader.";
            }
        }
        catch (Exception ex)
        {
            _status.Text = "Could not load project versions: " + ex.Message;
        }
    }

    private async Task InstallSelectedAsync()
    {
        var selectedProjects = _results.SelectedItems.Cast<ModrinthProject>().ToList();
        if (selectedProjects.Count == 0)
            return;

        _install.Enabled = false;
        _searchButton.Enabled = false;
        _updatesButton.Enabled = false;
        _progress.Value = 0;
        if (_progress.Parent is not null)
            _progress.Parent.Visible = true;
        _progressPercent.Text = "0%";
        var stagingDirectory = Path.Combine(Path.GetTempPath(), "MISG-Modrinth-" + Guid.NewGuid().ToString("N"));
        try
        {
            var roots = new List<ModrinthFile>();
            foreach (var project in selectedProjects)
            {
                _status.Text = "Checking compatible versions for " + project.Title + "...";
                ModrinthFile? file;
                if (selectedProjects.Count == 1 && _versions.SelectedItem is ModrinthFile selectedFile)
                    file = selectedFile;
                else
                    file = await GetLatestFileAsync(project.Id, project.Title);

                if (file is null)
                    throw new InvalidDataException("No compatible downloadable version was found for " + project.Title + ".");
                roots.Add(file);
            }

            var resolution = await BuildInstallPlanAsync(roots);
            if (resolution.Conflicts.Count > 0)
            {
                var details = string.Join(Environment.NewLine, resolution.Conflicts.Distinct());
                _status.Text = "Installation stopped because dependency conflicts were found.";
                MessageBox.Show(this, details, "Mod dependency conflict", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (resolution.Files.Count == 0)
            {
                if (_progress.Parent is not null)
                    _progress.Parent.Visible = false;
                _status.ForeColor = Color.FromArgb(116, 235, 158);
                _status.Text = "All selected mods and required dependencies are already installed.";
                return;
            }

            var folderName = _plugins ? "plugins" : "mods";
            var destinationDirectory = Path.Combine(_serverDirectory, folderName);
            Directory.CreateDirectory(destinationDirectory);

            var duplicateNames = resolution.Files
                .GroupBy(item => Path.GetFileName(item.FileName), StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .ToList();
            if (duplicateNames.Count > 0)
                throw new InvalidDataException("Different projects resolve to the same file name: " + string.Join(", ", duplicateNames));

            var overwriteFiles = resolution.Files
                .Select(item => Path.GetFileName(item.FileName))
                .Where(name => File.Exists(Path.Combine(destinationDirectory, name)))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (overwriteFiles.Count > 0)
            {
                var answer = MessageBox.Show(
                    this,
                    "These files already exist and will be replaced:" + Environment.NewLine + string.Join(Environment.NewLine, overwriteFiles) + Environment.NewLine + Environment.NewLine + "Continue?",
                    "Replace existing add-ons",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (answer != DialogResult.Yes)
                    return;
            }

            Directory.CreateDirectory(stagingDirectory);
            for (var index = 0; index < resolution.Files.Count; index++)
            {
                var item = resolution.Files[index];
                var safeFileName = Path.GetFileName(item.FileName);
                if (string.IsNullOrWhiteSpace(safeFileName))
                    throw new InvalidDataException("Modrinth returned an invalid file name for " + item.Name + ".");

                _status.Text = "Downloading " + item.Name + " (" + (index + 1) + "/" + resolution.Files.Count + ")...";
                using var response = await Client.GetAsync(item.Url, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                var stagedPath = Path.Combine(stagingDirectory, index.ToString("D4") + "-" + safeFileName);
                await using (var input = await response.Content.ReadAsStreamAsync())
                await using (var output = new FileStream(stagedPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var buffer = new byte[81920];
                    int read;
                    long total = 0;
                    while ((read = await input.ReadAsync(buffer)) > 0)
                    {
                        await output.WriteAsync(buffer.AsMemory(0, read));
                        total += read;
                        if (response.Content.Headers.ContentLength is long length && length > 0)
                        {
                            var fileProgress = (int)Math.Clamp(total * 100 / length, 0, 100);
                            _progress.Value = Math.Clamp((index * 100 + fileProgress) / resolution.Files.Count, 0, 100);
                            _progressPercent.Text = _progress.Value.ToString() + "%";
                        }
                    }
                    if (total < 4)
                        throw new InvalidDataException("The downloaded file is empty or incomplete: " + item.Name);
                }
            }

            var previouslyInstalled = LoadInstalledAddons();
            for (var index = 0; index < resolution.Files.Count; index++)
            {
                var item = resolution.Files[index];
                var safeFileName = Path.GetFileName(item.FileName);
                var stagedPath = Path.Combine(stagingDirectory, index.ToString("D4") + "-" + safeFileName);
                var destination = Path.Combine(destinationDirectory, safeFileName);
                File.Move(stagedPath, destination, true);

                var previous = previouslyInstalled.FirstOrDefault(entry =>
                    entry.ProjectId.Equals(item.ProjectId, StringComparison.OrdinalIgnoreCase));
                if (previous is not null && !previous.FileName.Equals(safeFileName, StringComparison.OrdinalIgnoreCase))
                {
                    var previousPath = Path.Combine(destinationDirectory, Path.GetFileName(previous.FileName));
                    if (File.Exists(previousPath))
                        File.Delete(previousPath);
                }

                SaveInstalledAddon(new InstalledAddon(item.ProjectId, item.Name, item.VersionId, item.VersionNumber, safeFileName, Loader));
            }

            RefreshInstalledProjects();
            _results.Invalidate();
            _progress.Value = 100;
            _progressPercent.Text = "100%";
            _status.ForeColor = Color.FromArgb(116, 235, 158);
            _status.Text = "Installed " + resolution.Files.Count + " add-on(s), including required dependencies. Restart the server to load them.";
        }
        catch (Exception ex)
        {
            _status.Text = "Installation failed: " + ex.Message;
            MessageBox.Show(this, ex.Message, "Modrinth installation failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            try
            {
                if (Directory.Exists(stagingDirectory))
                    Directory.Delete(stagingDirectory, true);
            }
            catch
            {
            }
            _searchButton.Enabled = true;
            _updatesButton.Enabled = true;
            _install.Enabled = _results.SelectedItems.Count > 1 || _versions.Items.Count > 0;
        }
    }

    private async Task<ModrinthFile?> GetLatestFileAsync(string projectId, string projectName)
    {
        var url = "https://api.modrinth.com/v2/project/" + Uri.EscapeDataString(projectId) +
                  "/version?game_versions=" + Uri.EscapeDataString(JsonSerializer.Serialize(new[] { _profile.MinecraftVersion })) +
                  "&loaders=" + Uri.EscapeDataString(JsonSerializer.Serialize(new[] { Loader }));
        using var response = await Client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        foreach (var version in document.RootElement.EnumerateArray())
        {
            var file = ParseModrinthFile(version, projectId, projectName);
            if (file is not null)
                return file;
        }
        return null;
    }

    private async Task<ModrinthFile?> GetVersionByIdAsync(string versionId, string fallbackProjectId)
    {
        var url = "https://api.modrinth.com/v2/version/" + Uri.EscapeDataString(versionId);
        using var response = await Client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return ParseModrinthFile(document.RootElement, fallbackProjectId, fallbackProjectId);
    }

    private ModrinthFile? ParseModrinthFile(JsonElement version, string fallbackProjectId, string fallbackName)
    {
        if (!version.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array)
            return null;
        var file = files.EnumerateArray().FirstOrDefault(item =>
            item.TryGetProperty("primary", out var primary) && primary.ValueKind == JsonValueKind.True);
        if (file.ValueKind == JsonValueKind.Undefined)
            file = files.EnumerateArray().FirstOrDefault();
        if (file.ValueKind == JsonValueKind.Undefined)
            return null;

        var url = file.TryGetProperty("url", out var urlElement) ? urlElement.GetString() ?? "" : "";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var fileUri) || fileUri.Scheme != Uri.UriSchemeHttps)
            return null;

        var projectId = version.TryGetProperty("project_id", out var projectElement)
            ? projectElement.GetString() ?? fallbackProjectId
            : fallbackProjectId;
        var versionId = version.TryGetProperty("id", out var idElement) ? idElement.GetString() ?? "" : "";
        var versionNumber = version.TryGetProperty("version_number", out var numberElement) ? numberElement.GetString() ?? "" : "";
        var versionName = version.TryGetProperty("name", out var nameElement) ? nameElement.GetString() ?? versionNumber : versionNumber;
        var fileName = file.TryGetProperty("filename", out var fileNameElement) ? fileNameElement.GetString() ?? "download.jar" : "download.jar";
        var dependencies = new List<ModrinthDependency>();
        if (version.TryGetProperty("dependencies", out var dependencyArray) && dependencyArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var dependency in dependencyArray.EnumerateArray())
            {
                var project = dependency.TryGetProperty("project_id", out var dependencyProject) ? dependencyProject.GetString() : null;
                var dependencyVersion = dependency.TryGetProperty("version_id", out var dependencyVersionElement) ? dependencyVersionElement.GetString() : null;
                var dependencyType = dependency.TryGetProperty("dependency_type", out var dependencyTypeElement) ? dependencyTypeElement.GetString() ?? "" : "";
                var dependencyFile = dependency.TryGetProperty("file_name", out var dependencyFileElement) ? dependencyFileElement.GetString() : null;
                dependencies.Add(new ModrinthDependency(project, dependencyVersion, dependencyType, dependencyFile));
            }
        }

        return new ModrinthFile(projectId, string.IsNullOrWhiteSpace(fallbackName) ? projectId : fallbackName, versionName, fileName, url, versionId, versionNumber, dependencies);
    }

    private async Task<InstallResolution> BuildInstallPlanAsync(IReadOnlyList<ModrinthFile> roots)
    {
        var resolved = new Dictionary<string, ModrinthFile>(StringComparer.OrdinalIgnoreCase);
        var conflicts = new List<string>();
        var installed = LoadInstalledAddons();
        var rootIds = roots.Select(item => item.ProjectId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var visitedVersions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        async Task VisitAsync(ModrinthFile item, bool requiredDependency)
        {
            if (string.IsNullOrWhiteSpace(item.ProjectId) || string.IsNullOrWhiteSpace(item.VersionId))
            {
                conflicts.Add("A selected project or dependency has missing version information.");
                return;
            }

            var visitKey = item.ProjectId + ":" + item.VersionId;
            if (!visitedVersions.Add(visitKey))
                return;

            if (resolved.TryGetValue(item.ProjectId, out var existingPlan))
            {
                if (!existingPlan.VersionId.Equals(item.VersionId, StringComparison.OrdinalIgnoreCase))
                    conflicts.Add(item.Name + " is required at two different versions: " + existingPlan.VersionNumber + " and " + item.VersionNumber + ".");
                return;
            }

            var installedItem = installed.FirstOrDefault(entry =>
                entry.ProjectId.Equals(item.ProjectId, StringComparison.OrdinalIgnoreCase) &&
                IsAddonFilePresent(entry));
            var alreadyInstalled = installedItem is not null &&
                installedItem.VersionId.Equals(item.VersionId, StringComparison.OrdinalIgnoreCase);

            if (requiredDependency && installedItem is not null && !alreadyInstalled)
            {
                conflicts.Add(item.Name + " is already installed as version " + installedItem.VersionNumber + " but a selected mod requires " + item.VersionNumber + ".");
                return;
            }

            if (!alreadyInstalled)
                resolved[item.ProjectId] = item;

            foreach (var dependency in item.Dependencies)
            {
                if (dependency.Type.Equals("required", StringComparison.OrdinalIgnoreCase))
                {
                    ModrinthFile? dependencyFile = null;
                    try
                    {
                        if (!string.IsNullOrWhiteSpace(dependency.VersionId))
                            dependencyFile = await GetVersionByIdAsync(dependency.VersionId, dependency.ProjectId ?? "");
                        else if (!string.IsNullOrWhiteSpace(dependency.ProjectId))
                            dependencyFile = await GetLatestFileAsync(dependency.ProjectId, dependency.ProjectId);
                    }
                    catch (Exception ex)
                    {
                        conflicts.Add("Could not resolve a required dependency for " + item.Name + ": " + ex.Message);
                    }

                    if (dependencyFile is null)
                    {
                        conflicts.Add("A required dependency for " + item.Name + " has no compatible downloadable version.");
                        continue;
                    }

                    await VisitAsync(dependencyFile, true);
                }
                else if (dependency.Type.Equals("incompatible", StringComparison.OrdinalIgnoreCase))
                {
                    var targetProjectId = dependency.ProjectId;
                    ModrinthFile? targetVersion = null;
                    if (string.IsNullOrWhiteSpace(targetProjectId) && !string.IsNullOrWhiteSpace(dependency.VersionId))
                    {
                        try
                        {
                            targetVersion = await GetVersionByIdAsync(dependency.VersionId, "");
                            targetProjectId = targetVersion?.ProjectId;
                        }
                        catch
                        {
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(targetProjectId))
                    {
                        var planned = resolved.TryGetValue(targetProjectId, out var plannedItem);
                        var installedMatch = installed.FirstOrDefault(entry =>
                            entry.ProjectId.Equals(targetProjectId, StringComparison.OrdinalIgnoreCase) &&
                            IsAddonFilePresent(entry));
                        var versionMatches = string.IsNullOrWhiteSpace(dependency.VersionId) ||
                            (planned && plannedItem!.VersionId.Equals(dependency.VersionId, StringComparison.OrdinalIgnoreCase)) ||
                            (installedMatch is not null && installedMatch.VersionId.Equals(dependency.VersionId, StringComparison.OrdinalIgnoreCase));
                        if ((planned || installedMatch is not null) && versionMatches)
                            conflicts.Add(item.Name + " is incompatible with " + targetProjectId + ".");
                    }
                }
            }
        }

        foreach (var root in roots)
            await VisitAsync(root, false);

        foreach (var item in resolved.Values.ToList())
        {
            foreach (var dependency in item.Dependencies.Where(entry => entry.Type.Equals("incompatible", StringComparison.OrdinalIgnoreCase)))
            {
                var targetProjectId = dependency.ProjectId;
                ModrinthFile? targetVersion = null;
                if (string.IsNullOrWhiteSpace(targetProjectId) && !string.IsNullOrWhiteSpace(dependency.VersionId))
                {
                    try
                    {
                        targetVersion = await GetVersionByIdAsync(dependency.VersionId, "");
                        targetProjectId = targetVersion?.ProjectId;
                    }
                    catch
                    {
                    }
                }

                if (string.IsNullOrWhiteSpace(targetProjectId))
                    continue;

                var planned = resolved.TryGetValue(targetProjectId, out var plannedItem);
                var installedMatch = installed.FirstOrDefault(entry =>
                    entry.ProjectId.Equals(targetProjectId, StringComparison.OrdinalIgnoreCase) &&
                    IsAddonFilePresent(entry));
                var versionMatches = string.IsNullOrWhiteSpace(dependency.VersionId) ||
                    (planned && plannedItem!.VersionId.Equals(dependency.VersionId, StringComparison.OrdinalIgnoreCase)) ||
                    (installedMatch is not null && installedMatch.VersionId.Equals(dependency.VersionId, StringComparison.OrdinalIgnoreCase));
                if ((planned || installedMatch is not null) && versionMatches)
                    conflicts.Add(item.Name + " is incompatible with " + targetProjectId + ".");
            }
        }

        foreach (var rootId in rootIds)
        {
            var selectedVersions = roots.Where(item => item.ProjectId.Equals(rootId, StringComparison.OrdinalIgnoreCase)).ToList();
            if (selectedVersions.Select(item => item.VersionId).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
                conflicts.Add(rootId + " was selected with conflicting versions.");
        }

        return new InstallResolution(resolved.Values.ToList(), conflicts.Distinct().ToList());
    }

    private string InstalledMetadataPath => Path.Combine(_serverDirectory, ".misg-modrinth-installed.json");

    private List<InstalledAddon> LoadInstalledAddons()
    {
        try
        {
            if (File.Exists(InstalledMetadataPath))
                return JsonSerializer.Deserialize<List<InstalledAddon>>(File.ReadAllText(InstalledMetadataPath)) ?? new List<InstalledAddon>();
        }
        catch
        {
        }
        return new List<InstalledAddon>();
    }

    private bool IsAddonFilePresent(InstalledAddon addon)
    {
        var directory = Path.Combine(_serverDirectory, _plugins ? "plugins" : "mods");
        var fileName = Path.GetFileName(addon.FileName);
        return !string.IsNullOrWhiteSpace(fileName) && File.Exists(Path.Combine(directory, fileName));
    }

    private void SaveInstalledAddon(InstalledAddon addon)
    {
        var installed = LoadInstalledAddons();
        installed.RemoveAll(item =>
            item.FileName.Equals(addon.FileName, StringComparison.OrdinalIgnoreCase) ||
            item.ProjectId.Equals(addon.ProjectId, StringComparison.OrdinalIgnoreCase));
        installed.Add(addon);
        File.WriteAllText(InstalledMetadataPath, JsonSerializer.Serialize(installed, new JsonSerializerOptions { WriteIndented = true }));
    }

    private async Task CheckInstalledUpdatesAsync()
    {
        _updatesButton.Enabled = false;
        try
        {
            var installed = LoadInstalledAddons();
            if (installed.Count == 0)
            {
                MessageBox.Show(this, "No add-ons installed through MISG have update metadata yet. Newly installed Modrinth files will be tracked automatically.", "No tracked add-ons", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var updates = new List<(InstalledAddon Installed, string VersionId, string VersionNumber, string FileName, string Url)>();
            foreach (var addon in installed)
            {
                _status.Text = "Checking " + addon.Title + "...";
                var url = "https://api.modrinth.com/v2/project/" + Uri.EscapeDataString(addon.ProjectId) +
                          "/version?game_versions=" + Uri.EscapeDataString(JsonSerializer.Serialize(new[] { _profile.MinecraftVersion })) +
                          "&loaders=" + Uri.EscapeDataString(JsonSerializer.Serialize(new[] { addon.Loader }));
                using var response = await Client.GetAsync(url);
                response.EnsureSuccessStatusCode();
                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var latest = document.RootElement.EnumerateArray().FirstOrDefault();
                if (latest.ValueKind == JsonValueKind.Undefined)
                    continue;
                var latestId = latest.GetProperty("id").GetString() ?? "";
                if (latestId.Equals(addon.VersionId, StringComparison.OrdinalIgnoreCase))
                    continue;
                var files = latest.GetProperty("files");
                var file = files.EnumerateArray().FirstOrDefault(item => item.TryGetProperty("primary", out var primary) && primary.GetBoolean());
                if (file.ValueKind == JsonValueKind.Undefined)
                    file = files.EnumerateArray().FirstOrDefault();
                if (file.ValueKind == JsonValueKind.Undefined)
                    continue;
                var fileUrl = file.GetProperty("url").GetString() ?? "";
                if (!Uri.TryCreate(fileUrl, UriKind.Absolute, out var fileUri) || fileUri.Scheme != Uri.UriSchemeHttps)
                    continue;
                updates.Add((addon, latestId, latest.GetProperty("version_number").GetString() ?? "", file.GetProperty("filename").GetString() ?? addon.FileName, fileUrl));
            }

            if (updates.Count == 0)
            {
                _status.Text = "All tracked add-ons are up to date.";
                MessageBox.Show(this, "All tracked add-ons are up to date.", "No updates available", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var summary = string.Join(Environment.NewLine, updates.Select(item => item.Installed.Title + ": " + item.Installed.VersionNumber + " → " + item.VersionNumber));
            if (MessageBox.Show(this, summary + Environment.NewLine + Environment.NewLine + "Download and install these updates now?", "Updates available", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            var folder = Path.Combine(_serverDirectory, _plugins ? "plugins" : "mods");
            Directory.CreateDirectory(folder);
            foreach (var update in updates)
            {
                _status.Text = "Updating " + update.Installed.Title + "...";
                var newName = Path.GetFileName(update.FileName);
                if (string.IsNullOrWhiteSpace(newName))
                    newName = update.Installed.FileName;
                var destination = Path.Combine(folder, newName);
                var temporary = destination + ".download";
                using var response = await Client.GetAsync(update.Url, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                await using (var input = await response.Content.ReadAsStreamAsync())
                await using (var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                    await input.CopyToAsync(output);
                if (new FileInfo(temporary).Length < 4)
                    throw new InvalidDataException("An updated add-on download was incomplete: " + update.Installed.Title);
                File.Move(temporary, destination, true);
                var oldPath = Path.Combine(folder, update.Installed.FileName);
                if (!oldPath.Equals(destination, StringComparison.OrdinalIgnoreCase) && File.Exists(oldPath))
                    File.Delete(oldPath);
                var current = LoadInstalledAddons();
                current.RemoveAll(item => item.ProjectId == update.Installed.ProjectId);
                current.Add(new InstalledAddon(update.Installed.ProjectId, update.Installed.Title, update.VersionId, update.VersionNumber, newName, update.Installed.Loader));
                File.WriteAllText(InstalledMetadataPath, JsonSerializer.Serialize(current, new JsonSerializerOptions { WriteIndented = true }));
            }
            _status.Text = "Updated " + updates.Count + " add-on(s). Restart the server to load them.";
            MessageBox.Show(this, "Updates installed. Restart the server to load the new versions.", "Update complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _status.Text = "Update check failed: " + ex.Message;
            MessageBox.Show(this, ex.Message, "Modrinth update check failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _updatesButton.Enabled = true;
        }
    }

    private sealed record ModrinthProject(string Id, string Title, string Description, long Downloads, string IconUrl)
    {
        public override string ToString() => Title;
    }

    private sealed record InstalledAddon(string ProjectId, string Title, string VersionId, string VersionNumber, string FileName, string Loader);

    private sealed record ModrinthDependency(string? ProjectId, string? VersionId, string Type, string? FileName);

    private sealed record InstallResolution(List<ModrinthFile> Files, List<string> Conflicts);

    private sealed record ModrinthFile(string ProjectId, string Name, string VersionName, string FileName, string Url, string VersionId, string VersionNumber, List<ModrinthDependency> Dependencies)
    {
        public override string ToString() => VersionName + " — " + FileName;
    }
}
