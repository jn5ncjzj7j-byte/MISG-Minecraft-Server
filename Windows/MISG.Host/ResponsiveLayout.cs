using System.Runtime.CompilerServices;

namespace MISG.Host;

public static class ResponsiveLayout
{
    private static readonly ConditionalWeakTable<Form, object> RegisteredForms = new();

    public static void Enable(Form form)
    {
        if (RegisteredForms.TryGetValue(form, out _))
            return;

        RegisteredForms.Add(form, new object());
        form.AutoScaleMode = AutoScaleMode.Dpi;
    }
}
