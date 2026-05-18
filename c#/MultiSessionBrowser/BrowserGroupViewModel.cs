using System.Collections.ObjectModel;

namespace MultiSessionBrowser;

public sealed class BrowserGroupViewModel : ViewModelBase
{
    private string _name = "Группа";
    private string _proxy = "";
    private string _userAgent = "";
    private string _proxyFilePath = "";
    private string _userAgentFilePath = "";
    private string _startAddress = "";

    public BrowserGroupViewModel()
    {
        Id = Guid.NewGuid().ToString("N");
    }

    public BrowserGroupViewModel(string id)
    {
        Id = string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("N") : id.Trim();
    }

    public string Id { get; }

    public string Name
    {
        get => _name;
        set => Set(ref _name, value);
    }

    public string Proxy
    {
        get => _proxy;
        set => Set(ref _proxy, value);
    }

    public string UserAgent
    {
        get => _userAgent;
        set => Set(ref _userAgent, value);
    }

    public string ProxyFilePath
    {
        get => _proxyFilePath;
        set => Set(ref _proxyFilePath, value);
    }

    public string UserAgentFilePath
    {
        get => _userAgentFilePath;
        set => Set(ref _userAgentFilePath, value);
    }

    public string StartAddress
    {
        get => _startAddress;
        set => Set(ref _startAddress, value);
    }

    private AccountViewModel? _selectedAccount;

    public ObservableCollection<AccountViewModel> Accounts { get; } = new();

    public AccountViewModel? SelectedAccount
    {
        get => _selectedAccount;
        set => Set(ref _selectedAccount, value);
    }
}
