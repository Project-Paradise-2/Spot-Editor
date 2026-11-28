using System.IO;

namespace TDU2Editor.Services
{
    /// <summary>Sucht das Bnk-Verzeichnis der Spieldaten (Euro/Bnk) automatisch oder aus den Einstellungen.</summary>
    public static class BnkLocator
    {
        static readonly string[] Relative =
        {
            @"Euro\Bnk",
            @"Client\Assets\StreamingAssets\Euro\Bnk",
            @"Client\StreamingAssets\Euro\Bnk",
            @"StreamingAssets\Euro\Bnk",
        };

        public static bool IsBnk(string dir)
        {
            try
            {
                return !string.IsNullOrEmpty(dir) && Directory.Exists(dir) &&
                       (Directory.Exists(Path.Combine(dir, "ig2")) || File.Exists(Path.Combine(dir, "scenarics", "spotworld.bin")));
            }
            catch { return false; }
        }

        /// <summary>Hinweis (Ordner) oder automatische Suche abwärts bis auf die Wurzel.</summary>
        public static string Find(string hint = null)
        {
            if (IsBnk(hint)) return Path.GetFullPath(hint);
            foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                var dir = start;
                for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++, dir = Path.GetDirectoryName(dir))
                    foreach (var rel in Relative)
                    {
                        var cand = Path.Combine(dir, rel);
                        if (IsBnk(cand)) return Path.GetFullPath(cand);
                    }
            }
            return null;
        }
    }
}
