using System.Drawing;
using System.Text.Json;

namespace MISG.Host;

public sealed class ConfigPresetForm : Form
{
    private readonly ServerProfile _profile;
    private readonly string _serverDirectory;
    private readonly string _root;
    private readonly ListBox _presets = new();
    private readonly Label _status = new();

    public ConfigPresetForm(ServerProfile profile, string serverDirectory, string root)
    {
        ResponsiveLayout.Enable(this);
        MISG.Host.ResponsiveLayout.Enable(this);
        _profile = profile;
        _serverDirectory = serverDirectory;
        _root = root;
        Text = "Configuration presets · " + profile.Name;
        Size = new Size(650, 450);
        MinimumSize = new Size(560, 360);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);

        Controls.Add(new Label { Text = "Save and reuse server.properties configurations.", Location = new Point(20, 16), AutoSize = true, ForeColor = Color.Silver });
        _presets.SetBounds(20, 52, 590, 250);
        _presets.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _presets.BackColor = Color.FromArgb(23, 28, 39);
        _presets.ForeColor = Color.White;
        _presets.BorderStyle = BorderStyle.None;
        Controls.Add(_presets);

        AddButton("Save current", 20, 318, SaveCurrent);
        AddButton("Apply selected", 160, 318, ApplySelected);
        AddButton("Delete selected", 300, 318, DeleteSelected);
        var close = new Button { Text = "Close", Location = new Point(490, 318), Size = new Size(120, 38), DialogResult = DialogResult.Cancel };
        Controls.Add(close);
        _status.SetBounds(20, 370, 590, 28);
        _status.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        _status.ForeColor = Color.Silver;
        Controls.Add(_status);
        RefreshPresets();
    }

    private void AddButton(string text, int x, int y, Action action)
    {
        var button = new Button { Text = text, Location = new Point(x, y), Size = new Size(130, 38), BackColor = Color.FromArgb(55, 62, 78), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        button.FlatAppearance.BorderSize = 0;
        button.Click += (_, _) => action();
        Controls.Add(button);
    }

    private string PresetDirectory
    {
        get
        {
            var path = Path.Combine(_root, "data", "config", "presets", _profile.Id);
            Directory.CreateDirectory(path);
            return path;
        }
    }

    private void SaveCurrent()
    {
        var properties = Path.Combine(_serverDirectory, "server.properties");
        if (!File.Exists(properties))
        {
            _status.Text = "No server.properties file exists yet.";
            return;
        }
        var name = PromptName();
        if (string.IsNullOrWhiteSpace(name))
            return;
        var safe = string.Concat(name.Trim().Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
        var destination = Path.Combine(PresetDirectory, safe + ".properties");
        if (File.Exists(destination) && MessageBox.Show(this, "Replace this preset?", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        File.Copy(properties, destination, true);
        RefreshPresets();
        _status.Text = "Saved preset: " + name.Trim();
    }

    private void ApplySelected()
    {
        if (_presets.SelectedItem is not FileInfo preset)
            return;
        if (MessageBox.Show(this, "Apply this preset? MISG will save a copy of the current server.properties first.", "Apply preset", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        try
        {
            var properties = Path.Combine(_serverDirectory, "server.properties");
            if (File.Exists(properties))
            {
                var backup = Path.Combine(_root, "data", "backups", _profile.Id + "_properties_" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".properties");
                Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
                File.Copy(properties, backup);
            }
            File.Copy(preset.FullName, properties, true);
            _status.Text = "Applied preset: " + Path.GetFileNameWithoutExtension(preset.Name);
        }
        catch (Exception ex)
        {
            _status.Text = "Could not apply preset: " + ex.Message;
        }
    }

    private void DeleteSelected()
    {
        if (_presets.SelectedItem is not FileInfo preset)
            return;
        if (MessageBox.Show(this, "Delete this preset?", "Delete preset", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        File.Delete(preset.FullName);
        RefreshPresets();
    }

    private string? PromptName()
    {
        using var dialog = new Form { Text = "Preset name", Size = new Size(360, 150), StartPosition = FormStartPosition.CenterParent, BackColor = Color.FromArgb(14, 17, 24), ForeColor = Color.White, FormBorderStyle = FormBorderStyle.FixedDialog };
        var input = new TextBox { Text = "My preset", Location = new Point(16, 16), Width = 310 };
        var save = new Button { Text = "Save", Location = new Point(226, 55), Size = new Size(100, 34), DialogResult = DialogResult.OK };
        dialog.Controls.Add(input);
        dialog.Controls.Add(save);
        dialog.AcceptButton = save;
        return dialog.ShowDialog(this) == DialogResult.OK ? input.Text : null;
    }

    private void RefreshPresets()
    {
        _presets.Items.Clear();
        foreach (var file in Directory.EnumerateFiles(PresetDirectory, "*.properties").OrderBy(Path.GetFileName))
            _presets.Items.Add(new FileInfo(file));
        _presets.DisplayMember = "Name";
        _status.Text = _presets.Items.Count + " preset(s) available.";
    }
}
