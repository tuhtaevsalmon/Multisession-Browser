using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.Globalization;
using System.Windows;

namespace MultiSessionBrowser;

public static class WebViewInit
{
    public static Uri BlankShellUri() => IdlePlaceholderPage();

    private static Uri IdlePlaceholderPage()
    {
        var html = "<!DOCTYPE html><html><body style=\"margin:0;background:#eef1f6\"></body></html>";
        return new Uri("data:text/html;charset=utf-8," + Uri.EscapeDataString(html));
    }

    /// <summary>
    /// Создаёт CoreWebView2 при необходимости и переходит по URI (вызов с UI-потока WPF, как и команды «Перейти»).
    /// </summary>
    public static async Task EnsureAndNavigateAsync(BrowserTabViewModel tabVm, WebView2 wv, Uri uri)
    {
        var env = await tabVm.Account.GetEnvironmentAsync(tabVm.Group);
        await wv.EnsureCoreWebView2Async(env);

        var core = wv.CoreWebView2;
        if (core is null)
            throw new InvalidOperationException("CoreWebView2 не создан после инициализации.");

        AttachCoreHandlersOnce(tabVm, wv, core);
        ApplySettings(tabVm, wv);
        wv.Source = uri;
    }

    /// <summary>
    /// Первый запуск после Loaded: та же цепочка, что и «Перейти», чтобы не было «немой» ошибки без Core.
    /// </summary>
    public static async Task InitializeAsync(BrowserTabViewModel tabVm, WebView2 wv)
    {
        if (wv.CoreWebView2 is not null)
        {
            ApplySettings(tabVm, wv);
            return;
        }

        try
        {
            var address = string.IsNullOrWhiteSpace(tabVm.Address) ? "" : tabVm.Address.Trim();
            var uri = NormalizeToUri(address);
            await EnsureAndNavigateAsync(tabVm, wv, uri);
        }
        catch (Exception ex)
        {
            var msg = ex.Message.Trim();

            var disp = Application.Current?.Dispatcher;
            if (disp is not null)
                await disp.InvokeAsync(() =>
                    MessageBox.Show(
                        "Не удалось инициализировать WebView (часто из‑за прокси или прав доступа к папке профиля):\n\n" + msg,
                        "MultiSessionBrowser",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning));
            else
                MessageBox.Show(
                    "Не удалось инициализировать WebView (часто из‑за прокси или прав доступа к папке профиля):\n\n" + msg,
                    "MultiSessionBrowser",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
        }
    }

    private static void AttachCoreHandlersOnce(BrowserTabViewModel tabVm, WebView2 wv, CoreWebView2 core)
    {
        if (tabVm.CoreHandlersAttached)
            return;

        tabVm.CoreHandlersAttached = true;

        core.DocumentTitleChanged += (_, __) =>
        {
            if (!string.IsNullOrWhiteSpace(tabVm.PinnedTitle))
            {
                tabVm.Title = tabVm.PinnedTitle!;
                return;
            }

            var t = core.DocumentTitle;
            tabVm.Title = string.IsNullOrWhiteSpace(t) ? "Вкладка" : t;
        };

        core.NavigationCompleted += (_, __) =>
        {
            if (!string.IsNullOrWhiteSpace(wv.Source?.ToString()))
            {
                var current = wv.Source!.ToString()!;
                tabVm.Address = current;
                tabVm.Account.LastAddress = current;
            }
        };

        core.NavigationCompleted += async (_, args) =>
        {
            if (!args.IsSuccess)
                return;
            await AttachAutofillOnFocusAsync(tabVm, core);
        };

        core.BasicAuthenticationRequested += (_, e) =>
        {
            var pu = tabVm.Account.ProxyBasicAuthUser;
            if (string.IsNullOrWhiteSpace(pu))
                return;

            try
            {
                e.Response.UserName = pu;
                e.Response.Password = tabVm.Account.ProxyBasicAuthPassword ?? "";
            }
            catch
            {
                // ignore
            }
        };

        core.ProcessFailed += (_, e) =>
        {
            var reason = e.ProcessFailedKind.ToString();
            Application.Current?.Dispatcher.BeginInvoke(() =>
                MessageBox.Show(
                    $"Процесс WebView2 остановился ({reason}). Частая причина — неверный прокси или блокировка. Проверьте строку прокси и нажмите «Перейти».",
                    "MultiSessionBrowser",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning));
        };
    }

    private static Uri NormalizeToUri(string input)
    {
        var s = (input ?? "").Trim();

        if (string.IsNullOrWhiteSpace(s) || string.Equals(s, "about:blank", StringComparison.OrdinalIgnoreCase))
            return IdlePlaceholderPage();

        if (Uri.TryCreate(s, UriKind.Absolute, out var abs))
            return abs;

        // If user typed "google.com" / "example.com/path", add https.
        if (Uri.TryCreate("https://" + s, UriKind.Absolute, out var https))
            return https;

        return IdlePlaceholderPage();
    }

    public static void ApplySettings(BrowserTabViewModel tabVm, WebView2 wv)
    {
        var ua = string.IsNullOrWhiteSpace(tabVm.Account.UserAgent) ? tabVm.Group.UserAgent : tabVm.Account.UserAgent;
        if (wv.CoreWebView2 is null)
            return;

        if (!string.IsNullOrWhiteSpace(ua))
        {
            try { wv.CoreWebView2.Settings.UserAgent = ua.Trim(); }
            catch { }
        }
    }

    private static async Task AttachAutofillOnFocusAsync(BrowserTabViewModel tabVm, CoreWebView2 core)
    {
        var login = tabVm.Account.Login?.Trim() ?? "";
        var password = tabVm.Account.Password ?? "";
        if (string.IsNullOrWhiteSpace(login) && string.IsNullOrWhiteSpace(password))
            return;

        var escapedLogin = EscapeJsString(login);
        var escapedPassword = EscapeJsString(password);

        var script = string.Format(
            CultureInfo.InvariantCulture,
            @"(() => {{
              if (window.__msbAutofillAttached) return true;
              window.__msbAutofillAttached = true;

              const login = '{0}';
              const pass = '{1}';
              let filled = false;
              const setVal = (el, val) => {{
                if (!el || !val) return;
                const proto = Object.getPrototypeOf(el);
                const desc = Object.getOwnPropertyDescriptor(proto, 'value');
                if (desc && typeof desc.set === 'function') desc.set.call(el, val);
                else el.value = val;
                el.dispatchEvent(new Event('input', {{ bubbles: true }}));
                el.dispatchEvent(new Event('change', {{ bubbles: true }}));
              }};

              const by = (sel) => document.querySelector(sel);
              const userField = by('input[type=""email""]')
                || by('input[name*=""user"" i]')
                || by('input[name*=""login"" i]')
                || by('input[name*=""email"" i]')
                || by('input[id*=""user"" i]')
                || by('input[id*=""login"" i]')
                || by('input[id*=""email"" i]')
                || by('input[type=""text""]');
              const passField = by('input[type=""password""]');

              const fillNow = () => {{
                if (filled) return;
                filled = true;
                setVal(userField, login);
                setVal(passField, pass);
              }};

              if (userField) {{
                userField.addEventListener('focus', fillNow, {{ once: true }});
                userField.addEventListener('click', fillNow, {{ once: true }});
              }}
              if (passField) {{
                passField.addEventListener('focus', fillNow, {{ once: true }});
                passField.addEventListener('click', fillNow, {{ once: true }});
              }}

              return true;
            }})();",
            escapedLogin,
            escapedPassword);

        try
        {
            await core.ExecuteScriptAsync(script);
        }
        catch
        {
            // ignore autofill errors on pages with restricted scripts
        }
    }

    private static string EscapeJsString(string value)
    {
        return value
            .Replace("\\", "\\\\")
            .Replace("'", "\\'")
            .Replace("\r", "\\r")
            .Replace("\n", "\\n");
    }
}
