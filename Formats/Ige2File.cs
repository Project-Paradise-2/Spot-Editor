using System.IO;
using System.Numerics;
using System.Text;
using TDU2Editor.IO;

namespace TDU2Editor.Formats
{
    /// <summary>Art eines Checkpoints (CHK2-Wort 0), Reihenfolge wie die Typtabelle der EXE.</summary>
    public enum Ige2GateKind : uint { Normal = 0, Cones = 1, Gate = 2, BrakingZone = 3 }

    /// <summary>Ein Einstellungs-Tag im MDSC-Block (.ig2 oder eingebettet in spotworld.bin).</summary>
    public sealed class Ige2Tag
    {
        public byte[] RawName = new byte[4];   // Original-4-Bytes (z.B. "\0\0\0#")
        public string Name = "";               // von führenden Nullbytes befreit
        public byte Flags;
        public byte Group;
        public int OriginalDataLen;         // declared length from file
        public byte[] Data = Array.Empty<byte>();

        public bool HasValue => Data != null && Data.Length >= 4;
        public uint AsUInt => HasValue ? BigEndian.U32(Data, 0) : 0;
        public int AsInt => HasValue ? BigEndian.I32(Data, 0) : 0;
        public float AsFloat => HasValue ? BigEndian.F32(Data, 0) : 0f;
        /// <summary>8-Byte-Werte (Marke/Modell-Paare wie VBrM, CvBr); bei 4 Byte der Int-Wert.</summary>
        public long AsLong => Data != null && Data.Length >= 8
            ? ((long)BigEndian.U32(Data, 0) << 32) | BigEndian.U32(Data, 4)
            : AsInt;
        /// <summary>64-Byte-Texte (mnme, DesC).</summary>
        public string AsText
        {
            get
            {
                if (Data == null || Data.Length == 0) return "";
                int n = 0; while (n < Data.Length && Data[n] != 0) n++;
                return Encoding.ASCII.GetString(Data, 0, n);
            }
        }

        public void SetInt(int v)
        {
            if (Data == null || Data.Length < 4) Data = new byte[4];
            BigEndian.PutI32(Data, 0, v);
        }
        public void SetUInt(uint v)
        {
            if (Data == null || Data.Length < 4) Data = new byte[4];
            BigEndian.PutU32(Data, 0, v);
        }
        public void SetLong(long v)
        {
            if (Data == null) Data = new byte[8];
            if (Data.Length < 8) Array.Resize(ref Data, 8);
            BigEndian.PutU32(Data, 0, (uint)((ulong)v >> 32));
            BigEndian.PutU32(Data, 4, (uint)v);
        }
        public void SetFloat(float v)
        {
            if (Data == null || Data.Length < 4) Data = new byte[4];
            BigEndian.PutF32(Data, 0, v);
        }
        public void SetText(string s)
        {
            int len = Data != null && Data.Length > 0 ? Data.Length : 64;
            var d = new byte[len];
            var b = Encoding.ASCII.GetBytes(s ?? "");
            Array.Copy(b, d, Math.Min(b.Length, len));
            Data = d;
        }

        public Ige2Tag Clone() => new Ige2Tag
        {
            RawName = (byte[])RawName.Clone(),
            Name = Name,
            Flags = Flags,
            Group = Group,
            Data = (byte[])Data.Clone(),
        };
    }

    /// <summary>
    /// MDSC-Einstellungsblock: Kopf-Bytes vor "MDSC" + geordnete Tag-Liste (inkl. des namenlosen Versions-Tags)
    /// + Restbytes bis zum Blockende. Baut den Block byte-identisch wieder auf.
    /// </summary>
    public sealed class MdscBlock
    {
        public byte[] Header = Array.Empty<byte>();     // z.B. der 0x1c-Byte-IGE2-Kopf
        public readonly List<Ige2Tag> Tags = new List<Ige2Tag>();
        public byte[] Trailing = Array.Empty<byte>();   // Bytes nach dem letzten Tag bis MDSC-Ende
        public bool IsValid;

        public Ige2Tag Find(string name)
        {
            foreach (var t in Tags)
                if (t.Name.Length > 0 && string.Equals(t.Name, name, StringComparison.Ordinal)) return t;
            return null;
        }

        /// <summary>Liest einen MDSC-Block, der bei <paramref name="mdscOff"/> beginnt (Header = [0..mdscOff)).</summary>
        public static MdscBlock ParseAt(byte[] b, int mdscOff)
        {
            if (mdscOff < 0 || mdscOff + 12 > b.Length || !BigEndian.TagIs(b, mdscOff, "MDSC")) return null;
            var m = new MdscBlock { Header = Copy(b, 0, mdscOff) };
            int size = BigEndian.I32(b, mdscOff + 4);
            int count = BigEndian.I32(b, mdscOff + 8);
            int end = Math.Min(mdscOff + size, b.Length);
            int q = mdscOff + 12;
            for (int i = 0; i < count && q + 8 <= end; i++)
            {
                int len = BigEndian.U16(b, q + 6);
                var tag = new Ige2Tag
                {
                    Flags = b[q + 4],
                    Group = b[q + 5],
                };
                Array.Copy(b, q, tag.RawName, 0, 4);
                tag.Name = Encoding.ASCII.GetString(tag.RawName).Trim('\0');
                int avail = Math.Max(0, Math.Min(len, b.Length - (q + 8)));
                tag.Data = Copy(b, q + 8, avail);
                if (avail < len) Array.Resize(ref tag.Data, len);   // abgeschnittene Datei: mit Nullen auffüllen
                tag.OriginalDataLen = len;
                m.Tags.Add(tag);
                q += 8 + len;
            }
            m.Trailing = q < end ? Copy(b, q, end - q) : Array.Empty<byte>();
            m.IsValid = true;
            return m;
        }

        /// <summary>MDSC-Block aus einem Blob (spotworld-Einstellungen: optionaler IGE2-Kopf + MDSC).</summary>
        public static MdscBlock ParseBlob(byte[] blob)
        {
            if (blob == null || blob.Length < 4) return null;
            if (blob.Length >= 0x20 && BigEndian.TagIs(blob, 0, "IGE2"))
                return ParseAt(blob, 0x1c);
            if (BigEndian.TagIs(blob, 0, "MDSC"))
                return ParseAt(blob, 0);
            return null;
        }

        public byte[] Build()
        {
            var body = new List<byte>();
            foreach (var t in Tags)
            {
                var d = t.Data ?? Array.Empty<byte>();
                body.AddRange(t.RawName);
                body.Add(t.Flags);
                body.Add(t.Group);
                int dlen = (ushort)(t.OriginalDataLen > 0 && t.OriginalDataLen <= t.Data.Length ? t.OriginalDataLen : t.Data.Length);
                if (dlen < 0) dlen = 0;
                var lenb = new byte[2];
                BigEndian.PutU16(lenb, 0, (ushort)dlen);
                body.AddRange(lenb);
                if (t.Data != null) body.AddRange(t.Data.Take(dlen).ToArray());
            }

            int size = 12 + body.Count + Trailing.Length;
            var outp = new byte[Header.Length + size];
            Array.Copy(Header, 0, outp, 0, Header.Length);
            int o = Header.Length;
            outp[o] = (byte)'M'; outp[o + 1] = (byte)'D'; outp[o + 2] = (byte)'S'; outp[o + 3] = (byte)'C';
            BigEndian.PutI32(outp, o + 4, size);
            BigEndian.PutI32(outp, o + 8, Tags.Count);
            Array.Copy(body.ToArray(), 0, outp, o + 12, body.Count);
            Array.Copy(Trailing, 0, outp, o + 12 + body.Count, Trailing.Length);
            return outp;
        }

        internal static byte[] Copy(byte[] src, int off, int len)
        {
            if (len <= 0) return Array.Empty<byte>();
            var d = new byte[len];
            Array.Copy(src, off, d, 0, len);
            return d;
        }
    }

    /// <summary>
    /// Ein Eintrag der ENTI-Liste einer .ig2-Datei (CHK2 / DEC2 / VEHI / unbekannt).
    /// Enthält alle Daten, die zum byte-exakten Rückschreiben nötig sind.
    /// </summary>
    public sealed class Ige2Rec
    {
        public byte[] RawKind = new byte[4];
        public string Kind = "";
        public bool Parsed;                    // Matrix gelesen (sonst nur Raw nutzen)
        public int Placement;                  // 0 = auf Straße, 1 = frei
        public int Road, Piece, Segment, Side;
        public float Along;
        public Vector3 Position, Right = new Vector3(1, 0, 0), Up = new Vector3(0, 1, 0), Forward = new Vector3(0, 0, 1);
        public byte[] Row3Raw = DefaultRow3(); // vierte Matrixzeile (0 0 0 1) – roh übernehmen
        public byte[] Tail = Array.Empty<byte>();
        public byte[] Raw = Array.Empty<byte>();

        // CHK2
        public uint GateKind, GateFlag;
        public float Width;
        public readonly int[] Links = { -1, -1, -1, -1 };

        // DEC2
        public uint DecorKind;

        // VEHI
        public byte[] VehiPrefix = Array.Empty<byte>();
        public List<Ige2Tag> VehiTags;
        public byte[] VehiRemainder = Array.Empty<byte>();

        public Ige2GateKind KindEnum => (Ige2GateKind)GateKind;

        // --- VEHI-Zugriffe (wie Ige2Vehicle) ---
        public Ige2Tag VehiSetting(string n)
        {
            if (VehiTags == null) return null;
            foreach (var t in VehiTags)
                if (t.Name.Length > 0 && string.Equals(t.Name, n, StringComparison.Ordinal)) return t;
            return null;
        }
        public int CarId => VehiSetting("VSph")?.AsInt ?? 0;
        public float MaxSpeed => (VehiSetting("Spmx")?.AsInt ?? 0) / 1000f;
        public int StartCheckpoint => VehiSetting("Stch")?.AsInt ?? 0;

        public Ige2Rec Clone()
        {
            var c = (Ige2Rec)MemberwiseClone();
            c.RawKind = (byte[])RawKind.Clone();
            c.Row3Raw = (byte[])Row3Raw.Clone();
            c.Tail = (byte[])Tail.Clone();
            c.Raw = (byte[])Raw.Clone();
            c.VehiPrefix = (byte[])VehiPrefix.Clone();
            c.VehiRemainder = (byte[])VehiRemainder.Clone();
            c.Links[0] = Links[0]; c.Links[1] = Links[1]; c.Links[2] = Links[2]; c.Links[3] = Links[3];
            if (VehiTags != null)
            {
                c.VehiTags = new List<Ige2Tag>();
                foreach (var t in VehiTags) c.VehiTags.Add(t.Clone());
            }
            return c;
        }

        static byte[] DefaultRow3()
        {
            var b = new byte[16];
            BigEndian.PutF32(b, 12, 1f);
            return b;
        }

        /// <summary>Serialisiert den Datensatz (Kind, Placement, Matrix, artabhängiger Schwanz).</summary>
        public byte[] BuildBytes()
        {
            if (!Parsed) return Raw;
            bool road = Placement == 0;
            int size = 12 + (road ? 20 : 0) + 64 + TailForWrite().Length;
            var b = new byte[size];
            int o = 0;
            Array.Copy(RawKind, 0, b, 0, 4); o = 4;
            BigEndian.PutI32(b, o, size); o += 4;
            BigEndian.PutI32(b, o, Placement); o += 4;
            if (road)
            {
                BigEndian.PutI32(b, o, Road); o += 4;
                BigEndian.PutI32(b, o, Piece); o += 4;
                BigEndian.PutI32(b, o, Segment); o += 4;
                BigEndian.PutI32(b, o, Side); o += 4;
                BigEndian.PutF32(b, o, Along); o += 4;
            }
            // Matrix: Spalten = Achsen (right, up, forward) | Translation
            BigEndian.PutF32(b, o + 0, Right.X); BigEndian.PutF32(b, o + 4, Up.X); BigEndian.PutF32(b, o + 8, Forward.X); BigEndian.PutF32(b, o + 12, Position.X);
            BigEndian.PutF32(b, o + 16, Right.Y); BigEndian.PutF32(b, o + 20, Up.Y); BigEndian.PutF32(b, o + 24, Forward.Y); BigEndian.PutF32(b, o + 28, Position.Y);
            BigEndian.PutF32(b, o + 32, Right.Z); BigEndian.PutF32(b, o + 36, Up.Z); BigEndian.PutF32(b, o + 40, Forward.Z); BigEndian.PutF32(b, o + 44, Position.Z);
            Array.Copy(Row3Raw, 0, b, o + 48, 16); o += 64;
            var tail = TailForWrite();
            Array.Copy(tail, 0, b, o, tail.Length);
            return b;
        }

        byte[] TailForWrite()
        {
            if (Kind == "CHK2" && Tail.Length >= 28)
            {
                var t = (byte[])Tail.Clone();
                BigEndian.PutU32(t, 0, GateKind);
                BigEndian.PutU32(t, 4, GateFlag);
                BigEndian.PutF32(t, 8, Width);
                for (int i = 0; i < 4; i++) BigEndian.PutI32(t, 12 + i * 4, Links[i]);
                return t;
            }
            if (Kind == "DEC2" && Tail.Length >= 4)
            {
                var t = (byte[])Tail.Clone();
                BigEndian.PutU32(t, 0, DecorKind);
                return t;
            }
            if (Kind == "VEHI" && VehiTags != null)
            {
                var t = new List<byte>();
                var prefix = VehiPrefix != null && VehiPrefix.Length >= 12
                    ? (byte[])VehiPrefix.Clone()
                    : new byte[12];
                if (VehiPrefix != null && VehiPrefix.Length > 0 && VehiPrefix.Length < 12)
                    Array.Copy(VehiPrefix, prefix, VehiPrefix.Length);
                BigEndian.PutI32(prefix, 8, VehiTags.Count);
                t.AddRange(prefix);
                foreach (var tag in VehiTags)
                {
                    t.AddRange(tag.RawName);
                    t.Add(tag.Flags);
                    t.Add(tag.Group);
                    var d = tag.Data ?? Array.Empty<byte>();
                    int dlen = (ushort)(tag.OriginalDataLen > 0 && tag.OriginalDataLen <= tag.Data.Length ? tag.OriginalDataLen : tag.Data.Length);
                    if (dlen < 0) dlen = 0;
                    var lenb = new byte[2];
                    BigEndian.PutU16(lenb, 0, (ushort)dlen);
                    t.AddRange(lenb);
                    if (tag.Data != null) t.AddRange(tag.Data.Take(dlen).ToArray());
                }
                t.AddRange(VehiRemainder ?? Array.Empty<byte>());
                return t.ToArray();
            }
            return Tail;
        }
    }

    /// <summary>
    /// .ig2 – Challenge-/Rennstreckendefinition (Big-Endian). Port aus Unity mit Schreibunterstützung.
    ///   "IGE2" u32 0x1c, u32 Version, u8[16]; @0x1C "MDSC" { size, count, Tags }; "ENTI" { size, count, Records }.
    /// </summary>
    public sealed class Ige2File
    {
        public byte[] Original = Array.Empty<byte>();
        public bool ParsedOk;
        public int Version;
        public byte[] HeaderRaw = Array.Empty<byte>();
        public MdscBlock Mdsc;
        public bool HasEnti;
        public byte[] EntiTrailing = Array.Empty<byte>();
        public byte[] FileTrailing = Array.Empty<byte>();
        public readonly List<Ige2Rec> Records = new List<Ige2Rec>();
        public bool Dirty;   // im Editor geändert

        public bool LooksLike => Original != null && Original.Length >= 0x20 && BigEndian.TagIs(Original, 0, "IGE2");

        // ---------------- Ansichten (wie Unity) ----------------
        public List<Ige2Rec> Checkpoints { get { var l = new List<Ige2Rec>(); foreach (var r in Records) if (r.Parsed && r.Kind == "CHK2") l.Add(r); return l; } }
        public List<Ige2Rec> Decors { get { var l = new List<Ige2Rec>(); foreach (var r in Records) if (r.Parsed && r.Kind == "DEC2") l.Add(r); return l; } }
        public List<Ige2Rec> Vehicles { get { var l = new List<Ige2Rec>(); foreach (var r in Records) if (r.Parsed && r.Kind == "VEHI") l.Add(r); return l; } }

        public int ConeCount => Decors.Count;
        public int VehicleCount => Vehicles.Count;

        public Ige2Tag Setting(string name) => Mdsc?.Find(name);
        public int Int(string name, int def = 0) { var t = Setting(name); return t != null && t.HasValue ? t.AsInt : def; }
        public uint UInt(string name, uint def = 0) { var t = Setting(name); return t != null && t.HasValue ? t.AsUInt : def; }

        public uint Mode => Setting("gmth")?.AsUInt ?? 0;
        public int Island => Setting("isla")?.AsInt ?? -1;
        public int Laps => Setting("nblp")?.AsInt ?? 0;
        public uint Length => Setting("leme")?.AsUInt ?? 0;
        /// <summary>Rundkurs (Tag "#" = 1).</summary>
        public bool IsCircuit => Int("#") == 1;

        public int SettingsCount => Mdsc?.Tags.Count ?? 0;

        public static bool LooksLikeIge2(byte[] b) => b != null && b.Length >= 0x20 && BigEndian.TagIs(b, 0, "IGE2");

        // ---------------- Parse ----------------
        public static Ige2File Parse(byte[] b)
        {
            var f = new Ige2File { Original = b ?? Array.Empty<byte>() };
            if (!LooksLikeIge2(b)) return f;
            f.Version = BigEndian.I32(b, 8);

            int mdsc = BigEndian.I32(b, 4);
            if (mdsc < 0 || mdsc + 12 > b.Length || !BigEndian.TagIs(b, mdsc, "MDSC")) return f;   // ParsedOk bleibt false

            f.ParsedOk = true;
            f.HeaderRaw = MdscBlock.Copy(b, 0, mdsc);
            f.Mdsc = MdscBlock.ParseAt(b, mdsc);
            int mEnd = Math.Min(mdsc + BigEndian.I32(b, mdsc + 4), b.Length);

            int enti = mEnd;
            if (enti + 12 > b.Length || !BigEndian.TagIs(b, enti, "ENTI"))
            {
                f.FileTrailing = MdscBlock.Copy(b, mEnd, b.Length - mEnd);
                return f;
            }
            f.HasEnti = true;
            int esize = BigEndian.I32(b, enti + 4);
            int ecount = BigEndian.I32(b, enti + 8);
            int q = enti + 12, eEnd = Math.Min(enti + esize, b.Length);
            for (int i = 0; i < ecount && q + 12 <= eEnd; i++)
            {
                int rsize = BigEndian.I32(b, q + 4);
                if (rsize <= 0 || q + rsize > b.Length) break;
                f.Records.Add(ReadRec(b, q, rsize));
                q += rsize;
            }
            f.EntiTrailing = q < eEnd ? MdscBlock.Copy(b, q, eEnd - q) : Array.Empty<byte>();
            f.FileTrailing = eEnd < b.Length ? MdscBlock.Copy(b, eEnd, b.Length - eEnd) : Array.Empty<byte>();
            return f;
        }

        static Ige2Rec ReadRec(byte[] b, int q, int rsize)
        {
            var r = new Ige2Rec();
            r.RawKind = MdscBlock.Copy(b, q, 4);
            r.Kind = BigEndian.Tag(b, q);
            r.Placement = BigEndian.I32(b, q + 8);
            r.Raw = MdscBlock.Copy(b, q, rsize);
            int baseP = q + 12 + (r.Placement == 0 ? 20 : 0);
            if (r.Placement == 0 && q + 32 <= q + rsize)
            {
                r.Road = BigEndian.I32(b, q + 12);
                r.Piece = BigEndian.I32(b, q + 16);
                r.Segment = BigEndian.I32(b, q + 20);
                r.Side = BigEndian.I32(b, q + 24);
                r.Along = BigEndian.F32(b, q + 28);
            }
            if (baseP + 64 > q + rsize) return r;   // zu kurz: nur Raw

            ReadAxes(b, baseP, out r.Position, out r.Right, out r.Up, out r.Forward);
            r.Row3Raw = MdscBlock.Copy(b, baseP + 48, 16);
            r.Tail = MdscBlock.Copy(b, baseP + 64, q + rsize - baseP - 64);
            r.Parsed = true;

            int recEnd = q + rsize;
            if (r.Kind == "CHK2" && baseP + 92 <= recEnd)
            {
                r.GateKind = BigEndian.U32(b, baseP + 64);
                r.GateFlag = BigEndian.U32(b, baseP + 68);
                r.Width = BigEndian.F32(b, baseP + 72);
                for (int i = 0; i < 4; i++) r.Links[i] = BigEndian.I32(b, baseP + 76 + i * 4);
            }
            else if (r.Kind == "DEC2" && baseP + 68 <= recEnd)
            {
                r.DecorKind = BigEndian.U32(b, baseP + 64);
            }
            else if (r.Kind == "VEHI" && r.Tail.Length >= 12)
            {
                r.VehiPrefix = MdscBlock.Copy(r.Tail, 0, 12);
                int n = BigEndian.I32(r.Tail, 8);
                int p = 12, end = r.Tail.Length;
                var tags = new List<Ige2Tag>();
                for (int i = 0; i < n && p + 8 <= end; i++)
                {
                    int len = BigEndian.U16(r.Tail, p + 6);
                    var tag = new Ige2Tag { Flags = r.Tail[p + 4], Group = r.Tail[p + 5] };
                    Array.Copy(r.Tail, p, tag.RawName, 0, 4);
                    tag.Name = Encoding.ASCII.GetString(tag.RawName).Trim('\0');
                    int avail = Math.Max(0, Math.Min(len, end - (p + 8)));
                    tag.Data = MdscBlock.Copy(r.Tail, p + 8, avail);
                    if (avail < len) Array.Resize(ref tag.Data, len);
                    tag.OriginalDataLen = len;
                    tags.Add(tag);
                    p += 8 + len;
                }
                r.VehiTags = tags;
                r.VehiRemainder = p < end ? MdscBlock.Copy(r.Tail, p, end - p) : Array.Empty<byte>();
            }
            return r;
        }

        static void ReadAxes(byte[] b, int baseP, out Vector3 pos, out Vector3 right, out Vector3 up, out Vector3 fwd)
        {
            pos = new Vector3(BigEndian.F32(b, baseP + 12), BigEndian.F32(b, baseP + 28), BigEndian.F32(b, baseP + 44));
            right = new Vector3(BigEndian.F32(b, baseP + 0), BigEndian.F32(b, baseP + 16), BigEndian.F32(b, baseP + 32));
            up = new Vector3(BigEndian.F32(b, baseP + 4), BigEndian.F32(b, baseP + 20), BigEndian.F32(b, baseP + 36));
            fwd = new Vector3(BigEndian.F32(b, baseP + 8), BigEndian.F32(b, baseP + 24), BigEndian.F32(b, baseP + 40));
        }

        // ---------------- Schreiben ----------------
        /// <summary>Serialisiert die Datei. Unveränderte Daten werden byte-identisch übernommen.</summary>
        public byte[] Write()
        {
            if (!ParsedOk) return Original;
            var ms = new MemoryStream();
            var mdsc = Mdsc.Build();   // enthält bereits den IGE2-Kopf (HeaderRaw)
            ms.Write(mdsc, 0, mdsc.Length);
            if (HasEnti)
            {
                var body = new List<byte>();
                foreach (var r in Records) body.AddRange(r.BuildBytes());
                int size = 12 + body.Count + EntiTrailing.Length;
                var head = new byte[12];
                head[0] = (byte)'E'; head[1] = (byte)'N'; head[2] = (byte)'T'; head[3] = (byte)'I';
                BigEndian.PutI32(head, 4, size);
                BigEndian.PutI32(head, 8, Records.Count);
                ms.Write(head, 0, 12);
                ms.Write(body.ToArray(), 0, body.Count);
                ms.Write(EntiTrailing, 0, EntiTrailing.Length);
            }
            ms.Write(FileTrailing, 0, FileTrailing.Length);
            return ms.ToArray();
        }

        /// <summary>Einen neuen Checkpoint am Ende anfügen (z.B. als Kopie).</summary>
        public Ige2Rec AddRecord(Ige2Rec rec, int index = -1)
        {
            if (!HasEnti) { HasEnti = true; }
            rec.Parsed = true;
            if (index < 0 || index >= Records.Count) Records.Add(rec);
            else Records.Insert(index, rec);
            Dirty = true;
            return rec;
        }

        public void RemoveRecord(Ige2Rec rec)
        {
            Records.Remove(rec);
            Dirty = true;
        }

        /// <summary>Hängt einen fehlenden Einstellungs-Tag an (Flags 3, übliche Gruppe).</summary>
        public Ige2Tag EnsureSetting(string name, byte group = 1, int length = 4)
        {
            var t = Setting(name);
            if (t != null) return t;
            if (Mdsc == null) return null;
            t = new Ige2Tag
            {
                Name = name,
                Flags = 3,
                Group = group,
                Data = new byte[length],
            };
            t.RawName = Encoding.ASCII.GetBytes(name.PadRight(4).Substring(0, 4));
            Mdsc.Tags.Add(t);
            Dirty = true;
            return t;
        }
    }
}
