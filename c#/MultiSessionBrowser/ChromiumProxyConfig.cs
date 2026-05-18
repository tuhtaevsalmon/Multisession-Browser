namespace MultiSessionBrowser;

/// <summary>
/// Chromium/WebView2 плохо переваривает учётку в строке --proxy-server (ERR_NO_SUPPORTED_PROXIES).
/// Разбираем http(s)-прокси: в флаг только host:port, логин/пароль — через BasicAuthenticationRequested.
/// SOCKS оставляем целиком (часто требует другой синтаксис).
/// </summary>
public sealed class ChromiumProxyConfig
{
    public string? ProxyServerFlag { get; init; }
    public string? BasicAuthUser { get; init; }
    public string? BasicAuthPassword { get; init; }

    public bool HasSeparateBasicAuth =>
        !string.IsNullOrEmpty(ProxyServerFlag)
        && !string.IsNullOrEmpty(BasicAuthUser);

    public static ChromiumProxyConfig? FromNormalized(string? normalizedProxy)
    {
        var s = (normalizedProxy ?? "").Trim();
        if (string.IsNullOrWhiteSpace(s))
            return null;

        if (s.StartsWith("socks5://", StringComparison.OrdinalIgnoreCase)
            || s.StartsWith("socks4://", StringComparison.OrdinalIgnoreCase))
        {
            return new ChromiumProxyConfig { ProxyServerFlag = s };
        }

        // host:port без схемы
        if (!s.Contains("://", StringComparison.Ordinal))
        {
            var parts = s.Split(':');
            if (parts.Length == 2
                && parts[0].Length > 0
                && ushort.TryParse(parts[1], out _))
            {
                return new ChromiumProxyConfig { ProxyServerFlag = $"http://{parts[0]}:{parts[1]}" };
            }

            return new ChromiumProxyConfig { ProxyServerFlag = s };
        }

        if (!Uri.TryCreate(s, UriKind.Absolute, out var u))
            return new ChromiumProxyConfig { ProxyServerFlag = s };

        var scheme = u.Scheme.ToLowerInvariant();
        if (scheme is not ("http" or "https"))
            return new ChromiumProxyConfig { ProxyServerFlag = s };

        var host = string.IsNullOrEmpty(u.IdnHost) ? u.Host : u.IdnHost;
        if (string.IsNullOrEmpty(host))
            return new ChromiumProxyConfig { ProxyServerFlag = s };

        var port = u.Port;
        if (port < 0)
            port = scheme == "https" ? 443 : 80;

        var defaultPort = scheme == "https" ? 443 : 80;
        var portSegment = port == defaultPort ? "" : ":" + port;
        var serverOnly = $"{scheme}://{host}{portSegment}";

        string? basicUser = null;
        string? basicPassword = null;
        var ui = u.UserInfo;
        if (!string.IsNullOrEmpty(ui))
        {
            var idx = ui.IndexOf(':');
            if (idx < 0)
            {
                basicUser = Uri.UnescapeDataString(ui);
                basicPassword = "";
            }
            else
            {
                basicUser = Uri.UnescapeDataString(ui[..idx]);
                basicPassword = Uri.UnescapeDataString(ui[(idx + 1)..]);
            }
        }

        return new ChromiumProxyConfig
        {
            ProxyServerFlag = serverOnly,
            BasicAuthUser = basicUser,
            BasicAuthPassword = basicPassword
        };
    }
}
