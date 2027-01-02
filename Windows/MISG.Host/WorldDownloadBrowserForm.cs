using System.Drawing;
using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;

namespace MISG.Host;

public sealed class WorldDownloadBrowserForm : Form
{
    private static readonly HttpClient Client = CreateClient();
    private readonly ServerProfile _profile;
    private readonly string _serverDirectory;
    private readonly string _worldRoot;
    private readonly TextBox _search = new();
    private readonly TextBox _apiKey = new();
    private readonly Button _searchButton = new();
    private readonly Button _previous = new();
    private readonly Button _next = new();
    private readonly ListBox _results = new();
    private readonly Label _status = new();
    private readonly ProgressBar _progress = new();
    private readonly Dictionary<string, Bitmap> _icons = new();
    private readonly HashSet<string> _iconLoads = new(StringComparer.OrdinalIgnoreCase);
    private int _page;
    private bool _loading;

    public WorldDownloadBrowserForm(ServerProfile profile, string serverDirectory)
    {
        ResponsiveLayout.Enable(this);
        _profile = profile;
        _serverDirectory = serverDirectory;
        _worldRoot = profile.Edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(serverDirectory, "worlds")
            : serverDirectory;
        Text = "Download Minecraft Worlds · " + profile.Edition;
        Size = new Size(1120, 760);
        MinimumSize = new Size(850, 620);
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
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MISG-Minecraft-Server-Manager/1.0");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22), RowCount = 4, ColumnCount = 1, BackColor = BackColor };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, _profile.Edition == "Java" ? 100 : 58));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        Controls.Add(root);

        var heading = new Panel { Dock = DockStyle.Fill };
        heading.Controls.Add(new Label { Text = "World Browser", Font = new Font("Segoe UI", 23, FontStyle.Bold), ForeColor = Color.White, AutoSize = true, Location = new Point(0, 0) });
        heading.Controls.Add(new Label { Text = _profile.Edition == "Java" ? "CurseForge Worlds API · Minecraft " + _profile.MinecraftVersion : "MCPEDL Worlds · Bedrock Edition", Font = new Font("Segoe UI", 10), ForeColor = Color.FromArgb(155, 166, 188), AutoSize = true, Location = new Point(2, 46) });
        root.Controls.Add(heading, 0, 0);

        var searchRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = _profile.Edition == "Java" ? 2 : 1, Padding = new Padding(0, 5, 0, 5) };
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        if (_profile.Edition == "Java")
        {
            searchRow.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            searchRow.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            _apiKey.Dock = DockStyle.Fill;
            _apiKey.UseSystemPasswordChar = true;
            _apiKey.PlaceholderText = "CurseForge API key (required)";
            _apiKey.BackColor = Color.FromArgb(24, 30, 42);
            _apiKey.ForeColor = Color.White;
            _apiKey.BorderStyle = BorderStyle.FixedSingle;
            searchRow.Controls.Add(_apiKey, 0, 0);
            var help = new LinkLabel { Text = "Get API key", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, LinkColor = Color.FromArgb(155, 166, 188) };
            help.LinkClicked += (_, _) => OpenUrl("https://console.curseforge.com/");
            searchRow.Controls.Add(help, 1, 0);
            _searchRowSetup(searchRow, 1);
        }
        else
        {
            searchRow.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            _searchRowSetup(searchRow, 0);
        }
        root.Controls.Add(searchRow, 0, 1);

        var listPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(24, 30, 42), Padding = new Padding(10) };
        _results.Dock = DockStyle.Fill;
        _results.BackColor = Color.FromArgb(24, 30, 42);
        _results.ForeColor = Color.White;
        _results.BorderStyle = BorderStyle.None;
        _results.DrawMode = DrawMode.OwnerDrawFixed;
        _results.ItemHeight = 92;
        _results.IntegralHeight = false;
        _results.DrawItem += DrawWorld;
        _results.MouseDown += ResultsMouseDown;
        _results.DoubleClick += async (_, _) => await DownloadSelectedAsync();
        listPanel.Controls.Add(_results);
        root.Controls.Add(listPanel, 0, 2);

        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(0, 8, 0, 0) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        _status.Text = "Search worlds to download.";
        _status.Dock = DockStyle.Fill;
        _status.ForeColor = Color.FromArgb(155, 166, 188);
        bottom.Controls.Add(_status, 0, 0);
        var download = new Button { Text = "Download selected world", Dock = DockStyle.Fill, BackColor = Color.FromArgb(105, 92, 255), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
        download.FlatAppearance.BorderSize = 0;
        download.Click += async (_, _) => await DownloadSelectedAsync();
        bottom.Controls.Add(download, 1, 0);
        _progress.Dock = DockStyle.Fill;
        _progress.Visible = false;
        bottom.Controls.Add(_progress, 0, 1);
        var source = new LinkLabel { Text = _profile.Edition == "Java" ? "CurseForge API" : "MCPEDL · Unofficial source", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, LinkColor = Color.FromArgb(155, 166, 188) };
        source.LinkClicked += (_, _) => OpenUrl(_profile.Edition == "Java" ? "https://www.curseforge.com/minecraft" : "https://mcpedl.com/category/maps/");
        bottom.Controls.Add(source, 1, 1);
        root.Controls.Add(bottom, 0, 3);
    }

    private void _searchRowSetup(TableLayoutPanel row, int rowIndex)
    {
        _search.Dock = DockStyle.Fill;
        _search.PlaceholderText = "Search Minecraft worlds...";
        _search.BackColor = Color.FromArgb(24, 30, 42);
        _search.ForeColor = Color.White;
        _search.BorderStyle = BorderStyle.FixedSingle;
        _search.Font = new Font("Segoe UI", 11);
        _search.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await SearchAsync(); } };
        row.Controls.Add(_search, 0, rowIndex);
        _searchButton.Text = "Search";
        _searchButton.Dock = DockStyle.Fill;
        _searchButton.BackColor = Color.FromArgb(105, 92, 255);
        _searchButton.ForeColor = Color.White;
        _searchButton.FlatStyle = FlatStyle.Flat;
        _searchButton.FlatAppearance.BorderSize = 0;
        _searchButton.Click += async (_, _) => await SearchAsync();
        row.Controls.Add(_searchButton, 1, rowIndex);
        _previous.Text = "‹";
        _previous.Dock = DockStyle.Fill;
        _previous.Enabled = false;
        _previous.Click += async (_, _) => { if (_page > 0) { _page--; await SearchAsync(false); } };
        row.Controls.Add(_previous, 2, rowIndex);
        _next.Text = "›";
        _next.Dock = DockStyle.Fill;
        _next.Enabled = false;
        _next.Click += async (_, _) => { _page++; await SearchAsync(false); };
        row.Controls.Add(_next, 3, rowIndex);
    }

    private async Task SearchAsync(bool resetPage = true)
    {
        if (_loading)
            return;
        if (resetPage)
            _page = 0;
        _loading = true;
        _searchButton.Enabled = false;
        _previous.Enabled = false;
        _next.Enabled = false;
        _results.Items.Clear();
        _status.Text = "Searching world catalogue...";
        try
        {
            if (_profile.Edition == "Java")
                await SearchCurseForgeAsync();
            else
                await SearchMcpedlAsync();
        }
        catch (Exception ex)
        {
            _status.Text = "World search failed: " + ex.Message;
        }
        finally
        {
            _loading = false;
            _searchButton.Enabled = true;
        }
    }

    private async Task SearchCurseForgeAsync()
    {
        var key = _apiKey.Text.Trim();
        if (key.Length == 0)
            throw new InvalidOperationException("Enter your CurseForge API key to search Java worlds. The key is used for this session only and is not saved.");
        var url = "https://api.curseforge.com/v1/mods/search?gameId=432&classId=17&pageSize=50&index=" + (_page * 50) + "&sortField=2&sortOrder=desc&gameVersion=" + Uri.EscapeDataString(_profile.MinecraftVersion) + "&searchFilter=" + Uri.EscapeDataString(_search.Text.Trim());
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("x-api-key", key);
        using var response = await Client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = document.RootElement.GetProperty("data");
        foreach (var item in data.EnumerateArray())
        {
            var id = item.GetProperty("id").GetInt32();
            var name = item.TryGetProperty("name", out var n) ? n.GetString() ?? "Minecraft world" : "Minecraft world";
            var summary = item.TryGetProperty("summary", out var s) ? s.GetString() ?? "" : "";
            var logo = item.TryGetProperty("logo", out var l) && l.ValueKind == JsonValueKind.Object && l.TryGetProperty("url", out var image) ? image.GetString() ?? "" : "";
            var slug = item.TryGetProperty("slug", out var sl) ? sl.GetString() ?? id.ToString() : id.ToString();
            var website = item.TryGetProperty("links", out var links) && links.TryGetProperty("websiteUrl", out var site) ? site.GetString() ?? "" : "https://www.curseforge.com/minecraft/worlds/" + slug;
            _results.Items.Add(new WorldEntry(id.ToString(), name, summary, logo, website, "CurseForge"));
        }
        _previous.Enabled = _page > 0;
        _next.Enabled = data.GetArrayLength() == 50;
        _status.Text = _results.Items.Count == 0 ? "No Java worlds found for this version." : $"CurseForge · Page {_page + 1} · {_results.Items.Count} worlds";
    }

    private async Task SearchMcpedlAsync()
    {
        var url = new UriBuilder("https://mcpedl.com/category/maps/") { Query = "s=" + Uri.EscapeDataString(_search.Text.Trim()) }.Uri;
        using var response = await Client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        var document = await new HtmlParser().ParseDocumentAsync(await response.Content.ReadAsStringAsync());
        var entries = document.QuerySelectorAll("article");
        foreach (var article in entries)
        {
            var link = article.QuerySelector("h2 a, h3 a, a[href]");
            var href = link?.GetAttribute("href") ?? "";
            if (!Uri.TryCreate(url, href, out var pageUri) || pageUri.Host != "mcpedl.com")
                continue;
            var title = link?.TextContent.Trim() ?? "";
            if (title.Length == 0)
                continue;
            var image = article.QuerySelector("img")?.GetAttribute("data-src") ?? article.QuerySelector("img")?.GetAttribute("src") ?? "";
            var description = article.QuerySelector("p")?.TextContent.Trim() ?? "";
            _results.Items.Add(new WorldEntry(pageUri.AbsoluteUri, title, description, image, pageUri.AbsoluteUri, "MCPEDL"));
        }
        _previous.Enabled = false;
        _next.Enabled = document.QuerySelector("a.next, .pagination a.next") is not null;
        _status.Text = _results.Items.Count == 0 ? "No Bedrock worlds found. Try another search." : $"MCPEDL · {_results.Items.Count} worlds";
    }

    private void DrawWorld(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _results.Items.Count)
            return;
        var item = (WorldEntry)_results.Items[e.Index]!;
        var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        using var background = new SolidBrush(selected ? Color.FromArgb(55, 62, 88) : Color.FromArgb(24, 30, 42));
        e.Graphics.FillRectangle(background, e.Bounds);
        var iconRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 12, 68, 68);
        using var placeholder = new SolidBrush(Color.FromArgb(48, 56, 75));
        e.Graphics.FillRectangle(placeholder, iconRect);
        if (_icons.TryGetValue(item.Id, out var icon))
            e.Graphics.DrawImage(icon, iconRect);
        else
        {
            RequestIcon(item);
            using var brush = new SolidBrush(Color.White);
            using var font = new Font("Segoe UI", 22, FontStyle.Bold);
            var initial = item.Name.Length == 0 ? "W" : item.Name[..1].ToUpperInvariant();
            e.Graphics.DrawString(initial, font, brush, iconRect.X + 18, iconRect.Y + 14);
        }
        using var titleFont = new Font("Segoe UI", 11, FontStyle.Bold);
        using var bodyFont = new Font("Segoe UI", 9);
        using var titleBrush = new SolidBrush(Color.White);
        using var bodyBrush = new SolidBrush(Color.FromArgb(155, 166, 188));
        e.Graphics.DrawString(item.Name, titleFont, titleBrush, e.Bounds.X + 90, e.Bounds.Y + 12);
        var description = item.Description.Length > 145 ? item.Description[..142] + "..." : item.Description;
        e.Graphics.DrawString(description, bodyFont, bodyBrush, new RectangleF(e.Bounds.X + 90, e.Bounds.Y + 39, e.Bounds.Width - 105, 36));
        e.Graphics.DrawString(item.Source, bodyFont, bodyBrush, e.Bounds.X + 90, e.Bounds.Y + 74);
        e.DrawFocusRectangle();
    }

    private async void RequestIcon(WorldEntry item)
    {
        if (string.IsNullOrWhiteSpace(item.IconUrl) || !_iconLoads.Add(item.Id))
            return;
        try
        {
            if (!Uri.TryCreate(item.IconUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                return;
            var bytes = await Client.GetByteArrayAsync(uri);
            using var stream = new MemoryStream(bytes);
            using var image = Image.FromStream(stream);
            var bitmap = new Bitmap(image, new Size(68, 68));
            if (IsDisposed)
            {
                bitmap.Dispose();
                return;
            }
            _icons[item.Id] = bitmap;
            if (_results.IsHandleCreated)
                _results.BeginInvoke(() => _results.Invalidate());
        }
        catch
        {
        }
    }

    private void ResultsMouseDown(object? sender, MouseEventArgs e)
    {
        var index = _results.IndexFromPoint(e.Location);
        if (index < 0)
            return;
        _results.SelectedIndex = index;
        if (e.Button != MouseButtons.Right || _results.Items[index] is not WorldEntry item)
            return;
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open description page", null, (_, _) => OpenUrl(item.PageUrl));
        menu.Items.Add("Download world", null, async (_, _) => await DownloadSelectedAsync());
        menu.Show(_results, e.Location);
    }

    private async Task DownloadSelectedAsync()
    {
        if (_results.SelectedItem is not WorldEntry item || _loading)
            return;
        if (_profile.Edition == "Java" && IsServerRunning())
        {
            MessageBox.Show(this, "Stop the Java server before installing a world.", "Server is running", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (_profile.Edition == "Bedrock" && IsServerRunning())
        {
            MessageBox.Show(this, "Stop the Bedrock server before installing a world.", "Server is running", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        try
        {
            _status.Text = "Resolving world download...";
            _progress.Visible = true;
            _progress.Style = ProgressBarStyle.Marquee;
            Uri downloadUri;
            string fileName;
            if (item.Source == "CurseForge")
            {
                var key = _apiKey.Text.Trim();
                var filesUrl = $"https://api.curseforge.com/v1/mods/{item.Id}/files?pageSize=50&index=0";
                using var request = new HttpRequestMessage(HttpMethod.Get, filesUrl);
                request.Headers.Add("x-api-key", key);
                using var response = await Client.SendAsync(request);
                response.EnsureSuccessStatusCode();
                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var files = doc.RootElement.GetProperty("data");
                var file = files.EnumerateArray().FirstOrDefault();
                if (file.ValueKind == JsonValueKind.Undefined)
                    throw new InvalidDataException("No downloadable world file was found.");
                var fileId = file.GetProperty("id").GetInt64();
                fileName = file.TryGetProperty("fileName", out var fn) ? fn.GetString() ?? "world.zip" : "world.zip";
                var resolveUrl = $"https://api.curseforge.com/v1/mods/{item.Id}/files/{fileId}/download-url";
                using var resolveRequest = new HttpRequestMessage(HttpMethod.Get, resolveUrl);
                resolveRequest.Headers.Add("x-api-key", key);
                using var resolveResponse = await Client.SendAsync(resolveRequest);
                resolveResponse.EnsureSuccessStatusCode();
                using var resolveDoc = JsonDocument.Parse(await resolveResponse.Content.ReadAsStringAsync());
                var value = resolveDoc.RootElement.GetProperty("data").GetString();
                if (!Uri.TryCreate(value, UriKind.Absolute, out var resolvedUri) || resolvedUri.Scheme != Uri.UriSchemeHttps)
                    throw new InvalidDataException("CurseForge did not provide a valid HTTPS download URL.");
                downloadUri = resolvedUri;
            }
            else
            {
                (downloadUri, fileName) = await ResolveMcpedlDownloadAsync(item);
            }

            using var download = await Client.GetAsync(downloadUri, HttpCompletionOption.ResponseHeadersRead);
            download.EnsureSuccessStatusCode();
            if (download.Content.Headers.ContentLength is long length && length > 2L * 1024 * 1024 * 1024)
                throw new InvalidDataException("World archive exceeds the 2 GB download limit.");
            var temporary = Path.Combine(Path.GetTempPath(), "MISG-world-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporary);
            var archivePath = Path.Combine(temporary, Path.GetFileName(fileName));
            try
            {
                await using (var input = await download.Content.ReadAsStreamAsync())
                await using (var output = File.Create(archivePath))
                {
                    await input.CopyToAsync(output);
                }
                if (new FileInfo(archivePath).Length > 2L * 1024 * 1024 * 1024)
                    throw new InvalidDataException("World archive exceeds the 2 GB download limit.");
                if (!IsZip(archivePath))
                    throw new InvalidDataException("The downloaded file is not a supported ZIP or MCWORLD archive.");
                var extracted = Path.Combine(temporary, "extracted");
                Directory.CreateDirectory(extracted);
                ExtractSafely(archivePath, extracted);
                var levelFile = Directory.EnumerateFiles(extracted, "level.dat", SearchOption.AllDirectories).FirstOrDefault()
                    ?? throw new InvalidDataException("The archive does not contain a Minecraft world (level.dat).");
                var worldDirectory = Path.GetDirectoryName(levelFile)!;
                Directory.CreateDirectory(_worldRoot);
                var name = MakeSafeName(Path.GetFileName(worldDirectory));
                if (name.Length == 0)
                    name = MakeSafeName(Path.GetFileNameWithoutExtension(fileName));
                if (name.Length == 0)
                    name = "Downloaded World";
                var destination = Path.Combine(_worldRoot, name);
                if (Directory.Exists(destination))
                    destination = Path.Combine(_worldRoot, name + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                Directory.Move(worldDirectory, destination);
                _status.Text = "World installed: " + Path.GetFileName(destination) + ". Select it and choose Set active.";
                DialogResult = DialogResult.OK;
            }
            finally
            {
                try { Directory.Delete(temporary, true); } catch { }
            }
        }
        catch (Exception ex)
        {
            _status.Text = "World download failed: " + ex.Message;
            MessageBox.Show(this, ex.Message, "World download failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _progress.Visible = false;
            _progress.Style = ProgressBarStyle.Blocks;
        }
    }

    private async Task<(Uri Uri, string FileName)> ResolveMcpedlDownloadAsync(WorldEntry item)
    {
        using var response = await Client.GetAsync(item.PageUrl);
        response.EnsureSuccessStatusCode();
        var document = await new HtmlParser().ParseDocumentAsync(await response.Content.ReadAsStringAsync());
        foreach (var anchor in document.QuerySelectorAll("a[href]"))
        {
            var href = anchor.GetAttribute("href") ?? "";
            if (Uri.TryCreate(new Uri(item.PageUrl), href, out var uri) &&
                uri.Scheme == Uri.UriSchemeHttps &&
                (uri.AbsolutePath.EndsWith(".mcworld", StringComparison.OrdinalIgnoreCase) ||
                 uri.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
            {
                return (uri, Path.GetFileName(uri.LocalPath));
            }
        }
        foreach (var form in document.QuerySelectorAll("#download-link form"))
        {
            var action = form.GetAttribute("action") ?? "";
            var match = Regex.Match(action, @"/(\d+)/?$");
            if (!match.Success)
                continue;
            var downloadPage = new UriBuilder("https://mcpedl.org/dw_file.php") { Query = "id=" + match.Groups[1].Value }.Uri;
            using var pageResponse = await Client.GetAsync(downloadPage);
            pageResponse.EnsureSuccessStatusCode();
            var pageDocument = await new HtmlParser().ParseDocumentAsync(await pageResponse.Content.ReadAsStringAsync());
            var href = pageDocument.QuerySelector("a[href]")?.GetAttribute("href");
            if (Uri.TryCreate(downloadPage, href, out var downloadUri) && downloadUri.Scheme == Uri.UriSchemeHttps)
                return (downloadUri, Path.GetFileName(downloadUri.LocalPath));
        }
        throw new InvalidDataException("No direct MCWORLD or ZIP download was found on this MCPEDL page.");
    }

    private bool IsServerRunning()
    {
        return Process.GetProcesses().Any(process =>
        {
            try
            {
                return process.ProcessName.Equals("bedrock_server", StringComparison.OrdinalIgnoreCase) ||
                       process.ProcessName.Equals("java", StringComparison.OrdinalIgnoreCase) &&
                       process.MainModule?.FileName?.Contains(_serverDirectory, StringComparison.OrdinalIgnoreCase) == true;
            }
            catch { return false; }
        });
    }

    private static bool IsZip(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length < 4)
            return false;
        Span<byte> signature = stackalloc byte[4];
        stream.ReadExactly(signature);
        return signature[0] == 0x50 && signature[1] == 0x4B;
    }

    private static void ExtractSafely(string archivePath, string destination)
    {
        using var archive = ZipFile.OpenRead(archivePath);
        if (archive.Entries.Count > 50000)
            throw new InvalidDataException("World archive contains too many files.");
        long expanded = 0;
        var root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
        foreach (var entry in archive.Entries)
        {
            expanded += entry.Length;
            if (expanded > 8L * 1024 * 1024 * 1024)
                throw new InvalidDataException("Expanded world exceeds the 8 GB safety limit.");
            var target = Path.GetFullPath(Path.Combine(destination, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("World archive contains an unsafe file path.");
            if (entry.FullName.EndsWith("/", StringComparison.Ordinal))
            {
                Directory.CreateDirectory(target);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, true);
        }
    }

    private static string MakeSafeName(string name) =>
        Regex.Replace(name, @"[^A-Za-z0-9 _.-]", "_").Trim().Trim('.');

    private static void OpenUrl(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    private sealed record WorldEntry(string Id, string Name, string Description, string IconUrl, string PageUrl, string Source)
    {
        public override string ToString() => Name;
    }
}
