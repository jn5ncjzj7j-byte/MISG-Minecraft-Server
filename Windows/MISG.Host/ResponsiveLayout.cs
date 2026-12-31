using System.Drawing;
using System.Runtime.CompilerServices;

namespace MISG.Host;

public static class ResponsiveLayout
{
    private sealed record ControlState(Rectangle Bounds, AnchorStyles Anchor, DockStyle Dock, bool AutoSize);
    private sealed record LayoutState(Dictionary<Control, ControlState> Controls, Dictionary<Control, Size> Sizes);
    private static readonly ConditionalWeakTable<Form, object> RegisteredForms = new();

    public static void Enable(Form form)
    {
        if (RegisteredForms.TryGetValue(form, out _))
            return;

        RegisteredForms.Add(form, new object());
        form.AutoScaleMode = AutoScaleMode.Dpi;
        form.Shown += (_, _) =>
        {
            EnsureScrollable(form);
            var controls = new Dictionary<Control, ControlState>();
            var sizes = new Dictionary<Control, Size>();
            Capture(form, controls, sizes);
            var state = new LayoutState(controls, sizes);
            form.Resize += (_, _) =>
            {
                if (form.IsDisposed || !form.IsHandleCreated)
                    return;
                try
                {
                    form.BeginInvoke(new Action(() => Apply(form, state)));
                }
                catch (InvalidOperationException)
                {
                }
            };
        };
    }

    private static void EnsureScrollable(Control parent)
    {
        if (parent is ScrollableControl scrollable && parent.Controls.Count > 0)
        {
            var visible = parent.Controls.Cast<Control>().Where(child => child.Visible).ToList();
            var right = visible.Select(child => child.Right).DefaultIfEmpty(0).Max();
            var bottom = visible.Select(child => child.Bottom).DefaultIfEmpty(0).Max();
            if (right > parent.ClientSize.Width || bottom > parent.ClientSize.Height)
            {
                scrollable.AutoScroll = true;
                scrollable.AutoScrollMinSize = new Size(Math.Max(parent.ClientSize.Width, right + 8), Math.Max(parent.ClientSize.Height, bottom + 8));
            }
        }

        foreach (Control child in parent.Controls)
            if (child.HasChildren)
                EnsureScrollable(child);
    }

    private static void Capture(Control parent, Dictionary<Control, ControlState> controls, Dictionary<Control, Size> sizes)
    {
        sizes[parent] = parent.ClientSize;
        foreach (Control child in parent.Controls)
        {
            controls[child] = new ControlState(child.Bounds, child.Anchor, child.Dock, child.AutoSize);
            if (child.HasChildren)
                Capture(child, controls, sizes);
        }
    }

    private static void Apply(Control parent, LayoutState state)
    {
        if (parent.IsDisposed || !state.Sizes.TryGetValue(parent, out var original) || original.Width <= 0 || original.Height <= 0)
            return;

        var scaleX = parent.ClientSize.Width / (float)original.Width;
        var scaleY = parent.ClientSize.Height / (float)original.Height;

        foreach (Control child in parent.Controls)
        {
            if (!state.Controls.TryGetValue(child, out var item))
                continue;

            if (parent is not TableLayoutPanel && parent is not FlowLayoutPanel && item.Dock == DockStyle.None)
            {
                var left = item.Bounds.Left;
                var top = item.Bounds.Top;
                var width = item.Bounds.Width;
                var height = item.Bounds.Height;
                var horizontal = item.Anchor & (AnchorStyles.Left | AnchorStyles.Right);
                var vertical = item.Anchor & (AnchorStyles.Top | AnchorStyles.Bottom);

                if (horizontal == (AnchorStyles.Left | AnchorStyles.Right))
                    width = Math.Max(24, (int)Math.Round(item.Bounds.Width * scaleX));
                else if (horizontal == AnchorStyles.Right)
                    left = parent.ClientSize.Width - (int)Math.Round((original.Width - item.Bounds.Right) * scaleX) - width;
                else if (horizontal == AnchorStyles.Left)
                    left = (int)Math.Round(item.Bounds.Left * scaleX);

                if (vertical == (AnchorStyles.Top | AnchorStyles.Bottom))
                    height = Math.Max(20, (int)Math.Round(item.Bounds.Height * scaleY));
                else if (vertical == AnchorStyles.Bottom)
                    top = parent.ClientSize.Height - (int)Math.Round((original.Height - item.Bounds.Bottom) * scaleY) - height;
                else if (vertical == AnchorStyles.Top)
                    top = (int)Math.Round(item.Bounds.Top * scaleY);

                if (item.AutoSize)
                    child.Location = new Point(left, top);
                else
                    child.Bounds = new Rectangle(left, top, width, height);
            }

            if (child.HasChildren)
                Apply(child, state);
        }
    }
}