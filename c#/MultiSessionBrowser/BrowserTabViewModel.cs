using Microsoft.Web.WebView2.Wpf;

namespace MultiSessionBrowser;

public sealed class BrowserTabViewModel : ViewModelBase
{
    private string _title = "Новая вкладка";
    private string _address = "";
    private WebView2? _webView;
    private string? _pinnedTitle;
    private bool _coreHandlersAttached;

    public BrowserTabViewModel(BrowserGroupViewModel group, AccountViewModel account)
    {
        Group = group;
        Account = account;
        Id = Guid.NewGuid().ToString("N");
        CreateWebView();
    }

    public string Id { get; }
    public BrowserGroupViewModel Group { get; }
    public AccountViewModel Account { get; }

    public string Title
    {
        get => _title;
        set => Set(ref _title, value);
    }

    public string? PinnedTitle
    {
        get => _pinnedTitle;
        set => Set(ref _pinnedTitle, value);
    }

    public string Address
    {
        get => _address;
        set => Set(ref _address, value);
    }

    public WebView2? WebView
    {
        get => _webView;
        private set => Set(ref _webView, value);
    }

    /// <summary>События CoreWebView2 подписываются один раз (и с Loaded, и с «Перейти»).</summary>
    internal bool CoreHandlersAttached
    {
        get => _coreHandlersAttached;
        set => Set(ref _coreHandlersAttached, value);
    }

    /// <summary>
    /// Если сессия ещё ни разу реально не открывала страницу (или остался about:blank),
    /// подтягиваем адрес из omnibox/группы или последней сохранённой навигации — иначе после «Загрузить»
    /// WebView заново показывает пустую страницу, что в WebView2 выглядит как сплошной чёрный экран.
    /// </summary>
    internal void SyncAddressWhenStillBlankSurface()
    {
        var curr = (Address ?? "").Trim();
        var isUnset = string.IsNullOrWhiteSpace(curr) ||
                      curr.Equals("about:blank", StringComparison.OrdinalIgnoreCase);

        if (!isUnset)
            return;

        var last = (Account.LastAddress ?? "").Trim();
        if (!string.IsNullOrWhiteSpace(last))
        {
            Address = last;
            return;
        }

        var start = (Group.StartAddress ?? "").Trim();
        if (!string.IsNullOrWhiteSpace(start))
            Address = start;
    }

    public void RecreateWebView()
    {
        CoreHandlersAttached = false;
        SyncAddressWhenStillBlankSurface();
        var keepAddress = Address;
        try { WebView?.Dispose(); } catch { }
        WebView = null;
        Address = keepAddress;
        CreateWebView();
    }

    private void CreateWebView()
    {
        var wv = new WebView2
        {
            HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
            VerticalAlignment = System.Windows.VerticalAlignment.Stretch,
            DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, 242, 245, 250)
        };
        wv.Loaded += async (_, __) => await WebViewInit.InitializeAsync(this, wv);
        WebView = wv;
    }
}
