using System.IO;

namespace TDU2Editor.Services
{
    /// <summary>Dateioperationen mit Sicherungskopie.</summary>
    public static class FileUtil
    {
        /// <summary>Schreibt die Datei und legt beim Überschreiben zuerst eine .bak-Anlage an.</summary>
        public static void WriteAllWithBackup(string path, byte[] data)
        {
            if (File.Exists(path))
            {
                string bak = path + ".bak";
                File.Copy(path, bak, true);
            }
            File.WriteAllBytes(path, data);
        }
    }
}
