using System.Numerics;

namespace TDU2Editor.Racing
{
    /// <summary>Testart einer Rennschul-Prüfung (ig2 "rsl2"). Reihenfolge = Zeigertabelle der EXE.</summary>
    public enum SchoolTestType { Turn = 0, Turn90, Turn180, Slalom, Overtaking, Drift, Acceleration, Braking, Mixed, Circuit, Manual, Obstacle, Jump }

    /// <summary>Ort der Prüfung (ig2 "rsl1"): Schulgelände oder offene Straße.</summary>
    public enum SchoolTestPlace { School = 0, Road = 1 }

    /// <summary>Wetter der Prüfung (ig2 "rswh").</summary>
    public enum SchoolTestWeather { Sun = 0, Rain = 1, Night = 2 }

    /// <summary>Spielart einer Challenge (ig2 "gmth"): 0 Zeitfahren, 1 Radar, 3 Rennen, 10 Tempo.</summary>
    public enum RaceMode { TimeAttack = 0, SpeedTrap = 1, Race = 3, Speed = 10 }

    /// <summary>Deko einer Prüfung: Kegel / Absperrung oder Linie von nach (Inselkoordinaten).</summary>
    public sealed class RaceDecor
    {
        public bool IsSeparator;
        public bool IsLine;
        public Vector3 From, To;
        public Vector3 Forward;
    }

    /// <summary>Fahrzeug einer Prüfung (VEHI), z.B. die zu überholenden Autos / Meisterschafts-Gegner.</summary>
    public sealed class RaceOpponentDef
    {
        public int CarId;
        public Vector3 Position;
        public Vector3 Forward;
        public float MaxSpeed;          // m/s (Spmx / 1000)
        public int StartCheckpoint;
        public string Name;
        public float Accel = 4f;
        public float LatAccel;
        public float LateralOffset;
        public List<Vector3> PathOverride;
        public float StartDistance;
    }

    /// <summary>
    /// Eine fahrbare Prüfung/ein Rennen: Startpunkt, geordnete Checkpoints, Runden, Zeiten, Auto, Props.
    /// Zusammengesetzt aus DBLicense, spotworld.bin (Startpunkt) und der .ig2-Datei.
    /// </summary>
    public sealed class RaceDefinition
    {
        public string Name;
        public ulong LicenseHash;
        public char School;             // 'A' Asphalt, 'B' Dirt, 'C' Classic (nur Rennschule)
        public int Island;
        public uint Mode;
        public int Laps = 1;            // effektive Runden
        public int LapsRaw;             // ig2 "nblp" wie gespeichert
        public bool IsCircuit;
        public float Length;            // ig2 "leme" (Meter)
        public Vector3 StartPosition;
        public float StartHeading;
        public bool HasSpotStart;
        public int TargetTimeMs;
        public int SilverTimeMs, BronzeTimeMs;
        public bool HasTimeLimit;
        public int TimeLimitMs;
        public int RewardMoney;
        public int CarId;
        public int PenaltyLevel;
        public bool OffroadPenalty;
        public SchoolTestType TestType;
        public SchoolTestPlace Place;
        public SchoolTestWeather Weather;
        public bool IsGradedTest;
        public ulong NameHc, DescHc;
        public int BotCount;

        public readonly List<RaceCheckpoint> Checkpoints = new List<RaceCheckpoint>();
        public readonly List<RaceDecor> Decors = new List<RaceDecor>();
        public readonly List<RaceOpponentDef> Opponents = new List<RaceOpponentDef>();
        public List<Vector3> RoadPath;
        public List<int> RoadPathSeg;

        public RaceCheckpoint Start => Checkpoints.Count > 0 ? Checkpoints[0] : null;
        public RaceCheckpoint Finish => Checkpoints.Count > 0 ? Checkpoints[Checkpoints.Count - 1] : null;
        public bool EndsInBrakingZone => !IsCircuit && Finish != null && Finish.IsBrakingZone;

        /// <summary>Reihenfolge der anzufahrenden Checkpoints (Indizes), ohne die Startlinie.</summary>
        public List<int> TargetSequence()
        {
            var seq = new List<int>();
            int n = Checkpoints.Count;
            if (n < 2) return seq;
            int laps = IsCircuit ? Math.Max(1, Laps) : 1;
            for (int l = 0; l < laps; l++)
            {
                for (int i = 1; i < n; i++) seq.Add(i);
                if (IsCircuit) seq.Add(0);
            }
            return seq;
        }

        public int TargetCount => TargetSequence().Count;
        public int TargetsPerLap => Checkpoints.Count < 2 ? 0 : (IsCircuit ? Checkpoints.Count : Checkpoints.Count - 1);

        public string Title => string.IsNullOrEmpty(Name) ? Name : Name.ToUpperInvariant();
        public RaceMode Kind => (RaceMode)Mode;
    }
}
