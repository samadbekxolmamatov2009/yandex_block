using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace YandexBlock
{
    /// <summary>
    /// yandex.com/games ni brauzer siyosatlari orqali bloklaydi (Chrome, Edge, Brave, Yandex Browser,
    /// Chromium — "URLBlocklist"; Firefox — "WebsiteFilter"). Faqat o'yinlar sahifasi bloklanadi,
    /// yandex.com ning qolgan qismi ochiq. Faqat o'zimiz qo'shgan qiymatlarga tegamiz.
    /// </summary>
    public static class Blocker
    {
        private static readonly string[] ChromiumPolicyKeys =
        {
            @"SOFTWARE\Policies\Google\Chrome",
            @"SOFTWARE\Policies\Microsoft\Edge",
            @"SOFTWARE\Policies\BraveSoftware\Brave",
            @"SOFTWARE\Policies\YandexBrowser",
            @"SOFTWARE\Policies\Chromium",
        };

        private const string FirefoxKey = @"SOFTWARE\Policies\Mozilla\Firefox";

        private static bool policiesChanged;

        [DllImport("userenv.dll", SetLastError = true)]
        private static extern bool RefreshPolicyEx(bool isMachine, uint options);

        private const uint RP_FORCE = 1;

        /// <param name="block">Yandex O'yinlar hozir bloklansinmi (Chromium brauzerlar uchun).</param>
        /// <param name="blocking">
        /// Bloklash rejimi yoqiqmi ("+5 daqiqa" paytida ham). Firefox siyosatlarni faqat ishga tushganda
        /// o'qiydi, shuning uchun unda "+5 daqiqa" ishlamaydi: bloklash rejimi yoqiq bo'lsa, doim bloklanadi.
        /// </param>
        public static void Apply(bool block, bool blocking)
        {
            policiesChanged = false;
            try { ApplyPolicies(block, blocking); } catch (Exception e) { Log.Write("policies: " + e.Message); }
            if (policiesChanged) NotifyPolicyChange();
        }

        /// <summary>Tekshiruv: Chrome ning URLBlocklist ro'yxatida (1, 2, 3...) yandex.com/games bormi.</summary>
        public static bool ChromePolicyBlocked()
        {
            try
            {
                using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey list = hklm.OpenSubKey(ChromiumPolicyKeys[0] + @"\URLBlocklist"))
                {
                    if (list == null) return false;
                    for (int i = 1; ; i++)
                    {
                        if (!(list.GetValue(i.ToString()) is string v)) return false;
                        if (string.Equals(v, Config.ChromiumBlockList[0], StringComparison.OrdinalIgnoreCase)) return true;
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        private static void ApplyPolicies(bool block, bool blocking)
        {
            using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            {
                foreach (string key in ChromiumPolicyKeys)
                {
                    using (RegistryKey root = block ? hklm.CreateSubKey(key) : hklm.OpenSubKey(key, true))
                    {
                        if (root != null) SetList(root, "URLBlocklist", Config.ChromiumBlockList, block);
                    }
                }

                using (RegistryKey ff = blocking ? hklm.CreateSubKey(FirefoxKey) : hklm.OpenSubKey(FirefoxKey, true))
                {
                    if (ff == null) return;
                    using (RegistryKey filter = blocking ? ff.CreateSubKey("WebsiteFilter") : ff.OpenSubKey("WebsiteFilter", true))
                    {
                        if (filter != null) SetList(filter, "Block", Config.FirefoxBlockList, blocking);
                    }
                }
            }
        }

        /// <summary>
        /// Brauzerlar ro'yxat siyosatini faqat 1, 2, 3... ketma-ket nomlangan qiymatlardan o'qiydi:
        /// ro'yxatni 1 dan oraliqsiz yozamiz, boshqa dasturlar qo'shgan qoidalar saqlanadi.
        /// </summary>
        private static void SetList(RegistryKey parent, string name, string[] items, bool block)
        {
            using (RegistryKey list = block ? parent.CreateSubKey(name) : parent.OpenSubKey(name, true))
            {
                if (list == null) return;
                var values = new Dictionary<string, string>();
                foreach (string valueName in list.GetValueNames())
                {
                    if (PolicyList.IsIndex(valueName)) values[valueName] = list.GetValue(valueName) as string ?? "";
                }
                List<string> wanted = PolicyList.Merge(values, items, block);
                if (PolicyList.IsWrittenAs(values, wanted)) return;

                policiesChanged = true;
                foreach (string valueName in values.Keys) list.DeleteValue(valueName, false);
                for (int i = 0; i < wanted.Count; i++)
                    list.SetValue((i + 1).ToString(), wanted[i], RegistryValueKind.String);
                Log.Write(name + ": " + (block ? "bloklandi" : "ochildi"));
            }
        }

        /// <summary>
        /// Chrome va Edge siyosatlarni registrdan faqat ishga tushganda, har 15 daqiqada yoki Windows
        /// "guruh siyosati yangilandi" signalini berganda qayta o'qiydi. Registrni o'zimiz o'zgartirganimiz
        /// uchun signalni o'zimiz chaqiramiz — shunda o'zgarish bir necha soniyada kuchga kiradi.
        /// </summary>
        private static void NotifyPolicyChange()
        {
            try
            {
                if (RefreshPolicyEx(true, RP_FORCE)) return;
                Log.Write("RefreshPolicyEx: " + Marshal.GetLastWin32Error());
            }
            catch (Exception e)
            {
                Log.Write("RefreshPolicyEx: " + e.Message);
            }
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("gpupdate.exe", "/target:computer /force")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                })?.Dispose();
            }
            catch (Exception e)
            {
                Log.Write("gpupdate: " + e.Message);
            }
        }
    }

    /// <summary>Oddiy jurnal: %ProgramData%\YandexBlock\log.txt (100 KB dan oshsa tozalanadi).</summary>
    public static class Log
    {
        private static readonly object Gate = new object();

        public static void Write(string message)
        {
            try
            {
                lock (Gate)
                {
                    string path = Path.Combine(Paths.DataDir, "log.txt");
                    if (File.Exists(path) && new FileInfo(path).Length > 100 * 1024) File.Delete(path);
                    File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + "\r\n");
                }
            }
            catch { /* jurnal yozilmasa ham ishlayveramiz */ }
        }
    }
}
