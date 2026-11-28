using System.IO;
using TDU2Editor.Formats;

namespace TDU2Editor.Services
{
    /// <summary>
    /// Roundtrip test without GUI: parse → write → compare bytes.
    /// Runs over spotworld.bin and all ig2 files; report written to %TEMP%\tdu2editor-verify.txt.
    /// </summary>
    public static class Verify
    {
        public static string ReportPath => Path.Combine(Path.GetTempPath(), "tdu2editor-verify.txt");

        public static int Run(string[] args)
        {
            var sb = new System.Text.StringBuilder();
            string bnk = args.Length > 1 ? args[1] : null;
            bnk = BnkLocator.Find(bnk);
            if (bnk == null)
            {
                sb.AppendLine("No Bnk folder found.");
                File.WriteAllText(ReportPath, sb.ToString());
                return 2;
            }
            sb.AppendLine("TDU2Editor Verify – " + bnk);
            sb.AppendLine("Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine();

            int fail = 0, total = 0;

            string sp = Path.Combine(bnk, "scenarics", "spotworld.bin");
            if (File.Exists(sp))
            {
                total++;
                byte[] orig = File.ReadAllBytes(sp);
                var f = SpotWorldFile.Parse(orig);
                if (!f.ParsedOk) { fail++; sb.AppendLine("FAIL  spotworld.bin: not parseable"); }
                else
                {
                    byte[] outp = f.Write();
                    Check(sb, "spotworld.bin", orig, outp, ref fail);
                }
            }
            else sb.AppendLine("SKIP  spotworld.bin missing");

            string ig2Dir = Path.Combine(bnk, "ig2");
            if (Directory.Exists(ig2Dir))
            {
                foreach (var path in Directory.GetFiles(ig2Dir, "*.ig2"))
                {
                    total++;
                    string name = Path.GetFileName(path);
                    try
                    {
                        byte[] orig = File.ReadAllBytes(path);
                        var f = Ige2File.Parse(orig);
                        if (!f.ParsedOk) { sb.AppendLine($"SKIP  {name}: no IGE2/MDSC"); total--; continue; }
                        byte[] outp = f.Write();
                        Check(sb, name, orig, outp, ref fail);
                    }
                    catch (Exception ex) { fail++; sb.AppendLine($"FAIL  {name}: {ex.GetType().Name} {ex.Message}"); }
                }
            }

            sb.AppendLine();
            sb.AppendLine($"Result: {total - fail}/{total} byte-identical" + (fail > 0 ? $", {fail} failures" : ""));
            File.WriteAllText(ReportPath, sb.ToString());
            return fail == 0 ? 0 : 1;
        }

        static void Check(System.Text.StringBuilder sb, string name, byte[] orig, byte[] outp, ref int fail)
        {
            if (orig.Length != outp.Length)
            {
                fail++;
                sb.AppendLine($"FAIL  {name}: length {orig.Length} → {outp.Length} ({outp.Length - orig.Length:+0;-0;0} bytes)");
                return;
            }
            for (int i = 0; i < orig.Length; i++)
                if (orig[i] != outp[i])
                {
                    fail++;
                    sb.AppendLine($"FAIL  {name}: first diff at 0x{i:X} ({orig[i]:X2} → {outp[i]:X2})");
                    return;
                }
            sb.AppendLine($"OK    {name} ({orig.Length} bytes)");
        }
    }
}
