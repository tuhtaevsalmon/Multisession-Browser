using Microsoft.Web.WebView2.Core;
using System.IO;

namespace MultiSessionBrowser;

public static class WebViewEnvironmentFactory
{
    /// <summary>
    /// Chromium/WebView2 expects <c>--proxy-server=&lt;proxy-uri&gt;</c> without wrapping the URI in extra quotes.
    /// Nested double-quotes (as we had before) often make the parser fail with ERR_NO_SUPPORTED_PROXIES.
    /// Spaces in the value are rare; if present, the whole flag is quoted once.
    /// </summary>
    public static async Task<CoreWebView2Environment> CreateEnvironmentAsync(ChromiumProxyConfig? proxy, string userDataFolder)
    {
        Directory.CreateDirectory(userDataFolder);

        var envOptions = new CoreWebView2EnvironmentOptions();
        if (!string.IsNullOrWhiteSpace(proxy?.ProxyServerFlag))
        {
            var flag = BuildProxyServerFlag(proxy!.ProxyServerFlag.Trim());
            if (!string.IsNullOrEmpty(flag))
                envOptions.AdditionalBrowserArguments = flag;
        }

        var browserExecutableFolder = ResolveLocalWebView2RuntimeFolder();
        return await CoreWebView2Environment.CreateAsync(browserExecutableFolder, userDataFolder, envOptions);
    }

    public static string BuildUserDataFolder(string? groupId, string? accountId)
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var root = Path.Combine(appData, "MultiSessionBrowser", "Profiles");
        var safeGroup = SanitizePathPart(groupId, "Group");
        var safeAccount = SanitizePathPart(accountId, "Account");
        return Path.Combine(root, safeGroup, safeAccount);
    }

    private static string? ResolveLocalWebView2RuntimeFolder()
    {
        var runtimeRoot = Path.Combine(AppContext.BaseDirectory, "WebView2Runtime");
        if (!Directory.Exists(runtimeRoot))
            return null;

        if (File.Exists(Path.Combine(runtimeRoot, "msedgewebview2.exe")))
            return runtimeRoot;

        foreach (var dir in Directory.EnumerateDirectories(runtimeRoot))
        {
            if (File.Exists(Path.Combine(dir, "msedgewebview2.exe")))
                return dir;
        }

        return null;
    }

    private static string BuildProxyServerFlag(string proxy)
    {
        if (string.IsNullOrWhiteSpace(proxy))
            return "";

        // Standard proxy URIs do not contain spaces; avoid quotes so Chromium sees a clean scheme/host.
        if (proxy.Contains(' ', StringComparison.Ordinal))
        {
            var escaped = proxy.Replace("\"", "\\\"", StringComparison.Ordinal);
            return $"--proxy-server=\"{escaped}\"";
        }

        return $"--proxy-server={proxy}";
    }

    private static string SanitizePathPart(string? value, string fallback)
    {
        var source = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        var chars = source
            .Where(ch => !Path.GetInvalidFileNameChars().Contains(ch))
            .ToArray();

        var safe = new string(chars).Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(safe) ? fallback : safe;
    }
}
