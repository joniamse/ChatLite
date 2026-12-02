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
}
