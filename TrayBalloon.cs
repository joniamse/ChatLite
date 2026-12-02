using System.Reflection;
using System.Runtime.InteropServices;

namespace ChatLite;

/// <summary>
/// Notificación de la bandeja sin sonido. NotifyIcon.ShowBalloonTip no permite quitar el sonido,
/// así que se envía la misma notificación por Shell_NotifyIcon con la marca NIIF_NOSOUND,
/// usando la ventana y el id internos del NotifyIcon (así el clic sigue llegando a BalloonTipClicked).
/// Si no se pudiera, devuelve false y se usa la notificación normal.
/// </summary>
static class TrayBalloon
{
    static readonly FieldInfo[] Fields =
        typeof(NotifyIcon).GetFields(BindingFlags.NonPublic | BindingFlags.Instance);

    static readonly FieldInfo? WindowField =
        Fields.FirstOrDefault(f => typeof(NativeWindow).IsAssignableFrom(f.FieldType));

    static readonly FieldInfo? IdField =
        Fields.FirstOrDefault(f => (f.FieldType == typeof(uint) || f.FieldType == typeof(int)) &&
                                   f.Name.TrimStart('_').Equals("id", StringComparison.OrdinalIgnoreCase));

    public static bool IsSupported => WindowField != null && IdField != null;

    public static bool TryShowSilent(NotifyIcon icon, string title, string text, ToolTipIcon tipIcon)
    {
        try
        {
            if (WindowField?.GetValue(icon) is not NativeWindow window || window.Handle == IntPtr.Zero) return false;
            uint id;
            switch (IdField?.GetValue(icon))
            {
                case uint u: id = u; break;
                case int i: id = (uint)i; break;
                default: return false;
            }

            var data = new NOTIFYICONDATAW
            {
                cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
                hWnd = window.Handle,
                uID = id,
                uFlags = NIF_INFO,
                szTip = "",
                szInfo = text,
                szInfoTitle = title,
                uTimeoutOrVersion = 5000,
                dwInfoFlags = (uint)tipIcon | NIIF_NOSOUND,
            };
            return Shell_NotifyIconW(NIM_MODIFY, ref data);
        }
        catch
        {
            return false;
        }
    }

    const uint NIM_MODIFY = 1;
    const uint NIF_INFO = 0x10;
    const uint NIIF_NOSOUND = 0x10;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern bool Shell_NotifyIconW(uint message, ref NOTIFYICONDATAW data);
}
