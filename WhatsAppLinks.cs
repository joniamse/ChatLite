using System.Web;
using Microsoft.Win32;

namespace ChatLite;

/// <summary>
/// Links que llegan desde otra apertura de ChatLite mientras la app ya está abierta: se dejan
/// en una carpeta y la instancia abierta los toma.
/// </summary>
static class LinkInbox
{
    static string Dir => Path.Combine(AppSettings.Root, "inbox");

    public static bool Put(string link)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            string tmp = Path.Combine(Dir, Guid.NewGuid().ToString("N") + ".tmp");
            File.WriteAllText(tmp, link);
            File.Move(tmp, Path.ChangeExtension(tmp, ".link"));
            return true;
        }
        catch { return false; }
    }

    /// <summary>Devuelve el link más reciente que llegó (y descarta los demás).</summary>
    public static string? TakeLatest()
    {
        try
        {
            if (!Directory.Exists(Dir)) return null;
            var files = new DirectoryInfo(Dir).GetFiles("*.link").OrderBy(f => f.CreationTimeUtc).ToList();
            string? latest = null;
            foreach (var f in files)
            {
                try { latest = File.ReadAllText(f.FullName); f.Delete(); } catch { }
            }
            return latest;
        }
        catch { return null; }
    }
}

/// <summary>
/// Links de WhatsApp (whatsapp://, wa.me, api.whatsapp.com, invitaciones a grupos):
/// los traduce a la dirección equivalente de WhatsApp Web y registra a ChatLite en Windows
/// como la app que los abre.
/// </summary>
static class WhatsAppLinks
{
    /// <summary>
    /// Si el link es de WhatsApp, devuelve la dirección de WhatsApp Web que abre ese chat
    /// (con el mensaje ya escrito, si trae uno). Si no lo es, devuelve null.
    /// </summary>
    public static string? ToWebUrl(string? link)
    {
        if (string.IsNullOrWhiteSpace(link)) return null;
        if (!Uri.TryCreate(link.Trim(), UriKind.Absolute, out var u)) return null;

        string scheme = u.Scheme.ToLowerInvariant();
        string host = u.Host.ToLowerInvariant();
        var query = HttpUtility.ParseQueryString(u.Query);
        string path = u.AbsolutePath.Trim('/');

        // whatsapp://send?phone=...&text=...   (lo que abre la página de api.whatsapp.com)
        if (scheme == "whatsapp")
        {
            if (host == "send") return Send(query["phone"], query["text"]);
            if (host == "chat" && query["code"] is { Length: > 0 } code) return Invite(code);
            return "https://web.whatsapp.com/";
        }

        if (scheme != "http" && scheme != "https") return null;

        // wa.me/5491112345678?text=...
        if (host is "wa.me" or "www.wa.me")
            return path.Length > 0 && !path.Contains('/') ? Send(path, query["text"]) : null;

        // api.whatsapp.com/send?phone=...  ·  whatsapp.com/send?phone=...
        if (host is "api.whatsapp.com" or "whatsapp.com" or "www.whatsapp.com")
            return path is "send" ? Send(query["phone"], query["text"]) : null;

        // chat.whatsapp.com/CODIGO   (invitación a un grupo)
        if (host == "chat.whatsapp.com" && path.Length > 0 && !path.Contains('/'))
            return Invite(path);

        return null;
    }

    /// <summary>Si la dirección de WhatsApp Web es "abrir chat con un número", devuelve el número y el mensaje.</summary>
    public static bool TryGetSend(string webUrl, out string phone, out string text)
    {
        phone = ""; text = "";
        if (!Uri.TryCreate(webUrl, UriKind.Absolute, out var u)) return false;
        if (!u.Host.Equals("web.whatsapp.com", StringComparison.OrdinalIgnoreCase) || u.AbsolutePath.Trim('/') != "send")
            return false;
        var q = HttpUtility.ParseQueryString(u.Query);
        phone = new string((q["phone"] ?? "").Where(char.IsAsciiDigit).ToArray());
        text = q["text"] ?? "";
        return phone.Length > 0;
    }

    static string? Send(string? phone, string? text)
    {
        string digits = new((phone ?? "").Where(char.IsAsciiDigit).ToArray());
        string url = "https://web.whatsapp.com/send?phone=" + digits;
        if (!string.IsNullOrEmpty(text)) url += "&text=" + Uri.EscapeDataString(text);
        return url;
    }

    static string Invite(string code) =>
        "https://web.whatsapp.com/accept?code=" + Uri.EscapeDataString(code);

    /// <summary>Un link de WhatsApp que, tocado dentro de ChatLite, conviene abrir en la propia app.</summary>
    public static bool IsDeepLink(string uri)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var u)) return false;
        if (u.Host.Equals("web.whatsapp.com", StringComparison.OrdinalIgnoreCase)) return false;
        return ToWebUrl(uri) != null;
    }

    // ---------- Registro en Windows (solo para el usuario actual, sin permisos de administrador) ----------

    const string ProgId = "ChatLite.whatsapp";
    const string CapabilitiesPath = @"Software\ChatLite\Capabilities";

    /// <summary>
    /// Registra a ChatLite como app que abre los links whatsapp://. Si ninguna otra app los abre,
    /// queda directamente como la elegida; si hay otra (por ejemplo WhatsApp Desktop), ChatLite
    /// aparece como opción en Configuración → Aplicaciones predeterminadas.
    /// </summary>
    public static void RegisterProtocol()
    {
        if (AppSettings.IsCustomRoot) return; // una instancia de prueba no toca la configuración real
        string? exe = Environment.ProcessPath;
        if (exe == null) return;
        string command = $"\"{exe}\" --open \"%1\"";

        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ProgId}"))
            {
                key.SetValue("", "Link de WhatsApp");
                key.SetValue("URL Protocol", "");
                using (var icon = key.CreateSubKey("DefaultIcon")) icon.SetValue("", $"\"{exe}\",0");
                using (var cmd = key.CreateSubKey(@"shell\open\command")) cmd.SetValue("", command);
            }
            using (var caps = Registry.CurrentUser.CreateSubKey(CapabilitiesPath))
            {
                caps.SetValue("ApplicationName", "ChatLite");
                caps.SetValue("ApplicationDescription", "Todas tus cuentas de WhatsApp en una sola ventana.");
                using var urls = caps.CreateSubKey("URLAssociations");
                urls.SetValue("whatsapp", ProgId);
            }
            using (var reg = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))
                reg.SetValue("ChatLite", CapabilitiesPath);

            // El protocolo en sí: solo si nadie más lo tiene, o si ya era nuestro (para actualizar la ruta).
            using var proto = Registry.CurrentUser.OpenSubKey(@"Software\Classes\whatsapp", writable: true);
            string? current = proto?.OpenSubKey(@"shell\open\command")?.GetValue("") as string;
            bool ours = current?.Contains("ChatLite.exe", StringComparison.OrdinalIgnoreCase) == true;
            if (proto == null || ours || string.IsNullOrEmpty(current))
            {
                using var p = Registry.CurrentUser.CreateSubKey(@"Software\Classes\whatsapp");
                p.SetValue("", "URL:WhatsApp");
                p.SetValue("URL Protocol", "");
                using (var icon = p.CreateSubKey("DefaultIcon")) icon.SetValue("", $"\"{exe}\",0");
                using (var cmd = p.CreateSubKey(@"shell\open\command")) cmd.SetValue("", command);
            }
        }
        catch { }
    }
}
