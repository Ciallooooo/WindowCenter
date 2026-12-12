using System.Windows;

namespace WindowCenter;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Length > 0 && e.Args[0] == "--dump")
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wc-dump.txt");
            Diagnostics.Dump(path);
            Environment.Exit(0);
            return;
        }

        DispatcherUnhandledException += (_, args) => args.Handled = true;
    }
}
