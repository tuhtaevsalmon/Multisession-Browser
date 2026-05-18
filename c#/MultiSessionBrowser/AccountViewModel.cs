using Microsoft.Web.WebView2.Core;

namespace MultiSessionBrowser;

public sealed class AccountViewModel : ViewModelBase
{
    private string _name = "Аккаунт";
    private string _login = "";
    private string _password = "";
    private string _notes = "";
    private string _proxy = "";
    private string _userAgent = "";
    private string _lastAddress = "";
    private CoreWebView2Environment? _environment;
    private string? _environmentKey;
    private readonly SemaphoreSlim _environmentLock = new(1, 1);
    private string? _proxyBasicAuthUser;
    private string? _proxyBasicAuthPassword;

    public AccountViewModel()
    {
        Id = Guid.NewGuid().ToString("N");
    }

    public AccountViewModel(string id)
    {
        Id = string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("N") : id.Trim();
    }

    public string Id { get; }

    public string UserDataFolder { get; private set; } = "";

    public string Name
    {
        get => _name;
        set => Set(ref _name, value);
    }

    public string Login
    {
        get => _login;
        set => Set(ref _login, value);
    }

    public string Password
    {
        get => _password;
        set => Set(ref _password, value);
    }

    public string Notes
    {
        get => _notes;
        set => Set(ref _notes, value);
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

    public string LastAddress
    {
        get => _lastAddress;
        set => Set(ref _lastAddress, value);
    }

    internal string? ProxyBasicAuthUser => _proxyBasicAuthUser;
    internal string? ProxyBasicAuthPassword => _proxyBasicAuthPassword;

    public async Task<CoreWebView2Environment> GetEnvironmentAsync(BrowserGroupViewModel group)
    {
        var userDataFolder = WebViewEnvironmentFactory.BuildUserDataFolder(group.Id, Id);
        var effectiveRaw = string.IsNullOrWhiteSpace(Proxy) ? group.Proxy : Proxy;
        var normalized = ProxyStringHelper.NormalizeProxy(effectiveRaw);
        var chromium = ChromiumProxyConfig.FromNormalized(normalized);
        var key = $"{normalized}|{userDataFolder}";

        if (_environment is not null && string.Equals(_environmentKey, key, StringComparison.Ordinal))
        {
            ApplyProxyCredentialsFromConfig(chromium);
            return _environment;
        }

        await _environmentLock.WaitAsync();
        try
        {
            if (_environment is not null && string.Equals(_environmentKey, key, StringComparison.Ordinal))
            {
                ApplyProxyCredentialsFromConfig(chromium);
                return _environment;
            }

            ApplyProxyCredentialsFromConfig(chromium);
            var env = await WebViewEnvironmentFactory.CreateEnvironmentAsync(chromium, userDataFolder);
            _environment = env;
            _environmentKey = key;
            UserDataFolder = userDataFolder;
            Raise(nameof(UserDataFolder));
            return env;
        }
        finally
        {
            _environmentLock.Release();
        }
    }

    /// <summary>Учётка для события BasicAuthenticationRequested (прокси HTTP Basic).</summary>
    private void ApplyProxyCredentialsFromConfig(ChromiumProxyConfig? chromium)
    {
        if (chromium is null || string.IsNullOrEmpty(chromium.BasicAuthUser))
        {
            _proxyBasicAuthUser = null;
            _proxyBasicAuthPassword = null;
            return;
        }

        _proxyBasicAuthUser = chromium.BasicAuthUser;
        _proxyBasicAuthPassword = chromium.BasicAuthPassword ?? "";
    }

    public void InvalidateEnvironment()
    {
        _environment = null;
        _environmentKey = null;
        _proxyBasicAuthUser = null;
        _proxyBasicAuthPassword = null;
    }
}
