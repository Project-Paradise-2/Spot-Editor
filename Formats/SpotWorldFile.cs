using System.IO;
using System.Numerics;
using System.Text;
using TDU2Editor.IO;

namespace TDU2Editor.Formats
{
    /// <summary>Basis der geordneten Einträge in spotworld.bin (Gruppe oder Rennstart).</summary>
    public abstract class SpotItem
    {
        public abstract void WriteTo(MemoryStream ms);
    }

    /// <summary>Gruppenkopf einer Challenge (TNOC + ECIL): Lizenz und Startposition der Gruppe.</summary>
    public sealed class SpotGroup : SpotItem
    {
        public byte[] Header = new byte[12];   // "TNOC" u32 1 u32 Lizenz
        public byte[] Ecil = new byte[28];     // "ECIL" f32[3] pos, u32 road, u32 piece, f32 heading
        public bool HasEcil = true;

        public ulong License;
        public Vector3 Position;
        public uint Road, Piece;
        public float Heading;

        public static SpotGroup Create(ulong license, Vector3 position, uint road, uint piece, float heading)
        {
            var g = new SpotGroup
            {
                License = license,
                Position = position,
                Road = road,
                Piece = piece,
                Heading = heading,
            };
            g.Header[0] = (byte)'T'; g.Header[1] = (byte)'N'; g.Header[2] = (byte)'O'; g.Header[3] = (byte)'C';
            Bin.PutU32(g.Header, 4, 1);
            g.Ecil[0] = (byte)'E'; g.Ecil[1] = (byte)'C'; g.Ecil[2] = (byte)'I'; g.Ecil[3] = (byte)'L';
            return g;
        }

        public override void WriteTo(MemoryStream ms)
        {
            var h = (byte[])Header.Clone();
            Bin.PutU32(h, 8, (uint)License);
            ms.Write(h, 0, h.Length);
            if (Ecil != null)
            {
                var e = (byte[])Ecil.Clone();
                Bin.PutF32(e, 4, Position.X);
                Bin.PutF32(e, 8, Position.Y);
                Bin.PutF32(e, 12, Position.Z);
                Bin.PutU32(e, 16, Road);
                Bin.PutU32(e, 20, Piece);
                Bin.PutF32(e, 24, Heading);
                ms.Write(e, 0, e.Length);
            }
        }
    }

    /// <summary>Ein Rennstart (2EGI = Challenge, TNVE = Event) mit eingebettetem IGE2-Einstellungsblock.</summary>
    public sealed class SpotEntry : SpotItem
    {
        public byte[] Header = new byte[40];   // Tag u321 name[8] pos[12] road piece heading
        public byte[] NameBytes = new byte[8];

        public string Name;
        public bool IsEvent;
        public ulong License;       // Lizenz der umgebenden Gruppe (Kontext, 0 = keine)
        public Vector3 Position;
        public uint Road, Piece;
        public float Heading;

        public byte[] SettingsBytes = Array.Empty<byte>();
        public MdscBlock Mdsc;                   // null = kein/lesbarer Einstellungsblock
        public byte[] Trailer = Array.Empty<byte>();  // Events: u32 0

        public bool SettingsDirty;

        public string TagName => IsEvent ? "TNVE" : "2EGI";

        public static SpotEntry Create(string name, bool isEvent, Vector3 position, uint road, uint piece, float heading)
        {
            var e = new SpotEntry
            {
                Name = name,
                IsEvent = isEvent,
                Position = position,
                Road = road,
                Piece = piece,
                Heading = heading,
            };
            e.SetName(name);
            string tag = isEvent ? "TNVE" : "2EGI";
            for (int i = 0; i < 4; i++) e.Header[i] = (byte)tag[i];
            Bin.PutU32(e.Header, 4, 1);
            return e;
        }

        public void SetName(string name)
        {
            Name = name ?? "";
            var b = new byte[8];
            var src = Encoding.ASCII.GetBytes(Name);
            Array.Copy(src, b, Math.Min(src.Length, 8));
            NameBytes = b;
        }

        public override void WriteTo(MemoryStream ms)
        {
            var h = (byte[])Header.Clone();
            Array.Copy(NameBytes, 0, h, 8, 8);
            Bin.PutF32(h, 16, Position.X);
            Bin.PutF32(h, 20, Position.Y);
            Bin.PutF32(h, 24, Position.Z);
            Bin.PutU32(h, 28, Road);
            Bin.PutU32(h, 32, Piece);
            Bin.PutF32(h, 36, Heading);
            ms.Write(h, 0, h.Length);

            byte[] settings = SettingsBytes;
            if (SettingsDirty && Mdsc != null) settings = Mdsc.Build();
            if (settings != null && settings.Length > 0) ms.Write(settings, 0, settings.Length);

            if (Trailer != null && Trailer.Length > 0) ms.Write(Trailer, 0, Trailer.Length);
        }
    }

    /// <summary>
    /// scenarics/spotworld.bin (.wtps, little-endian) – alle Rennstarts einer Insel.
    ///   "WTPS" u32 Version(3), danach Tags im Wechsel:
    ///     "TNOC" u32 1, u32 Lizenz + "ECIL" f32[3] Position, u32 road, u32 piece, f32 heading,
    ///     "2EGI"/"TNVE" u32 1, char[8] Name, f32[3] Position, u32 road, u32 piece, f32 heading
    ///     + IGE2-Einstellungsblock; Events mit u32 0 abschließend.
    /// Port aus Unity inkl. Schreibunterstützung (Bearbeiten + Hinzufügen).
    /// </summary>
    public sealed class SpotWorldFile
    {
        public int Version = 3;
        public byte[] Original = Array.Empty<byte>();
        public bool ParsedOk;
        public bool Dirty;

        public readonly List<SpotItem> Items = new List<SpotItem>();
        public readonly List<SpotGroup> Groups = new List<SpotGroup>();
        public readonly List<SpotEntry> Entries = new List<SpotEntry>();

        public static bool LooksLikeSpotWorld(byte[] b) => b != null && b.Length >= 8 && Bin.TagIs(b, 0, "WTPS");

        public SpotEntry Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var e in Entries)
                if (string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        public List<SpotEntry> EntriesFor(ulong license)
        {
            var list = new List<SpotEntry>();
            foreach (var e in Entries) if (e.License == license) list.Add(e);
            return list;
        }

        /// <summary>Index des Gruppen-Items, dem der Eintrag zugehört (sonder -1).</summary>
        public int GroupIndexOf(SpotItem item)
        {
            int idx = Items.IndexOf(item);
            if (idx < 0) return -1;
            for (int i = idx; i >= 0; i--)
                if (Items[i] is SpotGroup) return i;
            return -1;
        }

        /// <summary>Insertionsindex für einen neuen Eintrag: nach dem letzten Eintrag der Gruppe (sonst am Ende).</summary>
        public int IndexForNewEntry(SpotGroup group)
        {
            if (group == null) return Items.Count;
            int gi = Items.IndexOf(group);
            if (gi < 0) return Items.Count;
            int i = gi + 1;
            while (i < Items.Count && Items[i] is SpotEntry) i++;
            return i;
        }

        public void InsertItem(int index, SpotItem item)
        {
            Items.Insert(index, item);
            if (item is SpotGroup g) Groups.Add(g);
            else if (item is SpotEntry e) Entries.Add(e);
            Dirty = true;
        }

        public void RemoveItem(SpotItem item)
        {
            if (!Items.Remove(item)) return;
            if (item is SpotGroup g) Groups.Remove(g);
            else if (item is SpotEntry e) Entries.Remove(e);
            Dirty = true;
        }

        // ---------------- Parse ----------------
        public static SpotWorldFile Parse(byte[] b)
        {
            var f = new SpotWorldFile { Original = b ?? Array.Empty<byte>() };
            if (!LooksLikeSpotWorld(b)) return f;
            f.ParsedOk = true;
            f.Version = Bin.I32(b, 4);

            ulong curLic = 0;
            SpotGroup curGroup = null;
            int p = 8;
            while (p + 4 <= b.Length)
            {
                string tag = Bin.Tag(b, p);
                if (tag == "TNOC")
                {
                    if (p + 12 > b.Length) break;
                    var g = new SpotGroup
                    {
                        Header = MdscBlock.Copy(b, p, 12),
                        License = Bin.U32(b, p + 8),
                    };
                    int q = p + 12;
                    if (Bin.TagIs(b, q, "ECIL") && q + 28 <= b.Length)
                    {
                        g.Ecil = MdscBlock.Copy(b, q, 28);
                        g.Position = new Vector3(Bin.F32(b, q + 4), Bin.F32(b, q + 8), Bin.F32(b, q + 12));
                        g.Road = Bin.U32(b, q + 16);
                        g.Piece = Bin.U32(b, q + 20);
                        g.Heading = Bin.F32(b, q + 24);
                        p = q + 28;
                    }
                    else { g.Ecil = null; g.HasEcil = false; p = q; }
                    curLic = g.License;
                    curGroup = g;
                    f.Items.Add(g);
                    f.Groups.Add(g);
                }
                else if (tag == "2EGI" || tag == "TNVE")
                {
                    if (p + 40 > b.Length) break;
                    bool isEvent = tag == "TNVE";
                    var e = new SpotEntry
                    {
                        Header = MdscBlock.Copy(b, p, 40),
                        NameBytes = MdscBlock.Copy(b, p + 8, 8),
                        Name = Bin.CString(b, p + 8, 8),
                        IsEvent = isEvent,
                        License = curLic,
                        Position = new Vector3(Bin.F32(b, p + 16), Bin.F32(b, p + 20), Bin.F32(b, p + 24)),
                        Road = Bin.U32(b, p + 28),
                        Piece = Bin.U32(b, p + 32),
                        Heading = Bin.F32(b, p + 36),
                    };
                    int q = p + 40;
                    int mdsc = -1;
                    if (Bin.TagIs(b, q, "IGE2")) mdsc = q + 0x1c;
                    else if (Bin.TagIs(b, q, "MDSC")) mdsc = q;
                    int end;
                    if (mdsc >= 0 && Bin.TagIs(b, mdsc, "MDSC"))
                        end = mdsc + BigEndian.I32(b, mdsc + 4);   // eingebetteter Block ist big-endian
                    else end = q + 4;
                    if (end > b.Length) end = b.Length;
                    e.SettingsBytes = MdscBlock.Copy(b, q, end - q);
                    e.Mdsc = MdscBlock.ParseBlob(e.SettingsBytes);
                    int next = end;
                    if (isEvent && end + 4 <= b.Length)
                    {
                        e.Trailer = MdscBlock.Copy(b, end, 4);
                        next = end + 4;
                    }
                    f.Items.Add(e);
                    f.Entries.Add(e);
                    p = next;
                }
                else p += 4;
            }
            return f;
        }

        // ---------------- Schreiben ----------------
        public byte[] Write()
        {
            if (!ParsedOk) return Original;
            var ms = new MemoryStream();
            var head = new byte[8];
            head[0] = (byte)'W'; head[1] = (byte)'T'; head[2] = (byte)'P'; head[3] = (byte)'S';
            Bin.PutU32(head, 4, (uint)Version);
            ms.Write(head, 0, 8);
            foreach (var item in Items) item.WriteTo(ms);
            return ms.ToArray();
        }
    }
}
