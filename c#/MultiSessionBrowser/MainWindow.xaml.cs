using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MultiSessionBrowser;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void PwdBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;
        var acc = vm.SelectedAccount;
        if (acc is null)
            return;
        if (sender is PasswordBox pb)
            acc.Password = pb.Password ?? "";
    }

    private void AccountsList_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;
        var acc = vm.SelectedAccount;
        if (acc is null)
        {
            if (FindName("PwdBox") is PasswordBox pb0)
                pb0.Password = "";
            return;
        }

        if (FindName("PwdBox") is PasswordBox pb)
            pb.Password = acc.Password ?? "";
    }

    private void Omnibox_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        if (DataContext is not MainWindowViewModel vm)
            return;

        if (vm.NavigateSelectedCommand.CanExecute(null))
        {
            vm.NavigateSelectedCommand.Execute(null);
            e.Handled = true;
        }
    }
}