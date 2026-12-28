using PotassiumLauncher.Core;

namespace PotassiumLauncher;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm(LauncherConfig.GetDefaultInstallRoot()));
    }
}
