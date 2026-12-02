using System.Diagnostics;

namespace ChatLite;

/// <summary>Ventana para cargar, probar o quitar la clave de la API de Claude.</summary>
sealed class AiSettingsForm : Form
{
    const string ConsoleUrl = "https://console.anthropic.com/settings/keys";

    readonly AppSettings settings;
    readonly TextBox keyBox = new() { UseSystemPasswordChar = true };
    readonly Label status = new() { AutoSize = false };
    readonly Button save = new() { Text = "Probar y guardar" };
    readonly Button remove = new() { Text = "Quitar clave" };
    readonly Button cancel = new() { Text = "Cerrar", DialogResult = DialogResult.Cancel };

    public AiSettingsForm(AppSettings settings)
    {
        this.settings = settings;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Text = "Configurar IA";
        Font = new Font("Segoe UI", 9f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(460, 300);

        var intro = new Label
        {
            Left = 16, Top = 14, Width = 428, Height = 66,
            Text = "Las sugerencias de respuesta usan Claude con tu propia clave de API. " +
                   "La clave se guarda cifrada en esta computadora y solo la puede leer tu usuario de Windows. " +
                   "Nunca se incluye en el instalador.",
        };
        var link = new LinkLabel { Left = 16, Top = 84, AutoSize = true, Text = "Crear una clave en console.anthropic.com" };
        link.LinkClicked += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo(ConsoleUrl) { UseShellExecute = true }); } catch { }
        };

        var keyLabel = new Label { Left = 16, Top = 116, AutoSize = true, Text = "Clave de API:" };
        keyBox.SetBounds(16, 138, 428, 24);
        var show = new CheckBox { Left = 16, Top = 166, AutoSize = true, Text = "Mostrar" };
        show.CheckedChanged += (_, _) => keyBox.UseSystemPasswordChar = !show.Checked;

        status.SetBounds(16, 192, 428, 40);
        var tip = new Label
        {
            Left = 16, Top = 232, Width = 428, Height = 20, ForeColor = Color.DimGray,
            Text = "Consejo: en la consola poné un límite de gasto mensual (por ejemplo US$5).",
        };

        save.SetBounds(16, 260, 130, 30);
        remove.SetBounds(152, 260, 110, 30);
        cancel.SetBounds(364, 260, 80, 30);

        bool hasKey = settings.GetAiKey() != null;
        remove.Enabled = hasKey;
        SetStatus(hasKey ? "Ya hay una clave guardada. Para cambiarla, pegá la nueva." : "Todavía no hay una clave guardada.", false);

        save.Click += async (_, _) => await SaveAsync();
        remove.Click += (_, _) =>
        {
            settings.SetAiKey(null);
            settings.Save();
            remove.Enabled = false;
            SetStatus("Se quitó la clave de esta computadora.", false);
        };

        Controls.AddRange(new Control[] { intro, link, keyLabel, keyBox, show, status, tip, save, remove, cancel });
        AcceptButton = save;
        CancelButton = cancel;
    }

    void SetStatus(string text, bool error)
    {
        status.Text = text;
        status.ForeColor = error ? Color.Firebrick : Color.FromArgb(40, 40, 45);
    }

    async Task SaveAsync()
    {
        string key = keyBox.Text.Trim();
        if (key.Length == 0) { SetStatus("Pegá la clave en el campo de arriba.", true); return; }

        save.Enabled = false;
        SetStatus("Probando la clave…", false);
        string? error = await AiService.TestKeyAsync(key);
        save.Enabled = true;
        if (error != null) { SetStatus(error, true); return; }

        settings.SetAiKey(key);
        settings.Save();
        keyBox.Clear();
        DialogResult = DialogResult.OK;
        Close();
    }
}

static class AiInstructionsDialog
{
    public static string? Ask(IWin32Window owner, string accountName, string current)
    {
        using var f = new Form
        {
            AutoScaleMode = AutoScaleMode.Dpi,
            AutoScaleDimensions = new SizeF(96F, 96F),
            Text = $"Instrucciones para la IA · {accountName}",
            Font = new Font("Segoe UI", 9f),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(480, 330),
        };
        var lbl = new Label
        {
            Left = 12, Top = 12, Width = 456, Height = 54,
            Text = "Contale a la IA cómo responder en esta cuenta: quién sos, el tono y los datos que puede usar. " +
                   "Ejemplo: «Somos un negocio de ropa. Respondé formal y amable. Horario: lunes a sábado de 9 a 18.»",
        };
        var tb = new TextBox
        {
            Left = 12, Top = 70, Width = 456, Height = 206, Multiline = true,
            ScrollBars = ScrollBars.Vertical, AcceptsReturn = true, Text = current, MaxLength = 6000,
        };
        var ok = new Button { Text = "Guardar", DialogResult = DialogResult.OK, Left = 306, Top = 288, Width = 78, Height = 30 };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Left = 390, Top = 288, Width = 78, Height = 30 };
        f.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
        f.CancelButton = cancel;
        return f.ShowDialog(owner) == DialogResult.OK ? tb.Text.Trim() : null;
    }
}

/// <summary>Panel lateral con las sugerencias. Tocar una la pega en el chat (sin enviarla).</summary>
sealed class SuggestionPanel : Panel
{
    public event Action<string>? Chosen;
    public event Action? RegenerateRequested;
    public event Action? CloseRequested;

    readonly Label title = new() { Text = "Sugerencias", AutoSize = false };
    readonly Label subtitle = new() { AutoSize = false };
    readonly Button close = new() { Text = "✕", FlatStyle = FlatStyle.Flat };
    readonly FlowLayoutPanel list = new()
    {
        FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
    };
    readonly Label statusLabel = new() { AutoSize = false };
    readonly Button again = new() { Text = "Otras sugerencias", FlatStyle = FlatStyle.Flat };
    readonly Label note = new() { AutoSize = false };

    /// <summary>Colores del panel, tomados de los temas de WhatsApp Web.</summary>
    sealed record Palette(Color Bg, Color Card, Color CardHover, Color Border, Color Text, Color Muted,
        Color Accent, Color AccentHover, Color AccentText, Color DisabledBg, Color DisabledText);

    static readonly Palette DarkPalette = new(
        Bg: Color.FromArgb(17, 27, 33), Card: Color.FromArgb(32, 44, 51), CardHover: Color.FromArgb(42, 57, 66),
        Border: Color.FromArgb(42, 57, 66), Text: Color.FromArgb(233, 237, 239), Muted: Color.FromArgb(134, 150, 160),
        Accent: Color.FromArgb(0, 168, 132), AccentHover: Color.FromArgb(6, 207, 156), AccentText: Color.FromArgb(17, 27, 33),
        DisabledBg: Color.FromArgb(32, 44, 51), DisabledText: Color.FromArgb(100, 116, 126));

    static readonly Palette LightPalette = new(
        Bg: Color.FromArgb(240, 242, 245), Card: Color.White, CardHover: Color.FromArgb(245, 246, 246),
        Border: Color.FromArgb(222, 226, 230), Text: Color.FromArgb(17, 27, 33), Muted: Color.FromArgb(102, 119, 129),
        Accent: Color.FromArgb(0, 168, 132), AccentHover: Color.FromArgb(0, 143, 111), AccentText: Color.White,
        DisabledBg: Color.FromArgb(225, 229, 232), DisabledText: Color.FromArgb(140, 150, 158));

    Palette pal = DarkPalette;
    bool? isDark;

    Color Card => pal.Card;
    Color CardHover => pal.CardHover;
    Color Border => pal.Border;

    public SuggestionPanel()
    {
        Padding = new Padding(1, 0, 0, 0);

        title.Font = new Font("Segoe UI Semibold", 11f);
        subtitle.AutoEllipsis = true;
        close.FlatAppearance.BorderSize = 0;
        close.Font = new Font("Segoe UI", 10f);
        close.Cursor = Cursors.Hand;
        close.Click += (_, _) => CloseRequested?.Invoke();
        again.FlatAppearance.BorderSize = 0;
        again.Font = new Font("Segoe UI Semibold", 9f);
        again.Cursor = Cursors.Hand;
        again.Click += (_, _) => RegenerateRequested?.Invoke();
        again.EnabledChanged += (_, _) => PaintAgainButton();
        note.Font = new Font("Segoe UI", 8f);
        note.Text = "Nada se envía solo: la respuesta queda en el chat para que la revises y toques Enter.";

        Controls.AddRange(new Control[] { title, subtitle, close, list, statusLabel, again, note });
        ApplyTheme(dark: true);
    }

    /// <summary>Usa los colores oscuros o claros, igual que WhatsApp.</summary>
    public void ApplyTheme(bool dark)
    {
        if (isDark == dark) return;
        isDark = dark;
        pal = dark ? DarkPalette : LightPalette;

        BackColor = pal.Bg;
        list.BackColor = pal.Bg;
        title.ForeColor = pal.Text;
        subtitle.ForeColor = pal.Muted;
        statusLabel.ForeColor = pal.Text;
        note.ForeColor = pal.Muted;
        close.ForeColor = pal.Muted;
        close.BackColor = pal.Bg;
        close.FlatAppearance.MouseOverBackColor = pal.Card;
        close.FlatAppearance.MouseDownBackColor = pal.CardHover;
        PaintAgainButton();
        foreach (Control c in list.Controls)
        {
            c.BackColor = pal.Card;
            c.Invalidate();
        }
        Invalidate(true);
    }

    void PaintAgainButton()
    {
        again.BackColor = again.Enabled ? pal.Accent : pal.DisabledBg;
        again.ForeColor = again.Enabled ? pal.AccentText : pal.DisabledText;
        again.FlatAppearance.MouseOverBackColor = pal.AccentHover;
        again.FlatAppearance.MouseDownBackColor = pal.AccentHover;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Border);
        e.Graphics.DrawLine(pen, 0, 0, 0, Height);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int p = LogicalToDeviceUnits(14), w = ClientSize.Width - 2 * p;
        int y = LogicalToDeviceUnits(12);
        close.SetBounds(ClientSize.Width - p - LogicalToDeviceUnits(28), y, LogicalToDeviceUnits(28), LogicalToDeviceUnits(28));
        title.SetBounds(p, y, w - LogicalToDeviceUnits(32), LogicalToDeviceUnits(26));
        y += LogicalToDeviceUnits(28);
        subtitle.SetBounds(p, y, w, LogicalToDeviceUnits(20));
        y += LogicalToDeviceUnits(26);

        int bottomH = LogicalToDeviceUnits(36 + 8 + 34 + 12);
        int statusH = string.IsNullOrEmpty(statusLabel.Text)
            ? 0
            : TextRenderer.MeasureText(statusLabel.Text, statusLabel.Font, new Size(w, int.MaxValue),
                  TextFormatFlags.WordBreak).Height + LogicalToDeviceUnits(10);
        statusLabel.SetBounds(p, y, w, statusH);
        y += statusH;
        list.SetBounds(p, y, w, Math.Max(0, ClientSize.Height - y - bottomH));
        again.SetBounds(p, ClientSize.Height - bottomH + LogicalToDeviceUnits(4), w, LogicalToDeviceUnits(34));
        note.SetBounds(p, again.Bottom + LogicalToDeviceUnits(6), w, LogicalToDeviceUnits(34));

        foreach (Control c in list.Controls)
            c.Width = list.ClientSize.Width - LogicalToDeviceUnits(4);
    }

    public void ShowLoading(string? chat)
    {
        SetCards(Array.Empty<string>());
        subtitle.Text = string.IsNullOrEmpty(chat) ? "" : chat;
        SetStatus("Pensando respuestas…");
        again.Text = "Otras sugerencias";
        again.Enabled = false;
    }

    public void ShowSuggestions(string chat, IReadOnlyList<string> suggestions, DateTime? at = null)
    {
        subtitle.Text = at is { } t ? $"{chat} · sugeridas a las {t:HH:mm}" : chat;
        SetCards(suggestions);
        SetStatus(suggestions.Count == 0 ? "No llegaron sugerencias. Probá de nuevo." : "");
        again.Text = "Otras sugerencias";
        again.Enabled = true;
    }

    /// <summary>Chat abierto sin sugerencias todavía: no se pide nada hasta que el usuario toque el botón.</summary>
    public void ShowEmpty(string chat)
    {
        subtitle.Text = chat;
        SetCards(Array.Empty<string>());
        SetStatus("Todavía no pediste sugerencias para este chat.");
        again.Text = "Sugerir para este chat";
        again.Enabled = true;
    }

    public void ShowMessage(string message, bool canRetry = true)
    {
        if (!canRetry) subtitle.Text = "";
        SetCards(Array.Empty<string>());
        SetStatus(message);
        again.Text = "Sugerir para este chat";
        again.Enabled = canRetry;
    }

    public void SetStatus(string message)
    {
        statusLabel.Text = message;
        PerformLayout();
    }

    void SetCards(IReadOnlyList<string> suggestions)
    {
        list.SuspendLayout();
        foreach (Control c in list.Controls.Cast<Control>().ToList()) { list.Controls.Remove(c); c.Dispose(); }
        foreach (string s in suggestions)
            list.Controls.Add(MakeCard(s));
        list.ResumeLayout();
        PerformLayout();
    }

    Control MakeCard(string text)
    {
        int pad = LogicalToDeviceUnits(10);
        var card = new Panel
        {
            BackColor = Card, Cursor = Cursors.Hand, Margin = new Padding(0, 0, 0, LogicalToDeviceUnits(8)),
            Padding = new Padding(pad), Width = list.ClientSize.Width - LogicalToDeviceUnits(4),
        };
        // El texto se dibuja y se mide con la misma función, así el alto siempre alcanza.
        const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix;
        var font = new Font("Segoe UI", 9.5f);
        card.Disposed += (_, _) => font.Dispose();

        void Fit()
        {
            int textW = Math.Max(50, card.Width - 2 * pad);
            int textH = TextRenderer.MeasureText(text, font, new Size(textW, int.MaxValue), flags).Height;
            card.Height = textH + 2 * pad;
            card.Invalidate();
        }
        card.Resize += (_, _) => Fit();
        Fit();

        card.MouseEnter += (_, _) => card.BackColor = CardHover;
        card.MouseLeave += (_, _) => card.BackColor = Card;
        card.Click += (_, _) => Chosen?.Invoke(text);
        card.Paint += (_, e) =>
        {
            var area = new Rectangle(pad, pad, card.Width - 2 * pad, card.Height - 2 * pad);
            TextRenderer.DrawText(e.Graphics, text, font, area, pal.Text, flags);
            using var pen = new Pen(Border);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };
        return card;
    }
}
