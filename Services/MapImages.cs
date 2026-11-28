using System.IO;
using System.Windows.Media.Imaging;

namespace TDU2Editor.Services
{
    /// <summary>Lädt die Inselkarten (Docs\Hawaii.jpg / Docs\Ibiza.jpg) und cached sie.</summary>
    public static class MapImages
    {
        static BitmapImage _ibiza, _hawaii;
        static string _docsDir;

        public static string DocsDir
        {
            get
            {
                if (_docsDir != null) return _docsDir;
                foreach (var start in new[] { EditorContext.Instance.BnkDir, AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                {
                    var dir = start;
                    for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++, dir = Path.GetDirectoryName(dir))
                    {
                        var cand = Path.Combine(dir, "Docs");
                        if (File.Exists(Path.Combine(cand, "Hawaii.jpg")) || File.Exists(Path.Combine(cand, "Ibiza.jpg")))
                            return _docsDir = cand;
                    }
                }
                return _docsDir = "";
            }
        }

        public static BitmapImage ForIsland(int island)
        {
            if (island == 1) return _hawaii ??= Load("Hawaii.jpg");
            return _ibiza ??= Load("Ibiza.jpg");
        }

        static BitmapImage Load(string file)
        {
            string p = Path.Combine(DocsDir, file);
            if (!File.Exists(p)) return null;
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.UriSource = new Uri(p);
            img.EndInit();
            img.Freeze();
            return img;
        }
    }
}
