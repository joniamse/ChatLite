using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ChatLite;

/// <summary>
/// Mide CPU y RAM de la app completa: el proceso propio más todos los procesos de WebView2
/// (navegador, renderizadores, utilidades). La RAM es el "conjunto de trabajo privado",
/// el mismo número que muestra el Administrador de tareas.
/// </summary>
public sealed class ResourceMonitor
{
    readonly Dictionary<int, long> lastCpuTicks = new();
    readonly Stopwatch clock = Stopwatch.StartNew();
    TimeSpan lastSample;

    public (double CpuPercent, long MemoryBytes, int ProcessCount) Sample(IEnumerable<int> pids)
    {
        var now = clock.Elapsed;
        double wallTicks = (now - lastSample).Ticks;
        lastSample = now;

        long cpuDelta = 0, memory = 0;
        int count = 0;
        var seen = new HashSet<int>();

        foreach (int pid in pids)
        {
            if (!seen.Add(pid)) continue;
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | PROCESS_VM_READ, false, pid);
            if (h == IntPtr.Zero) h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) continue;
            try
            {
                count++;
                if (GetProcessTimes(h, out _, out _, out long kernel, out long user))
                {
                    long total = kernel + user;
                    if (lastCpuTicks.TryGetValue(pid, out long prev) && total >= prev)
                        cpuDelta += total - prev;
                    lastCpuTicks[pid] = total;
                }
                memory += GetPrivateWorkingSet(h);
            }
            finally { CloseHandle(h); }
        }

        foreach (int gone in lastCpuTicks.Keys.Where(k => !seen.Contains(k)).ToList())
            lastCpuTicks.Remove(gone);

        double cpu = wallTicks > 0 ? cpuDelta / wallTicks / Environment.ProcessorCount * 100.0 : 0;
        return (Math.Clamp(cpu, 0, 100), memory, count);
    }

    static long GetPrivateWorkingSet(IntPtr h)
    {
        var c = new PROCESS_MEMORY_COUNTERS_EX2();
        uint size = (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS_EX2>();
        c.cb = size;
        if (GetProcessMemoryInfo(h, ref c, size))
            return (long)c.PrivateWorkingSetSize;

        // Windows sin la estructura EX2: se usa el conjunto de trabajo total.
        uint legacy = size - 16;
        c = new PROCESS_MEMORY_COUNTERS_EX2 { cb = legacy };
        return GetProcessMemoryInfo(h, ref c, legacy) ? (long)c.WorkingSetSize : 0;
    }

    const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    const uint PROCESS_VM_READ = 0x0010;

    [StructLayout(LayoutKind.Sequential)]
    struct PROCESS_MEMORY_COUNTERS_EX2
    {
        public uint cb;
        public uint PageFaultCount;
        public nuint PeakWorkingSetSize;
        public nuint WorkingSetSize;
        public nuint QuotaPeakPagedPoolUsage;
        public nuint QuotaPagedPoolUsage;
        public nuint QuotaPeakNonPagedPoolUsage;
        public nuint QuotaNonPagedPoolUsage;
        public nuint PagefileUsage;
        public nuint PeakPagefileUsage;
        public nuint PrivateUsage;
        public ulong PrivateWorkingSetSize;
        public ulong SharedCommitUsage;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, bool inheritHandle, int processId);

    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll")]
    static extern bool GetProcessTimes(IntPtr handle, out long creation, out long exit, out long kernel, out long user);

    [DllImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo")]
    static extern bool GetProcessMemoryInfo(IntPtr handle, ref PROCESS_MEMORY_COUNTERS_EX2 counters, uint cb);
}
