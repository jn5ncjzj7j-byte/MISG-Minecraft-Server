using System.Diagnostics;
using System.IO.Compression;
using System.Drawing;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;

namespace MISG.Host;

public sealed class BedrockAddonBrowserForm : Form
{
    private static readonly HttpClient Client = CreateClient();
    private readonly ServerProfile _profile;
    private readonly string _serverDirectory;
    private readonly TextBox _search = new();
    private readonly Button _searchButton = new();
    private readonly Button _previous = new();
    private readonly Button _next = new();
    private readonly Label _pageLabel = new();
    private readonly ListBox _results = new();
    private readonly CheckedListBox _downloads = new();
    private readonly Label _details = new();
    private readonly Label _status = new();
    private readonly ProgressBar _progress = new();
    private int _page = 1;
    private bool _loading;
    private bool _hasNextPage;
    private readonly Dictionary<string, Bitmap> _icons = new();
    private readonly HashSet<string> _iconLoads = new(StringComparer.OrdinalIgnoreCase);

    public BedrockAddonBrowserForm(ServerProfile profile, string serverDirectory)
    {
        ResponsiveLayout.Enable(this);
        _profile = profile;
        _serverDirectory = serverDirectory;
        Text = "Bedrock Add-on Library";
        Size = new Size(1120, 760);
        MinimumSize = new Size(860, 620);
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
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MISG-Minecraft-Server-Manager/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        client.DefaultRequestHeaders.Referrer = new Uri("https://mcpedl.com/");
        return client;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), RowCount = 4, ColumnCount = 1, BackColor = BackColor };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        Controls.Add(root);

        var header = new Panel { Dock = DockStyle.Fill };
        header.Controls.Add(new Label { Text = "Bedrock Add-on Library", Font = new Font("Segoe UI", 21, FontStyle.Bold), ForeColor = Color.White, AutoSize = true, Location = new Point(0, 0) });
        header.Controls.Add(new Label { Text = $"Browse Bedrock add-ons and packs · Server: {_profile.Name} · Choose an add-on, then select its pack files", Font = new Font("Segoe UI", 9.5f), ForeColor = Color.FromArgb(155, 166, 188), AutoSize = true, Location = new Point(2, 42) });
        root.Controls.Add(header, 0, 0);

        var searchRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Padding = new Padding(0, 5, 0, 5) };
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42));
        _search.Dock = DockStyle.Fill;
        _search.PlaceholderText = "Search add-ons, behavior packs, resource packs...";
        _search.BackColor = Color.FromArgb(24, 30, 42);
        _search.ForeColor = Color.White;
        _search.BorderStyle = BorderStyle.FixedSingle;
        _search.Font = new Font("Segoe UI", 11);
        _search.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _page = 1; await SearchAsync(); } };
        searchRow.Controls.Add(_search, 0, 0);
        StyleButton(_searchButton, "Search", Color.FromArgb(36, 166, 126));
        _searchButton.Click += async (_, _) => { _page = 1; await SearchAsync(); };
        searchRow.Controls.Add(_searchButton, 1, 0);
        StyleButton(_previous, "‹", Color.FromArgb(55, 62, 78));
        _previous.Enabled = false;
        _previous.Click += async (_, _) => { if (_page > 1) { _page--; await SearchAsync(); } };
        searchRow.Controls.Add(_previous, 2, 0);
        StyleButton(_next, "›", Color.FromArgb(55, 62, 78));
        _next.Enabled = false;
        _next.Click += async (_, _) => { _page++; await SearchAsync(); };
        searchRow.Controls.Add(_next, 3, 0);
        root.Controls.Add(searchRow, 0, 1);

        var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 500, BackColor = BackColor, FixedPanel = FixedPanel.Panel1 };
        split.Panel1.Padding = new Padding(0, 0, 8, 0);
        split.Panel2.Padding = new Padding(8, 0, 0, 0);
        _results.Dock = DockStyle.Fill;
        _results.BackColor = Color.FromArgb(24, 30, 42);
        _results.ForeColor = Color.White;
        _results.BorderStyle = BorderStyle.None;
        _results.Font = new Font("Segoe UI", 10);
        _results.DrawMode = DrawMode.OwnerDrawFixed;
        _results.ItemHeight = 84;
        _results.IntegralHeight = false;
        _results.DrawItem += DrawAddon;
        _results.MouseDown += ResultsMouseDown;
        _results.SelectedIndexChanged += async (_, _) => await LoadSelectedDetailsAsync();
        split.Panel1.Controls.Add(_results);

        var right = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, BackColor = Color.FromArgb(24, 30, 42), Padding = new Padding(12) };
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        _details.Text = "Select an add-on to view available downloads.";
        _details.Dock = DockStyle.Fill;
        _details.ForeColor = Color.FromArgb(190, 200, 215);
        _details.AutoEllipsis = true;
        right.Controls.Add(_details, 0, 0);
        _downloads.Dock = DockStyle.Fill;
        _downloads.BackColor = Color.FromArgb(24, 30, 42);
        _downloads.ForeColor = Color.White;
        _downloads.BorderStyle = BorderStyle.None;
        _downloads.CheckOnClick = true;
        right.Controls.Add(_downloads, 0, 1);
        _status.Text = "Choose one or more download files.";
        _status.Dock = DockStyle.Fill;
        _status.ForeColor = Color.FromArgb(155, 166, 188);
        right.Controls.Add(_status, 0, 2);
        split.Panel2.Controls.Add(right);
        root.Controls.Add(split, 0, 2);

        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(0, 10, 0, 0) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
        bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        _pageLabel.Text = "MCPEDL page 1";
        _pageLabel.Dock = DockStyle.Fill;
        _pageLabel.ForeColor = Color.FromArgb(155, 166, 188);
        _pageLabel.TextAlign = ContentAlignment.MiddleLeft;
        bottom.Controls.Add(_pageLabel, 0, 0);
        var install = new Button();
        StyleButton(install, "Install selected packs", Color.FromArgb(36, 166, 126));
        install.Click += async (_, _) => await InstallSelectedAsync();
        bottom.Controls.Add(install, 1, 0);
        _progress.Dock = DockStyle.Fill;
        _progress.Visible = false;
        bottom.Controls.Add(_progress, 0, 1);
        var source = new LinkLabel { Text = "Content provided by MCPEDL · Unofficial integration", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, LinkColor = Color.FromArgb(155, 166, 188), ActiveLinkColor = Color.White };
        source.LinkClicked += (_, _) => OpenMcpedl();
        bottom.Controls.Add(source, 1, 1);
        root.Controls.Add(bottom, 0, 3);
    }

    private static void StyleButton(Button button, string text, Color color)
    {
        button.Text = text;
        button.Dock = DockStyle.Fill;
        button.Margin = new Padding(6, 0, 0, 0);
        button.BackColor = color;
        button.ForeColor = Color.White;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
    }

    private async Task SearchAsync()
    {
        if (_loading)
            return;
        var query = _search.Text.Trim();
        _loading = true;
        SetBusy(true, "Searching MCPEDL...");
        try
        {
            var parameters = new Dictionary<string, string>
            {
                ["per_page"] = "20",
                ["page"] = _page.ToString(),
                ["slug"] = "addons",
                ["sort"] = "latest",
                ["is_actual_version"] = "1"
            };
            if (!string.IsNullOrWhiteSpace(query))
                parameters["s"] = query;
            var queryString = string.Join("&", parameters.Select(pair =>
                Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value)));
            var uri = new Uri("https://api.mcpedl.com/api/submissions?" + queryString);
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.TryAddWithoutValidation("Origin", "https://mcpedl.com");
            request.Headers.TryAddWithoutValidation("Referer", "https://mcpedl.com/");
            using var response = await Client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var results = EnumerateSearchItems(payload.RootElement)
                .Select(ParseSearchItem)
                .Where(item => item is not null)
                .Cast<McpedlSearchItem>()
                .GroupBy(item => item.Id, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .ToList();
            _results.BeginUpdate();
            _results.Items.Clear();
            foreach (var item in results)
                _results.Items.Add(item);
            _results.DisplayMember = nameof(McpedlSearchItem.Name);
            _results.EndUpdate();
            _pageLabel.Text = $"MCPEDL page {_page} · {results.Count} results";
            _previous.Enabled = _page > 1;
            _hasNextPage = results.Count >= 20 || HasNextPage(payload.RootElement);
            _next.Enabled = _hasNextPage;
            _downloads.Items.Clear();
            _details.Text = results.Count == 0 ? "No results found. Try another search." : "Select an add-on to view available download files.";
            _status.Text = results.Count == 0 ? "No matching Bedrock add-ons were returned by MCPEDL." : "Search complete.";
        }
        catch (HttpRequestException ex)
        {
            _status.Text = "MCPEDL search is temporarily unavailable.";
            MessageBox.Show(this, ex.Message, "MCPEDL search error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            _status.Text = "Could not read MCPEDL search results.";
            MessageBox.Show(this, ex.Message, "MCPEDL search error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            SetBusy(false, _status.Text);
            _loading = false;
        }
    }

    private static IEnumerable<JsonElement> EnumerateSearchItems(JsonElement element, int depth = 0)
    {
        if (depth > 4)
            yield break;
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                if (item.ValueKind == JsonValueKind.Object)
                    yield return item;
            yield break;
        }
        if (element.ValueKind != JsonValueKind.Object)
            yield break;
        foreach (var key in new[] { "data", "items", "results", "submissions" })
        {
            if (!TryGetProperty(element, key, out var child))
                continue;
            if (child.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in child.EnumerateArray())
                    if (item.ValueKind == JsonValueKind.Object)
                        yield return item;
                yield break;
            }
            if (child.ValueKind == JsonValueKind.Object)
            {
                foreach (var item in EnumerateSearchItems(child, depth + 1))
                    yield return item;
                yield break;
            }
        }
    }

    private static McpedlSearchItem? ParseSearchItem(JsonElement item)
    {
        var slug = ReadJsonText(item, "slug", "url_slug", "identifier", "permalink");
        if (string.IsNullOrWhiteSpace(slug))
            return null;
        slug = slug.Trim().Trim('/');
        if (Uri.TryCreate(slug, UriKind.Absolute, out var itemUri))
        {
            if (!itemUri.Host.EndsWith("mcpedl.com", StringComparison.OrdinalIgnoreCase))
                return null;
            slug = itemUri.AbsolutePath.Trim('/').Split('/').LastOrDefault() ?? "";
        }
        if (string.IsNullOrWhiteSpace(slug))
            return null;
        var name = ReadJsonText(item, "title", "name", "display_name");
        if (string.IsNullOrWhiteSpace(name))
            name = slug.Replace('-', ' ');
        var image = ReadJsonText(item, "thumbnail", "image", "cover", "icon", "featured_image");
        var rating = ReadJsonText(item, "rating", "rating_value", "average_rating");
        return new McpedlSearchItem(name, slug, image, rating);
    }

    private static string ReadJsonText(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryGetProperty(element, name, out var value))
                continue;
            if (value.ValueKind == JsonValueKind.String)
                return value.GetString() ?? "";
            if (value.ValueKind == JsonValueKind.Number)
                return value.ToString();
            if (value.ValueKind == JsonValueKind.Object)
            {
                foreach (var nestedName in new[] { "url", "src", "large", "original" })
                    if (TryGetProperty(value, nestedName, out var nested) && nested.ValueKind == JsonValueKind.String)
                        return nested.GetString() ?? "";
            }
        }
        return "";
    }

    private static bool HasNextPage(JsonElement element)
    {
        foreach (var key in new[] { "has_next_page", "hasNextPage", "has_more" })
            if (TryGetProperty(element, key, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                return value.GetBoolean();
        return false;
    }

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }
        value = default;
        return false;
    }

    private void DrawAddon(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _results.Items.Count) return;
        var item = (McpedlSearchItem)_results.Items[e.Index]!;
        using var background = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Color.FromArgb(55, 62, 88) : Color.FromArgb(24, 30, 42));
        e.Graphics.FillRectangle(background, e.Bounds);
        var iconRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y + 8, 64, 64);
        using var placeholder = new SolidBrush(Color.FromArgb(48, 56, 75));
        e.Graphics.FillRectangle(placeholder, iconRect);
        if (_icons.TryGetValue(item.Id, out var icon)) e.Graphics.DrawImage(icon, iconRect);
        else { RequestIcon(item); using var brush = new SolidBrush(Color.White); using var font = new Font("Segoe UI", 21, FontStyle.Bold); e.Graphics.DrawString(item.Name.Length == 0 ? "B" : item.Name[..1].ToUpperInvariant(), font, brush, iconRect.X + 18, iconRect.Y + 12); }
        using var titleFont = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        using var bodyFont = new Font("Segoe UI", 8.5f);
        using var titleBrush = new SolidBrush(Color.White);
        using var bodyBrush = new SolidBrush(Color.FromArgb(155, 166, 188));
        e.Graphics.DrawString(item.Name, titleFont, titleBrush, e.Bounds.X + 82, e.Bounds.Y + 10);
        e.Graphics.DrawString(item.Rating, bodyFont, bodyBrush, e.Bounds.X + 82, e.Bounds.Y + 42);
        e.Graphics.DrawString("MCPEDL", bodyFont, bodyBrush, e.Bounds.X + 82, e.Bounds.Y + 62);
        e.DrawFocusRectangle();
    }

    private async void RequestIcon(McpedlSearchItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Image) || !_iconLoads.Add(item.Id)) return;
        try {
            var imageUrl = item.Image.StartsWith("//", StringComparison.Ordinal) ? "https:" + item.Image : item.Image;
            if (!Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return;
            var bytes = await Client.GetByteArrayAsync(uri);
            using var stream = new MemoryStream(bytes); using var image = Image.FromStream(stream);
            var bitmap = new Bitmap(image, new Size(64, 64));
            if (IsDisposed) { bitmap.Dispose(); return; }
            _icons[item.Id] = bitmap;
            if (_results.IsHandleCreated) _results.BeginInvoke(() => _results.Invalidate());
        } catch { }
    }

    private void ResultsMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right) return;
        var index = _results.IndexFromPoint(e.Location);
        if (index < 0 || _results.Items[index] is not McpedlSearchItem item) return;
        _results.SelectedIndex = index;
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open description page", null, (_, _) => Process.Start(new ProcessStartInfo("https://mcpedl.com/" + Uri.EscapeDataString(item.Id) + "/") { UseShellExecute = true }));
        menu.Show(_results, e.Location);
    }
    private async Task LoadSelectedDetailsAsync()
    {
        if (_results.SelectedItem is not McpedlSearchItem selected || _loading)
            return;
        _loading = true;
        SetBusy(true, "Loading add-on details...");
        _downloads.Items.Clear();
        try
        {
            using var response = await Client.GetAsync(new Uri("https://mcpedl.com/" + Uri.EscapeDataString(selected.Id) + "/"));
            response.EnsureSuccessStatusCode();
            var html = await response.Content.ReadAsStringAsync();
            var document = await new HtmlParser().ParseDocumentAsync(html);
            var entries = new List<McpedlDownloadItem>();
            foreach (var row in document.QuerySelectorAll("#download-link table tbody tr"))
            {
                var cells = row.QuerySelectorAll("td").ToArray();
                if (cells.Length < 2)
                    continue;
                var name = cells[0].TextContent.Trim();
                var version = cells.Length == 3 ? cells[1].TextContent.Trim() : "Latest";
                var container = cells[^1];
                foreach (var form in container.QuerySelectorAll("form"))
                {
                    var action = form.GetAttribute("action") ?? "";
                    var match = Regex.Match(action, @"/(\d+)/?$");
                    if (!match.Success || !int.TryParse(match.Groups[1].Value, out var id))
                        continue;
                    var type = form.QuerySelector("button")?.TextContent.Trim() ?? "Download";
                    entries.Add(new McpedlDownloadItem($"{name} · {version} · {type}", id));
                }
            }

            foreach (var item in entries)
                _downloads.Items.Add(item, false);
            _details.Text = selected.Name + Environment.NewLine + $"Available files: {entries.Count}. Check the files you want to install.";
            _status.Text = entries.Count == 0 ? "No downloadable files were found on this MCPEDL page." : "Select multiple files if needed.";
        }
        catch (Exception ex)
        {
            _status.Text = "Could not load add-on details.";
            MessageBox.Show(this, ex.Message, "MCPEDL details error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            SetBusy(false, _status.Text);
            _loading = false;
        }
    }

    private async Task InstallSelectedAsync()
    {
        var selected = _downloads.CheckedItems.Cast<McpedlDownloadItem>().ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show(this, "Select at least one download file.", "Nothing selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show(this, $"Install {selected.Count} selected pack file(s) into the Bedrock server world?", "Install Bedrock packs", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes)
            return;

        SetBusy(true, "Preparing Bedrock packs...");
        _progress.Visible = true;
        _progress.Minimum = 0;
        _progress.Maximum = selected.Count;
        _progress.Value = 0;
        var installed = 0;
        var failures = new List<string>();
        var tempRoot = Path.Combine(Path.GetTempPath(), "MISG-Bedrock-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            foreach (var item in selected)
            {
                var installedBeforeThisFile = installed;
                try
                {
                    SetBusy(true, "Resolving " + item.Name);
                    var downloadPage = new UriBuilder("https://mcpedl.com/dw_file.php") { Query = "id=" + item.Id }.Uri;
                    using var pageResponse = await Client.GetAsync(downloadPage);
                    pageResponse.EnsureSuccessStatusCode();
                    var pageHtml = await pageResponse.Content.ReadAsStringAsync();
                    var pageDocument = await new HtmlParser().ParseDocumentAsync(pageHtml);
                    var href = pageDocument.QuerySelector("a[href]")?.GetAttribute("href");
                    if (!Uri.TryCreate(downloadPage, href, out var downloadUri) || downloadUri.Scheme != Uri.UriSchemeHttps)
                        throw new InvalidDataException("MCPEDL did not return a valid HTTPS download link.");

                    using var downloadResponse = await Client.GetAsync(downloadUri, HttpCompletionOption.ResponseHeadersRead);
                    downloadResponse.EnsureSuccessStatusCode();
                    if (downloadResponse.Content.Headers.ContentLength is long length && length > 300L * 1024 * 1024)
                        throw new InvalidDataException("Pack file exceeds the 300 MB safety limit.");
                    var fileName = Path.GetFileName(downloadResponse.RequestMessage?.RequestUri?.LocalPath);
                    if (string.IsNullOrWhiteSpace(fileName))
                        fileName = "bedrock-pack-" + item.Id + ".zip";
                    fileName = Regex.Replace(fileName, @"[^A-Za-z0-9._-]", "_");
                    var archivePath = Path.Combine(tempRoot, Guid.NewGuid().ToString("N") + Path.GetExtension(fileName));
                    await using (var output = File.Create(archivePath))
                        await downloadResponse.Content.CopyToAsync(output);
                    if (new FileInfo(archivePath).Length > 300L * 1024 * 1024)
                        throw new InvalidDataException("Pack file exceeds the 300 MB safety limit.");
                    if (!IsZipArchive(archivePath))
                        throw new InvalidDataException("The downloaded file is not a supported Bedrock pack archive.");
                    var extracted = Path.Combine(tempRoot, Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(extracted);
                    ExtractArchiveSafely(archivePath, extracted);
                    installed += InstallPackFolders(extracted);
                    if (installed == installedBeforeThisFile)
                        throw new InvalidDataException("No valid Bedrock manifest.json was found in this download.");
                }
                catch (Exception ex)
                {
                    failures.Add(item.Name + ": " + ex.Message);
                }
                _progress.Value = Math.Min(_progress.Maximum, _progress.Value + 1);
            }

            var message = $"Installed {installed} pack folder(s).";
            if (failures.Count > 0)
                message += Environment.NewLine + Environment.NewLine + "Some downloads could not be installed:" + Environment.NewLine + string.Join(Environment.NewLine, failures);
            _status.Text = message;
            MessageBox.Show(this, message, "Bedrock pack installation", MessageBoxButtons.OK, failures.Count == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        finally
        {
            try { Directory.Delete(tempRoot, true); } catch { }
            _progress.Visible = false;
            SetBusy(false, _status.Text);
        }
    }

    private int InstallPackFolders(string extractedRoot)
    {
        var worldName = ReadServerProperty("level-name") ?? "Bedrock level";
        var worldDirectory = Path.Combine(_serverDirectory, "worlds", worldName);
        Directory.CreateDirectory(worldDirectory);
        var installed = 0;
        foreach (var manifestPath in Directory.EnumerateFiles(extractedRoot, "manifest.json", SearchOption.AllDirectories))
        {
            var packDirectory = Path.GetDirectoryName(manifestPath)!;
            using var manifestDocument = JsonDocument.Parse(File.ReadAllText(manifestPath));
            var root = manifestDocument.RootElement;
            if (!root.TryGetProperty("header", out var header) ||
                !header.TryGetProperty("uuid", out var uuidElement) ||
                !Guid.TryParse(uuidElement.GetString(), out var packId) ||
                !header.TryGetProperty("version", out var versionElement) ||
                versionElement.ValueKind != JsonValueKind.Array)
                continue;

            var version = versionElement.EnumerateArray().Select(value => value.GetInt32()).ToArray();
            if (version.Length != 3)
                continue;
            var isResource = root.TryGetProperty("modules", out var modules) &&
                modules.EnumerateArray().Any(module => module.TryGetProperty("type", out var type) && type.GetString() == "resources");
            var packType = isResource ? "resource" : "behavior";
            var targetRoot = Path.Combine(_serverDirectory, isResource ? "resource_packs" : "behavior_packs");
            Directory.CreateDirectory(targetRoot);
            var safeName = Path.GetFileName(packDirectory.TrimEnd(Path.DirectorySeparatorChar));
            if (string.IsNullOrWhiteSpace(safeName))
                safeName = packId.ToString("N");
            var destination = Path.Combine(targetRoot, safeName);
            if (Directory.Exists(destination))
                destination += "-" + Guid.NewGuid().ToString("N")[..6];
            CopyDirectory(packDirectory, destination);
            AddWorldPackReference(worldDirectory, packType, packId, version);
            if (root.TryGetProperty("dependencies", out var dependencies) && dependencies.ValueKind == JsonValueKind.Array)
            {
                foreach (var dependency in dependencies.EnumerateArray())
                {
                    if (dependency.TryGetProperty("uuid", out var dependencyId) &&
                        Guid.TryParse(dependencyId.GetString(), out var dependencyGuid) &&
                        dependency.TryGetProperty("version", out var dependencyVersion) &&
                        dependencyVersion.ValueKind == JsonValueKind.Array)
                    {
                        var dependencyValues = dependencyVersion.EnumerateArray().Select(value => value.GetInt32()).ToArray();
                        var dependencyType = FindInstalledPackType(dependencyGuid);
                        if (dependencyValues.Length == 3 && dependencyType is not null)
                            AddWorldPackReference(worldDirectory, dependencyType, dependencyGuid, dependencyValues);
                    }
                }
            }
            installed++;
        }
        return installed;
    }

    private string? FindInstalledPackType(Guid id)
    {
        foreach (var candidate in new[]
        {
            (Path.Combine(_serverDirectory, "behavior_packs"), "behavior"),
            (Path.Combine(_serverDirectory, "resource_packs"), "resource")
        })
        {
            if (!Directory.Exists(candidate.Item1))
                continue;
            foreach (var manifestPath in Directory.EnumerateFiles(candidate.Item1, "manifest.json", SearchOption.AllDirectories))
            {
                try
                {
                    using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
                    var root = document.RootElement;
                    if (root.TryGetProperty("header", out var header) &&
                        header.TryGetProperty("uuid", out var uuid) &&
                        Guid.TryParse(uuid.GetString(), out var found) && found == id)
                        return candidate.Item2;
                }
                catch
                {
                }
            }
        }
        return null;
    }

    private static void AddWorldPackReference(string worldDirectory, string packType, Guid id, int[] version)
    {
        var fileName = packType == "resource" ? "world_resource_packs.json" : "world_behavior_packs.json";
        var path = Path.Combine(worldDirectory, fileName);
        var packs = File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path)) as JsonArray ?? new JsonArray() : new JsonArray();
        var exists = packs.OfType<JsonObject>().Any(item =>
            string.Equals(item["pack_id"]?.GetValue<string>(), id.ToString(), StringComparison.OrdinalIgnoreCase));
        if (!exists)
        {
            packs.Add(new JsonObject
            {
                ["pack_id"] = id.ToString(),
                ["version"] = new JsonArray(version.Select(value => (JsonNode?)JsonValue.Create(value)).ToArray())
            });
            File.WriteAllText(path, packs.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    private string? ReadServerProperty(string key)
    {
        var path = Path.Combine(_serverDirectory, "server.properties");
        if (!File.Exists(path))
            return null;
        var line = File.ReadLines(path).FirstOrDefault(value => value.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase));
        return line is null ? null : line[(line.IndexOf('=') + 1)..].Trim();
    }

    private static bool IsZipArchive(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length < 4)
            return false;
        Span<byte> signature = stackalloc byte[4];
        stream.ReadExactly(signature);
        return signature[0] == 0x50 && signature[1] == 0x4B;
    }

    private static void ExtractArchiveSafely(string archivePath, string destination)
    {
        using var archive = ZipFile.OpenRead(archivePath);
        if (archive.Entries.Count > 10000)
            throw new InvalidDataException("Pack archive contains too many files.");
        long totalExpanded = 0;
        foreach (var entry in archive.Entries)
        {
            totalExpanded += entry.Length;
            if (totalExpanded > 600L * 1024 * 1024)
                throw new InvalidDataException("Expanded pack archive exceeds the 600 MB safety limit.");
            var target = Path.GetFullPath(Path.Combine(destination, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            var root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase) && !string.Equals(target, Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Pack archive contains an unsafe file path.");
            if (entry.FullName.EndsWith("/", StringComparison.Ordinal))
            {
                Directory.CreateDirectory(target);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, true);
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
        foreach (var child in Directory.EnumerateDirectories(source))
            CopyDirectory(child, Path.Combine(destination, Path.GetFileName(child)));
    }

    private void SetBusy(bool busy, string status)
    {
        _searchButton.Enabled = !busy;
        _search.Enabled = !busy;
        _previous.Enabled = !busy && _page > 1;
        _next.Enabled = !busy && _hasNextPage;
        _results.Enabled = !busy;
        _downloads.Enabled = !busy;
        _status.Text = status;
        UseWaitCursor = busy;
    }

    private static void OpenMcpedl()
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://mcpedl.com") { UseShellExecute = true });
    }

    private sealed record McpedlSearchItem(string Name, string Id, string Image, string Rating)
    {
        public override string ToString() => Name;
    }

    private sealed record McpedlDownloadItem(string Name, int Id)
    {
        public override string ToString() => Name;
    }
}
