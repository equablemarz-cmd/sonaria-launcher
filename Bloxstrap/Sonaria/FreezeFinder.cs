using System.Runtime.InteropServices;

namespace Bloxstrap.Sonaria
{
    /// <summary>
    /// Finds out what is behind Roblox freezing, by writing down what the PC was doing at the moment it froze.
    ///
    /// Four times a second it asks Roblox's window for an empty reply (the same check Windows itself uses to
    /// decide a program is "Not Responding"); Roblox answers that in well under a millisecond whenever it is
    /// running. When no answer comes for half a second or more, it notes in the KoStrap log:
    ///  - how long the freeze lasted;
    ///  - whether Roblox was busy working through it or sitting waiting (how much processor time it used);
    ///  - Roblox's memory before and after, and how much memory the PC had free;
    ///  - which other programs used the most processor time during it, and any that started during it;
    ///  - any window that came to the front around it (by program name only, never window titles);
    ///  - whether KoStrap itself was held up too, which would mean the whole PC stalled and not just Roblox.
    /// Nothing is sent anywhere: it only ever writes to the log file on this PC.
    /// </summary>
    public sealed class FreezeFinder : IDisposable
    {
        private const string LOG_IDENT = "FreezeFinder";

        private const int CheckEveryMs = 250;
        private const int AnswerWithinMs = 200;
        private const double ReportFromSeconds = 0.5;
        private const int GiveUpAfterSeconds = 120;
        private const int ForegroundKept = 40;

        private const uint WM_NULL = 0x0000;
        private const uint WM_QUIT = 0x0012;
        private const uint SMTO_NORMAL = 0x0000;
        private const int ERROR_TIMEOUT = 1460;
        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;

        private readonly int _robloxPid;
        private readonly CancellationTokenSource _cts = new();

        private Thread? _checkThread;
        private Thread? _foregroundThread;
        private volatile uint _foregroundThreadId;
        private WinEventDelegate? _foregroundCallback;

        private readonly object _lock = new();
        private readonly List<(DateTime When, string What)> _foreground = new();

        private int _freezes;
        private int _freezesWaiting;
        private int _freezesWorking;
        private int _wholePcStalls;
        private double _longest;
        private readonly Dictionary<string, int> _busiestTally = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<int, int> _secondTally = new();

        private bool _disposed;

        public FreezeFinder(int robloxPid)
        {
            _robloxPid = robloxPid;
        }

        public void Start()
        {
            _foregroundThread = new Thread(ForegroundLoop)
            {
                IsBackground = true,
                Name = "FreezeFinder.Foreground"
            };
            _foregroundThread.Start();

            _checkThread = new Thread(CheckLoop)
            {
                IsBackground = true,
                Name = "FreezeFinder",
                // the watcher as a whole runs below normal priority; this thread doesn't, so that it isn't
                // the thing being held up when it times how long Roblox took to answer
                Priority = ThreadPriority.Highest
            };
            _checkThread.Start();

            App.Logger.WriteLine(LOG_IDENT, "Watching for Roblox freezing (half a second or longer)");
        }

        private void CheckLoop()
        {
            var token = _cts.Token;
            IntPtr window = IntPtr.Zero;

            try
            {
                while (!token.IsCancellationRequested)
                {
                    if (window == IntPtr.Zero || !IsWindow(window))
                    {
                        window = FindRobloxWindow();

                        if (window == IntPtr.Zero)
                        {
                            token.WaitHandle.WaitOne(1000);
                            continue;
                        }
                    }

                    DateTime sentUtc = DateTime.UtcNow;
                    long sentTicks = Stopwatch.GetTimestamp();

                    if (!Answers(window, AnswerWithinMs, out bool windowGone))
                    {
                        if (windowGone)
                        {
                            window = IntPtr.Zero;
                            continue;
                        }

                        // a minimised Roblox can be slow to answer without anything being wrong
                        if (!IsIconic(window))
                            FollowFreeze(window, sentUtc, sentTicks, token);
                    }

                    long before = Stopwatch.GetTimestamp();
                    token.WaitHandle.WaitOne(CheckEveryMs);
                    double slept = MsSince(before);

                    // a 250 ms wait that took over a second and a half means this program wasn't being run either
                    if (slept > CheckEveryMs + 1250 && !token.IsCancellationRequested)
                    {
                        _wholePcStalls++;
                        App.Logger.WriteLine(LOG_IDENT, $"KoStrap itself was held up for {slept / 1000:0.0}s at {Clock(DateTime.UtcNow.AddMilliseconds(-slept))}, so the whole PC stalled there, not just Roblox");
                    }
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Stopped watching for freezes after an error");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        /// <summary>
        /// Roblox didn't answer in time: take a look at the PC straight away, then keep asking until Roblox
        /// answers again, and write down what happened.
        /// </summary>
        private void FollowFreeze(IntPtr window, DateTime sentUtc, long sentTicks, CancellationToken token)
        {
            bool inFront = GetForegroundWindow() == window;
            var before = Snapshot();
            double longestOwnDelay = 0;
            bool answered = false;
            bool gone = false;

            while (!token.IsCancellationRequested)
            {
                long askedAt = Stopwatch.GetTimestamp();

                if (Answers(window, 100, out gone))
                {
                    answered = true;
                    break;
                }

                if (gone)
                    break;

                // asking takes 100 ms when Roblox doesn't answer; anything far beyond that is this program being held up
                double took = MsSince(askedAt);
                longestOwnDelay = Math.Max(longestOwnDelay, took - 100);

                if (MsSince(sentTicks) / 1000 > GiveUpAfterSeconds)
                    break;
            }

            if (token.IsCancellationRequested || gone)
                return;

            double seconds = MsSince(sentTicks) / 1000;

            if (answered && seconds < ReportFromSeconds)
                return;

            if (IsIconic(window))
                return;

            var after = Snapshot();

            // windows often swap places just as a freeze ends, so wait a moment before reading off what came to the front
            token.WaitHandle.WaitOne(2000);

            Report(sentUtc, seconds, answered, inFront, before, after, longestOwnDelay);
        }

        private void Report(DateTime startUtc, double seconds, bool answered, bool inFront, Dictionary<int, ProcessSample> before, Dictionary<int, ProcessSample> after, double longestOwnDelayMs)
        {
            var parts = new List<string>();

            _freezes++;
            _longest = Math.Max(_longest, seconds);

            int second = (int)Math.Floor(startUtc.Second + startUtc.Millisecond / 1000.0) % 30;
            _secondTally[second] = _secondTally.GetValueOrDefault(second) + 1;

            string length = answered ? $"{seconds:0.0}s" : $"over {GiveUpAfterSeconds}s (still frozen, stopped timing)";

            // Roblox itself: working or waiting?
            double sampled = 0;
            string robloxState = "Roblox's processor time couldn't be read";

            if (before.TryGetValue(_robloxPid, out var rBefore) && after.TryGetValue(_robloxPid, out var rAfter))
            {
                sampled = Math.Max(0.05, (rAfter.Taken - rBefore.Taken).TotalSeconds);
                double cpu = (rAfter.CpuMs - rBefore.CpuMs) / 1000.0;
                double cores = cpu / sampled;

                if (cpu >= 0 && rBefore.CpuMs >= 0)
                {
                    if (cores >= 0.6)
                    {
                        _freezesWorking++;
                        robloxState = $"Roblox was busy working through it ({cores * 100:0}% of a core)";
                    }
                    else
                    {
                        _freezesWaiting++;
                        robloxState = $"Roblox was waiting on something, not working ({cores * 100:0}% of a core)";
                    }
                }

                robloxState += $", its memory {rBefore.WorkingSetMb:0} MB to {rAfter.WorkingSetMb:0} MB";
            }

            parts.Add(inFront ? "Roblox was the window in front" : "another window was in front");
            parts.Add(robloxState);
            parts.Add($"{FreeMemoryGb():0.0} GB of memory free");

            // everything else that was busy
            var busy = new List<(string Name, double Cpu)>();

            foreach (var (pid, now) in after)
            {
                if (pid == _robloxPid || pid == 0 || pid == Environment.ProcessId)
                    continue;

                if (!before.TryGetValue(pid, out var then) || then.CpuMs < 0 || now.CpuMs < 0)
                    continue;

                double used = (now.CpuMs - then.CpuMs) / 1000.0;

                if (used >= 0.05)
                    busy.Add((now.Name, used));
            }

            var top = busy
                .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => (Name: g.Key, Cpu: g.Sum(x => x.Cpu)))
                .OrderByDescending(x => x.Cpu)
                .Take(5)
                .ToList();

            if (top.Count == 0)
            {
                parts.Add("no other program was busy");
            }
            else
            {
                parts.Add("busiest other programs: " + String.Join(", ", top.Select(x => $"{x.Name} {x.Cpu:0.00}s")));
                _busiestTally[top[0].Name] = _busiestTally.GetValueOrDefault(top[0].Name) + 1;
            }

            // programs that started while it was frozen
            var started = after
                .Where(x => !before.ContainsKey(x.Key))
                .Select(x => x.Value.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            parts.Add(started.Count == 0 ? "nothing started" : "started during it: " + String.Join(", ", started));

            // windows that came to the front from a second before it to two seconds after
            DateTime from = startUtc.AddSeconds(-1);
            DateTime to = startUtc.AddSeconds(seconds + 2);
            List<string> fronts;

            lock (_lock)
                fronts = _foreground.Where(x => x.When >= from && x.When <= to).Select(x => $"{x.What} at {Clock(x.When)}").ToList();

            parts.Add(fronts.Count == 0 ? "no window came to the front" : "came to the front: " + String.Join(", ", fronts));

            if (longestOwnDelayMs > 1000)
                parts.Add($"KoStrap was held up too (for up to {longestOwnDelayMs / 1000:0.0}s), so the whole PC stalled");
            else
                parts.Add("KoStrap kept running normally, so only Roblox stalled");

            App.Logger.WriteLine(LOG_IDENT, $"Roblox froze for {length} at {Clock(startUtc)}: " + String.Join("; ", parts));
        }

        private sealed class ProcessSample
        {
            public string Name = "";
            public double CpuMs = -1;
            public double WorkingSetMb;
            public DateTime Taken;
        }

        /// <summary>
        /// Processor time used so far by every program this account is allowed to look at. Programs that
        /// can't be looked at are left out. Taken only when Roblox has frozen, never while it's running fine.
        /// </summary>
        private static Dictionary<int, ProcessSample> Snapshot()
        {
            var result = new Dictionary<int, ProcessSample>();
            DateTime taken = DateTime.UtcNow;

            Process[] processes;

            try
            {
                processes = Process.GetProcesses();
            }
            catch
            {
                return result;
            }

            foreach (var process in processes)
            {
                try
                {
                    var sample = new ProcessSample
                    {
                        Name = process.ProcessName,
                        WorkingSetMb = process.WorkingSet64 / 1048576.0,
                        Taken = taken
                    };

                    try
                    {
                        sample.CpuMs = process.TotalProcessorTime.TotalMilliseconds;
                    }
                    catch
                    {
                        // protected or system program
                    }

                    result[process.Id] = sample;
                }
                catch
                {
                    // it closed while being looked at
                }
                finally
                {
                    process.Dispose();
                }
            }

            return result;
        }

        private IntPtr FindRobloxWindow()
        {
            IntPtr found = IntPtr.Zero;

            EnumWindows((hwnd, _) =>
            {
                GetWindowThreadProcessId(hwnd, out uint pid);

                if (pid != _robloxPid || !IsWindowVisible(hwnd) || GetWindow(hwnd, 4 /* GW_OWNER */) != IntPtr.Zero)
                    return true;

                found = hwnd;
                return false;
            }, IntPtr.Zero);

            return found;
        }

        private static bool Answers(IntPtr window, int withinMs, out bool windowGone)
        {
            windowGone = false;

            IntPtr ok = SendMessageTimeout(window, WM_NULL, IntPtr.Zero, IntPtr.Zero, SMTO_NORMAL, (uint)withinMs, out _);

            if (ok != IntPtr.Zero)
                return true;

            int error = Marshal.GetLastWin32Error();

            if (error != ERROR_TIMEOUT && error != 0)
                windowGone = !IsWindow(window);

            return false;
        }

        private void ForegroundLoop()
        {
            try
            {
                _foregroundThreadId = GetCurrentThreadId();
                _foregroundCallback = OnForeground;

                IntPtr hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _foregroundCallback, 0, 0, WINEVENT_OUTOFCONTEXT);

                if (hook == IntPtr.Zero)
                {
                    App.Logger.WriteLine(LOG_IDENT, "Could not watch which window is in front, carrying on without it");
                    return;
                }

                while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
                {
                    TranslateMessage(ref msg);
                    DispatchMessage(ref msg);
                }

                UnhookWinEvent(hook);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private void OnForeground(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            try
            {
                if (hwnd == IntPtr.Zero)
                    return;

                GetWindowThreadProcessId(hwnd, out uint pid);

                var cls = new StringBuilder(64);
                GetClassName(hwnd, cls, cls.Capacity);

                string name;

                if (pid == _robloxPid)
                {
                    name = "Roblox";
                }
                else
                {
                    try
                    {
                        using var process = Process.GetProcessById((int)pid);
                        name = process.ProcessName;
                    }
                    catch
                    {
                        name = $"pid {pid}";
                    }
                }

                string what = cls.Length > 0 ? $"{name} ({cls})" : name;

                lock (_lock)
                {
                    _foreground.Add((DateTime.UtcNow, what));

                    if (_foreground.Count > ForegroundKept)
                        _foreground.RemoveAt(0);
                }
            }
            catch
            {
                // a window that closed straight away
            }
        }

        private static double FreeMemoryGb()
        {
            var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            return GlobalMemoryStatusEx(ref status) ? status.ullAvailPhys / 1073741824.0 : -1;
        }

        private static double MsSince(long timestamp) => (Stopwatch.GetTimestamp() - timestamp) * 1000.0 / Stopwatch.Frequency;

        private static string Clock(DateTime utc) => utc.ToString("HH:mm:ss.f", CultureInfo.InvariantCulture);

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _cts.Cancel();

            if (_foregroundThreadId != 0)
                PostThreadMessage(_foregroundThreadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);

            _checkThread?.Join(1500);

            if (_freezes == 0)
            {
                App.Logger.WriteLine(LOG_IDENT, "Summary: Roblox didn't freeze for half a second or longer this session");
            }
            else
            {
                string busiest = _busiestTally.Count == 0
                    ? "no other program stood out"
                    : "busiest other program most often: " + String.Join(", ", _busiestTally.OrderByDescending(x => x.Value).Take(3).Select(x => $"{x.Key} ({x.Value}x)"));

                string seconds = String.Join(", ", _secondTally.OrderByDescending(x => x.Value).Take(4).Select(x => $":{x.Key:00}/:{x.Key + 30:00} ({x.Value}x)"));

                App.Logger.WriteLine(LOG_IDENT, $"Summary: {_freezes} freeze(s), longest {_longest:0.0}s; Roblox was waiting in {_freezesWaiting} and working in {_freezesWorking}; the whole PC stalled {_wholePcStalls} time(s) outside them; {busiest}; most common start times past the minute: {seconds}");
            }

            _cts.Dispose();
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        private delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
            public uint lPrivate;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        [DllImport("user32.dll")]
        private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
    }
}
