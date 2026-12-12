using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ChatLite;

sealed class AccountView
{
    public required Account Account { get; init; }
    public required SidebarButton Button { get; init; }
    public required WebView2 Web { get; init; }
    public int Unread { get; set; }
    public bool Ready => Web.CoreWebView2 != null;
}

public sealed partial class MainForm : Form
{
    const string WhatsAppUrl = "https://web.whatsapp.com/";

    readonly bool startInTray;
    string? pendingLink;   // link de WhatsApp a abrir cuando terminen de cargar las cuentas
    bool initDone;
    bool choosingLinkAccount;
    string? linkWhileChoosing;
    readonly AppSettings settings;
    readonly Panel sidebar = new();
    readonly FlowLayoutPanel accountList = new();
    readonly Panel bottomPanel = new();
    readonly SidebarButton addButton = new() { IsAddButton = true };
    readonly SidebarButton soundButton = new() { IsSoundButton = true };
    readonly SidebarButton aiButton = new() { IsAiButton = true };
    readonly SuggestionPanel suggestionPanel = new() { Dock = DockStyle.Right, Visible = false };
    sealed record CachedSuggestions(List<string> Items, DateTime At);
    readonly Dictionary<string, CachedSuggestions> suggestionCache = new();
    readonly HashSet<string> suggestionsLoading = new();
    readonly System.Windows.Forms.Timer chatWatch = new() { Interval = 700 };
    string? shownSuggestionKey;
    bool checkingChat;
    readonly ToolStripMenuItem muteMenuItem = new("Silenciar sonidos") { CheckOnClick = true };
    readonly Label statsLabel = new();
    readonly Label versionLabel = new();
    static readonly string AppVersion = typeof(MainForm).Assembly.GetName().Version?.ToString(3) ?? "";
    readonly Panel content = new();
    readonly Label emptyLabel = new();
    readonly NotifyIcon tray = new();
    readonly ToolTip tips = new();
    readonly System.Windows.Forms.Timer statsTimer = new() { Interval = 2000 };
    readonly System.Windows.Forms.Timer updateTimer = new();
    UpdateChecker.Release? availableUpdate;
    string? updatePromptedFor;
    bool updating;
    readonly ResourceMonitor monitor = new();
    readonly List<AccountView> views = new();

    CoreWebView2Environment? env;
    AccountView? current;
    bool initStarted, exiting;
    string? lastNotifiedAccountId;
    CoreWebView2Notification? lastNotification;

    public MainForm(bool startInTray, string? initialLink = null)
    {
        this.startInTray = startInTray;
        pendingLink = initialLink;
        settings = AppSettings.Load();
        if (settings.RecoverAccounts())
            settings.Save();

        Text = "ChatLite";
        Icon = AppIcons.Window;
        Font = new Font("Segoe UI", 9f);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Content;
        ClientSize = new Size(LogicalToDeviceUnits(1200), LogicalToDeviceUnits(780));
        MinimumSize = new Size(LogicalToDeviceUnits(640), LogicalToDeviceUnits(480));

        // Área de contenido (donde viven los WebView2)
        content.Dock = DockStyle.Fill;
        content.BackColor = Theme.Content;
        emptyLabel.Dock = DockStyle.Fill;
        emptyLabel.TextAlign = ContentAlignment.MiddleCenter;
        emptyLabel.ForeColor = Color.FromArgb(90, 90, 95);
        emptyLabel.Font = new Font("Segoe UI", 11f);
        emptyLabel.Text = "Cargando…";
        content.Controls.Add(emptyLabel);
        content.Controls.Add(suggestionPanel);
        suggestionPanel.Chosen += text => _ = InsertSuggestionAsync(text);
        suggestionPanel.RegenerateRequested += () => _ = GenerateSuggestionsAsync();
        suggestionPanel.CloseRequested += CloseSuggestions;
        chatWatch.Tick += (_, _) => _ = WatchChatAsync();

        // Barra lateral
        sidebar.Dock = DockStyle.Left;
        sidebar.BackColor = Theme.Sidebar;

        accountList.Dock = DockStyle.Fill;
        accountList.FlowDirection = FlowDirection.TopDown;
        accountList.WrapContents = false;
        accountList.AutoScroll = true;
        accountList.BackColor = Theme.Sidebar;

        statsLabel.Dock = DockStyle.Fill;
        statsLabel.ForeColor = Theme.Muted;
        statsLabel.Font = new Font("Segoe UI", 7.5f);
        statsLabel.TextAlign = ContentAlignment.MiddleCenter;
        statsLabel.Text = "CPU –\nRAM –";
        tips.SetToolTip(statsLabel, "Consumo total de ChatLite (todas las cuentas)");

        addButton.Dock = DockStyle.Top;
        addButton.Click += (_, _) => AddAccount();
        tips.SetToolTip(addButton, "Agregar cuenta");

        soundButton.Dock = DockStyle.Top;
        soundButton.Click += (_, _) => SetMuted(!settings.Muted);

        aiButton.Dock = DockStyle.Top;
        aiButton.Click += (_, _) =>
        {
            if (suggestionPanel.Visible) CloseSuggestions();
            else OpenSuggestions();
        };
        tips.SetToolTip(aiButton, "Sugerir respuestas con IA");

        versionLabel.Dock = DockStyle.Bottom;
        versionLabel.ForeColor = Color.FromArgb(100, 102, 110);
        versionLabel.Font = new Font("Segoe UI", 7f);
        versionLabel.TextAlign = ContentAlignment.TopCenter;
        versionLabel.Text = "v" + AppVersion;
        tips.SetToolTip(versionLabel, $"ChatLite versión {AppVersion}");
        versionLabel.Click += (_, _) => { if (availableUpdate != null) _ = OfferUpdateAsync(availableUpdate); };

        bottomPanel.Dock = DockStyle.Bottom;
        bottomPanel.Controls.Add(statsLabel);
        bottomPanel.Controls.Add(versionLabel);
        bottomPanel.Controls.Add(soundButton);
        bottomPanel.Controls.Add(aiButton);
        bottomPanel.Controls.Add(addButton);

        sidebar.Controls.Add(accountList);
        sidebar.Controls.Add(bottomPanel);

        Controls.Add(content);
        Controls.Add(sidebar);

        BuildTray();
        statsTimer.Tick += (_, _) => UpdateStats();
        updateTimer.Tick += (_, _) => _ = CheckForUpdatesAsync(manual: false);

        foreach (var acc in settings.Accounts)
            CreateView(acc);
        ApplySizes();
        SetMuted(settings.Muted);
    }

    /// <summary>Silencia o activa todos los sonidos. La elección queda guardada.</summary>
    void SetMuted(bool muted)
    {
        if (settings.Muted != muted)
        {
            settings.Muted = muted;
            settings.Save();
        }
        soundButton.Muted = muted;
        muteMenuItem.Checked = muted;
        tips.SetToolTip(soundButton, muted ? "Sonido desactivado (clic para activarlo)" : "Silenciar sonidos");
        foreach (var v in views.Where(v => v.Ready))
            v.Web.CoreWebView2.IsMuted = muted;
    }

    void ShowBalloon(string title, string text, ToolTipIcon icon)
    {
        if (settings.Muted && TrayBalloon.TryShowSilent(tray, title, text, icon))
            return;
        tray.ShowBalloonTip(5000, title, text, icon);
    }

    // ---------- Ventana / bandeja ----------

    protected override void SetVisibleCore(bool value)
    {
        // Arranque minimizado en la bandeja (inicio con Windows): se crea la ventana sin mostrarla.
        if (startInTray && !IsHandleCreated)
        {
            CreateHandle();
            value = false;
        }
        base.SetVisibleCore(value);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (initStarted) return;
        initStarted = true;
        BeginInvoke(async () => await InitializeAsync());
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplySizes();
    }

    void ApplySizes()
    {
        int w = LogicalToDeviceUnits(68);
        sidebar.Width = w;
        addButton.Height = LogicalToDeviceUnits(58);
        soundButton.Height = LogicalToDeviceUnits(40);
        aiButton.Height = LogicalToDeviceUnits(40);
        versionLabel.Height = LogicalToDeviceUnits(18);
        bottomPanel.Height = LogicalToDeviceUnits(58 + 40 + 40 + 40 + 18);
        suggestionPanel.Width = LogicalToDeviceUnits(340);
        accountList.Padding = new Padding(0, LogicalToDeviceUnits(6), 0, 0);
        foreach (var v in views)
            v.Button.Size = new Size(w, LogicalToDeviceUnits(58));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (!IsHandleCreated) return;
        if (WindowState == FormWindowState.Minimized) Sleep();
        else if (Visible) Wake();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!exiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideToTray();
            if (!settings.TrayHintShown)
            {
                settings.TrayHintShown = true;
                settings.Save();
                lastNotifiedAccountId = null;
                lastNotification = null;
                ShowBalloon("ChatLite sigue abierto",
                    "Vas a seguir recibiendo notificaciones. Para salir, usá el ícono de la bandeja.", ToolTipIcon.Info);
            }
            return;
        }
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        tray.Visible = false;
        tray.Dispose();
        settings.Save();

        // Cierre ordenado: se cierran las cuentas una por una para que el navegador interno
        // guarde todo y termine solo (en vez de cortarlo cuando se cierra la app).
        statsTimer.Stop();
        try
        {
            browserPid = env?.GetProcessInfos()
                .FirstOrDefault(p => p.Kind == CoreWebView2ProcessKind.Browser)?.ProcessId ?? 0;
        }
        catch { }
        foreach (var v in views)
        {
            try { v.Web.Dispose(); } catch { }
        }
        views.Clear();
        env = null;
        // Suelta las referencias COM al navegador para que pueda cerrarse ya.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        base.OnFormClosed(e);
    }

    void BuildTray()
    {
        tray.Icon = AppIcons.Tray;
        tray.Text = "ChatLite";
        tray.Visible = true;

        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem($"ChatLite {AppVersion}") { Enabled = false });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Abrir ChatLite", null, (_, _) => ShowFromTray());
        menu.Items.Add(new ToolStripSeparator());
        muteMenuItem.Click += (_, _) => SetMuted(muteMenuItem.Checked);
        menu.Items.Add(muteMenuItem);
        menu.Items.Add("Configurar IA…", null, (_, _) => { ShowFromTray(); ShowAiSettings(); });
        menu.Items.Add("Buscar actualizaciones", null, (_, _) => { ShowFromTray(); _ = CheckForUpdatesAsync(manual: true); });
        menu.Items.Add("Cuenta para links de WhatsApp…", null, (_, _) => { ShowFromTray(); ChooseLinkAccountFromMenu(); });
        var startup = new ToolStripMenuItem("Iniciar con Windows") { CheckOnClick = true };
        startup.Click += (_, _) =>
        {
            try { Startup.Set(startup.Checked); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "ChatLite"); }
        };
        menu.Opening += (_, _) => startup.Checked = Startup.IsEnabled;
        menu.Items.Add(startup);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Salir", null, (_, _) => ExitApp());
        tray.ContextMenuStrip = menu;

        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowFromTray(); };
        tray.BalloonTipClicked += (_, _) =>
        {
            ShowFromTray();
            var v = views.FirstOrDefault(x => x.Account.Id == lastNotifiedAccountId);
            if (v == null) return;
            Select(v);
            // Le avisa a WhatsApp Web que se hizo clic: abre ese chat.
            try { lastNotification?.ReportClicked(); } catch { }
        };
    }

    public void ShowFromTray()
    {
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        Wake();
    }

    void HideToTray()
    {
        Hide();
        Sleep();
    }

    public void ExitApp()
    {
        exiting = true;
        Close();
    }

    int browserPid;

    /// <summary>Espera a que el proceso del navegador interno termine de guardar y se cierre.</summary>
    public void WaitForBrowserExit(TimeSpan timeout)
    {
        if (browserPid == 0) return;
        try
        {
            using var p = Process.GetProcessById(browserPid);
            p.WaitForExit(timeout);
        }
        catch { } // ya terminó
    }

    /// <summary>Ventana oculta o minimizada: ninguna cuenta se dibuja y todas usan poca memoria.</summary>
    void Sleep()
    {
        statsTimer.Stop();
        chatWatch.Stop();
        foreach (var v in views)
        {
            v.Web.Visible = false;
            SetMemoryLow(v, true);
        }
    }

    void Wake()
    {
        if (current != null) Select(current);
        if (env != null) { statsTimer.Start(); UpdateStats(); }
        if (suggestionPanel.Visible) chatWatch.Start();
    }

    // ---------- Cuentas ----------

    async Task InitializeAsync()
    {
        try
        {
            CoreWebView2Environment.GetAvailableBrowserVersionString();
        }
        catch (WebView2RuntimeNotFoundException)
        {
            MessageBox.Show(this,
                "Falta el componente Microsoft Edge WebView2, necesario para ChatLite.\n\n" +
                "Podés descargarlo gratis desde la página de Microsoft («WebView2 Runtime») y volver a abrir la app.",
                "ChatLite", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            ExitApp();
            return;
        }

        try
        {
            var options = new CoreWebView2EnvironmentOptions
            {
                // Sin placa de video: WhatsApp Web no la necesita y así se evitan los tildes.
                AdditionalBrowserArguments = "--disable-gpu --disable-gpu-compositing",
                Language = "es-AR",
            };
            env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(AppSettings.Root, "WebView2"), options);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "No se pudo iniciar el navegador interno:\n" + ex.Message, "ChatLite",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            ExitApp();
            return;
        }

        if (views.Count == 0)
        {
            var acc = Account.Create("Cuenta 1", 0);
            settings.Accounts.Add(acc);
            settings.Save();
            CreateView(acc);
            ApplySizes();
        }

        var first = views.FirstOrDefault(v => v.Account.Id == settings.SelectedId) ?? views[0];
        Select(first);

        // Primero la cuenta visible, después las demás.
        await InitWebAsync(first);
        foreach (var v in views.Where(v => v != first).ToList())
            await InitWebAsync(v);

        if (Visible && WindowState != FormWindowState.Minimized)
            statsTimer.Start();
        UpdateStats();

        // Buscar versiones nuevas: un rato después de abrir y luego una vez por día.
        // Una instancia de prueba no lo hace, salvo que se pida con CHATLITE_UPDATE_CHECK=1.
        if (!AppSettings.IsCustomRoot || Environment.GetEnvironmentVariable("CHATLITE_UPDATE_CHECK") == "1")
        {
            updateTimer.Interval = 30_000;
            updateTimer.Start();
        }

        // ChatLite como app que abre los links de WhatsApp (whatsapp://).
        _ = Task.Run(WhatsAppLinks.RegisterProtocol);

        initDone = true;
        string? link = pendingLink ?? LinkInbox.TakeLatest();
        pendingLink = null;
        if (link != null) await OpenWhatsAppLinkAsync(link, null);

#if DEBUG
        // Solo en pruebas (nunca en el instalador): muestra el panel con sugerencias de ejemplo.
        // CHATLITE_DEMO_SUGGESTIONS=1: abre el panel. Si además la cuenta abierta tiene cargada la
        // maqueta de prueba con un chat "Ana Pérez", ese chat ya tiene sugerencias guardadas.
        if (AppSettings.IsCustomRoot && Environment.GetEnvironmentVariable("CHATLITE_DEMO_SUGGESTIONS") == "1" && current != null)
        {
            // CHATLITE_DEMO_CHAT y CHATLITE_DEMO_REPLIES (separadas por "|") permiten otro ejemplo.
            string demoChat = Environment.GetEnvironmentVariable("CHATLITE_DEMO_CHAT") is { Length: > 0 } dc ? dc : "Ana Pérez";
            var demoReplies = Environment.GetEnvironmentVariable("CHATLITE_DEMO_REPLIES") is { Length: > 0 } dr
                ? dr.Split('|').ToList()
                : new List<string>
                {
                    "¡Hola Ana! Sí, tenemos la remera negra en talle M. ¿Querés que te la reserve?",
                    "Hola Ana, sí hay en talle M. Te paso el precio y las formas de pago en un momento.",
                    "¡Sí! Queda en talle M. ¿Preferís retirarla por el local o que te la enviemos?",
                };
            suggestionCache[SuggestionKey(current, demoChat)] = new CachedSuggestions(demoReplies, DateTime.Now.AddMinutes(-1));
            if (Environment.GetEnvironmentVariable("CHATLITE_DEMO_URL") is { Length: > 0 } demoUrl)
            {
                var core = current.Web.CoreWebView2;
                var loaded = new TaskCompletionSource();
                void Done(object? s, CoreWebView2NavigationCompletedEventArgs e) { core.NavigationCompleted -= Done; loaded.TrySetResult(); }
                core.NavigationCompleted += Done;
                core.Navigate(demoUrl);
                await loaded.Task;
            }
            suggestionPanel.Visible = true;
            aiButton.Selected = true;
            chatWatch.Start();
            await RefreshSuggestionPanelAsync(requestIfMissing: false);
        }
#endif
    }

    void CreateView(Account acc)
    {
        var button = new SidebarButton
        {
            CircleColor = Theme.AccountColor(acc.ColorIndex),
            Initials = SidebarButton.MakeInitials(acc.Name),
            Size = new Size(LogicalToDeviceUnits(68), LogicalToDeviceUnits(58)),
        };
        tips.SetToolTip(button, acc.Name);

        var web = new WebView2
        {
            Dock = DockStyle.Fill,
            Visible = false,
            DefaultBackgroundColor = Theme.Content,
        };

        var view = new AccountView { Account = acc, Button = button, Web = web };
        button.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) Select(view);
            else if (e.Button == MouseButtons.Right) ShowAccountMenu(view, e.Location);
        };

        views.Add(view);
        accountList.Controls.Add(button);
        content.Controls.Add(web);
        suggestionPanel.SendToBack(); // el panel se acomoda a la derecha antes que las cuentas
        UpdateEmptyState();
    }

    async Task InitWebAsync(AccountView view)
    {
        if (env == null || view.Ready || view.Web.IsDisposed) return;
        try
        {
            _ = view.Web.Handle; // el control necesita su ventana aunque esté oculto
            var controllerOptions = env.CreateCoreWebView2ControllerOptions();
            controllerOptions.ProfileName = view.Account.Id; // cada cuenta con su sesión separada
            await view.Web.EnsureCoreWebView2Async(env, controllerOptions);
        }
        catch (Exception ex)
        {
            if (!view.Web.IsDisposed)
                MessageBox.Show(this, $"No se pudo abrir la cuenta «{view.Account.Name}»:\n{ex.Message}", "ChatLite");
            return;
        }

        var core = view.Web.CoreWebView2;
        var s = core.Settings;
        s.IsStatusBarEnabled = false;
        s.IsGeneralAutofillEnabled = false;
        s.IsPasswordAutosaveEnabled = false;
#if !DEBUG
        s.AreDevToolsEnabled = false;
#endif

        core.PermissionRequested += (_, a) =>
        {
            if (a.PermissionKind is CoreWebView2PermissionKind.Notifications
                or CoreWebView2PermissionKind.Microphone
                or CoreWebView2PermissionKind.Camera
                or CoreWebView2PermissionKind.ClipboardRead)
            {
                a.State = CoreWebView2PermissionState.Allow;
                a.SavesInProfile = true;
            }
        };

        core.NotificationReceived += (_, a) => OnNotification(view, a);
        core.DocumentTitleChanged += (_, _) => OnTitleChanged(view);
        core.NewWindowRequested += (_, a) =>
        {
            a.Handled = true;
            // Un link de WhatsApp (wa.me, api.whatsapp.com, invitación a grupo) se abre en la misma cuenta.
            if (WhatsAppLinks.IsDeepLink(a.Uri)) _ = OpenWhatsAppLinkAsync(a.Uri, view);
            else OpenExternal(a.Uri);
        };
        core.NavigationStarting += (_, a) =>
        {
            if (WhatsAppLinks.IsDeepLink(a.Uri))
            {
                a.Cancel = true;
                _ = OpenWhatsAppLinkAsync(a.Uri, view);
            }
            else if (!IsWhatsAppUrl(a.Uri))
            {
                a.Cancel = true;
                OpenExternal(a.Uri);
            }
        };
        core.ProcessFailed += (_, a) =>
        {
            if (a.ProcessFailedKind is CoreWebView2ProcessFailedKind.RenderProcessExited
                or CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)
            {
                try { core.Reload(); } catch { }
            }
        };

        core.IsMuted = settings.Muted;
        SetMemoryLow(view, view != current || !Visible);
        core.Navigate(WhatsAppUrl);
    }

    void Select(AccountView view)
    {
        if (view.Web.IsDisposed) return;
        bool showing = Visible && WindowState != FormWindowState.Minimized;

        if (showing)
        {
            view.Web.Visible = true;
            view.Web.BringToFront();
            SetMemoryLow(view, false);
        }
        foreach (var v in views)
        {
            v.Button.Selected = v == view;
            if (v != view)
            {
                v.Web.Visible = false;
                SetMemoryLow(v, true);
            }
        }

        bool accountChanged = current != view;
        current = view;
        // Con el panel abierto, al cambiar de cuenta se muestran las sugerencias del chat de esa cuenta.
        if (accountChanged && suggestionPanel.Visible)
            _ = RefreshSuggestionPanelAsync(requestIfMissing: false);
        if (settings.SelectedId != view.Account.Id)
        {
            settings.SelectedId = view.Account.Id;
            settings.Save();
        }
        if (showing && view.Ready)
            view.Web.Focus();
    }

    static void SetMemoryLow(AccountView view, bool low)
    {
        if (!view.Ready) return;
        try
        {
            view.Web.CoreWebView2.MemoryUsageTargetLevel =
                low ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal;
        }
        catch { }
    }

    void AddAccount()
    {
        string? name = Prompt.Ask(this, "Agregar cuenta", "Nombre de la cuenta:", $"Cuenta {views.Count + 1}");
        if (name == null) return;

        int color = Enumerable.Range(0, Theme.AccountColors.Length)
            .FirstOrDefault(i => views.All(v => v.Account.ColorIndex != i), views.Count);
        var acc = Account.Create(name, color);
        settings.Accounts.Add(acc);
        settings.Save();

        CreateView(acc);
        ApplySizes();
        var view = views[^1];
        Select(view);
        _ = InitWebAsync(view).ContinueWith(_ => BeginInvoke(() => Select(view)),
            TaskScheduler.FromCurrentSynchronizationContext());
    }

    void ShowAccountMenu(AccountView view, Point location)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Renombrar…", null, (_, _) =>
        {
            string? name = Prompt.Ask(this, "Renombrar cuenta", "Nombre de la cuenta:", view.Account.Name);
            if (name == null) return;
            view.Account.Name = name;
            view.Button.Initials = SidebarButton.MakeInitials(name);
            view.Button.Invalidate();
            tips.SetToolTip(view.Button, name);
            settings.Save();
        });
        menu.Items.Add("Cambiar color", null, (_, _) =>
        {
            view.Account.ColorIndex = (view.Account.ColorIndex + 1) % Theme.AccountColors.Length;
            view.Button.CircleColor = Theme.AccountColor(view.Account.ColorIndex);
            view.Button.Invalidate();
            settings.Save();
        });
        menu.Items.Add("Instrucciones para la IA…", null, (_, _) =>
        {
            string? text = AiInstructionsDialog.Ask(this, view.Account.Name, view.Account.AiInstructions);
            if (text == null) return;
            view.Account.AiInstructions = text;
            settings.Save();
        });
        menu.Items.Add("Recargar", null, (_, _) => { if (view.Ready) view.Web.CoreWebView2.Reload(); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quitar cuenta…", null, (_, _) => RemoveAccount(view));
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(view.Button, location);
    }

    void RemoveAccount(AccountView view)
    {
        var answer = MessageBox.Show(this,
            $"¿Querés quitar la cuenta «{view.Account.Name}»?\n\n" +
            "Se borrarán de esta computadora la sesión y los datos guardados de esa cuenta.\n" +
            "Te recomendamos cerrar sesión antes desde el menú de WhatsApp, así el dispositivo " +
            "también desaparece de «Dispositivos vinculados» en tu teléfono.",
            "Quitar cuenta", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;

        try { if (view.Ready) view.Web.CoreWebView2.Profile.Delete(); } catch { }

        foreach (string k in suggestionCache.Keys.Where(k => k.StartsWith(view.Account.Id + "\u001f")).ToList())
            suggestionCache.Remove(k);

        int index = views.IndexOf(view);
        views.Remove(view);
        settings.Accounts.Remove(view.Account);
        if (settings.LinkAccountId == view.Account.Id) settings.LinkAccountId = null;
        // WebView2 borra la carpeta recién al cerrarse; si la app se cierra de golpe quedaría.
        // Se anota para borrarla en el próximo inicio (y para no "recuperarla" por error).
        if (!settings.PendingDeletes.Contains(view.Account.Id))
            settings.PendingDeletes.Add(view.Account.Id);
        accountList.Controls.Remove(view.Button);
        content.Controls.Remove(view.Web);
        view.Button.Dispose();
        view.Web.Dispose();

        if (current == view)
        {
            current = null;
            if (views.Count > 0) Select(views[Math.Clamp(index, 0, views.Count - 1)]);
            else settings.SelectedId = null;
        }
        settings.Save();
        UpdateEmptyState();
        UpdateUnreadTotals();
    }

    // ---------- Links de WhatsApp ----------

    /// <summary>Links que llegaron desde otra apertura de ChatLite (por ejemplo, un link whatsapp:// del navegador).</summary>
    public void ProcessLinkInbox()
    {
        string? link = LinkInbox.TakeLatest();
        if (link == null) return;
        if (!initDone) { pendingLink = link; return; }
        _ = OpenWhatsAppLinkAsync(link, null);
    }

    /// <summary>
    /// Abre el chat del link en ChatLite (con el mensaje ya escrito, si trae uno). Nunca envía nada:
    /// el usuario revisa el mensaje y aprieta Enter.
    /// </summary>
    async Task OpenWhatsAppLinkAsync(string link, AccountView? inAccount)
    {
        string? url = WhatsAppLinks.ToWebUrl(link);
        if (url == null)
        {
            if (inAccount == null) OpenExternal(link);
            return;
        }

        ShowFromTray();
        var view = inAccount;
        if (view == null)
        {
            // Si ya se está preguntando la cuenta, el link nuevo reemplaza al anterior.
            if (choosingLinkAccount) { linkWhileChoosing = link; return; }
            choosingLinkAccount = true;
            try { view = ChooseLinkAccount(); }
            finally { choosingLinkAccount = false; }
            if (linkWhileChoosing != null)
            {
                url = WhatsAppLinks.ToWebUrl(linkWhileChoosing) ?? url;
                linkWhileChoosing = null;
            }
        }
        if (view == null || view.Web.IsDisposed) return;

        Select(view);
        if (!view.Ready) await InitWebAsync(view);
        if (!view.Ready) return;
        var core = view.Web.CoreWebView2;

        // Lo rápido: si ya hay un chat con ese número, abrirlo con el buscador, sin recargar WhatsApp.
        if (WhatsAppLinks.TryGetSend(url, out string phone, out string text))
        {
            string result;
            try { result = await WhatsAppDom.TryOpenChatByPhoneAsync(core, phone); }
            catch { result = "error"; }
            if (result == "ok" && (text.Length == 0 || await WhatsAppDom.InsertAsync(core, text)))
            {
                LogLinkResult("abierto sin recargar");
                view.Web.Focus();
                Activate();
                return;
            }
            LogLinkResult("recarga (" + (result == "ok" ? "no se pudo pegar el mensaje" : result) + ")");
        }

        // Lo seguro: WhatsApp Web abre el chat al cargar la dirección (recarga la página).
        try { core.Navigate(url); } catch { }
        Activate();
#if DEBUG
        if (AppSettings.IsCustomRoot)
            File.AppendAllText(Path.Combine(AppSettings.Root, "debug-links.txt"), $"{view.Account.Name} | {url}\n");
#endif
    }

    /// <summary>
    /// Diagnóstico mínimo de cómo se abrió cada link (sin números, nombres ni mensajes), para poder
    /// ajustar la búsqueda si WhatsApp cambia su página. Guarda solo las últimas 100 líneas.
    /// </summary>
    static void LogLinkResult(string result)
    {
        try
        {
            string path = Path.Combine(AppSettings.Root, "links.log");
            var lines = File.Exists(path) ? File.ReadAllLines(path).TakeLast(99).ToList() : new List<string>();
            lines.Add($"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {result}");
            File.WriteAllLines(path, lines);
        }
        catch { }
    }

    /// <summary>Con varias cuentas, pregunta con cuál abrir el link (salvo que el usuario haya elegido una fija).</summary>
    AccountView? ChooseLinkAccount()
    {
        if (views.Count == 0) return null;
        if (views.Count == 1) return views[0];
        var saved = views.FirstOrDefault(v => v.Account.Id == settings.LinkAccountId);
        if (saved != null) return saved;

        var (account, remember) = AccountPicker.Ask(this, views.Select(v => v.Account).ToList(),
            current?.Account, rememberChecked: false);
        if (account == null) return null;
        if (remember)
        {
            settings.LinkAccountId = account.Id;
            settings.Save();
        }
        return views.FirstOrDefault(v => v.Account == account);
    }

    void ChooseLinkAccountFromMenu()
    {
        if (views.Count < 2)
        {
            MessageBox.Show(this, "Con una sola cuenta, los links de WhatsApp se abren siempre en esa cuenta.",
                "ChatLite", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var saved = views.FirstOrDefault(v => v.Account.Id == settings.LinkAccountId)?.Account;
        var (account, remember) = AccountPicker.Ask(this, views.Select(v => v.Account).ToList(),
            saved ?? current?.Account, rememberChecked: saved != null);
        if (account == null) return;
        settings.LinkAccountId = remember ? account.Id : null;
        settings.Save();
    }

    // ---------- Actualizaciones ----------

    async Task CheckForUpdatesAsync(bool manual)
    {
        updateTimer.Interval = (int)TimeSpan.FromHours(24).TotalMilliseconds;
        if (updating) return;

        UpdateChecker.Release? latest;
        try { latest = await UpdateChecker.GetLatestAsync(); }
        catch
        {
            if (manual)
                MessageBox.Show(this, "No se pudo buscar actualizaciones. Revisá tu conexión a internet y probá de nuevo.",
                    "ChatLite", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (latest == null || latest.Version <= UpdateChecker.Current)
        {
            availableUpdate = null;
            if (manual)
                MessageBox.Show(this, $"Ya tenés la última versión de ChatLite ({AppVersion}).",
                    "ChatLite", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        availableUpdate = latest;
        string v = latest.Version.ToString(3);
        versionLabel.Text = $"v{AppVersion}\n↑ {v}";
        versionLabel.ForeColor = Color.FromArgb(0, 168, 132);
        versionLabel.Cursor = Cursors.Hand;
        versionLabel.Height = LogicalToDeviceUnits(30);
        bottomPanel.Height = LogicalToDeviceUnits(58 + 40 + 40 + 40 + 30);
        tips.SetToolTip(versionLabel, $"Hay una versión nueva: {v}. Hacé clic para instalarla.");

        // Se pregunta una sola vez por versión (salvo que el usuario lo pida); el aviso queda en la barra.
        if (manual || updatePromptedFor != v)
        {
            updatePromptedFor = v;
            await OfferUpdateAsync(latest);
        }
    }

    async Task OfferUpdateAsync(UpdateChecker.Release release)
    {
        if (updating) return;
        string v = release.Version.ToString(3);
        if (!Visible) ShowFromTray();
        var answer = MessageBox.Show(this,
            $"Hay una versión nueva de ChatLite: {v} (tenés la {AppVersion}).\n\n" +
            "¿Querés descargarla e instalarla ahora? Tus cuentas vinculadas se conservan.",
            "Actualización disponible", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
        if (answer != DialogResult.Yes) return;

        if (release.DownloadUrl == null)
        {
            OpenExternal(release.PageUrl);
            return;
        }

        updating = true;
        string oldText = versionLabel.Text;
        versionLabel.Text = "Descargando…";
        try
        {
            string file = await UpdateChecker.DownloadAsync(release);
            // El actualizador pide confirmación, cierra ChatLite en orden y la vuelve a abrir.
            Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
        }
        catch
        {
            versionLabel.Text = oldText;
            var r = MessageBox.Show(this,
                "No se pudo descargar la actualización. ¿Querés abrir la página de descargas para bajarla a mano?",
                "ChatLite", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r == DialogResult.Yes) OpenExternal(release.PageUrl);
        }
        finally
        {
            updating = false;
        }
    }

    // ---------- Sugerencias con IA ----------

    bool ShowAiSettings()
    {
        using var f = new AiSettingsForm(settings);
        return f.ShowDialog(this) == DialogResult.OK;
    }

    // Las sugerencias se guardan por cuenta y por chat, solo en memoria (se borran al cerrar la app).
    // El panel siempre muestra las del chat que está abierto ahora.
    static string SuggestionKey(AccountView v, string chat) => v.Account.Id + "\u001f" + chat;

    /// <summary>El panel copia el tema de WhatsApp; si no se puede saber, el de Windows.</summary>
    void ApplyPanelTheme(bool? whatsAppDark)
    {
        suggestionPanel.ApplyTheme(whatsAppDark ?? WindowsUsesDarkTheme());
    }

    static bool WindowsUsesDarkTheme()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return false; }
    }

    void OpenSuggestions()
    {
        ApplyPanelTheme(null);
        suggestionPanel.Visible = true;
        aiButton.Selected = true;
        chatWatch.Start();
        _ = RefreshSuggestionPanelAsync(requestIfMissing: true);
    }

    void CloseSuggestions()
    {
        suggestionPanel.Visible = false;
        aiButton.Selected = false;
        chatWatch.Stop();
        shownSuggestionKey = null;
    }

    async Task RefreshSuggestionPanelAsync(bool requestIfMissing)
    {
        var view = current;
        if (view == null || !view.Ready)
        {
            suggestionPanel.ShowMessage("La cuenta todavía está cargando.", canRetry: false);
            return;
        }
        WhatsAppDom.ChatState state;
        try { state = await WhatsAppDom.ReadChatStateAsync(view.Web.CoreWebView2); }
        catch { state = new WhatsAppDom.ChatState("", null); }
        ApplyPanelTheme(state.Dark);
        if (view == current && suggestionPanel.Visible)
            ShowChatInPanel(view, state.Title, requestIfMissing);
    }

    void ShowChatInPanel(AccountView view, string chat, bool requestIfMissing)
    {
        if (chat.Length == 0)
        {
            shownSuggestionKey = null;
            suggestionPanel.ShowMessage("Abrí un chat en WhatsApp para ver sugerencias.", canRetry: false);
            return;
        }
        string key = SuggestionKey(view, chat);
        shownSuggestionKey = key;
        if (suggestionCache.TryGetValue(key, out var cached))
            suggestionPanel.ShowSuggestions(chat, cached.Items, cached.At);
        else if (suggestionsLoading.Contains(key))
            suggestionPanel.ShowLoading(chat);
        else if (requestIfMissing)
            _ = GenerateSuggestionsAsync();
        else
            suggestionPanel.ShowEmpty(chat);
    }

    /// <summary>Revisa si el usuario cambió de chat o de cuenta con el panel abierto.</summary>
    async Task WatchChatAsync()
    {
        var view = current;
        if (checkingChat || !suggestionPanel.Visible || view == null || !view.Ready) return;
        checkingChat = true;
        try
        {
            var state = await WhatsAppDom.ReadChatStateAsync(view.Web.CoreWebView2);
            ApplyPanelTheme(state.Dark);
            string chat = state.Title;
            string? key = chat.Length == 0 ? null : SuggestionKey(view, chat);
            if (view == current && suggestionPanel.Visible && key != shownSuggestionKey)
                ShowChatInPanel(view, chat, requestIfMissing: false);
        }
        catch { }
        finally { checkingChat = false; }
    }

    /// <summary>Pide sugerencias nuevas para el chat abierto (reemplaza las anteriores de ese chat).</summary>
    async Task GenerateSuggestionsAsync()
    {
        var view = current;
        if (view == null || !view.Ready) return;

        string? apiKey = settings.GetAiKey();
        if (apiKey == null)
        {
            if (!ShowAiSettings() || (apiKey = settings.GetAiKey()) == null)
            {
                await RefreshSuggestionPanelAsync(requestIfMissing: false);
                return;
            }
        }

        WhatsAppDom.ChatSnapshot? snap;
        try { snap = await WhatsAppDom.ReadOpenChatAsync(view.Web.CoreWebView2); }
        catch { snap = null; }
        if (snap == null || snap.Chat.Length == 0)
        {
            suggestionPanel.ShowMessage("Abrí un chat en WhatsApp para ver sugerencias.", canRetry: false);
            return;
        }

        string key = SuggestionKey(view, snap.Chat);
        if (snap.Messages.Count == 0)
        {
            if (shownSuggestionKey == key)
                suggestionPanel.ShowMessage("No encontré mensajes de texto en este chat.");
            return;
        }
        if (!suggestionsLoading.Add(key)) return; // ya se están pidiendo para este chat
        if (shownSuggestionKey == key) suggestionPanel.ShowLoading(snap.Chat);

        try
        {
            var list = await AiService.SuggestAsync(apiKey, snap.Chat, snap.Messages, view.Account.AiInstructions);
            var entry = new CachedSuggestions(list, DateTime.Now);
            suggestionCache[key] = entry;
            // Si el usuario se fue a otro chat mientras tanto, quedan guardadas para cuando vuelva.
            if (suggestionPanel.Visible && shownSuggestionKey == key)
                suggestionPanel.ShowSuggestions(snap.Chat, entry.Items, entry.At);
        }
        catch (Exception ex)
        {
            if (suggestionPanel.Visible && shownSuggestionKey == key)
                suggestionPanel.ShowMessage(AiService.Describe(ex));
        }
        finally
        {
            suggestionsLoading.Remove(key);
        }
    }

    async Task InsertSuggestionAsync(string text)
    {
        var view = current;
        if (view == null || !view.Ready) return;
        try
        {
            // Nunca pegar una respuesta en un chat distinto del que se está mostrando.
            string chat = await WhatsAppDom.ReadOpenChatTitleAsync(view.Web.CoreWebView2);
            if (chat.Length == 0 || SuggestionKey(view, chat) != shownSuggestionKey)
            {
                await RefreshSuggestionPanelAsync(requestIfMissing: false);
                return;
            }
            if (await WhatsAppDom.InsertAsync(view.Web.CoreWebView2, text))
            {
                view.Web.Focus();
                suggestionPanel.SetStatus("Lista en el chat: revisala y tocá Enter para enviarla.");
                return;
            }
        }
        catch { }

        try { Clipboard.SetText(text); } catch { }
        suggestionPanel.SetStatus("No pude pegarla sola, pero quedó copiada: pegala en el chat con Ctrl+V.");
    }

    void UpdateEmptyState()
    {
        emptyLabel.Text = views.Count == 0 ? "Agregá una cuenta con el botón +" : "Cargando…";
    }

    // ---------- Notificaciones y no leídos ----------

    void OnNotification(AccountView view, CoreWebView2NotificationReceivedEventArgs a)
    {
        a.Handled = true; // la mostramos nosotros, como notificación de Windows
        var n = a.Notification;
        try { n.ReportShown(); } catch { }

        bool userIsLooking = Visible && WindowState != FormWindowState.Minimized &&
                             ActiveForm == this && current == view;
        if (userIsLooking) return;

        string title = views.Count > 1 ? $"{view.Account.Name} · {n.Title}" : n.Title;
        string body = string.IsNullOrWhiteSpace(n.Body) ? "Nuevo mensaje" : n.Body;
        lastNotifiedAccountId = view.Account.Id;
        lastNotification = n;
        ShowBalloon(Truncate(title, 63), Truncate(body, 250), ToolTipIcon.None);
    }

    [GeneratedRegex(@"^\((\d+)\)")]
    private static partial Regex UnreadRegex();

    void OnTitleChanged(AccountView view)
    {
        var m = UnreadRegex().Match(view.Web.CoreWebView2.DocumentTitle ?? "");
        view.Unread = m.Success ? int.Parse(m.Groups[1].Value) : 0;
        view.Button.Badge = view.Unread;
        UpdateUnreadTotals();
    }

    void UpdateUnreadTotals()
    {
        int total = views.Sum(v => v.Unread);
        Text = total > 0 ? $"({total}) ChatLite" : "ChatLite";
        tray.Text = total > 0 ? $"ChatLite · {total} sin leer" : "ChatLite";
        tray.Icon = total > 0 ? AppIcons.TrayUnread : AppIcons.Tray;
        Icon = total > 0 ? AppIcons.WindowUnread : AppIcons.Window;
    }

    // ---------- Consumo ----------

    void UpdateStats()
    {
        if (env == null) return;
        try
        {
            var pids = env.GetProcessInfos().Select(p => p.ProcessId).Append(Environment.ProcessId);
            var (cpu, mem, count) = monitor.Sample(pids);
            statsLabel.Text = $"CPU {cpu:0}%\n{FormatMb(mem)}";
            statsLabel.ForeColor = cpu >= 30 ? Theme.Warn : Theme.Muted;
            tips.SetToolTip(statsLabel,
                $"Consumo total de ChatLite\nCPU: {cpu:0.0}%\nRAM: {mem / 1048576.0:0} MB en {count} procesos");
        }
        catch { }
    }

    static string FormatMb(long bytes) =>
        bytes >= 1024L * 1048576 ? $"{bytes / 1073741824.0:0.0} GB" : $"{bytes / 1048576.0:0} MB";

    // ---------- Utilidades ----------

    static bool IsWhatsAppUrl(string uri)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var u)) return true;
        if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) return true; // blob:, data:, about:
        string h = u.Host.ToLowerInvariant();
        return h == "whatsapp.com" || h.EndsWith(".whatsapp.com") || h == "whatsapp.net" || h.EndsWith(".whatsapp.net");
    }

    static void OpenExternal(string uri)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var u)) return;
        if (u.Scheme is not ("http" or "https" or "mailto" or "tel")) return;
        try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); } catch { }
    }

    static string Truncate(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";
}
