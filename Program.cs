namespace ChatLite;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        string suffix = AppSettings.InstanceSuffix;
        string mutexName = @"Local\ChatLite.SingleInstance" + suffix;
        string showEventName = @"Local\ChatLite.Show" + suffix;
        string exitEventName = @"Local\ChatLite.Exit" + suffix;
        string openEventName = @"Local\ChatLite.Open" + suffix;
        bool exitRequest = args.Any(a => a.Equals("--exit", StringComparison.OrdinalIgnoreCase));
        string? openLink = GetOpenLink(args);

        using var mutex = new Mutex(false, mutexName);
        bool isFirst;
        try { isFirst = mutex.WaitOne(0); }
        catch (AbandonedMutexException) { isFirst = true; } // la instancia anterior terminó de golpe

        if (!isFirst)
        {
            // "--exit": lo usa el instalador para pedirle a la app abierta que se cierre en orden
            // (guardando todo) y esperar a que termine. Devuelve 0 si se cerró.
            if (exitRequest)
                return RequestExitAndWait(mutex, exitEventName);

            // Un link de WhatsApp: se le pasa a la que ya está abierta para que lo abra.
            if (openLink != null && LinkInbox.Put(openLink))
            {
                try
                {
                    using var ev = EventWaitHandle.OpenExisting(openEventName);
                    ev.Set();
                    return 0;
                }
                catch { }
            }

            // Segunda apertura: se le pide a la que ya está abierta que se muestre.
            try
            {
                using var ev = EventWaitHandle.OpenExisting(showEventName);
                ev.Set();
            }
            catch { }
            return 0;
        }

        if (exitRequest)
        {
            mutex.ReleaseMutex(); // no estaba abierta: no hay nada que cerrar
            return 0;
        }

        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, showEventName);
        using var exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, exitEventName);
        using var openEvent = new EventWaitHandle(false, EventResetMode.AutoReset, openEventName);

        ApplicationConfiguration.Initialize();
        bool startInTray = openLink == null && args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
        var form = new MainForm(startInTray, openLink);

        ThreadPool.RegisterWaitForSingleObject(openEvent, (_, _) =>
        {
            try { form.BeginInvoke(form.ProcessLinkInbox); } catch { }
        }, null, Timeout.Infinite, false);

        ThreadPool.RegisterWaitForSingleObject(showEvent, (_, _) =>
        {
            try { form.BeginInvoke(form.ShowFromTray); } catch { }
        }, null, Timeout.Infinite, false);
        ThreadPool.RegisterWaitForSingleObject(exitEvent, (_, _) =>
        {
            try { form.BeginInvoke(form.ExitApp); } catch { }
        }, null, Timeout.Infinite, true);

        Application.Run(form);

        // Antes de soltar el mutex se espera a que el navegador interno termine de guardar
        // (sesiones de WhatsApp incluidas). Así el instalador nunca lo corta a mitad de una escritura.
        form.WaitForBrowserExit(TimeSpan.FromSeconds(20));
        mutex.ReleaseMutex();
        return 0;
    }

    /// <summary>"--open link" (así lo llama Windows al tocar un link whatsapp://) o un link suelto.</summary>
    static string? GetOpenLink(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].Equals("--open", StringComparison.OrdinalIgnoreCase))
                return i + 1 < args.Length ? args[i + 1] : null;
            if (WhatsAppLinks.ToWebUrl(args[i]) != null)
                return args[i];
        }
        return null;
    }

    static int RequestExitAndWait(Mutex mutex, string exitEventName)
    {
        try
        {
            using var ev = EventWaitHandle.OpenExisting(exitEventName);
            ev.Set();
        }
        catch
        {
            return 1; // versión vieja sin cierre ordenado
        }

        try
        {
            if (!mutex.WaitOne(TimeSpan.FromSeconds(30))) return 1;
        }
        catch (AbandonedMutexException) { }
        mutex.ReleaseMutex();
        return 0;
    }
}
