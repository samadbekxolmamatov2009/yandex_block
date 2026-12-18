using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace YandexBlock
{
    /// <summary>
    /// Foydalanuvchi sessiyasidagi yordamchi ("--agent"). Kompyuterga kirilganda avtomatik ishga tushadi
    /// (oyna ko'rinmaydi). Bloklash paytida sarlavhasida "Yandex O'yinlar" bor brauzer oynasini topsa,
    /// o'sha varaqni yopadi (Ctrl+W). Bu "+5 daqiqa" tugaganda ochiq qolgan o'yinni to'xtatish uchun kerak:
    /// brauzer siyosati faqat yangi ochilgan sahifalarni bloklaydi, ochiq sahifaga tegmaydi.
    /// </summary>
    public static class Agent
    {
        public const string MutexName = @"Local\YandexBlockAgent";

        private const int SW_RESTORE = 9;
        private const uint WM_CLOSE = 0x0010;
        private const byte VK_CONTROL = 0x11;
        private const byte VK_W = 0x57;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);
        [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint from, uint to, bool attach);
        [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();

        public static void Run()
        {
            using (var mutex = new Mutex(true, MutexName, out bool first))
            {
                if (!first) return; // allaqachon ishlab turibdi
                var lastTry = new Dictionary<IntPtr, DateTime>();
                while (true)
                {
                    Thread.Sleep(1500);
                    Status status = Status.Parse(Ipc.Send("STATUS", 1000));
                    if (status == null)
                    {
                        // Dastur o'chirib tashlangan bo'lsa, yordamchi ham to'xtaydi
                        try { if (!Installer.IsServiceInstalled()) return; } catch { }
                        continue;
                    }
                    if (!status.Blocking || status.GraceSeconds > 0) continue;

                    foreach (IntPtr hwnd in FindGameWindows())
                    {
                        if (lastTry.TryGetValue(hwnd, out DateTime t) && (DateTime.UtcNow - t).TotalSeconds < 3) continue;
                        lastTry[hwnd] = DateTime.UtcNow;
                        CloseGameTab(hwnd);
                    }
                    if (lastTry.Count > 100) lastTry.Clear();
                }
            }
        }

        public static bool IsRunning()
        {
            try
            {
                using (Mutex.OpenExisting(MutexName)) return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Faol varag'i Yandex O'yinlar bo'lgan brauzer oynalari.</summary>
        private static List<IntPtr> FindGameWindows()
        {
            var found = new List<IntPtr>();
            var names = new Dictionary<uint, string>();
            EnumWindows((hwnd, _) =>
            {
                if (!IsWindowVisible(hwnd) || !TitleMatches(hwnd)) return true;
                GetWindowThreadProcessId(hwnd, out uint pid);
                if (!names.TryGetValue(pid, out string name))
                {
                    try { using (var p = Process.GetProcessById((int)pid)) name = p.ProcessName.ToLowerInvariant(); }
                    catch { name = ""; }
                    names[pid] = name;
                }
                if (Array.IndexOf(Config.BrowserProcesses, name) >= 0) found.Add(hwnd);
                return true;
            }, IntPtr.Zero);
            return found;
        }

        private static bool TitleMatches(IntPtr hwnd)
        {
            int len = GetWindowTextLength(hwnd);
            if (len <= 0) return false;
            var sb = new StringBuilder(len + 1);
            GetWindowText(hwnd, sb, sb.Capacity);
            return Config.TitleIsGames(sb.ToString());
        }

        /// <summary>Oynani oldinga chiqarib Ctrl+W bosadi; varaq yopilmasa — butun oynani yopadi.</summary>
        private static void CloseGameTab(IntPtr hwnd)
        {
            try
            {
                if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);
                BringToFront(hwnd);
                Thread.Sleep(200);
                if (GetForegroundWindow() == hwnd)
                {
                    keybd_event(VK_CONTROL, 0, 0, UIntPtr.Zero);
                    keybd_event(VK_W, 0, 0, UIntPtr.Zero);
                    keybd_event(VK_W, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                    keybd_event(VK_CONTROL, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                    Thread.Sleep(800);
                }
                if (IsWindow(hwnd) && TitleMatches(hwnd)) PostMessage(hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }
            catch
            {
                // keyingi aylanishda yana urinib ko'riladi
            }
        }

        /// <summary>Windows boshqa dasturga oynani oldinga chiqarishni cheklaydi; faol oyna oqimiga ulanib chetlab o'tamiz.</summary>
        private static void BringToFront(IntPtr hwnd)
        {
            IntPtr fg = GetForegroundWindow();
            uint fgThread = GetWindowThreadProcessId(fg, out _);
            uint self = GetCurrentThreadId();
            bool attached = fgThread != 0 && fgThread != self && AttachThreadInput(self, fgThread, true);
            try
            {
                BringWindowToTop(hwnd);
                SetForegroundWindow(hwnd);
            }
            finally
            {
                if (attached) AttachThreadInput(self, fgThread, false);
            }
        }
    }
}
