using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Fuenfi
{
    static class Native
    {
        public static readonly bool IsWindows = Environment.OSVersion.Platform == PlatformID.Win32NT;

        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll")]
        static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);

        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        [DllImport("shell32.dll")]
        static extern int SHQueryUserNotificationState(out int state);

        [DllImport("user32.dll")]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);

        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr h);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr w, IntPtr l);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
        public static extern IntPtr SendMessageText(IntPtr hWnd, int msg, IntPtr w, string l);

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        /// <summary>Fenster nach vorn (oberste Ebene), ohne den Tastaturfokus zu stehlen.</summary>
        public static void TopmostNoActivate(IntPtr h)
        {
            if (!IsWindows) return;
            try
            {
                // HWND_TOPMOST, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE | SWP_SHOWWINDOW
                SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0040);
            }
            catch
            {
            }
        }

        public static double IdleSeconds()
        {
            if (!IsWindows) return 0;
            LASTINPUTINFO li = new LASTINPUTINFO();
            li.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
            if (!GetLastInputInfo(ref li)) return 0;
            uint now = unchecked((uint)Environment.TickCount);
            uint diff = unchecked(now - li.dwTime);
            return diff / 1000.0;
        }

        public static string WindowTitle(IntPtr h)
        {
            StringBuilder sb = new StringBuilder(512);
            GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }

        public static uint WindowPid(IntPtr h)
        {
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            return pid;
        }

        /// <summary>1 gesperrt/Bildschirmschoner, 2 Vollbild, 3 Direct3D-Vollbild, 4 Präsentation, 5 normal, 6 Ruhephase nach Installation, 7 Vollbild-App.</summary>
        public static int NotificationState()
        {
            if (!IsWindows) return 5;
            int s;
            if (SHQueryUserNotificationState(out s) != 0) return 5;
            return s;
        }

        public static void DragWindow(IntPtr handle)
        {
            if (!IsWindows) return;
            try
            {
                ReleaseCapture();
                SendMessage(handle, 0xA1, (IntPtr)2, IntPtr.Zero);   // WM_NCLBUTTONDOWN, HTCAPTION
            }
            catch
            {
            }
        }

        public static void SetCue(IntPtr textBox, string cue)
        {
            if (!IsWindows) return;
            try
            {
                SendMessageText(textBox, 0x1501, (IntPtr)1, cue);  // EM_SETCUEBANNER
            }
            catch
            {
            }
        }
    }

    /// <summary>Liest den PC-Zustand für die Engine.</summary>
    class WinContext : IContextSource
    {
        DateTime lastNotif = DateTime.MinValue, lastMic = DateTime.MinValue, lastCacheClear = DateTime.Now;
        int notifState = 5;
        List<string> micApps = new List<string>();
        readonly Dictionary<uint, string> procNames = new Dictionary<uint, string>();
        readonly int ownPid = Process.GetCurrentProcess().Id;

        public Snapshot Read(DateTime now)
        {
            Snapshot s = new Snapshot();
            if (!Native.IsWindows) return s;
            try { s.IdleSec = Native.IdleSeconds(); } catch { }
            try
            {
                IntPtr h = Native.GetForegroundWindow();
                s.Window = h.ToInt64();
                if (h != IntPtr.Zero)
                {
                    s.Title = Native.WindowTitle(h);
                    uint pid = Native.WindowPid(h);
                    s.App = pid == ownPid ? "fuenfi" : ProcName(pid);
                }
            }
            catch { }
            if ((now - lastNotif).TotalSeconds >= 5)
            {
                lastNotif = now;
                try { notifState = Native.NotificationState(); } catch { notifState = 5; }
            }
            switch (notifState)
            {
                case 1: s.Busy = true; s.BusyWhy = "Bildschirm gesperrt"; break;
                case 2: s.Busy = true; s.BusyWhy = "Vollbild"; break;
                case 3: s.Busy = true; s.BusyWhy = "Vollbild (Spiel oder Video)"; break;
                case 4: s.Busy = true; s.BusyWhy = "Präsentation"; break;
                case 7: s.Busy = true; s.BusyWhy = "Vollbild-App"; break;
            }
            if ((now - lastMic).TotalSeconds >= 10)
            {
                lastMic = now;
                try { micApps = MicUsers(); } catch { micApps = new List<string>(); }
            }
            s.MicApps = new List<string>(micApps);
            s.MicActive = micApps.Count > 0;
            if ((now - lastCacheClear).TotalMinutes > 10)
            {
                procNames.Clear();
                lastCacheClear = now;
            }
            return s;
        }

        string ProcName(uint pid)
        {
            string n;
            if (procNames.TryGetValue(pid, out n)) return n;
            try
            {
                using (Process p = Process.GetProcessById((int)pid)) n = p.ProcessName.ToLowerInvariant();
            }
            catch
            {
                n = "?";
            }
            procNames[pid] = n;
            return n;
        }

        /// <summary>
        /// Mikrofon in Benutzung? Windows vermerkt pro App LastUsedTimeStart/-Stop;
        /// Stop = 0 bedeutet „läuft gerade“ (Datenschutz-Protokoll, nur Lesezugriff).
        /// </summary>
        public static List<string> MicUsers()
        {
            List<string> r = new List<string>();
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone"))
            {
                if (k != null) Scan(k, 0, r);
            }
            return r;
        }

        static void Scan(RegistryKey k, int depth, List<string> result)
        {
            foreach (string n in k.GetSubKeyNames())
            {
                using (RegistryKey sk = k.OpenSubKey(n))
                {
                    if (sk == null) continue;
                    if (depth == 0 && n == "NonPackaged")
                    {
                        Scan(sk, 1, result);
                        continue;
                    }
                    object a = sk.GetValue("LastUsedTimeStart");
                    object b = sk.GetValue("LastUsedTimeStop");
                    if (a == null || b == null) continue;
                    if (ToLong(a) > 0 && ToLong(b) == 0)
                    {
                        string shortName = ShortName(n, depth == 1);
                        if (!result.Contains(shortName)) result.Add(shortName);
                    }
                }
            }
        }

        /// <summary>„C:#Programme#obs-studio#bin#64bit#obs64.exe“ → obs64, „MSTeams_8wekyb3d8bbwe“ → msteams.</summary>
        public static string ShortName(string key, bool nonPackaged)
        {
            string n = key;
            if (nonPackaged)
            {
                int i = n.LastIndexOf('#');
                if (i >= 0) n = n.Substring(i + 1);
                if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
            }
            else
            {
                int u = n.IndexOf('_');
                if (u > 0) n = n.Substring(0, u);
            }
            return n.ToLowerInvariant();
        }

        static long ToLong(object o)
        {
            try
            {
                if (o is long) return (long)o;
                if (o is int) return (int)o;
                byte[] arr = o as byte[];
                if (arr != null && arr.Length >= 8) return BitConverter.ToInt64(arr, 0);
                return Convert.ToInt64(o);
            }
            catch
            {
                return -1;
            }
        }
    }
}
