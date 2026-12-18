namespace YandexBlock
{
    /// <summary>Barcha sozlamalar bir joyda.</summary>
    public static class Config
    {
        public const string AppName = "Yandex Games Block";
        public const string ServiceName = "YandexBlock";
        public const string PipeName = "YandexBlockPipe";

        /// <summary>O'rnatilganda avtomatik qo'yiladigan parol.</summary>
        public const string DefaultPassword = "hechkim";

        /// <summary>"+5 daqiqa": bir martada necha daqiqa ochiladi.</summary>
        public const int GraceMinutes = 5;

        /// <summary>"+5 daqiqa": kuniga necha marta.</summary>
        public const int GracePerDay = 4;

        /// <summary>Parol necha marta noto'g'ri kiritilsa kutish boshlanadi.</summary>
        public const int MaxWrongTries = 5;
        public const int LockoutSeconds = 30;

        /// <summary>
        /// Chrome / Edge / Brave / Yandex Browser "URLBlocklist" qoidalari. "sayt/yo'l" ko'rinishidagi qoida
        /// faqat shu yo'lni bloklaydi: yandex.com ning qolgan qismi (qidiruv, pochta) ochiq qoladi.
        /// games.s3.yandex.net — o'yinlarning o'zi yuklanadigan manzil.
        /// </summary>
        public static readonly string[] ChromiumBlockList =
        {
            "yandex.com/games", "yandex.ru/games", "yandex.uz/games",
            "yandex.kz/games", "yandex.by/games", "yandex.com.tr/games",
            "games.s3.yandex.net",
        };

        /// <summary>Firefox "WebsiteFilter" qoidalari.</summary>
        public static readonly string[] FirefoxBlockList =
        {
            "*://yandex.com/games*", "*://*.yandex.com/games*",
            "*://yandex.ru/games*", "*://*.yandex.ru/games*",
            "*://yandex.uz/games*", "*://*.yandex.uz/games*",
            "*://yandex.kz/games*", "*://yandex.by/games*", "*://yandex.com.tr/games*",
            "*://*.games.s3.yandex.net/*",
        };

        /// <summary>
        /// Yandex O'yinlar sahifalari sarlavhasida uchraydigan so'zlar. Bloklash paytida shunday sarlavhali
        /// brauzer oynasi ko'rinsa (masalan, "+5 daqiqa" tugaganda ochiq qolgan o'yin), u yopiladi.
        /// </summary>
        public static readonly string[] GamesTitleKeywords =
        {
            "Яндекс Игры", "Яндекс Игр", "Yandex Games", "Yandex O'yinlar", "Yandex Oʻyinlar",
            "Яндекс Ойындар", "Yandex Oyunlar", "Яндекс Гульні", "Яндекс Ігри",
        };

        /// <summary>Kuzatiladigan brauzer jarayonlari.</summary>
        public static readonly string[] BrowserProcesses =
        {
            "chrome", "msedge", "firefox", "brave", "browser", "opera", "vivaldi", "chromium", "yandex",
        };

        /// <summary>Brauzer oynasi sarlavhasi Yandex O'yinlar sahifasiga tegishlimi.</summary>
        public static bool TitleIsGames(string title)
        {
            if (string.IsNullOrEmpty(title)) return false;
            foreach (string k in GamesTitleKeywords)
            {
                if (title.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }
    }
}
