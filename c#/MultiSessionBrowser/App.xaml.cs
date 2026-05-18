using System.Windows;

namespace MultiSessionBrowser;

public partial class App : Application
{
    private MainWindowViewModel? _vm;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var cfg = ConfigStore.LoadOrDefault();
        _vm = new MainWindowViewModel(cfg);

        var wnd = new MainWindow
        {
            DataContext = _vm
        };
        MainWindow = wnd;
        wnd.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            if (_vm is not null)
                ConfigStore.Save(_vm.ToConfig());
        }
        catch
        {
            // ignore
        }

        base.OnExit(e);
    }
}

