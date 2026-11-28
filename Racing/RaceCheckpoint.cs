using System.Numerics;
using TDU2Editor.Formats;

namespace TDU2Editor.Racing
{
    /// <summary>Ein Checkpoint / Tor eines Rennens (aus <see cref="Ige2Rec"/>). Alle Koordinaten in Inselkoordinaten.</summary>
    public sealed class RaceCheckpoint
    {
        public int Index;
        public Vector3 Position;
        public Vector3 Forward;     // Durchfahrtsrichtung (+Z der Tor-Matrix)
        public Vector3 Right;
        public Vector3 Up;
        public float Width;
        public int Kind;            // 0 Linie, 1 Kegel-Tor, 2 Tor (Bogen), 3 Bremszone
        public bool OnRoad;
        public bool IsFinish;

        public Ige2GateKind GateKind => (Ige2GateKind)Kind;
        public bool IsStart => Index == 0;
        public bool IsBrakingZone => Kind == (int)Ige2GateKind.BrakingZone;

        /// <summary>
        /// Halbe Breite, innerhalb der die Durchfahrt zählt. Das Spiel erweitert Straßen-Checkpoints um
        /// 7 m (auf Straße) bzw. 11 m (offroad); freie Checkpoints um 1,5 m.
        /// </summary>
        public float HalfAcceptWidth(bool offroad)
        {
            float extra = OnRoad ? (offroad ? 11f : 7f) * 0.5f : 1.5f;
            return Math.Max(2.5f, Width * 0.5f) + extra;
        }

        /// <summary>Länge der Bremszone in Fahrtrichtung (im Spiel nicht gespeichert; vermutet: so tief wie breit).</summary>
        public float ZoneDepth => Math.Max(8f, Width);

        public static RaceCheckpoint From(Ige2Rec cp, int index)
        {
            var f = cp.Forward; f.Y = 0f;
            if (f.LengthSquared() < 1e-6f) f = new Vector3(0f, 0f, 1f);
            f = Vector3.Normalize(f);
            var r = cp.Right; r.Y = 0f;
            if (r.LengthSquared() < 1e-6f) r = new Vector3(f.Z, 0f, -f.X);
            r = Vector3.Normalize(r);
            return new RaceCheckpoint
            {
                Index = index,
                Position = cp.Position,
                Forward = f,
                Right = r,
                Up = cp.Up.LengthSquared() > 1e-6f ? Vector3.Normalize(cp.Up) : new Vector3(0f, 1f, 0f),
                Width = cp.Width > 0.5f ? cp.Width : 10f,
                Kind = (int)cp.GateKind,
                OnRoad = cp.Placement == 0,
            };
        }
    }
}
