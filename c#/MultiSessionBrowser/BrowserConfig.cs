namespace MultiSessionBrowser;

public sealed class BrowserConfig
{
    public string? BrowserTitle { get; set; }
    public List<string> ProxyPool { get; set; } = new();
    public List<string> UserAgentPool { get; set; } = new();
    public List<GroupConfig> Groups { get; set; } = new();
}

public sealed class GroupConfig
{
    public string? GroupId { get; set; }
    public string? Name { get; set; }
    public string? Proxy { get; set; }
    public string? UserAgent { get; set; }
    public string? ProxyFilePath { get; set; }
    public string? UserAgentFilePath { get; set; }
    public string? StartAddress { get; set; }
    public List<AccountConfig> Accounts { get; set; } = new();
}

public sealed class AccountConfig
{
    public string? AccountId { get; set; }
    public string? Name { get; set; }
    public string? Login { get; set; }
    public string? Password { get; set; }
    public string? Notes { get; set; }
    public string? Proxy { get; set; }
    public string? UserAgent { get; set; }
    public string? LastAddress { get; set; }
}
