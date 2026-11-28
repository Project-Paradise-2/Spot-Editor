using System.Text;

namespace TDU2Editor.IO
{
    /// <summary>
    /// Big-endian Lese-/Schreibhilfen (Port von TDU2.Map.IO.BigEndian).
    /// Die Rennstrecken-Definitionen (.ig2) speichern ihre Zahlen big-endian.
    /// </summary>
    public static class BigEndian
    {
        public static ushort U16(byte[] d, int o) => (ushort)((d[o] << 8) | d[o + 1]);
        public static short I16(byte[] d, int o) => (short)U16(d, o);

        public static uint U32(byte[] d, int o) =>
            ((uint)d[o] << 24) | ((uint)d[o + 1] << 16) | ((uint)d[o + 2] << 8) | d[o + 3];

        public static int I32(byte[] d, int o) =>
            (d[o] << 24) | (d[o + 1] << 16) | (d[o + 2] << 8) | d[o + 3];

        public static float F32(byte[] d, int o) => BitConverter.Int32BitsToSingle(I32(d, o));

        public static string Tag(byte[] d, int o) => Encoding.ASCII.GetString(d, o, 4);

        public static bool TagIs(byte[] d, int o, string tag) =>
            o >= 0 && o + 4 <= d.Length &&
            d[o] == tag[0] && d[o + 1] == tag[1] && d[o + 2] == tag[2] && d[o + 3] == tag[3];

        // ---- Schreibhilfen (BE) ----
        public static void PutU32(byte[] d, int o, uint v)
        {
            d[o] = (byte)(v >> 24); d[o + 1] = (byte)(v >> 16); d[o + 2] = (byte)(v >> 8); d[o + 3] = (byte)v;
        }
        public static void PutI32(byte[] d, int o, int v) => PutU32(d, o, (uint)v);
        public static void PutF32(byte[] d, int o, float v) => PutI32(d, o, BitConverter.SingleToInt32Bits(v));
        public static void PutU16(byte[] d, int o, ushort v) { d[o] = (byte)(v >> 8); d[o + 1] = (byte)v; }

        public static byte[] BytesU32(uint v) { var b = new byte[4]; PutU32(b, 0, v); return b; }
        public static byte[] BytesF32(float v) { var b = new byte[4]; PutF32(b, 0, v); return b; }
    }
}
