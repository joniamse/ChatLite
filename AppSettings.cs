using System.Text.Json;
using Microsoft.Win32;

namespace ChatLite;

public sealed class Account
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int ColorIndex { get; set; }
    /// <summary>Instrucciones para la IA en esta cuenta (tono, datos del negocio, etc.).</summary>
    public string AiInstructions { get; set; } = "";

    public static Account Create(string name, int colorIndex) => new()
    {
        Id = "a" + Guid.NewGuid().ToString("N"),
        Name = name,
        ColorIndex = colorIndex,
    };
}

public sealed class AppSettings
{
    public List<Account> Accounts { get; set; } = new();
    public string? SelectedId { get; set; }
    public bool TrayHintShown { get; set; }
    public bool Muted { get; set; }
    /// <summary>Cuenta con la que se abren los links de WhatsApp (null: preguntar cada vez).</summary>
    public string? LinkAccountId { get; set; }
    /// <summary>Cuentas quitadas cuyos datos todavía hay que borrar del disco.</summary>
    public List<string> PendingDeletes { get; set; } = new();

    /// <summary>
    /// Clave de la API de Claude, cifrada con DPAPI para el usuario de Windows actual:
    /// copiada a otra PC u otro usuario no se puede leer. Nunca se guarda en texto plano.
    /// </summary>
    public string? AiKeyProtected { get; set; }

    public string? GetAiKey()
    {
        if (string.IsNullOrEmpty(AiKeyProtected)) return null;
        try
        {
            var bytes = System.Security.Cryptography.ProtectedData.Unprotect(
                Convert.FromBase64String(AiKeyProtected), KeyEntropy,
                System.Security.Cryptography.DataProtectionScope.CurrentUser);
            return System.Text.Encoding.UTF8.GetString(bytes);
        }
        catch { return null; }
    }

    public void SetAiKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) { AiKeyProtected = null; return; }
        var bytes = System.Security.Cryptography.ProtectedData.Protect(
            System.Text.Encoding.UTF8.GetBytes(key.Trim()), KeyEntropy,
            System.Security.Cryptography.DataProtectionScope.CurrentUser);
        AiKeyProtected = Convert.ToBase64String(bytes);
    }

    // No cambiar: con este valor se cifró la clave desde la primera versión (cuando la app se llamaba
    // WhatsLite). Si cambiara, las claves ya guardadas no se podrían leer.
    static readonly byte[] KeyEntropy = System.Text.Encoding.UTF8.GetBytes("WhatsLite.AiKey.v1");

    static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>
    /// Carpeta de datos. Para pruebas se puede usar otra con la variable CHATLITE_DATA:
    /// esa instancia queda totalmente separada (datos, mutex y eventos propios).
    /// </summary>
    public static string Root { get; } = ResolveRoot();

    static string ResolveRoot()
    {
        if (Environment.GetEnvironmentVariable("CHATLITE_DATA") is { Length: > 0 } custom)
            return Path.GetFullPath(custom);

        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string current = Path.Combine(local, "ChatLite");
        // Hasta la versión 1.2 la app se llamaba WhatsLite. Si ya hay datos de entonces (cuentas
        // vinculadas, clave de IA), se siguen usando en su lugar: moverlos podría desvincular cuentas.
        string legacy = Path.Combine(local, "WhatsLite");
        if (!Directory.Exists(current) && File.Exists(Path.Combine(legacy, "settings.json")))
            return legacy;
        return current;
    }

    public static bool IsCustomRoot => Environment.GetEnvironmentVariable("CHATLITE_DATA") is { Length: > 0 };

    /// <summary>Sufijo para los nombres de mutex/eventos: vacío en la instancia normal.</summary>
    public static string InstanceSuffix => IsCustomRoot
        ? "." + Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(
              System.Text.Encoding.UTF8.GetBytes(Root.ToLowerInvariant())))[..10]
        : "";

    static string FilePath => Path.Combine(Root, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOptions) ?? new();
        }
        catch
        {
            // Archivo dañado: se guarda aparte en vez de pisarlo. Las cuentas se recuperan igual
            // desde sus carpetas (ver RecoverAccounts).
            try { File.Copy(FilePath, FilePath + $".danado-{DateTime.Now:yyyyMMdd-HHmmss}", true); } catch { }
        }
        return new();
    }

    static string ProfilesDir => Path.Combine(Root, "WebView2", "EBWebView");
    const string ProfilePrefix = "WV2Profile_";

    /// <summary>
    /// Borra los datos de las cuentas quitadas y recupera cuentas cuyos datos están en el disco
    /// pero que no figuran en la lista (por ejemplo, si la lista se perdió). Devuelve true si cambió algo.
    /// </summary>
    public bool RecoverAccounts()
    {
        bool changed = false;
        if (!Directory.Exists(ProfilesDir)) return false;

        foreach (string id in PendingDeletes.ToList())
        {
            string dir = Path.Combine(ProfilesDir, ProfilePrefix + id);
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
            if (!Directory.Exists(dir)) { PendingDeletes.Remove(id); changed = true; }
        }

        var known = new HashSet<string>(Accounts.Select(a => a.Id).Concat(PendingDeletes), StringComparer.OrdinalIgnoreCase);
        var orphans = new DirectoryInfo(ProfilesDir).GetDirectories(ProfilePrefix + "a*")
            .Select(d => (Dir: d, Id: d.Name[ProfilePrefix.Length..]))
            .Where(x => x.Id.Length == 33 && x.Id.Skip(1).All(Uri.IsHexDigit) && !known.Contains(x.Id))
            .OrderBy(x => x.Dir.CreationTime);

        foreach (var (_, id) in orphans)
        {
            int color = Enumerable.Range(0, Theme.AccountColors.Length)
                .FirstOrDefault(i => Accounts.All(a => a.ColorIndex != i), Accounts.Count);
            Accounts.Add(new Account { Id = id, Name = $"Recuperada {Accounts.Count + 1}", ColorIndex = color });
            changed = true;
        }
        return changed;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Root);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, JsonOptions));
            File.Move(tmp, FilePath, true);
        }
        catch { }
    }
}

/// <summary>Inicio automático con Windows (clave Run del usuario actual).</summary>
public static class Startup
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "ChatLite";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string;
        }
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
            key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" --tray");
        else
            key.DeleteValue(ValueName, false);
    }

    /// <summary>
    /// Si estaba activado el inicio con Windows de cuando la app se llamaba WhatsLite, lo pasa a ChatLite.
    /// </summary>
    public static void MigrateLegacy()
    {
        if (AppSettings.IsCustomRoot) return; // una instancia de prueba no toca la configuración real
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (key?.GetValue("WhatsLite") is not string) return;
            key.DeleteValue("WhatsLite", false);
            key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" --tray");
        }
        catch { }
    }
}
