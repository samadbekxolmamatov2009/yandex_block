using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Windows.Forms;
using Microsoft.Win32;

namespace YandexBlock
{
    /// <summary>
    /// O'rnatish ("--install") va o'chirib tashlash ("--uninstall"). Ikkalasi ham administrator huquqida
    /// ishga tushiriladi (oyna buni UAC orqali so'raydi).
    /// </summary>
    public static class Installer
    {
        private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string AgentValue = "YandexBlockAgent";

        public static bool IsAdmin() =>
            new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

        public static bool IsServiceInstalled() =>
            ServiceController.GetServices().Any(s => s.ServiceName == Config.ServiceName);

        /// <summary>Ma'lumotlar papkasi: faqat SYSTEM va administratorlar o'qiy/yoza oladi.</summary>
        public static void EnsureDataDir()
        {
            var security = new DirectorySecurity();
            security.SetAccessRuleProtection(true, false);
            const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            foreach (var sid in new[] { WellKnownSidType.LocalSystemSid, WellKnownSidType.BuiltinAdministratorsSid })
            {
                security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid, null),
                    FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            }
            if (!Directory.Exists(Paths.DataDir)) Directory.CreateDirectory(Paths.DataDir, security);
            else Directory.SetAccessControl(Paths.DataDir, security);
        }

        /// <summary>Birinchi o'rnatishda: parol "hechkim", bloklash yoqilgan.</summary>
        public static State CreateDefaultState()
        {
            var state = new State { Blocking = true };
            state.SetPassword(Config.DefaultPassword);
            state.Save(Paths.StateFile);
            return state;
        }

        public static int Install()
        {
            if (!IsAdmin())
            {
                Error("O'rnatish uchun administrator huquqi kerak.");
                return 1;
            }
            try
            {
                EnsureDataDir();
                if (!File.Exists(Paths.StateFile)) CreateDefaultState();

                bool exists = IsServiceInstalled();

                // Avval faylni almashtiramiz (xizmat ishlab turgan holda), keyin xizmatni qayta ishga tushiramiz:
                // nusxalashda xato bo'lsa ham xizmat to'xtab qolmaydi.
                Directory.CreateDirectory(Paths.InstallDir);
                ReplaceInstalledExe();

                if (exists) StopService();

                string binPath = "\"\\\"" + Paths.InstalledExe + "\\\" --service\"";
                if (!exists)
                    Sc("create " + Config.ServiceName + " binPath= " + binPath + " start= auto DisplayName= \"" + Config.AppName + "\"");
                else
                    Sc("config " + Config.ServiceName + " binPath= " + binPath + " start= auto");
                Sc("description " + Config.ServiceName + " \"yandex.com/games (Yandex O'yinlar) ni bloklaydi. To'xtatish uchun Yandex Games Block dasturida parol kerak.\"");
                Sc("failure " + Config.ServiceName + " reset= 0 actions= restart/5000/restart/5000/restart/5000");

                using (var sc = new ServiceController(Config.ServiceName))
                {
                    sc.Start();
                    sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
                }

                // Yordamchi har bir foydalanuvchi kirganda ishga tushadi (ochiq o'yin varag'ini yopish uchun)
                using (RegistryKey run = Registry.LocalMachine.OpenSubKey(RunKey, true))
                    run?.SetValue(AgentValue, "\"" + Paths.InstalledExe + "\" --agent");

                CreateShortcut(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms));
                CreateShortcut(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));

                MessageBox.Show("Yandex Games Block o'rnatildi va Yandex O'yinlar bloklandi.\n\n"
                                + "Dasturni Ish stolidagi yoki Pusk menyusidagi \"Yandex Games Block\" yorlig'idan ochasiz.",
                    Config.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
            catch (Exception e)
            {
                TryStartService();
                Error("O'rnatishda xato: " + e.Message + "\n\nYandex Games Block oynalarini yoping va qayta urinib ko'ring.");
                return 1;
            }
        }

        public static int Uninstall()
        {
            if (!IsAdmin())
            {
                Error("O'chirib tashlash uchun administrator huquqi kerak.");
                return 1;
            }
            // Bloklash yoqiq bo'lsa, o'chirib tashlashga ruxsat yo'q: avval parol bilan o'chirish kerak.
            Status status = Status.Parse(Ipc.Send("STATUS"));
            bool blocking = status != null ? status.Blocking : (State.Load(Paths.StateFile)?.Blocking ?? false);
            if (blocking)
            {
                Error("Avval Yandex Games Block oynasida parol bilan bloklashni o'chiring.");
                return 1;
            }
            try
            {
                if (IsServiceInstalled())
                {
                    StopService();
                    Sc("delete " + Config.ServiceName);
                }
                Blocker.Apply(false, false);
                using (RegistryKey run = Registry.LocalMachine.OpenSubKey(RunKey, true))
                    run?.DeleteValue(AgentValue, false);
                CloseOtherWindows(Paths.InstalledExe); // yordamchi (--agent) jarayonlari ham yopiladi
                foreach (var folder in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.CommonDesktopDirectory })
                {
                    string lnk = Path.Combine(Environment.GetFolderPath(folder), Config.AppName + ".lnk");
                    if (File.Exists(lnk)) File.Delete(lnk);
                }
                if (Directory.Exists(Paths.DataDir)) Directory.Delete(Paths.DataDir, true);

                // Ishlab turgan .exe o'zini o'chira olmaydi: papkani bir necha soniyadan keyin cmd o'chiradi.
                Process.Start(new ProcessStartInfo("cmd.exe",
                    "/c ping 127.0.0.1 -n 4 > nul & rmdir /s /q \"" + Paths.InstallDir + "\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                });

                MessageBox.Show("Yandex Games Block o'chirib tashlandi.", Config.AppName,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
            catch (Exception e)
            {
                Error("O'chirishda xato: " + e.Message);
                return 1;
            }
        }

        /// <summary>
        /// Yangi .exe ni Program Files ga qo'yadi. Ishlab turgan .exe ni o'chirib bo'lmaydi, lekin
        /// nomini o'zgartirish mumkin: eskisini "YandexBlock.old.exe" qilib, yangisini joyiga nusxalaymiz.
        /// </summary>
        private static void ReplaceInstalledExe()
        {
            string current = Path.GetFullPath(Paths.CurrentExe);
            string target = Path.GetFullPath(Paths.InstalledExe);
            if (string.Equals(current, target, StringComparison.OrdinalIgnoreCase)) return;

            CloseOtherWindows(target);
            DeleteOldCopy();
            Exception last = null;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                try
                {
                    if (File.Exists(target))
                    {
                        string old = OldCopyPath;
                        if (File.Exists(old)) old = Path.Combine(Paths.InstallDir, "YandexBlock.old" + DateTime.Now.Ticks + ".exe");
                        File.Move(target, old);
                    }
                    File.Copy(current, target, true);
                    return;
                }
                catch (IOException e) { last = e; }
                catch (UnauthorizedAccessException e) { last = e; }
                System.Threading.Thread.Sleep(500);
            }
            throw last ?? new IOException("Faylni almashtirib bo'lmadi");
        }

        private static string OldCopyPath => Path.Combine(Paths.InstallDir, "YandexBlock.old.exe");

        /// <summary>Oldingi yangilashdan qolgan eski nusxalarni o'chiradi (ishlatilayotgan bo'lsa — keyinga qoladi).</summary>
        public static void DeleteOldCopy()
        {
            try
            {
                if (!Directory.Exists(Paths.InstallDir)) return;
                foreach (string f in Directory.GetFiles(Paths.InstallDir, "YandexBlock.old*.exe"))
                {
                    try { File.Delete(f); } catch { /* hali ishlatilmoqda */ }
                }
            }
            catch { }
        }

        /// <summary>O'rnatilgan nusxadan ochilgan Yandex Games Block oynalarini yopadi (xizmatga tegmaydi).</summary>
        private static void CloseOtherWindows(string installedExe)
        {
            int self = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcessesByName("YandexBlock"))
            {
                try
                {
                    if (p.Id == self || p.SessionId == 0) continue; // 0-sessiya — xizmatning o'zi
                    string path = p.MainModule?.FileName;
                    if (path != null && string.Equals(Path.GetFullPath(path), installedExe, StringComparison.OrdinalIgnoreCase))
                    {
                        p.CloseMainWindow();
                        if (!p.WaitForExit(2000)) p.Kill();
                    }
                }
                catch { /* boshqa foydalanuvchining jarayoni yoki allaqachon yopilgan */ }
                finally { p.Dispose(); }
            }
        }

        private static void TryStartService()
        {
            try
            {
                if (!IsServiceInstalled()) return;
                using (var sc = new ServiceController(Config.ServiceName))
                {
                    if (sc.Status == ServiceControllerStatus.Stopped) sc.Start();
                }
            }
            catch { }
        }

        private static void StopService()
        {
            using (var sc = new ServiceController(Config.ServiceName))
            {
                if (sc.Status != ServiceControllerStatus.Stopped && sc.Status != ServiceControllerStatus.StopPending)
                    sc.Stop();
                sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
            }
        }

        private static void Sc(string arguments)
        {
            var psi = new ProcessStartInfo("sc.exe", arguments)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
            };
            using (var p = Process.Start(psi))
            {
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0) throw new InvalidOperationException("sc " + arguments.Split(' ')[0] + ": " + output.Trim());
            }
        }

        private static void CreateShortcut(string folder)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic link = shell.CreateShortcut(Path.Combine(folder, Config.AppName + ".lnk"));
                link.TargetPath = Paths.InstalledExe;
                link.WorkingDirectory = Paths.InstallDir;
                link.Description = "Yandex O'yinlar ni bloklash";
                link.Save();
            }
            catch (Exception e)
            {
                Log.Write("shortcut: " + e.Message);
            }
        }

        private static void Error(string message) =>
            MessageBox.Show(message, Config.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
