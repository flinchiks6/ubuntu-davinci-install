using System.Text.Json;
using UbuntuDavinciInstaller.Infrastructure;

namespace UbuntuDavinciInstaller.Services;

public static class UpdateService
{
    public static async Task<string> CheckAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(AppInfo.Repository)) return Loc.Instance["upd_unconfigured"];
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("UbuntuDavinciInstaller");
            var json = await http.GetStringAsync($"https://api.github.com/repos/{AppInfo.Repository}/releases/latest", ct);
            using var doc = JsonDocument.Parse(json);
            var tag = doc.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v', 'V') ?? "";
            if (Version.TryParse(tag, out var remote) && Version.TryParse(AppInfo.Version, out var local) && remote > local)
                return Loc.Instance.Format("upd_new", tag);
            return Loc.Instance["upd_latest"];
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return Loc.Instance["upd_failed"];
        }
    }
}
