using System.Drawing.Drawing2D;
using System.Reflection;

namespace ChatLite;

static class Theme
{
    public static readonly Color Sidebar = Color.FromArgb(32, 33, 36);
    public static readonly Color SidebarHover = Color.FromArgb(48, 49, 54);
    public static readonly Color Muted = Color.FromArgb(150, 152, 160);
    public static readonly Color Content = Color.FromArgb(240, 242, 245);
    public static readonly Color Badge = Color.FromArgb(234, 67, 53);
    public static readonly Color Warn = Color.FromArgb(245, 180, 60);

    public static readonly Color[] AccountColors =
    {
        Color.FromArgb(13, 148, 136),   // verde azulado
        Color.FromArgb(99, 102, 241),   // índigo
        Color.FromArgb(234, 136, 12),   // naranja
        Color.FromArgb(219, 39, 119),   // rosa
        Color.FromArgb(14, 145, 205),   // celeste
        Color.FromArgb(101, 163, 13),   // verde lima
        Color.FromArgb(139, 92, 246),   // violeta
        Color.FromArgb(220, 38, 38),    // rojo
    };

    public static Color AccountColor(int index) => AccountColors[Math.Abs(index) % AccountColors.Length];

    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

static class AppIcons
{
    static Icon Load(Size size)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico")!;
        return new Icon(s, size);
    }

    public static readonly Icon Window = Load(new Size(32, 32));
    public static readonly Icon Tray = Load(SystemInformation.SmallIconSize);
    public static readonly Icon TrayUnread = WithDot(Tray);
    public static readonly Icon WindowUnread = WithDot(Window);

    static Icon WithDot(Icon icon)
    {
        using var bmp = icon.ToBitmap();
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float d = bmp.Width * 0.5f;
            var r = new RectangleF(bmp.Width - d, bmp.Height - d, d - 0.5f, d - 0.5f);
            using var b = new SolidBrush(Theme.Badge);
            using var pen = new Pen(Color.White, Math.Max(1f, bmp.Width / 16f));
            g.FillEllipse(b, r);
            g.DrawEllipse(pen, r);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }
}

/// <summary>Botón circular de la barra lateral: una cuenta o el botón "+".</summary>
sealed class SidebarButton : Control
{
    public Color CircleColor { get; set; } = Theme.AccountColors[0];
    public string Initials { get; set; } = "";
    public bool IsAddButton { get; set; }
    public bool IsSoundButton { get; set; }
    public bool IsAiButton { get; set; }

    bool muted;
    public bool Muted { get => muted; set { muted = value; Invalidate(); } }

    bool selected;
    public bool Selected { get => selected; set { selected = value; Invalidate(); } }

    int badge;
    public int Badge { get => badge; set { if (badge != value) { badge = value; Invalidate(); } } }

    bool hover;

    public SidebarButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        BackColor = Theme.Sidebar;
        Margin = Padding.Empty;
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(hover ? Theme.SidebarHover : BackColor);

        float s = DeviceDpi / 96f;
        float d = 40 * s;
        var circle = new RectangleF((Width - d) / 2f, (Height - d) / 2f, d, d);

        if (Selected)
        {
            using var bar = Theme.RoundedRect(new RectangleF(0, circle.Top + d * 0.2f, 4 * s, d * 0.6f), 2 * s);
            using var white = new SolidBrush(Color.White);
            g.FillPath(white, bar);
        }

        if (IsAddButton)
        {
            using var pen = new Pen(hover ? Color.White : Theme.Muted, 1.6f * s);
            g.DrawEllipse(pen, circle);
            float c = 8 * s, cx = circle.X + d / 2, cy = circle.Y + d / 2;
            g.DrawLine(pen, cx - c, cy, cx + c, cy);
            g.DrawLine(pen, cx, cy - c, cx, cy + c);
            return;
        }

        if (IsSoundButton)
        {
            DrawSpeaker(g, s);
            return;
        }

        if (IsAiButton)
        {
            DrawSparkle(g, s);
            return;
        }

        using (var fill = new SolidBrush(CircleColor))
            g.FillEllipse(fill, circle);
        if (Selected)
        {
            using var ring = new Pen(Color.White, 2f * s);
            g.DrawEllipse(ring, RectangleF.Inflate(circle, 2.5f * s, 2.5f * s));
        }

        using (var font = new Font("Segoe UI Semibold", 11f))
            TextRenderer.DrawText(g, Initials, font, Rectangle.Round(circle), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        if (Badge > 0)
        {
            string text = Badge > 99 ? "99+" : Badge.ToString();
            using var font = new Font("Segoe UI", 7f, FontStyle.Bold);
            var size = TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPadding);
            float h = 18 * s;
            float w = Math.Max(h, size.Width + 8 * s);
            var r = new RectangleF(circle.Right - w + 8 * s, circle.Top - 4 * s, w, h);
            using var path = Theme.RoundedRect(r, h / 2);
            using var red = new SolidBrush(Theme.Badge);
            using var border = new Pen(BackColor, 2f * s);
            g.FillPath(red, path);
            g.DrawPath(border, path);
            TextRenderer.DrawText(g, text, font, Rectangle.Round(r), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>Destello de IA; violeta cuando el panel de sugerencias está abierto.</summary>
    void DrawSparkle(Graphics g, float s)
    {
        Color color = Selected ? Color.FromArgb(167, 139, 250) : (hover ? Color.White : Theme.Muted);
        using var brush = new SolidBrush(color);
        PointF[] Star(float cx, float cy, float r, float inner) =>
        [
            new(cx, cy - r), new(cx + inner, cy - inner), new(cx + r, cy), new(cx + inner, cy + inner),
            new(cx, cy + r), new(cx - inner, cy + inner), new(cx - r, cy), new(cx - inner, cy - inner),
        ];
        float x = Width / 2f - 2 * s, y = Height / 2f + 1 * s;
        g.FillPolygon(brush, Star(x, y, 9 * s, 2.2f * s));
        g.FillPolygon(brush, Star(x + 9 * s, y - 8 * s, 4.5f * s, 1.2f * s));
    }

    /// <summary>Parlante: con ondas si hay sonido; rojo y tachado si está silenciado.</summary>
    void DrawSpeaker(Graphics g, float s)
    {
        float cx = Width / 2f, cy = Height / 2f;
        Color color = Muted ? Theme.Badge : (hover ? Color.White : Theme.Muted);
        using var brush = new SolidBrush(color);
        using var pen = new Pen(color, 1.6f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round };

        float x = cx - 9 * s; // desplazado a la izquierda para dejar lugar a las ondas
        g.FillPolygon(brush, new[]
        {
            new PointF(x - 4 * s, cy - 3.5f * s), new PointF(x, cy - 3.5f * s),
            new PointF(x + 5 * s, cy - 8 * s), new PointF(x + 5 * s, cy + 8 * s),
            new PointF(x, cy + 3.5f * s), new PointF(x - 4 * s, cy + 3.5f * s),
        });

        if (Muted)
        {
            float mx = x + 10 * s, r = 4 * s;
            g.DrawLine(pen, mx, cy - r, mx + 2 * r, cy + r);
            g.DrawLine(pen, mx, cy + r, mx + 2 * r, cy - r);
        }
        else
        {
            g.DrawArc(pen, x + 2 * s, cy - 5 * s, 10 * s, 10 * s, -50, 100);
            g.DrawArc(pen, x + 1 * s, cy - 9 * s, 18 * s, 18 * s, -50, 100);
        }
    }

    public static string MakeInitials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "?";
        if (parts.Length == 1) return parts[0].Length >= 2 ? parts[0][..2].ToUpperInvariant() : parts[0].ToUpperInvariant();
        return (char.ToUpperInvariant(parts[0][0]).ToString() + char.ToUpperInvariant(parts[1][0])).ToString();
    }
}

/// <summary>Pregunta con qué cuenta abrir un link de WhatsApp.</summary>
static class AccountPicker
{
    public static (Account? Account, bool Remember) Ask(IWin32Window owner, IReadOnlyList<Account> accounts,
        Account? preselected, bool rememberChecked)
    {
        int rowH = 30;
        using var f = new Form
        {
            AutoScaleMode = AutoScaleMode.Dpi,
            AutoScaleDimensions = new SizeF(96F, 96F),
            Text = "Abrir link de WhatsApp",
            Font = new Font("Segoe UI", 9f),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(360, 120 + rowH * accounts.Count),
        };
        var lbl = new Label { Left = 14, Top = 12, Width = 332, Height = 22, Text = "¿Con qué cuenta querés abrir este chat?" };
        f.Controls.Add(lbl);

        var radios = new List<RadioButton>();
        for (int i = 0; i < accounts.Count; i++)
        {
            var rb = new RadioButton
            {
                Left = 22, Top = 40 + i * rowH, Width = 320, Height = 26, Text = accounts[i].Name,
                Checked = accounts[i] == preselected || (preselected == null && i == 0),
            };
            radios.Add(rb);
            f.Controls.Add(rb);
        }

        int y = 44 + accounts.Count * rowH;
        var remember = new CheckBox
        {
            Left = 14, Top = y, Width = 332, Height = 24, Checked = rememberChecked,
            Text = "Usar siempre esta cuenta para los links de WhatsApp",
        };
        var ok = new Button { Text = "Abrir", DialogResult = DialogResult.OK, Left = 186, Top = y + 34, Width = 78, Height = 28 };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Left = 270, Top = y + 34, Width = 78, Height = 28 };
        f.Controls.AddRange(new Control[] { remember, ok, cancel });
        f.AcceptButton = ok;
        f.CancelButton = cancel;
        // Si el foco cae en la primera opción, Windows la marca sola: se lo damos a la ya elegida.
        f.ActiveControl = radios.FirstOrDefault(r => r.Checked) ?? (Control)ok;

        if (f.ShowDialog(owner) != DialogResult.OK) return (null, false);
        int idx = radios.FindIndex(r => r.Checked);
        return idx < 0 ? (null, false) : (accounts[idx], remember.Checked);
    }
}

static class Prompt
{
    public static string? Ask(IWin32Window owner, string title, string label, string initial)
    {
        using var f = new Form
        {
            AutoScaleMode = AutoScaleMode.Dpi,
            AutoScaleDimensions = new SizeF(96F, 96F),
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(340, 124),
            Font = new Font("Segoe UI", 9f),
        };
        var lbl = new Label { Text = label, Left = 12, Top = 12, AutoSize = true };
        var tb = new TextBox { Left = 12, Top = 38, Width = 316, Text = initial, MaxLength = 40 };
        var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Left = 166, Top = 82, Width = 78, Height = 28 };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Left = 250, Top = 82, Width = 78, Height = 28 };
        f.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
        f.AcceptButton = ok;
        f.CancelButton = cancel;
        f.Shown += (_, _) => { tb.Focus(); tb.SelectAll(); };
        return f.ShowDialog(owner) == DialogResult.OK && tb.Text.Trim().Length > 0 ? tb.Text.Trim() : null;
    }
}
