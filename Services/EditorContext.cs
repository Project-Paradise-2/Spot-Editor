using System.IO;
using System.Text.Json;
using TDU2Editor.Racing;
using TDU2Editor.Vehicles;

namespace TDU2Editor.Services
{
    /// <summary>Zentraler Anwendungszustand: Bnk-Pfad, Katalog (Renn-Definitionen, Cars, Texte), Einstellungen.</summary>
    public sealed class EditorContext
    {
        public static EditorContext Instance { get; } = new EditorContext();

        public string BnkDir { get; private set; }
        public string Language = "us";
        public RaceRepository Repository { get; private set; }
        public CarDatabase Cars { get; private set; }

        public event Action<string> StatusChanged;
        public event Action<bool, string> BusyChanged;

        /// <summary>Alle ig2-Namen im Bnk (ohne .meta), alphabetisch – der Rennkatalog.</summary>
        public List<string> Ige2Names { get; } = new List<string>();

        public bool CatalogReady => Repository != null;

        public void ReportStatus(string msg) => StatusChanged?.Invoke(msg);
        public void ReportBusy(bool busy, string msg) => BusyChanged?.Invoke(busy, msg);

        // ---------------- Map calibration ----------------
        public sealed class MapCalib
        {
            public double X0, Z0;          // world coords of image top-left (SW-origin style)
            public double W = 43008, H = 36864;
        }
        public MapCalib IbizaMap { get; } = new MapCalib();
        public MapCalib HawaiiMap { get; } = new MapCalib { W = 67584, H = 55296 };
        public MapCalib CalibFor(int island) => island == 1 ? HawaiiMap : IbizaMap;

        // ---------------- Settings ----------------
        sealed class Settings
        {
            public string BnkDir { get; set; }
            public string Lang { get; set; }
            public double[] Ibiza { get; set; }   // [X0, Z0, W, H]
            public double[] Hawaii { get; set; }
        }

        static string SettingsPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TDU2Editor", "settings.json");

        public void LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsPath));
                    if (s != null)
                    {
                        if (BnkLocator.IsBnk(s.BnkDir)) BnkDir = s.BnkDir;
                        if (!string.IsNullOrEmpty(s.Lang)) Language = s.Lang;
                        ApplyCalib(IbizaMap, s.Ibiza);
                        ApplyCalib(HawaiiMap, s.Hawaii);
                    }
                }
            }
            catch { /* ignore settings */ }
            if (BnkDir == null) BnkDir = BnkLocator.Find();
        }

        static void ApplyCalib(MapCalib m, double[] a)
        {
            if (a == null || a.Length < 4) return;
            m.X0 = a[0]; m.Z0 = a[1]; m.W = a[2]; m.H = a[3];
        }

        static double[] ToArr(MapCalib m) => new[] { m.X0, m.Z0, m.W, m.H };

        public void SaveSettings()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
                File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new Settings
                {
                    BnkDir = BnkDir,
                    Lang = Language,
                    Ibiza = ToArr(IbizaMap),
                    Hawaii = ToArr(HawaiiMap),
                }, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { /* not critical */ }
        }

        public void SetBnkDir(string dir)
        {
            if (!BnkLocator.IsBnk(dir)) throw new DirectoryNotFoundException("Not a valid Bnk folder: " + dir);
            BnkDir = Path.GetFullPath(dir);
            Repository = null;
            SaveSettings();
        }

        // ---------------- Catalog ----------------
        public async Task EnsureCatalogAsync()
        {
            if (CatalogReady) return;
            if (BnkDir == null) { LoadSettings(); }
            if (BnkDir == null) { ReportStatus("No Bnk folder found — set path under Settings"); return; }

            ReportBusy(true, "Loading game data …");
            try
            {
                await Task.Run(() =>
                {
                    Repository = RaceRepository.Load(BnkDir);
                    string db = CarDatabase.FindDatabase(BnkDir);
                    Cars = db != null ? CarDatabase.Load(db) : new CarDatabase();
                    RaceTexts.Ensure(BnkDir, Language);

                    Ige2Names.Clear();
                    string ig2Dir = Path.Combine(BnkDir, "ig2");
                    if (Directory.Exists(ig2Dir))
                        foreach (var f in Directory.GetFiles(ig2Dir, "*.ig2"))
                            Ige2Names.Add(Path.GetFileNameWithoutExtension(f));
                    Ige2Names.Sort(StringComparer.OrdinalIgnoreCase);
                });
                ReportStatus($"Loaded: {Ige2Names.Count} ig2 files, {Repository.Database.Licenses.Count} licenses, {Cars.Cars.Count} cars");
            }
            catch (Exception ex)
            {
                ReportStatus("Load error: " + ex.Message);
            }
            finally { ReportBusy(false, CatalogReady ? "Ready" : "No data"); }
        }

        /// <summary>Rebuild the catalog (e.g. after path change).</summary>
        public async Task ReloadCatalogAsync()
        {
            Repository = null;
            Ige2Names.Clear();
            await EnsureCatalogAsync();
        }

        /// <summary>Prüft, ob eine ig2-Datei dazugehört (Dateiname in der DB).</summary>
        public LicenseInfo LicenseFor(string challengeName) => Repository?.LicenseFor(challengeName);
    }
}
