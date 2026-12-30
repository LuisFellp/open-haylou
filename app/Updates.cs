using System.Text.Json;

namespace S40;

public static class Updates
{
    public const string Page = "https://github.com/LuisFellp/haylou-s40-windows/releases/latest";
    const string Api = "https://api.github.com/repos/LuisFellp/haylou-s40-windows/releases/latest";

    // Devolve a versão nova, ou nulo se não há. No máximo uma consulta por dia.
    public static async Task<string?> CheckAsync()
    {
        var s = App.Settings;
        if (!s.CheckUpdates || DateTime.UtcNow - s.LastUpdateCheck < TimeSpan.FromDays(1)) return null;
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("S40-app");
            using var json = JsonDocument.Parse(await http.GetStringAsync(Api));
            s.LastUpdateCheck = DateTime.UtcNow;
            s.Save();
            var tag = json.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v');
            return Version.TryParse(tag, out var latest) && latest > Current ? tag : null;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
        {
            Log.Write("versão nova: " + e.Message);
            return null;
        }
    }

    static Version Current => typeof(Updates).Assembly.GetName().Version is { } v ? new(v.Major, v.Minor, v.Build) : new(0, 0, 0);
}
