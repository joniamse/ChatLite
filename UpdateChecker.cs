using System.Net;
using System.Text.Json;

namespace ChatLite;

/// <summary>
/// Busca versiones nuevas en los releases públicos del repositorio de GitHub.
/// Solo descarga si el usuario acepta, y únicamente archivos publicados en ese repositorio.
/// </summary>
static class UpdateChecker
{
    public const string Repo = "joniamse/ChatLite";
    public static readonly string ReleasesPage = $"https://github.com/{Repo}/releases/latest";

    public sealed record Release(Version Version, string PageUrl, string? DownloadUrl, string? FileName);

    static HttpClient NewClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("ChatLite-Updater");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return http;
    }

    public static Version Current { get; } =
        typeof(UpdateChecker).Assembly.GetName().Version is { } v ? new Version(v.Major, v.Minor, Math.Max(v.Build, 0)) : new Version(0, 0, 0);

    /// <summary>
    /// Devuelve el último release publicado, o null si todavía no hay ninguno.
    /// Lanza excepción si no se pudo consultar (sin internet, etc.).
    /// </summary>
    public static async Task<Release?> GetLatestAsync(CancellationToken ct = default)
    {
        using var http = NewClient();
        using var resp = await http.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest", ct);
        if (resp.StatusCode == HttpStatusCode.NotFound) return null; // todavía no hay releases
        resp.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var version)) return null;
        version = new Version(version.Major, version.Minor, Math.Max(version.Build, 0));

        // Preferimos el actualizador; si no está, el instalador completo.
        string prefix = $"https://github.com/{Repo}/releases/download/";
        string? url = null, name = null;
        foreach (string wanted in new[] { "ChatLite-Actualizar-", "ChatLite-Setup-" })
        {
            foreach (var asset in root.GetProperty("assets").EnumerateArray())
            {
                string n = asset.GetProperty("name").GetString() ?? "";
                string u = asset.GetProperty("browser_download_url").GetString() ?? "";
                if (n.StartsWith(wanted, StringComparison.OrdinalIgnoreCase) && n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    && u.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    url = u; name = n; break;
                }
            }
            if (url != null) break;
        }

        string page = root.TryGetProperty("html_url", out var h) ? h.GetString() ?? ReleasesPage : ReleasesPage;
        return new Release(version, page, url, name);
    }

    /// <summary>Descarga el archivo del release a una carpeta temporal y devuelve su ruta.</summary>
    public static async Task<string> DownloadAsync(Release release, CancellationToken ct = default)
    {
        if (release.DownloadUrl == null || release.FileName == null)
            throw new InvalidOperationException("El release no tiene instalador para descargar.");

        string dir = Path.Combine(Path.GetTempPath(), "ChatLite-update");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, Path.GetFileName(release.FileName));
        string tmp = path + ".part";

        using var http = NewClient();
        http.Timeout = TimeSpan.FromMinutes(10);
        using (var resp = await http.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = File.Create(tmp);
            await src.CopyToAsync(dst, ct);
        }
        File.Move(tmp, path, true);
        return path;
    }
}
