using System.Drawing;
using System.Runtime.InteropServices;

namespace MISG.Host;

public sealed class ServerProfileSettingsForm : Form
{
    private const int MinimumRamMb = 512;
    private const int MaximumRamMb = 1048576;
    private readonly ServerProfile _profile;
    private readonly NumericUpDown _minRam = new();
    private readonly NumericUpDown _maxRam = new();
    private readonly ComboBox _ramUnit = new();
    private readonly TextBox _jvmArgs = new();
    private readonly Label _minRamLabel = new();
    private readonly Label _maxRamLabel = new();
    private readonly Label _deviceMemory = new();
    private string _displayedUnit = "MB";

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus buffer);

    public ServerProfileSettingsForm(ServerProfile profile)
    {
        ResponsiveLayout.Enable(this);
        _profile = profile;
        Text = "Performance settings · " + profile.Name;
        Size = new Size(560, 350);
        MinimumSize = new Size(540, 350);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);

        var detectedMemoryGb = GetTotalPhysicalMemoryGb();
        var defaultUnit = detectedMemoryGb >= 1024 ? "TB" : detectedMemoryGb >= 1 ? "GB" : "MB";

        _minRamLabel.Text = "Minimum RAM (" + defaultUnit + ")";
        _minRamLabel.Location = new Point(20, 24);
        _minRamLabel.AutoSize = true;
        _minRamLabel.ForeColor = Color.FromArgb(205, 215, 230);
        Controls.Add(_minRamLabel);
        ConfigureNumber(_minRam, profile.MinRamMb, 210, 20);
        Controls.Add(_minRam);

        _maxRamLabel.Text = "Maximum RAM (" + defaultUnit + ")";
        _maxRamLabel.Location = new Point(20, 76);
        _maxRamLabel.AutoSize = true;
        _maxRamLabel.ForeColor = Color.FromArgb(205, 215, 230);
        Controls.Add(_maxRamLabel);
        ConfigureNumber(_maxRam, profile.MaxRamMb, 210, 72);
        Controls.Add(_maxRam);

        var unitLabel = new Label
        {
            Text = "RAM unit",
            Location = new Point(20, 124),
            AutoSize = true,
            ForeColor = Color.FromArgb(205, 215, 230)
        };
        Controls.Add(unitLabel);
        _ramUnit.DropDownStyle = ComboBoxStyle.DropDownList;
        _ramUnit.Items.AddRange(new object[] { "MB", "GB", "TB" });
        _ramUnit.Location = new Point(210, 120);
        _ramUnit.Size = new Size(150, 30);
        _ramUnit.BackColor = Color.FromArgb(34, 41, 56);
        _ramUnit.ForeColor = Color.White;
        _ramUnit.SelectedItem = defaultUnit;
        _ramUnit.SelectedIndexChanged += (_, _) => UpdateRamDisplay();
        Controls.Add(_ramUnit);

        _deviceMemory.Text = "Detected device RAM: " + FormatBytes((ulong)(detectedMemoryGb * 1024d * 1024d * 1024d));
        _deviceMemory.Location = new Point(20, 158);
        _deviceMemory.AutoSize = true;
        _deviceMemory.ForeColor = Color.FromArgb(160, 170, 190);
        Controls.Add(_deviceMemory);

        AddLabel("Additional JVM arguments", 20, 190);
        _jvmArgs.Location = new Point(20, 216);
        _jvmArgs.Size = new Size(500, 32);
        _jvmArgs.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _jvmArgs.BackColor = Color.FromArgb(34, 41, 56);
        _jvmArgs.ForeColor = Color.White;
        _jvmArgs.Text = profile.ExtraJvmArgs;
        Controls.Add(_jvmArgs);
        Controls.Add(new Label
        {
            Text = "Separate arguments with spaces. Maximum supported by MISG is 1 TB.",
            Location = new Point(20, 253),
            AutoSize = true,
            ForeColor = Color.FromArgb(160, 170, 190)
        });

        var save = new Button { Text = "Save", Location = new Point(400, 280), Size = new Size(120, 38), BackColor = Color.FromArgb(105, 92, 255), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        save.FlatAppearance.BorderSize = 0;
        save.Click += (_, _) =>
        {
            var multiplier = GetUnitMultiplier();
            var minMb = decimal.ToInt32(decimal.Ceiling(_minRam.Value * multiplier));
            var maxMb = decimal.ToInt32(decimal.Ceiling(_maxRam.Value * multiplier));
            if (maxMb < minMb)
            {
                MessageBox.Show(this, "Maximum RAM must be greater than or equal to minimum RAM.", "Invalid RAM settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (maxMb > MaximumRamMb)
            {
                MessageBox.Show(this, "Maximum RAM cannot exceed 1 TB.", "Invalid RAM settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            _profile.MinRamMb = minMb;
            _profile.MaxRamMb = maxMb;
            _profile.ExtraJvmArgs = _jvmArgs.Text.Trim();
            DialogResult = DialogResult.OK;
            Close();
        };
        Controls.Add(save);
        var cancel = new Button { Text = "Cancel", Location = new Point(20, 280), Size = new Size(100, 38), DialogResult = DialogResult.Cancel };
        Controls.Add(cancel);
        UpdateRamDisplay();
    }

    private void AddLabel(string text, int x, int y) => Controls.Add(new Label { Text = text, Location = new Point(x, y), AutoSize = true, ForeColor = Color.FromArgb(205, 215, 230) });

    private static void ConfigureNumber(NumericUpDown control, int valueMb, int x, int y)
    {
        control.Location = new Point(x, y);
        control.Size = new Size(150, 30);
        control.Minimum = MinimumRamMb;
        control.Maximum = MaximumRamMb;
        control.Increment = 256;
        control.Value = Math.Clamp(valueMb, MinimumRamMb, MaximumRamMb);
        control.BackColor = Color.FromArgb(34, 41, 56);
        control.ForeColor = Color.White;
        control.ThousandsSeparator = true;
    }

    private void UpdateRamDisplay()
    {
        var unit = _ramUnit.SelectedItem?.ToString() ?? "GB";
        var oldMultiplier = _displayedUnit switch
        {
            "TB" => 1024m * 1024m,
            "GB" => 1024m,
            _ => 1m
        };
        var minMb = decimal.ToInt32(decimal.Ceiling(_minRam.Value * oldMultiplier));
        var maxMb = decimal.ToInt32(decimal.Ceiling(_maxRam.Value * oldMultiplier));
        var multiplier = GetUnitMultiplier();
        _displayedUnit = unit;
        _minRam.DecimalPlaces = unit == "MB" ? 0 : unit == "GB" ? 2 : 5;
        _maxRam.DecimalPlaces = _minRam.DecimalPlaces;
        _minRam.Minimum = MinimumRamMb / multiplier;
        _maxRam.Minimum = MinimumRamMb / multiplier;
        _minRam.Maximum = MaximumRamMb / multiplier;
        _maxRam.Maximum = MaximumRamMb / multiplier;
        _minRam.Increment = unit == "MB" ? 256 : unit == "GB" ? 0.25m : 0.00025m;
        _maxRam.Increment = _minRam.Increment;
        _minRam.Value = Math.Clamp(minMb / multiplier, _minRam.Minimum, _minRam.Maximum);
        _maxRam.Value = Math.Clamp(maxMb / multiplier, _maxRam.Minimum, _maxRam.Maximum);
        _minRamLabel.Text = "Minimum RAM (" + unit + ")";
        _maxRamLabel.Text = "Maximum RAM (" + unit + ")";
    }

    private decimal GetUnitMultiplier() => _ramUnit.SelectedItem?.ToString() switch
    {
        "TB" => 1024m * 1024m,
        "GB" => 1024m,
        _ => 1m
    };

    private static double GetTotalPhysicalMemoryGb()
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref status) ? status.TotalPhysical / 1024d / 1024d / 1024d : 0;
    }

    private static string FormatBytes(ulong bytes)
    {
        var value = (double)bytes;
        var units = new[] { "B", "KB", "MB", "GB", "TB" };
        var index = 0;
        while (value >= 1024 && index < units.Length - 1)
        {
            value /= 1024;
            index++;
        }
        return value.ToString("F1") + " " + units[index];
    }
}
