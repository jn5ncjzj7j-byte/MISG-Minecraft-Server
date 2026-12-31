using System.Drawing;

namespace MISG.Host;

public sealed class ServerPropertiesForm : Form
{
    private readonly string _propertiesPath;
    private readonly string _allowListProperty;
    private readonly DataGridView _grid = new();
    private readonly TextBox _search = new();
    private readonly List<string> _originalLines;
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DataGridViewRow> _rows = new(StringComparer.OrdinalIgnoreCase);
    private readonly Color _surface = Color.FromArgb(23, 28, 39);

    public ServerPropertiesForm(string serverDirectory, string edition)
    {
        ResponsiveLayout.Enable(this);
        _propertiesPath = Path.Combine(serverDirectory, "server.properties");
        _allowListProperty = edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase) ? "allow-list" : "white-list";
        if (!File.Exists(_propertiesPath))
            File.WriteAllText(_propertiesPath, _allowListProperty + "=false" + Environment.NewLine);
        _originalLines = File.ReadAllLines(_propertiesPath).ToList();
        foreach (var line in _originalLines)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("#") || !trimmed.Contains('='))
                continue;
            var split = trimmed.IndexOf('=');
            _values[trimmed[..split]] = trimmed[(split + 1)..];
        }
        if (!_values.TryGetValue(_allowListProperty, out var allowListValue) || string.IsNullOrWhiteSpace(allowListValue))
            _values[_allowListProperty] = "false";

        Text = edition + " Server Settings";
        Size = new Size(900, 680);
        MinimumSize = new Size(760, 540);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);

        var heading = new Label { Text = "Server Properties", Location = new Point(20, 16), AutoSize = true, Font = new Font("Segoe UI", 20, FontStyle.Bold), ForeColor = Color.White };
        Controls.Add(heading);
        var searchLabel = new Label { Text = "Search settings", Location = new Point(22, 62), AutoSize = true, ForeColor = Color.Silver };
        Controls.Add(searchLabel);
        _search.Location = new Point(22, 86);
        _search.Size = new Size(840, 34);
        _search.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _search.PlaceholderText = "Search property name or value...";
        _search.BackColor = Color.FromArgb(34, 41, 56);
        _search.ForeColor = Color.White;
        _search.BorderStyle = BorderStyle.FixedSingle;
        _search.TextChanged += (_, _) => FilterRows();
        Controls.Add(_search);

        _grid.Location = new Point(22, 132);
        _grid.Size = new Size(840, 440);
        _grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _grid.BackgroundColor = _surface;
        _grid.ForeColor = Color.Black;
        _grid.AllowUserToAddRows = true;
        _grid.AllowUserToDeleteRows = true;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.RowHeadersVisible = false;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Key", HeaderText = "Property", FillWeight = 42 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Value", HeaderText = "Value", FillWeight = 58 });
        _grid.CellBeginEdit += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == 1 && _grid.Rows[e.RowIndex].Cells[1] is DataGridViewComboBoxCell)
                e.Cancel = false;
        };
        Controls.Add(_grid);
        BuildRows();

        var save = new Button { Text = "Save changes", Location = new Point(722, 592), Size = new Size(140, 38), Anchor = AnchorStyles.Right | AnchorStyles.Bottom, BackColor = Color.FromArgb(105, 92, 255), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        save.FlatAppearance.BorderSize = 0;
        save.Click += (_, _) => SaveChanges();
        Controls.Add(save);
        var cancel = new Button { Text = "Cancel", Location = new Point(22, 592), Size = new Size(110, 38), Anchor = AnchorStyles.Left | AnchorStyles.Bottom, DialogResult = DialogResult.Cancel };
        Controls.Add(cancel);
    }

    private void BuildRows()
    {
        foreach (var item in _values.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase))
        {
            var rowIndex = _grid.Rows.Add(item.Key, item.Value);
            var row = _grid.Rows[rowIndex];
            _rows[item.Key] = row;
            if (item.Key.Equals("difficulty", StringComparison.OrdinalIgnoreCase))
            {
                var cell = new DataGridViewComboBoxCell { FlatStyle = FlatStyle.Flat };
                cell.Items.AddRange("peaceful", "easy", "normal", "hard");
                var difficulty = item.Value.Trim().ToLowerInvariant();
                cell.Value = cell.Items.Contains(difficulty) ? difficulty : "normal";
                row.Cells[1] = cell;
            }
            else if (item.Value.Equals("true", StringComparison.OrdinalIgnoreCase) || item.Value.Equals("false", StringComparison.OrdinalIgnoreCase))
            {
                var cell = new DataGridViewComboBoxCell { FlatStyle = FlatStyle.Flat };
                cell.Items.Add("true");
                cell.Items.Add("false");
                cell.Value = item.Value.ToLowerInvariant();
                row.Cells[1] = cell;
            }
            else if (int.TryParse(item.Value, out _) || long.TryParse(item.Value, out _) || double.TryParse(item.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _))
            {
                row.Cells[1].Style.BackColor = Color.FromArgb(235, 242, 255);
                row.Cells[1].ToolTipText = "Numeric value";
            }
            else
            {
                row.Cells[1].Style.BackColor = Color.White;
                row.Cells[1].ToolTipText = string.IsNullOrEmpty(item.Value) ? "Empty value; enter text if needed" : "Text value";
            }
        }
        _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(105, 92, 255);
        _grid.DefaultCellStyle.SelectionForeColor = Color.White;
        _grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(239, 243, 250);
    }

    private void FilterRows()
    {
        var query = _search.Text.Trim();
        foreach (var pair in _rows)
        {
            var value = Convert.ToString(pair.Value.Cells[1].Value) ?? "";
            pair.Value.Visible = query.Length == 0 ||
                pair.Key.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                value.Contains(query, StringComparison.OrdinalIgnoreCase);
        }
    }

    private void SaveChanges()
    {
        try
        {
            _grid.EndEdit();
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (row.IsNewRow)
                    continue;
                var key = Convert.ToString(row.Cells[0].Value)?.Trim();
                var value = Convert.ToString(row.Cells[1].Value) ?? "";
                if (string.IsNullOrWhiteSpace(key) || key.Contains('=') || key.Contains('\n') || key.Contains('\r'))
                    continue;
                values[key] = value.Replace("\r", "").Replace("\n", "");
            }

            var output = new List<string>();
            var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in _originalLines)
            {
                var trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#") || !trimmed.Contains('='))
                {
                    output.Add(line);
                    continue;
                }
                var split = trimmed.IndexOf('=');
                var key = trimmed[..split];
                if (values.TryGetValue(key, out var value))
                {
                    output.Add(key + "=" + value);
                    written.Add(key);
                }
            }
            foreach (var item in values.Where(item => !written.Contains(item.Key)))
                output.Add(item.Key + "=" + item.Value);
            if (!values.ContainsKey(_allowListProperty))
                output.Add(_allowListProperty + "=false");
            File.WriteAllLines(_propertiesPath, output);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not save properties", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
