namespace MultiSessionBrowser;

public static class ProxyStringHelper
{
    /// <summary>
    /// Приводит строку прокси к виду, удобному для хранения и разбора (http(s), socks, ip:port:user:pass).
    /// </summary>
    public static string NormalizeProxy(string? raw)
    {
        var s = (raw ?? "").Trim();
        if (string.IsNullOrWhiteSpace(s))
            return "";

        if (s.StartsWith("socks5://", StringComparison.OrdinalIgnoreCase) ||
            s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            if (Uri.TryCreate(s, UriKind.Absolute, out var abs) && !string.IsNullOrEmpty(abs.UserInfo))
                return EncodeUserInfoInProxyUri(abs);
            return s;
        }

        if (s.Contains('@'))
        {
            var withScheme = "http://" + s;
            if (Uri.TryCreate(withScheme, UriKind.Absolute, out var bare) && !string.IsNullOrEmpty(bare.UserInfo))
                return EncodeUserInfoInProxyUri(bare);
            return s;
        }

        var parts = s.Split(':');
        if (parts.Length == 2)
            return s;

        if (parts.Length == 4)
        {
            var ip = parts[0];
            var port = parts[1];
            var user = parts[2];
            var pass = parts[3];
            var eu = Uri.EscapeDataString(user);
            var ep = Uri.EscapeDataString(pass);
            return $"http://{eu}:{ep}@{ip}:{port}";
        }

        return s;
    }

    private static string EncodeUserInfoInProxyUri(Uri u)
    {
        var ui = u.UserInfo;
        var idx = ui.IndexOf(':');
        string user;
        string password;
        if (idx < 0)
        {
            user = Uri.UnescapeDataString(ui);
            password = "";
        }
        else
        {
            user = Uri.UnescapeDataString(ui[..idx]);
            password = Uri.UnescapeDataString(ui[(idx + 1)..]);
        }

        var host = u.IdnHost;
        var portPart = u.IsDefaultPort ? "" : ":" + u.Port;
        var auth = $"{Uri.EscapeDataString(user)}:{Uri.EscapeDataString(password)}";

        if (u.Scheme.Equals("socks5", StringComparison.OrdinalIgnoreCase))
            return $"socks5://{auth}@{host}{portPart}";

        return $"{u.Scheme}://{auth}@{host}{portPart}";
    }
}
