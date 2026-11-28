using System.Text;

namespace TDU2Editor.IO
{
    /// <summary>
    /// Little-endian Lesehilfen (Port von TDU2.Map.IO.Bin). Alle TDU2-PC-Dateien sind little-endian.
    /// </summary>
    public static class Bin
    {
        public static uint U32(byte[] d, int o) => (uint)(d[o] | (d[o + 1] << 8) | (d[o + 2] << 16) | (d[o + 3] << 24));
        public static int I32(byte[] d, int o) => d[o] | (d[o + 1] << 8) | (d[o + 2] << 16) | (d[o + 3] << 24);
        public static ushort U16(byte[] d, int o) => (ushort)(d[o] | (d[o + 1] << 8));
        public static short I16(byte[] d, int o) => (short)(d[o] | (d[o + 1] << 8));
        public static float F32(byte[] d, int o) => BitConverter.ToSingle(d, o);
        public static ulong U64(byte[] d, int o) => BitConverter.ToUInt64(d, o);

        public static string Tag(byte[] d, int o) => Encoding.ASCII.GetString(d, o, 4);

        public static bool TagIs(byte[] d, int o, string tag)
        {
            return o >= 0 && o + 4 <= d.Length &&
                   d[o] == tag[0] && d[o + 1] == tag[1] && d[o + 2] == tag[2] && d[o + 3] == tag[3];
        }

        /// <summary>Nullterminierter ASCII-String fester Länge.</summary>
        public static string CString(byte[] d, int o, int maxLen)
        {
            int n = 0;
            while (n < maxLen && o + n < d.Length && d[o + n] != 0) n++;
            return Encoding.ASCII.GetString(d, o, n);
        }

        // ---- Schreibhilfen (LE) ----
        public static void PutU32(byte[] d, int o, uint v)
        {
            d[o] = (byte)v; d[o + 1] = (byte)(v >> 8); d[o + 2] = (byte)(v >> 16); d[o + 3] = (byte)(v >> 24);
        }
        public static void PutI32(byte[] d, int o, int v) => PutU32(d, o, (uint)v);
        public static void PutF32(byte[] d, int o, float v) => PutU32(d, o, BitConverter.SingleToUInt32Bits(v));
        public static void PutU16(byte[] d, int o, ushort v) { d[o] = (byte)v; d[o + 1] = (byte)(v >> 8); }
    }
}
