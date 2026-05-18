using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Threading.Tasks;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Wpf;

namespace MultiSessionBrowser;

public sealed class MainWindowViewModel : ViewModelBase
{
    private readonly Dictionary<string, BrowserTabViewModel> _sessions = new();
    private string _browserTitle = "Мой браузер";
    private BrowserGroupViewModel? _selectedGroup;
    private BrowserTabViewModel? _activeSession;
    private string _omniboxText = "";
    private string? _selectedProxyItem;
    private string? _selectedUserAgentItem;
    private int _nextGroupNumber = 2;

    /// <summary>Не пересоздавать WebView на каждом шаге <see cref="AssignProxiesRoundRobin"/> — один проход делает <see cref="ForceRefreshSessionsForProxyGroup"/>.</summary>
    private int _suppressProxyWebViewRefresh;

    public MainWindowViewModel() : this(new BrowserConfig())
    {
    }

    public MainWindowViewModel(BrowserConfig config)
    {
        BrowserTitle = config.BrowserTitle ?? "Мой браузер";

        foreach (var p in config.ProxyPool.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal))
            ProxyPool.Add(p.Trim());
        foreach (var ua in config.UserAgentPool.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal))
            UserAgentPool.Add(ua.Trim());

        if (config.Groups.Count == 0)
            config.Groups.Add(new GroupConfig { Name = "Группа 1" });

        foreach (var group in config.Groups)
        {
            var g = new BrowserGroupViewModel(group.GroupId ?? "")
            {
                Name = group.Name ?? "Группа",
                Proxy = group.Proxy ?? "",
                UserAgent = group.UserAgent ?? "",
                ProxyFilePath = group.ProxyFilePath ?? "",
                UserAgentFilePath = group.UserAgentFilePath ?? "",
                StartAddress = group.StartAddress ?? ""
            };

            foreach (var account in group.Accounts)
            {
                var a = new AccountViewModel(account.AccountId ?? "")
                {
                    Name = account.Name ?? "Аккаунт",
                    Login = account.Login ?? "",
                    Password = account.Password ?? "",
                    Notes = account.Notes ?? "",
                    Proxy = account.Proxy ?? "",
                    UserAgent = account.UserAgent ?? "",
                    LastAddress = account.LastAddress ?? ""
                };
                a.PropertyChanged += OnAccountPropertyChanged;
                g.Accounts.Add(a);
            }

            if (g.Accounts.Count == 0)
            {
                var first = new AccountViewModel { Name = "Аккаунт 1" };
                first.PropertyChanged += OnAccountPropertyChanged;
                g.Accounts.Add(first);
            }

            g.SelectedAccount = g.Accounts.FirstOrDefault();
            g.PropertyChanged += OnGroupPropertyChanged;
            Groups.Add(g);
        }

        _nextGroupNumber = GuessNextGroupNumber(Groups);

        AddGroupCommand = new RelayCommand(AddGroup);
        RemoveGroupCommand = new RelayCommand(RemoveGroup, () => SelectedGroup is not null && Groups.Count > 1);
        GoBackCommand = new RelayCommand(GoBack);
        GoForwardCommand = new RelayCommand(GoForward);
        ReloadCommand = new RelayCommand(ReloadPage, () => ActiveSession is not null);
        NavigateSelectedCommand = new RelayCommand(NavigateSelected, () => ActiveSession is not null);
        AddAccountCommand = new RelayCommand(AddAccount, () => SelectedGroup is not null);
        RemoveAccountCommand = new RelayCommand(RemoveAccount, () => SelectedGroup?.SelectedAccount is not null && SelectedGroup.Accounts.Count > 1);
        BrowseGroupProxyFileCommand = new RelayCommand(BrowseGroupProxyFile, () => SelectedGroup is not null);
        BrowseGroupUserAgentFileCommand = new RelayCommand(BrowseGroupUserAgentFile, () => SelectedGroup is not null);
        LoadGroupProxyFromFileCommand = new RelayCommand(LoadGroupProxyFromFile, () => SelectedGroup is not null);
        LoadGroupUserAgentFromFileCommand = new RelayCommand(
            () => LoadGroupUserAgentFromFile(promptWhenManualEmpty: true),
            () => SelectedGroup is not null);
        ApplyPoolProxyToGroupCommand = new RelayCommand(
            ApplyPoolProxyToGroup,
            () => SelectedGroup is not null && !string.IsNullOrWhiteSpace(SelectedProxyItem));
        ApplyPoolUserAgentToGroupCommand = new RelayCommand(
            ApplyPoolUserAgentToGroup,
            () => SelectedGroup is not null && !string.IsNullOrWhiteSpace(SelectedUserAgentItem));
        ImportProxyCommand = new RelayCommand(ImportProxies);
        RemoveProxyCommand = new RelayCommand(RemoveSelectedProxy, () => !string.IsNullOrWhiteSpace(SelectedProxyItem));
        ImportUserAgentCommand = new RelayCommand(ImportUserAgents);
        RemoveUserAgentCommand = new RelayCommand(RemoveSelectedUserAgent, () => !string.IsNullOrWhiteSpace(SelectedUserAgentItem));

        SelectedGroup = Groups.FirstOrDefault();
        if (SelectedGroup is not null)
            LoadGroupUserAgentFromFile(promptWhenManualEmpty: false);
        ActivateSelectedAccountSession();
    }

    public string BrowserTitle
    {
        get => _browserTitle;
        set => Set(ref _browserTitle, value);
    }

    public ObservableCollection<BrowserGroupViewModel> Groups { get; } = new();
    public ObservableCollection<string> ProxyPool { get; } = new();
    public ObservableCollection<string> UserAgentPool { get; } = new();

    public BrowserGroupViewModel? SelectedGroup
    {
        get => _selectedGroup;
        set
        {
            if (!Set(ref _selectedGroup, value))
                return;

            (RemoveGroupCommand as RelayCommand)?.RaiseCanExecuteChanged();
            AddAccountCommand.RaiseCanExecuteChanged();
            RemoveAccountCommand.RaiseCanExecuteChanged();
            Raise(nameof(GroupProxy));
            Raise(nameof(GroupUserAgent));
            Raise(nameof(SelectedAccount));
            ApplyPoolProxyToGroupCommand.RaiseCanExecuteChanged();
            ApplyPoolUserAgentToGroupCommand.RaiseCanExecuteChanged();
            OmniboxText = (SelectedGroup?.StartAddress ?? "").Trim();
            ActivateSelectedAccountSession();
            PersistConfig();
        }
    }

    public AccountViewModel? SelectedAccount
    {
        get => SelectedGroup?.SelectedAccount;
        set
        {
            if (SelectedGroup is null || ReferenceEquals(SelectedGroup.SelectedAccount, value))
                return;

            SelectedGroup.SelectedAccount = value;
            Raise();
            RemoveAccountCommand.RaiseCanExecuteChanged();
            ActivateSelectedAccountSession();
            PersistConfig();
        }
    }

    public BrowserTabViewModel? ActiveSession
    {
        get => _activeSession;
        private set
        {
            if (!Set(ref _activeSession, value))
                return;
            Raise(nameof(ActiveWebView));
            NavigateSelectedCommand.RaiseCanExecuteChanged();
            ReloadCommand.RaiseCanExecuteChanged();
        }
    }

    public WebView2? ActiveWebView => ActiveSession?.WebView;

    public string OmniboxText
    {
        get => _omniboxText;
        set
        {
            if (!Set(ref _omniboxText, value))
                return;
            if (SelectedGroup is not null)
                SelectedGroup.StartAddress = _omniboxText ?? "";
        }
    }

    public string GroupProxy
    {
        get => SelectedGroup?.Proxy ?? "";
        set
        {
            if (SelectedGroup is null)
                return;
            var v = (value ?? "").Trim();
            if (string.Equals(SelectedGroup.Proxy, v, StringComparison.Ordinal))
                return;
            SelectedGroup.Proxy = v;
            Raise(nameof(GroupProxy));
            // сохранение и WebView выполняются в OnGroupPropertyChanged для Proxy
        }
    }

    public string GroupUserAgent
    {
        get => SelectedGroup?.UserAgent ?? "";
        set
        {
            if (SelectedGroup is null)
                return;
            var v = (value ?? "").Trim();
            if (string.Equals(SelectedGroup.UserAgent, v, StringComparison.Ordinal))
                return;
            SelectedGroup.UserAgent = v;
            Raise(nameof(GroupUserAgent));
        }
    }

    public string? SelectedProxyItem
    {
        get => _selectedProxyItem;
        set
        {
            if (Set(ref _selectedProxyItem, value))
            {
                RemoveProxyCommand.RaiseCanExecuteChanged();
                ApplyPoolProxyToGroupCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string? SelectedUserAgentItem
    {
        get => _selectedUserAgentItem;
        set
        {
            if (Set(ref _selectedUserAgentItem, value))
            {
                RemoveUserAgentCommand.RaiseCanExecuteChanged();
                ApplyPoolUserAgentToGroupCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public RelayCommand AddGroupCommand { get; }
    public RelayCommand RemoveGroupCommand { get; }
    public RelayCommand GoBackCommand { get; }
    public RelayCommand GoForwardCommand { get; }
    public RelayCommand ReloadCommand { get; }
    public RelayCommand NavigateSelectedCommand { get; }
    public RelayCommand AddAccountCommand { get; }
    public RelayCommand RemoveAccountCommand { get; }
    public RelayCommand BrowseGroupProxyFileCommand { get; }
    public RelayCommand BrowseGroupUserAgentFileCommand { get; }
    public RelayCommand LoadGroupProxyFromFileCommand { get; }
    public RelayCommand LoadGroupUserAgentFromFileCommand { get; }
    public RelayCommand ApplyPoolProxyToGroupCommand { get; }
    public RelayCommand ApplyPoolUserAgentToGroupCommand { get; }
    public RelayCommand ImportProxyCommand { get; }
    public RelayCommand RemoveProxyCommand { get; }
    public RelayCommand ImportUserAgentCommand { get; }
    public RelayCommand RemoveUserAgentCommand { get; }

    private void AddGroup()
    {
        var g = new BrowserGroupViewModel { Name = $"Группа {_nextGroupNumber++}" };
        var first = new AccountViewModel { Name = "Аккаунт 1" };
        first.PropertyChanged += OnAccountPropertyChanged;
        g.Accounts.Add(first);
        g.SelectedAccount = first;
        g.PropertyChanged += OnGroupPropertyChanged;
        Groups.Add(g);
        SelectedGroup = g;
        PersistConfig();
    }

    private void RemoveGroup()
    {
        if (SelectedGroup is null || Groups.Count <= 1)
            return;

        var removed = SelectedGroup;
        removed.PropertyChanged -= OnGroupPropertyChanged;

        foreach (var account in removed.Accounts)
        {
            account.PropertyChanged -= OnAccountPropertyChanged;
            account.InvalidateEnvironment();
        }

        foreach (var key in _sessions.Keys.Where(k => k.StartsWith(removed.Id + "|", StringComparison.Ordinal)).ToList())
            RemoveSession(key);

        Groups.Remove(removed);
        SelectedGroup = Groups.FirstOrDefault();
        PersistConfig();
    }

    private void NavigateSelected()
    {
        var session = ActiveSession;
        if (session?.WebView is null)
            return;

        var raw = (OmniboxText ?? "").Trim();
        session.Address = raw;

        Uri uri;
        try
        {
            uri = BuildUriFromInput(raw);
        }
        catch
        {
            MessageBox.Show("Некорректный адрес.", "Навигация", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _ = NavigateSelectedAsync(session, uri);
    }

    private async Task NavigateSelectedAsync(BrowserTabViewModel session, Uri uri)
    {
        var wv = session.WebView;
        if (wv is null)
            return;

        try
        {
            await WebViewInit.EnsureAndNavigateAsync(session, wv, uri);
            PersistConfig();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Страница не открылась: " + ex.Message.Trim() +
                "\n\nПроверьте прокси (логин/пароль/тип) и адрес, затем снова «Перейти».",
                "Навигация",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void GoBack()
    {
        var core = ActiveSession?.WebView?.CoreWebView2;
        if (core?.CanGoBack == true)
            core.GoBack();
    }

    private void GoForward()
    {
        var core = ActiveSession?.WebView?.CoreWebView2;
        if (core?.CanGoForward == true)
            core.GoForward();
    }

    private void ReloadPage()
    {
        var core = ActiveSession?.WebView?.CoreWebView2;
        if (core is null)
        {
            MessageBox.Show(
                "Браузер ещё инициализируется — подождите пару секунд и повторите.",
                "Обновить",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        core.Reload();
    }

    /// <summary>
    /// После загрузки прокси из файла нужно всегда пересоздать WebView:
    /// если строки прокси не изменились, Set не кидает PropertyChanged и окружение остаётся старым.
    /// </summary>
    private void ForceRefreshSessionsForProxyGroup(BrowserGroupViewModel group)
    {
        foreach (var account in group.Accounts)
            account.InvalidateEnvironment();
        foreach (var session in _sessions.Values.Where(s => ReferenceEquals(s.Group, group)))
            SafeRecreateWebView(session);
    }

    private static Uri BuildUriFromInput(string? rawInput)
    {
        var s = (rawInput ?? "").Trim();
        if (string.IsNullOrWhiteSpace(s) || string.Equals(s, "about:blank", StringComparison.OrdinalIgnoreCase))
            return WebViewInit.BlankShellUri();

        if (Uri.TryCreate(s, UriKind.Absolute, out var abs))
            return abs;

        if (LooksLikeUrl(s) && Uri.TryCreate("https://" + s, UriKind.Absolute, out var https))
            return https;

        var q = Uri.EscapeDataString(s);
        return new Uri($"https://www.google.com/search?q={q}");
    }

    private static bool LooksLikeUrl(string s)
    {
        if (s.Contains(' '))
            return false;
        if (s.StartsWith("localhost", StringComparison.OrdinalIgnoreCase))
            return true;
        return s.Contains('.') || s.Contains('/');
    }

    private void OnGroupPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not BrowserGroupViewModel group)
            return;

        if (e.PropertyName == nameof(BrowserGroupViewModel.Proxy))
        {
            if (_suppressProxyWebViewRefresh > 0)
                return;

            foreach (var account in group.Accounts)
                account.InvalidateEnvironment();
            foreach (var session in _sessions.Values.Where(s => ReferenceEquals(s.Group, group)))
                SafeRecreateWebView(session);
            if (ReferenceEquals(group, SelectedGroup))
                Raise(nameof(GroupProxy));
            PersistConfig();
            return;
        }

        if (e.PropertyName == nameof(BrowserGroupViewModel.UserAgent))
        {
            foreach (var session in _sessions.Values.Where(s => ReferenceEquals(s.Group, group)))
            {
                if (session.WebView?.CoreWebView2 is not null)
                    WebViewInit.ApplySettings(session, session.WebView);
            }
            if (ReferenceEquals(group, SelectedGroup))
                Raise(nameof(GroupUserAgent));
            PersistConfig();
            return;
        }

        if (e.PropertyName == nameof(BrowserGroupViewModel.SelectedAccount) && ReferenceEquals(group, SelectedGroup))
        {
            Raise(nameof(SelectedAccount));
            RemoveAccountCommand.RaiseCanExecuteChanged();
            ActivateSelectedAccountSession();
            PersistConfig();
            return;
        }

        if (e.PropertyName == nameof(BrowserGroupViewModel.Name))
            PersistConfig();
    }

    private void OnAccountPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not AccountViewModel account)
            return;

        if (e.PropertyName is nameof(AccountViewModel.Proxy) or nameof(AccountViewModel.Name))
        {
            if (_suppressProxyWebViewRefresh > 0 && e.PropertyName == nameof(AccountViewModel.Proxy))
                return;

            account.InvalidateEnvironment();
            foreach (var session in _sessions.Values.Where(s => ReferenceEquals(s.Account, account)))
                SafeRecreateWebView(session);
            PersistConfig();
            return;
        }

        if (e.PropertyName == nameof(AccountViewModel.UserAgent))
        {
            foreach (var session in _sessions.Values.Where(s => ReferenceEquals(s.Account, account)))
            {
                if (session.WebView?.CoreWebView2 is not null)
                    WebViewInit.ApplySettings(session, session.WebView);
            }
            PersistConfig();
            return;
        }

        if (e.PropertyName is nameof(AccountViewModel.Login) or nameof(AccountViewModel.Password) or nameof(AccountViewModel.Notes) or nameof(AccountViewModel.LastAddress))
            PersistConfig();
    }

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not BrowserTabViewModel session)
            return;
        if (e.PropertyName != nameof(BrowserTabViewModel.Address))
            return;

        // Keep last URL per account (for session restore), but DO NOT overwrite omnibox.
        session.Account.LastAddress = session.Address;
    }

    private void AddAccount()
    {
        if (SelectedGroup is null)
            return;
        var idx = SelectedGroup.Accounts.Count + 1;
        var account = new AccountViewModel { Name = $"Аккаунт {idx}" };
        account.PropertyChanged += OnAccountPropertyChanged;
        SelectedGroup.Accounts.Add(account);
        SelectedGroup.SelectedAccount = account;
        RemoveAccountCommand.RaiseCanExecuteChanged();
        RebalanceGroupProxyRoundRobin(SelectedGroup);
        RebalanceGroupUserAgentRoundRobin(SelectedGroup);
        PersistConfig();
    }

    private void RemoveAccount()
    {
        if (SelectedGroup?.SelectedAccount is null || SelectedGroup.Accounts.Count <= 1)
            return;

        var removed = SelectedGroup.SelectedAccount;
        var idx = SelectedGroup.Accounts.IndexOf(removed);
        var sessionKey = BuildSessionKey(SelectedGroup, removed);
        RemoveSession(sessionKey);

        SelectedGroup.Accounts.Remove(removed);
        removed.PropertyChanged -= OnAccountPropertyChanged;
        removed.InvalidateEnvironment();
        SelectedGroup.SelectedAccount = SelectedGroup.Accounts[Math.Clamp(idx - 1, 0, SelectedGroup.Accounts.Count - 1)];
        PersistConfig();
    }

    public BrowserConfig ToConfig()
    {
        var cfg = new BrowserConfig
        {
            BrowserTitle = BrowserTitle,
            ProxyPool = ProxyPool.ToList(),
            UserAgentPool = UserAgentPool.ToList()
        };

        foreach (var group in Groups)
        {
            var gc = new GroupConfig
            {
                GroupId = group.Id,
                Name = group.Name,
                Proxy = group.Proxy,
                UserAgent = group.UserAgent,
                ProxyFilePath = group.ProxyFilePath,
                UserAgentFilePath = group.UserAgentFilePath,
                StartAddress = group.StartAddress
            };

            foreach (var account in group.Accounts)
            {
                gc.Accounts.Add(new AccountConfig
                {
                    AccountId = account.Id,
                    Name = account.Name,
                    Login = account.Login,
                    Password = account.Password,
                    Notes = account.Notes,
                    Proxy = account.Proxy,
                    UserAgent = account.UserAgent,
                    LastAddress = account.LastAddress
                });
            }

            cfg.Groups.Add(gc);
        }

        return cfg;
    }

    private void ImportProxies()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Импорт прокси",
            Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog() != true)
            return;

        var merged = new HashSet<string>(ProxyPool, StringComparer.Ordinal);
        var toAdd = new List<string>();
        foreach (var line in ReadTextItems(dlg.FileName))
        {
            var n = ProxyStringHelper.NormalizeProxy(line);
            if (string.IsNullOrWhiteSpace(n) || !merged.Add(n))
                continue;
            toAdd.Add(n);
        }

        if (toAdd.Count == 0)
            return;

        var poolView = CollectionViewSource.GetDefaultView(ProxyPool) as ListCollectionView;
        if (poolView is not null)
        {
            using (poolView.DeferRefresh())
            {
                foreach (var n in toAdd)
                    ProxyPool.Add(n);
            }
        }
        else
        {
            foreach (var n in toAdd)
                ProxyPool.Add(n);
        }

        PersistConfig();
    }

    private void RemoveSelectedProxy()
    {
        if (string.IsNullOrWhiteSpace(SelectedProxyItem))
            return;
        var removed = SelectedProxyItem;
        ProxyPool.Remove(removed);
        SelectedProxyItem = null;

        foreach (var group in Groups)
        {
            if (string.Equals(group.Proxy, removed, StringComparison.Ordinal))
                group.Proxy = "";
            foreach (var account in group.Accounts.Where(a => string.Equals(a.Proxy, removed, StringComparison.Ordinal)))
                account.Proxy = "";
        }
        PersistConfig();
    }

    private void ImportUserAgents()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Импорт User-Agent",
            Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog() != true)
            return;

        var lines = ReadTextItems(dlg.FileName);
        foreach (var line in lines)
        {
            if (!UserAgentPool.Contains(line))
                UserAgentPool.Add(line);
        }
        PersistConfig();
    }

    private void RemoveSelectedUserAgent()
    {
        if (string.IsNullOrWhiteSpace(SelectedUserAgentItem))
            return;
        var removed = SelectedUserAgentItem;
        UserAgentPool.Remove(removed);
        SelectedUserAgentItem = null;

        foreach (var group in Groups)
        {
            if (string.Equals(group.UserAgent, removed, StringComparison.Ordinal))
                group.UserAgent = "";
            foreach (var account in group.Accounts.Where(a => string.Equals(a.UserAgent, removed, StringComparison.Ordinal)))
                account.UserAgent = "";
        }
        PersistConfig();
    }

    private static IEnumerable<string> ReadTextItems(string path)
    {
        return File.ReadAllLines(path)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Distinct(StringComparer.Ordinal);
    }

    /// <summary>Несколько значений из многострочного поля (как строки файла).</summary>
    private static List<string> ParseMultilineManualField(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return new List<string>();
        return text
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private void AssignProxiesRoundRobin(BrowserGroupViewModel group, IReadOnlyList<string> proxies, bool deferWebViewRefresh = false)
    {
        if (proxies.Count == 0)
            return;

        try
        {
            if (deferWebViewRefresh)
                _suppressProxyWebViewRefresh++;

            group.Proxy = proxies[0];
            for (var i = 0; i < group.Accounts.Count; i++)
                group.Accounts[i].Proxy = proxies[i % proxies.Count];
        }
        finally
        {
            if (deferWebViewRefresh)
                _suppressProxyWebViewRefresh--;
        }
    }

    private void AddDistinctLinesToProxyPool(IEnumerable<string> normalizedLines)
    {
        var poolView = CollectionViewSource.GetDefaultView(ProxyPool) as ListCollectionView;
        void addCore()
        {
            foreach (var line in normalizedLines)
            {
                if (!ProxyPool.Contains(line))
                    ProxyPool.Add(line);
            }
        }

        if (poolView is not null)
        {
            using (poolView.DeferRefresh())
                addCore();
        }
        else
            addCore();
    }

    private void AssignUserAgentsRoundRobin(BrowserGroupViewModel group, IReadOnlyList<string> uas)
    {
        if (uas.Count == 0)
            return;
        group.UserAgent = uas[0];
        for (var i = 0; i < group.Accounts.Count; i++)
            group.Accounts[i].UserAgent = uas[i % uas.Count];
    }

    private static int GuessNextGroupNumber(IEnumerable<BrowserGroupViewModel> groups)
    {
        var max = 1;
        foreach (var group in groups)
        {
            var name = group.Name?.Trim() ?? "";
            if (!name.StartsWith("Группа ", StringComparison.OrdinalIgnoreCase))
                continue;
            var tail = name["Группа ".Length..].Trim();
            if (int.TryParse(tail, out var n))
                max = Math.Max(max, n);
        }
        return max + 1;
    }

    private void PersistConfig()
    {
        try
        {
            ConfigStore.Save(ToConfig());
        }
        catch
        {
            // ignore autosave write errors
        }
    }

    private void ActivateSelectedAccountSession()
    {
        if (SelectedGroup?.SelectedAccount is null)
        {
            ActiveSession = null;
            return;
        }

        var key = BuildSessionKey(SelectedGroup, SelectedGroup.SelectedAccount);
        if (_sessions.TryGetValue(key, out var existing))
        {
            ActiveSession = existing;
            return;
        }

        var session = new BrowserTabViewModel(SelectedGroup, SelectedGroup.SelectedAccount)
        {
            Address = string.IsNullOrWhiteSpace(SelectedGroup.SelectedAccount.LastAddress)
                ? (string.IsNullOrWhiteSpace(SelectedGroup.StartAddress) ? "" : SelectedGroup.StartAddress.Trim())
                : SelectedGroup.SelectedAccount.LastAddress
        };
        session.PropertyChanged += OnSessionPropertyChanged;
        _sessions[key] = session;
        ActiveSession = session;
    }

    private void BrowseGroupProxyFile()
    {
        if (SelectedGroup is null)
            return;
        var dlg = new OpenFileDialog
        {
            Title = "Proxy из файла",
            Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog() != true)
            return;
        SelectedGroup.ProxyFilePath = dlg.FileName;
        LoadGroupProxyFromFile();
    }

    private void BrowseGroupUserAgentFile()
    {
        if (SelectedGroup is null)
            return;
        var dlg = new OpenFileDialog
        {
            Title = "User-Agent из файла",
            Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog() != true)
            return;
        SelectedGroup.UserAgentFilePath = dlg.FileName;
        LoadGroupUserAgentFromFile(promptWhenManualEmpty: true);
    }

    private void ApplyPoolProxyToGroup()
    {
        var p = SelectedProxyItem?.Trim();
        if (SelectedGroup is null || string.IsNullOrWhiteSpace(p))
            return;
        GroupProxy = p;
    }

    private void ApplyPoolUserAgentToGroup()
    {
        var ua = SelectedUserAgentItem?.Trim();
        if (SelectedGroup is null || string.IsNullOrWhiteSpace(ua))
            return;
        GroupUserAgent = ua;
    }

    private void LoadGroupProxyFromFile()
    {
        if (SelectedGroup is null)
            return;
        var group = SelectedGroup;
        var path = (group.ProxyFilePath ?? "").Trim();

        List<string> proxiesNorm;
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            proxiesNorm = ReadTextItems(path)
                .Select(ProxyStringHelper.NormalizeProxy)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            AddDistinctLinesToProxyPool(proxiesNorm);
        }
        else
        {
            proxiesNorm = ParseMultilineManualField(group.Proxy)
                .Select(ProxyStringHelper.NormalizeProxy)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (proxiesNorm.Count == 0)
            {
                MessageBox.Show(
                    "Нет строк прокси: введите в поле «Прокси группы» (можно несколько строк) или выберите .txt («Обзор…»).",
                    "Прокси",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            AddDistinctLinesToProxyPool(proxiesNorm);
        }

        if (proxiesNorm.Count == 0)
            return;

        AssignProxiesRoundRobin(group, proxiesNorm, deferWebViewRefresh: true);
        ForceRefreshSessionsForProxyGroup(group);
        if (ReferenceEquals(group, SelectedGroup))
            Raise(nameof(GroupProxy));

        PersistConfig();
    }

    private void LoadGroupUserAgentFromFile(bool promptWhenManualEmpty = true)
    {
        if (SelectedGroup is null)
            return;
        var group = SelectedGroup;
        var path = (group.UserAgentFilePath ?? "").Trim();

        List<string> uasList;
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            uasList = ReadTextItems(path)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            foreach (var line in uasList)
            {
                if (!UserAgentPool.Contains(line))
                    UserAgentPool.Add(line);
            }
        }
        else
        {
            uasList = ParseMultilineManualField(group.UserAgent)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (uasList.Count == 0)
            {
                if (promptWhenManualEmpty)
                {
                    MessageBox.Show(
                        "Нет User-Agent: введите в поле «User-Agent группы» (можно несколько строк) или выберите файл («Обзор…»).",
                        "User-Agent",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }

                return;
            }

            foreach (var line in uasList)
            {
                if (!UserAgentPool.Contains(line))
                    UserAgentPool.Add(line);
            }
        }

        if (uasList.Count == 0)
            return;

        AssignUserAgentsRoundRobin(group, uasList);
        if (ReferenceEquals(group, SelectedGroup))
            Raise(nameof(GroupUserAgent));

        PersistConfig();
    }

    private void RebalanceGroupProxyRoundRobin(BrowserGroupViewModel group)
    {
        var path = (group.ProxyFilePath ?? "").Trim();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        var proxies = ReadTextItems(path)
            .Select(ProxyStringHelper.NormalizeProxy)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();
        if (proxies.Count == 0)
            return;

        AssignProxiesRoundRobin(group, proxies);
    }

    private void RebalanceGroupUserAgentRoundRobin(BrowserGroupViewModel group)
    {
        var path = (group.UserAgentFilePath ?? "").Trim();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        var uas = ReadTextItems(path)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();
        if (uas.Count == 0)
            return;

        AssignUserAgentsRoundRobin(group, uas);
    }

    private static string BuildSessionKey(BrowserGroupViewModel group, AccountViewModel account)
        => $"{group.Id}|{account.Id}";

    /// <summary>
    /// WebView нельзя <see cref="WebView2.Dispose"/>ить, пока он отображается через <see cref="ActiveWebView"/>.
    /// Иначе WPF/WebView2 падают при добавлении/удалении сущностей, когда перераспределяется прокси и вызывается пересоздание.
    /// </summary>
    private void SafeRecreateWebView(BrowserTabViewModel session)
    {
        var wasActive = ReferenceEquals(ActiveSession, session);
        if (wasActive)
            ActiveSession = null;

        session.RecreateWebView();

        if (wasActive)
            ActiveSession = session;
    }

    private void RemoveSession(string key)
    {
        if (!_sessions.TryGetValue(key, out var session))
            return;

        session.PropertyChanged -= OnSessionPropertyChanged;

        if (ReferenceEquals(ActiveSession, session))
            ActiveSession = null;

        try { session.WebView?.Dispose(); } catch { }
        _sessions.Remove(key);
    }
}
