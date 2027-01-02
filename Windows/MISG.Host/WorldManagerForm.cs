using System.Drawing;
using System.IO.Compression;
using System.Text.Json;

namespace MISG.Host;

public sealed class WorldManagerForm : Form
{
    private readonly ServerProfile _profile;
    private readonly string _serverDirectory;
    private readonly string _worldRoot;
    private readonly ListBox _worlds = new();
    private readonly Label _status = new();

    public WorldManagerForm(ServerProfile profile, string serverDirectory)
    {
        ResponsiveLayout.Enable(this);
        _profile = profile;
        _serverDirectory = serverDirectory;
        _worldRoot = profile.Edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(serverDirectory, "worlds")
            : serverDirectory;
        Text = "World manager · " + profile.Name;
        Size = new Size(780, 500);
        MinimumSize = new Size(780, 500);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Controls.Add(new Label { Text = "World folders detected in this server.", Location = new Point(18, 16), AutoSize = true, ForeColor = Color.Silver });
        _worlds.SetBounds(18, 48, 720, 280);
        _worlds.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _worlds.BackColor = Color.FromArgb(23, 28, 39);
        _worlds.ForeColor = Color.White;
        _worlds.BorderStyle = BorderStyle.None;
        Controls.Add(_worlds);
        var isBedrock = profile.Edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase);
        AddButton("Use on next start", 18, 342, 142, SetActive);
        AddButton("Download", 170, 342, 112, OpenWorldDownloader);
        AddButton(isBedrock ? "Import MCWORLD / Template" : "Import ZIP", 292, 342, isBedrock ? 180 : 112, ImportWorld);
        AddButton(isBedrock ? "Export MCWORLD" : "Export ZIP", isBedrock ? 482 : 414, 342, isBedrock ? 132 : 112, ExportWorld);
        var refresh = new Button { Text = "Refresh", Location = new Point(isBedrock ? 624 : 536, 342), Size = new Size(112, 36) };
        refresh.Click += (_, _) => RefreshWorlds();
        Controls.Add(refresh);
        var close = new Button { Text = "Close", Location = new Point(628, 386), Size = new Size(112, 36), DialogResult = DialogResult.Cancel };
        Controls.Add(close);
        _status.SetBounds(18, 438, 720, 28);
        _status.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        _status.ForeColor = Color.Silver;
        Controls.Add(_status);
        RefreshWorlds();
    }

    private void AddButton(string text, int x, int y, int width, Action action)
    {
        var button = new Button { Text = text, Location = new Point(x, y), Size = new Size(width, 36), BackColor = Color.FromArgb(55, 62, 78), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        button.FlatAppearance.BorderSize = 0;
        button.Click += (_, _) => action();
        Controls.Add(button);
    }

    private void OpenWorldDownloader()
    {
        if (_profile.Edition == "Java" && !string.IsNullOrWhiteSpace(_profile.MinecraftVersion))
        {
            using var browser = new WorldDownloadBrowserForm(_profile, _serverDirectory);
            if (browser.ShowDialog(this) == DialogResult.OK)
                RefreshWorlds();
            return;
        }

        using var bedrockBrowser = new WorldDownloadBrowserForm(_profile, _serverDirectory);
        if (bedrockBrowser.ShowDialog(this) == DialogResult.OK)
            RefreshWorlds();
    }

    private void RefreshWorlds()
    {
        _worlds.Items.Clear();
        if (Directory.Exists(_worldRoot))
        {
            foreach (var directory in Directory.EnumerateDirectories(_worldRoot).Where(path => File.Exists(Path.Combine(path, "level.dat"))).OrderBy(Path.GetFileName))
                _worlds.Items.Add(new DirectoryInfo(directory));
        }
        var active = GetActiveWorldName();
        _worlds.DisplayMember = "Name";
        var activeWorld = _worlds.Items.Cast<DirectoryInfo>()
            .FirstOrDefault(item => item.Name.Equals(active, StringComparison.OrdinalIgnoreCase));
        if (activeWorld is not null)
            _worlds.SelectedItem = activeWorld;
        _status.Text = _worlds.Items.Count + " world folder(s) found. Active world: " + active;
    }

    private string GetActiveWorldName()
    {
        var properties = Path.Combine(_serverDirectory, "server.properties");
        if (!File.Exists(properties))
            return "world";
        var line = File.ReadLines(properties).FirstOrDefault(value => value.StartsWith("level-name=", StringComparison.OrdinalIgnoreCase));
        return line is null ? "world" : line[(line.IndexOf('=') + 1)..].Trim();
    }

    private void SetActive()
    {
        if (_worlds.SelectedItem is not DirectoryInfo world)
            return;
        try
        {
            var properties = Path.Combine(_serverDirectory, "server.properties");
            var lines = File.Exists(properties) ? File.ReadAllLines(properties).ToList() : new List<string>();
            var index = lines.FindIndex(line => line.StartsWith("level-name=", StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
                lines[index] = "level-name=" + world.Name;
            else
                lines.Add("level-name=" + world.Name);
            File.WriteAllLines(properties, lines);
            _status.Text = world.Name + " is now the active world. Start the server to load it.";
        }
        catch (Exception ex)
        {
            _status.Text = "Could not change active world: " + ex.Message;
        }
    }

    private void ImportWorld()
    {
        var isBedrock = _profile.Edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase);
        using var picker = new OpenFileDialog
        {
            Filter = isBedrock
                ? "Bedrock worlds and templates (*.mcworld;*.mctemplate;*.zip)|*.mcworld;*.mctemplate;*.zip|Bedrock world (*.mcworld)|*.mcworld|Bedrock template (*.mctemplate)|*.mctemplate|ZIP archive (*.zip)|*.zip"
                : "Java world ZIP (*.zip)|*.zip",
            CheckFileExists = true
        };
        if (picker.ShowDialog(this) != DialogResult.OK)
            return;
        var temporary = Path.Combine(Path.GetTempPath(), "misg-world-import-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(temporary);
            var root = Path.GetFullPath(temporary) + Path.DirectorySeparatorChar;
            using (var archive = ZipFile.OpenRead(picker.FileName))
            {
                if (archive.Entries.Count == 0)
                    throw new InvalidDataException("The selected ZIP is empty.");
                foreach (var entry in archive.Entries)
                {
                    var target = Path.GetFullPath(Path.Combine(temporary, entry.FullName));
                    if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("The ZIP contains an unsafe file path.");
                }
                archive.ExtractToDirectory(temporary);
            }
            var levelFile = Directory.EnumerateFiles(temporary, "level.dat", SearchOption.AllDirectories)
                .OrderBy(path => path.Length)
                .FirstOrDefault()
                ?? throw new InvalidDataException(isBedrock
                    ? "The selected file does not contain a Bedrock world with level.dat. Resource-only templates cannot be started as worlds."
                    : "The ZIP does not contain a Minecraft world with level.dat.");
            var worldDirectory = Path.GetDirectoryName(levelFile)!;
            Directory.CreateDirectory(_worldRoot);
            var name = string.Equals(Path.GetFullPath(worldDirectory), Path.GetFullPath(temporary), StringComparison.OrdinalIgnoreCase)
                ? Path.GetFileNameWithoutExtension(picker.FileName)
                : Path.GetFileName(worldDirectory);
            if (string.IsNullOrWhiteSpace(name))
                name = "Imported World";
            var destination = Path.Combine(_worldRoot, name);
            if (Directory.Exists(destination))
                destination = Path.Combine(_worldRoot, name + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.Move(worldDirectory, destination);
            _status.Text = "Imported world: " + Path.GetFileName(destination) + ". Choose Use on next start to load it when the server starts.";
            RefreshWorlds();
            var imported = _worlds.Items.Cast<DirectoryInfo>().FirstOrDefault(item => item.FullName.Equals(destination, StringComparison.OrdinalIgnoreCase));
            if (imported is not null)
                _worlds.SelectedItem = imported;
        }
        catch (Exception ex)
        {
            _status.Text = "World import failed: " + ex.Message;
        }
        finally
        {
            if (Directory.Exists(temporary))
                Directory.Delete(temporary, true);
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
        foreach (var directory in Directory.EnumerateDirectories(source))
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
    }
    private void ExportWorld()
    {
        if (_worlds.SelectedItem is not DirectoryInfo world)
            return;
        var isBedrock = _profile.Edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase);
        using var picker = new SaveFileDialog
        {
            FileName = world.Name + (isBedrock ? ".mcworld" : ".zip"),
            Filter = isBedrock ? "Bedrock world or template (*.mcworld;*.mctemplate)|*.mcworld;*.mctemplate" : "Java World ZIP (*.zip)|*.zip"
        };
        if (picker.ShowDialog(this) != DialogResult.OK)
            return;
        try
        {
            if (File.Exists(picker.FileName))
                File.Delete(picker.FileName);
            if (isBedrock && Path.GetExtension(picker.FileName).Equals(".mctemplate", StringComparison.OrdinalIgnoreCase))
            {
                var templateRoot = Path.Combine(Path.GetTempPath(), "misg-world-template-" + Guid.NewGuid().ToString("N"));
                try
                {
                    Directory.CreateDirectory(templateRoot);
                    foreach (var file in Directory.EnumerateFiles(world.FullName))
                        File.Copy(file, Path.Combine(templateRoot, Path.GetFileName(file)), true);
                    foreach (var directory in Directory.EnumerateDirectories(world.FullName))
                        CopyDirectory(directory, Path.Combine(templateRoot, Path.GetFileName(directory)));
                    var manifest = new
                    {
                        format_version = 2,
                        header = new { name = world.Name, description = "World exported by MISG Minecraft Server Manager", uuid = Guid.NewGuid(), version = new[] { 1, 0, 0 } },
                        modules = new[] { new { type = "world_template", uuid = Guid.NewGuid(), version = new[] { 1, 0, 0 } } }
                    };
                    File.WriteAllText(Path.Combine(templateRoot, "manifest.json"), JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
                    ZipFile.CreateFromDirectory(templateRoot, picker.FileName, CompressionLevel.Fastest, false);
                }
                finally
                {
                    if (Directory.Exists(templateRoot))
                        Directory.Delete(templateRoot, true);
                }
            }
            else
            {
                ZipFile.CreateFromDirectory(world.FullName, picker.FileName, CompressionLevel.Fastest, false);
            }
            _status.Text = "Exported " + world.Name + " to " + picker.FileName;
        }
        catch (Exception ex)
        {
            _status.Text = "World export failed: " + ex.Message;
        }
    }
}
