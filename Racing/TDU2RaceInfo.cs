using TDU2Editor.Formats;
using TDU2Editor.Racing;
using TDU2Editor.Vehicles;

namespace TDU2Editor.Racing
{
    /// <summary>Auswahlobjekt des Rennen-Fensters: ein geladenes Rennen mit ig2, Lizenz und Auto.</summary>
    public sealed class TDU2RaceInfo
    {
        public string File;
        public int SelectedCheckpoint = -1;
        public RaceDefinition Race;
        public Ige2File Ig2;
        public LicenseInfo License;
        public CarDatabase Cars;
        public string CarName = "";
        public string CarSticker;

        public void Set(string file, RaceDefinition race, Ige2File ig2, LicenseInfo license, CarDatabase cars)
        {
            File = file; Race = race; Ig2 = ig2; License = license; Cars = cars;
            CarName = race != null ? CarLabel(race.CarId) : "";
            CarSticker = null;
            if (race != null && cars != null && cars.ById.TryGetValue(race.CarId, out var c) && c.Raw != null)
            {
                var st = c.Raw.S("_sticker", "");
                if (!string.IsNullOrEmpty(st) && st != "##") CarSticker = st;
            }
        }

        public string CarLabel(int id)
        {
            if (Cars == null || id == 0 || !Cars.ById.TryGetValue(id, out var c)) return "";
            string ver = c.Raw != null ? c.Raw.S("_version_name", "") : "";
            return (c.Brand + " " + c.ModelName + " " + ver).Trim() + "  [" + c.FileName + "]";
        }
    }
}
