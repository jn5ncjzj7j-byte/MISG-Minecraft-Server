using System.Drawing;

namespace MISG.Host;

internal static class ResponsiveLayout
{
    private sealed record ControlState(Rectangle Bounds, float FontSize, AnchorStyles Anchor, DockStyle Dock);

    public static void Enable(Form form)
    {
        form.AutoScaleMode = AutoScaleMode.Dpi;
        form.Shown += (_, _) =>
        {
            var states = new Dictionary<Control, ControlState>();
            var containers = new Dictionary<Control, Size>();
            Capture(form, states, containers);
            form.Resize += (_, _) => Apply(form, states, containers);
        };
    }

    private static void Capture(Control parent, Dictionary<Control, ControlState> states, Dictionary<Control, Size> containers)
    {
        containers[parent] = parent.ClientSize;
        foreach (Control child in parent.Controls)
        {
            states[child] = new ControlState(child.Bounds, child.Font.Size, child.Anchor, child.Dock);
            if (child.Dock == DockStyle.None)
                child.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            if (child.HasChildren)
                Capture(child, states, containers);
        }
    }

    private static void Apply(Control parent, Dictionary<Control, ControlState> states, Dictionary<Control, Size> containers)
    {
        if (!containers.TryGetValue(parent, out var original) || original.Width <= 0 || original.Height <= 0)
            return;
        var scaleX = Math.Clamp(parent.ClientSize.Width / (float)original.Width, 0.65f, 2.5f);
        var scaleY = Math.Clamp(parent.ClientSize.Height / (float)original.Height, 0.65f, 2.5f);
        foreach (Control child in parent.Controls)
        {
            if (!states.TryGetValue(child, out var state))
                continue;
            if (state.Dock == DockStyle.None)
            {
                child.Bounds = new Rectangle(
                    (int)Math.Round(state.Bounds.X * scaleX),
                    (int)Math.Round(state.Bounds.Y * scaleY),
                    Math.Max(24, (int)Math.Round(state.Bounds.Width * scaleX)),
                    Math.Max(20, (int)Math.Round(state.Bounds.Height * scaleY)));
                var fontScale = Math.Clamp(Math.Min(scaleX, scaleY), 0.8f, 1.6f);
                child.Font = new Font(child.Font.FontFamily, Math.Max(7f, state.FontSize * fontScale), child.Font.Style, child.Font.Unit);
            }
            if (child.HasChildren)
                Apply(child, states, containers);
        }
    }
}
