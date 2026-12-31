using System.Drawing;

namespace MISG.Host;

public sealed class PlayerHistoryForm : Form
{
    private readonly ServerProfile _profile;
    private readonly string _root;
    private readonly ListBox _entries = new();
    private readonly Label _status = new();

    public PlayerHistoryForm(ServerProfile profile, string root)
    {
        ResponsiveLayout.Enable(this);
        MISG.Host.ResponsiveLayout.Enable(this);
        _profile = profile;
        _root = root;
        Text = "Player history · " + profile.Name;
        Size = new Size(620, 480);
        MinimumSize = new Size(620, 480);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        _entries.SetBounds(18, 18, 568, 350);
        _entries.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _entries.BackColor = Color.FromArgb(23, 28, 39);
        _entries.ForeColor = Color.White;
        _entries.BorderStyle = BorderStyle.None;
        Controls.Add(_entries);
        var refresh = new Button { Text = "Refresh", Location = new Point(18, 385), Size = new Size(110, 36) };
        refresh.Click += (_, _) => RefreshEntries();
        Controls.Add(refresh);
        _status.SetBounds(140, 390, 445, 28);
        _status.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        Controls.Add(_status);
        RefreshEntries();
    }

    private void RefreshEntries()
    {
        _entries.Items.Clear();
        var items = PlayerHistoryService.Load(_profile, _root);
        foreach (var item in items)
            _entries.Items.Add(item.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") + " · " + item.Player + " " + item.Event);
        _status.Text = items.Count + " recorded player event(s).";
    }
}
