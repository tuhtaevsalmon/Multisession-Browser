using System.IO;
using System.Text.Json;

namespace MultiSessionBrowser;

public static class ConfigStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true
    };

    public static string GetConfigPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var dir = Path.Combine(appData, "MultiSessionBrowser");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "config.json");
    }

    public static BrowserConfig LoadOrDefault()
    {
        var path = GetConfigPath();
        if (!File.Exists(path))
            return new BrowserConfig();

        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<BrowserConfig>(json, Options) ?? new BrowserConfig();
        }
        catch
        {
            return new BrowserConfig();
        }
    }

    public static void Save(BrowserConfig config)
    {
        var path = GetConfigPath();
        var json = JsonSerializer.Serialize(config, Options);
        File.WriteAllText(path, json);
    }
}
