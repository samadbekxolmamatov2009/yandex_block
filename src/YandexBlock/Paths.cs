using System;
using System.IO;

namespace YandexBlock
{
    public static class Paths
    {
        public static string DataDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "YandexBlock");

        public static string StateFile => Path.Combine(DataDir, "state.txt");

        public static string InstallDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "YandexBlock");

        public static string InstalledExe => Path.Combine(InstallDir, "YandexBlock.exe");


        public static string CurrentExe => System.Reflection.Assembly.GetExecutingAssembly().Location;
    }
}
