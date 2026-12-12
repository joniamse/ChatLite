using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace ChatLite;

/// <summary>
/// Lee el chat abierto en WhatsApp Web y pega texto en la caja de mensaje.
/// Nunca envía: el usuario siempre aprieta Enter o el botón de enviar.
/// Si WhatsApp cambia su página, estos selectores son lo que hay que ajustar.
/// </summary>
static class WhatsAppDom
{
    const string ReadScript = """
        (() => {
          const main = document.querySelector('#main');
          if (!main) return JSON.stringify({ ok: false, error: 'nochat' });
          const header = main.querySelector('header');
          const titleEl = header && (header.querySelector('span[dir="auto"]') || header.querySelector('span[title]'));
          const title = titleEl ? (titleEl.getAttribute('title') || titleEl.textContent || '').trim() : '';
          const out = [];
          main.querySelectorAll('[data-pre-plain-text]').forEach(n => {
            const pre = n.getAttribute('data-pre-plain-text') || '';
            const m = pre.match(/^\[(.*?)\]\s*(.*?):\s*$/);
            let mine = null;
            const row = n.closest('.message-out, .message-in');
            if (row) mine = row.classList.contains('message-out');
            if (mine === null) {
              const idEl = n.closest('[data-id]');
              const id = idEl ? idEl.getAttribute('data-id') || '' : '';
              mine = id.startsWith('true_');
            }
            const textEl = n.querySelector('span.selectable-text') || n.querySelector('span[dir]');
            const text = ((textEl ? textEl.innerText : n.innerText) || '').trim();
            if (text) out.push({ mine, name: m ? m[2] : '', time: m ? m[1] : '', text });
          });
          return JSON.stringify({ ok: true, chat: title, messages: out.slice(-25) });
        })()
        """;

    const string InsertScriptTemplate = """
        ((text) => {
          const box = document.querySelector('#main footer div[contenteditable="true"]')
                   || document.querySelector('footer div[contenteditable="true"][role="textbox"]');
          if (!box) return 'nobox';
          box.focus();
          document.execCommand('selectAll', false, null);
          const ok = document.execCommand('insertText', false, text);
          return ok ? 'ok' : 'fail';
        })(__TEXT__)
        """;

    // Nombre del chat abierto y si WhatsApp está en tema oscuro (por el color de fondo real de la página).
    const string StateScript = """
        (() => {
          const header = document.querySelector('#main header');
          const el = header && (header.querySelector('span[dir="auto"]') || header.querySelector('span[title]'));
          const title = el ? (el.getAttribute('title') || el.textContent || '').trim() : '';
          let dark = null;
          for (const sel of ['#main header', '#side header', 'header', '#app', 'body']) {
            const n = document.querySelector(sel);
            if (!n) continue;
            const m = getComputedStyle(n).backgroundColor.match(/[\d.]+/g);
            if (!m || m.length < 3 || (m.length > 3 && +m[3] === 0)) continue;
            dark = (0.299 * m[0] + 0.587 * m[1] + 0.114 * m[2]) < 128;
            break;
          }
          return JSON.stringify({ title, dark });
        })()
        """;

    public sealed record ChatState(string Title, bool? Dark);

    /// <summary>Chat abierto ("" si ninguno) y tema. Es liviano: se puede consultar seguido.</summary>
    public static async Task<ChatState> ReadChatStateAsync(CoreWebView2 core)
    {
        string raw = await core.ExecuteScriptAsync(StateScript);
        string? json = JsonSerializer.Deserialize<string>(raw);
        if (json == null) return new ChatState("", null);
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        bool? dark = r.GetProperty("dark").ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null,
        };
        return new ChatState(r.GetProperty("title").GetString() ?? "", dark);
    }

    public static async Task<string> ReadOpenChatTitleAsync(CoreWebView2 core) =>
        (await ReadChatStateAsync(core)).Title;

    public sealed record ChatSnapshot(string Chat, List<ChatMessage> Messages);

    /// <summary>Devuelve null si no hay un chat abierto.</summary>
    public static async Task<ChatSnapshot?> ReadOpenChatAsync(CoreWebView2 core)
    {
        string raw = await core.ExecuteScriptAsync(ReadScript);
        string? json = JsonSerializer.Deserialize<string>(raw);
        if (json == null) return null;

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!root.GetProperty("ok").GetBoolean()) return null;

        var list = new List<ChatMessage>();
        foreach (var m in root.GetProperty("messages").EnumerateArray())
        {
            list.Add(new ChatMessage(
                m.GetProperty("mine").GetBoolean(),
                m.GetProperty("name").GetString() ?? "",
                m.GetProperty("time").GetString() ?? "",
                m.GetProperty("text").GetString() ?? ""));
        }
        return new ChatSnapshot(root.GetProperty("chat").GetString() ?? "", list);
    }

    /// <summary>Pega el texto en la caja de mensaje (reemplaza lo que hubiera). True si pudo.</summary>
    public static async Task<bool> InsertAsync(CoreWebView2 core, string text)
    {
        string script = InsertScriptTemplate.Replace("__TEXT__", JsonSerializer.Serialize(text));
        string raw = await core.ExecuteScriptAsync(script);
        return JsonSerializer.Deserialize<string>(raw) == "ok";
    }

    // ---------- Abrir un chat por número sin recargar WhatsApp Web ----------
    // Usa el buscador de chats como lo haría el usuario: escribe el número, y si aparece un único
    // chat o contacto, lo abre. Si hay dudas (ninguno, varios o un número distinto), devuelve un
    // motivo y quien llama recarga WhatsApp Web con el link, que es lo seguro.

    const string SearchBoxJs = """
        (() => {
          const side = document.querySelector('#side');
          if (!side) return null;
          return side.querySelector('input[type="text"], input[role="textbox"], [contenteditable="true"][role="textbox"], [contenteditable="true"]');
        })()
        """;

    const string TypeSearchTemplate = """
        ((q) => {
          const box = __BOX__;
          if (!box) return document.querySelector('#side') ? 'nobox' : 'noside';
          box.focus();
          if (box.tagName === 'INPUT') {
            const set = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set;
            set.call(box, q);
            box.dispatchEvent(new Event('input', { bubbles: true }));
          } else {
            document.execCommand('selectAll', false, null);
            if (q) document.execCommand('insertText', false, q); else document.execCommand('delete', false, null);
          }
          return 'ok';
        })(__Q__)
        """;

    // Resultados del buscador: títulos de chats/contactos, sin la sección de mensajes encontrados.
    const string ReadResultsJs = """
        (() => {
          const pane = document.querySelector('#pane-side') || document.querySelector('#side');
          if (!pane) return JSON.stringify([]);
          let section = 'chats';
          const titles = [];
          const walker = document.createTreeWalker(pane, NodeFilter.SHOW_ELEMENT);
          let n;
          while ((n = walker.nextNode())) {
            if (n.children.length === 0) {
              const t = (n.textContent || '').trim();
              if (/^(mensajes|messages)$/i.test(t)) section = 'messages';
              else if (/^(chats|contactos|contacts|grupos|groups)$/i.test(t)) section = 'chats';
            }
            const role = n.getAttribute('role');
            if (section === 'chats' && (role === 'listitem' || role === 'row' || n.hasAttribute('aria-selected'))) {
              const s = n.querySelector('span[title]');
              const title = s ? s.getAttribute('title') : '';
              if (title && !titles.includes(title)) titles.push(title);
            }
          }
          return JSON.stringify(titles);
        })()
        """;

    const string ClickResultTemplate = """
        ((title) => {
          const pane = document.querySelector('#pane-side') || document.querySelector('#side');
          const span = pane && [...pane.querySelectorAll('span[title]')].find(s => s.getAttribute('title') === title);
          if (!span) return 'norow';
          const row = span.closest('[role="listitem"], [role="row"], [aria-selected]') || span;
          const target = row.querySelector('[tabindex]') || row;
          for (const type of ['pointerdown', 'mousedown', 'pointerup', 'mouseup', 'click'])
            target.dispatchEvent(new MouseEvent(type, { bubbles: true, cancelable: true, view: window }));
          return 'ok';
        })(__T__)
        """;

    static string Digits(string s) => new(s.Where(char.IsAsciiDigit).ToArray());

    static async Task<string> Exec(CoreWebView2 core, string script) =>
        JsonSerializer.Deserialize<string>(await core.ExecuteScriptAsync(script)) ?? "";

    static Task<string> TypeSearch(CoreWebView2 core, string q) =>
        Exec(core, TypeSearchTemplate.Replace("__BOX__", SearchBoxJs).Replace("__Q__", JsonSerializer.Serialize(q)));

    static async Task<List<string>> ReadResults(CoreWebView2 core)
    {
        string json = await Exec(core, ReadResultsJs);
        return JsonSerializer.Deserialize<List<string>>(json) ?? new();
    }

    /// <summary>Espera a que los resultados del buscador dejen de cambiar (máximo ~3 segundos).</summary>
    static async Task<List<string>> WaitResults(CoreWebView2 core)
    {
        await Task.Delay(500);
        var last = await ReadResults(core);
        for (int i = 0; i < 10; i++)
        {
            await Task.Delay(250);
            var now = await ReadResults(core);
            if (now.SequenceEqual(last)) return now;
            last = now;
        }
        return last;
    }

    /// <summary>
    /// Intenta abrir el chat con ese número sin recargar. Devuelve "ok" si quedó abierto el chat correcto;
    /// si no, un motivo (y no deja nada a medias: el buscador queda vacío).
    /// </summary>
    public static async Task<string> TryOpenChatByPhoneAsync(CoreWebView2 core, string phoneDigits)
    {
        phoneDigits = Digits(phoneDigits);
        if (phoneDigits.Length < 8) return "numero-corto";

        // ¿Ya está abierto ese chat? (un número no agendado se muestra como título)
        var state = await ReadChatStateAsync(core);
        if (Digits(state.Title) == phoneDigits) return "ok";

        var queries = new List<string> { phoneDigits };
        if (phoneDigits.Length > 10) queries.Add(phoneDigits[^10..]); // sin código de país

        string reason = "sin-resultados";
        foreach (string q in queries)
        {
            string typed = await TypeSearch(core, q);
            if (typed != "ok") return typed == "noside" ? "whatsapp-no-listo" : "sin-buscador";

            var results = await WaitResults(core);
            if (results.Count > 1) { reason = "varios-resultados"; break; }
            if (results.Count == 0) continue;

            string title = results[0];
            await Exec(core, ClickResultTemplate.Replace("__T__", JsonSerializer.Serialize(title)));
            for (int i = 0; i < 20; i++)
            {
                state = await ReadChatStateAsync(core);
                if (state.Title == title) break;
                await Task.Delay(150);
            }
            await TypeSearch(core, ""); // deja el buscador vacío, como estaba

            if (state.Title != title) return "no-se-abrio";
            // Si el título es un número (contacto no agendado), tiene que ser el mismo del link.
            string titleDigits = Digits(state.Title);
            if (titleDigits.Length >= 8 && !phoneDigits.EndsWith(titleDigits) && !titleDigits.EndsWith(phoneDigits[^Math.Min(10, phoneDigits.Length)..]))
                return "numero-distinto";
            return "ok";
        }

        await TypeSearch(core, "");
        return reason;
    }
}
