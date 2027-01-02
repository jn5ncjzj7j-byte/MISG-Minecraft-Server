namespace MISG.WebHost;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var activation = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\\MISG.WebHost.Activate");
        using var mutex = new Mutex(true, @"Local\\MISG.WebHost.Singleton", out var createdNew);
        if (!createdNew)
        {
            activation.Set();
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new WebHostForm(activation));
    }
}
