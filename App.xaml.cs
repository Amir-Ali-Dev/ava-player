using Microsoft.UI.Xaml;

namespace Ava;

public partial class App : Application
{
    private Window? window;

    public App()
    {
        UnhandledException += (_, args) => Log(args.Exception.ToString());
        InitializeComponent();
    }

    private static void Log(string message)
    {
        try
        {
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Ava-startup.log"), message);
        }
        catch (System.Exception) { System.Diagnostics.Debug.WriteLine(message); }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            window = new MainWindow();
            window.Activate();
        }
        catch (System.Exception error)
        {
            Log(error.ToString());
            throw;
        }
    }
}
