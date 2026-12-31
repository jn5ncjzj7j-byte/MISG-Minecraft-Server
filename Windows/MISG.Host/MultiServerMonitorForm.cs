using System.Drawing;

namespace MISG.Host;

public sealed class MultiServerMonitorForm : Form
{
    private sealed record Item(ServerProfile Profile, ServerRunner Runner)
    {
        public override string ToString() => Profile.Name + " · " + Profile.Edition;
    }

    private readonly ListBox _servers = new();
    private readonly RichTextBox _output = new();
    private readonly TextBox _command = new();
    private readonly Dictionary<ServerRunner, Action<string>> _handlers = new();

    public MultiServerMonitorForm(List<(ServerProfile profile, ServerRunner runner)> active)
    {
        ResponsiveLayout.Enable(this);
        MISG.Host.ResponsiveLayout.Enable(this);
        Text = "MISG · Multi-server console";
        Size = new Size(920, 620);
        MinimumSize = new Size(720, 460);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(14, 17, 24);
        ForeColor = Color.White;
        _servers.SetBounds(16, 16, 220, 510);
        _servers.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
        _servers.BackColor = Color.FromArgb(23, 28, 39);
        _servers.ForeColor = Color.White;
        _servers.BorderStyle = BorderStyle.None;
        Controls.Add(_servers);
        _output.SetBounds(250, 16, 635, 460);
        _output.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _output.BackColor = Color.FromArgb(9, 12, 18);
        _output.ForeColor = Color.FromArgb(205, 215, 230);
        _output.BorderStyle = BorderStyle.None;
        _output.ReadOnly = true;
        _output.Font = new Font("Consolas", 9);
        Controls.Add(_output);
        _command.SetBounds(250, 490, 520, 36);
        _command.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        _command.BackColor = Color.FromArgb(23, 28, 39);
        _command.ForeColor = Color.White;
        _command.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter)
                return;
            SendCommand();
            e.SuppressKeyPress = true;
        };
        Controls.Add(_command);
        var send = new Button { Text = "Send", Location = new Point(780, 490), Size = new Size(105, 36), Anchor = AnchorStyles.Right | AnchorStyles.Bottom };
        send.Click += (_, _) => SendCommand();
        Controls.Add(send);
        foreach (var pair in active)
        {
            var item = new Item(pair.profile, pair.runner);
            _servers.Items.Add(item);
            Action<string> handler = line => Append(item.Profile.Name + ": " + line);
            pair.runner.Output += handler;
            _handlers[pair.runner] = handler;
        }
        _servers.SelectedIndexChanged += (_, _) => _command.Enabled = _servers.SelectedItem is Item;
        _command.Enabled = false;
        if (_servers.Items.Count > 0)
            _servers.SelectedIndex = 0;
        FormClosed += (_, _) =>
        {
            foreach (var pair in _handlers)
                pair.Key.Output -= pair.Value;
        };
        Append(active.Count == 0 ? "No servers are currently running." : "Monitoring " + active.Count + " running server(s).");
    }

    private void SendCommand()
    {
        if (_servers.SelectedItem is not Item item || string.IsNullOrWhiteSpace(_command.Text))
            return;
        try
        {
            item.Runner.SendCommand(_command.Text.Trim());
            Append(item.Profile.Name + " > " + _command.Text.Trim());
            _command.Clear();
        }
        catch (Exception ex)
        {
            Append(item.Profile.Name + " command failed: " + ex.Message);
        }
    }

    private void Append(string line)
    {
        if (IsDisposed)
            return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => Append(line)));
            return;
        }
        _output.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + line + Environment.NewLine);
        _output.SelectionStart = _output.TextLength;
        _output.ScrollToCaret();
    }
}
