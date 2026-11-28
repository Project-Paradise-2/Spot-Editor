using System.IO;
using TDU2Editor.Formats;

namespace TDU2Editor.Vehicles
{
    /// <summary>Eintrag aus DBCarPhysicsData (db_data.cpr). Einheiten wie in der Datenbank (mm, kg, km/h, %).</summary>
    public sealed class CarPhysics
    {
        public XmbNode Raw;
        public int Id;
        public string FileName, ModelName, Brand, HudFile;
        /// <summary>DBBrands._logo_global_index; -1 = keins.</summary>
        public int LogoIndex = -1;
        public bool Kmh = true;
        public float Mass, Length, Width, Height, Wheelbase, TrackFront, TrackRear, OverhangFront, OverhangRear;
        public float GravityCenterLength, GravityCenterHeight;
        public int Drive, Gearbox, NbGears;                      // Drive: 1 = Allrad, 3 = Front, 4 = Heck
        public float[] GearRatios = new float[11];
        public float FinalDrive, ShiftTimeUp, ShiftTimeDown, MaxPowerShiftUpPercent;
        public float PowerBhp, PowerRpm, TorqueNm, TorqueRpm, RpmMin, RpmMax, RedLine, RupteurTime, TimeIgnition;
        public float EngineInertia, EngineDamping, EngineBrakeNm, GearboxInertia;
        public float BrakeBalance, Braking100To0, BrakesPowerFront, BrakesPowerRear;
        public float RideHeightFront, RideHeightRear, SuspensionLengthFront, SuspensionLengthRear;
        public float SuspensionRateFront, SuspensionRateRear, DamperRateFront, DamperRateRear;
        public float AntiRollFront, AntiRollRear, AntiRollDampingFront, AntiRollDampingRear;
        public float CamberFront, CamberRear, ToeFront, ToeRear, CasterFront;
        public float Cx, LiftLoadFront, LiftLoadRear, LiftVelocity, GroundEffectLoad, GroundEffectVelocity;
        public float MaxLatFrictionFront, MaxLatFrictionRear, MaxLongFrictionFront, MaxLongFrictionRear, MaxNormalFrictionFront, MaxNormalFrictionRear;
        public float WetFrictionPercent;
        public float DiffValueFront, DiffValueRear, DiffValueCentral, TransmissionPrimacy;
        public int DiffTypeFront, DiffTypeRear, DiffTypeCentral;
        public bool Abs, TractionControl;
        public float AbsSlipSecure, AbsSlipSport, AbsSlipHyper, AbsSlipOff;
        public float TcSlipSecure, TcSlipSport, TcSlipHyper, TcSlipOff;
        public float HandBrakeSlipRatio;
        public float WheelMassFront, WheelMassRear, TireRadius;
        public float MaxTheoricalSpeed, Accel0To100;
        public float ThrottleRatioNormal, ThrottleRatioSport;
        public int CameraId, DefaultRims, TiresPhysics;
        public float StabilityManagement;
        public bool IsBike;

        public static CarPhysics From(XmbNode n)
        {
            float F(string k, float d = 0) => n.F(k, d);
            var c = new CarPhysics
            {
                Raw = n,
                Id = n.I("_id_car"),
                FileName = n.S("_car_file_name", ""),
                HudFile = n.S("_hud_file_name", ""),
                Kmh = n.B("_kmh", true),
                ModelName = n.S("_model_name", n.S("_car_model", "")),
                Mass = F("_mass", 1400),
                Length = F("_length", 4500),
                Width = F("_width", 1900),
                Height = F("_height", 1300),
                Wheelbase = F("_wheelbase", 2700),
                TrackFront = F("_track_front", 1600),
                TrackRear = F("_track_back", 1600),
                OverhangFront = F("_overhang_front"),
                OverhangRear = F("_overhang_rear"),
                GravityCenterLength = F("_gravity_center_length", 50),
                GravityCenterHeight = F("_gravity_center_height", 20),
                Drive = n.I("_drive", 4),
                Gearbox = n.I("_gearbox", 2),
                NbGears = n.I("_nb_gears", 6),
                FinalDrive = F("_final_drive_ratio", 3.5f),
                ShiftTimeUp = F("_shifttime_up", 0.2f),
                ShiftTimeDown = F("_shifttime_down", 0.2f),
                MaxPowerShiftUpPercent = F("_max_power_shift_up_purcent", 90),
                PowerBhp = F("_power_bhp", 300),
                PowerRpm = F("_power_rpm", 6500),
                TorqueNm = F("_torque_nm", 400),
                TorqueRpm = F("_torque_rpm", 4500),
                RpmMin = F("_rpm_min", 900),
                RpmMax = F("_rpm_max", 7500),
                RedLine = F("_red_line", 7000),
                RupteurTime = F("_rupteur_time", 0.1f),
                TimeIgnition = F("_time_ignition", 0.5f),
                EngineInertia = F("_engine_inertia", 20),
                EngineDamping = F("_engine_damping", 0.1f),
                EngineBrakeNm = F("_engine_brake_nm"),
                GearboxInertia = F("_gearbox_inertia"),
                BrakeBalance = F("_brake_balance", 60),
                Braking100To0 = F("_braking_100_0", 120),
                BrakesPowerFront = F("_brakes_power_front"),
                BrakesPowerRear = F("_brakes_power_rear"),
                RideHeightFront = F("_ride_height_front", 130),
                RideHeightRear = F("_ride_height_rear", 130),
                SuspensionLengthFront = F("_suspension_length_front", 150),
                SuspensionLengthRear = F("_suspension_lenght_rear", 150),
                SuspensionRateFront = F("_suspension_rate_front", 50),
                SuspensionRateRear = F("_suspension_rate_rear", 50),
                DamperRateFront = F("_damper_rate_front", 5),
                DamperRateRear = F("_damper_rate_rear", 5),
                AntiRollFront = F("_antirollbar_front", 10),
                AntiRollRear = F("_antirollbar_rear", 10),
                AntiRollDampingFront = F("_antirollbar_damping_front"),
                AntiRollDampingRear = F("_antirollbar_damping_rear"),
                CamberFront = F("_camber_front"),
                CamberRear = F("_camber_rear"),
                ToeFront = F("_toe_front"),
                ToeRear = F("_toe_rear"),
                CasterFront = F("_caster_front"),
                Cx = F("_cx", 0.35f),
                LiftLoadFront = F("_lift_load_front"),
                LiftLoadRear = F("_lift_load_rear"),
                LiftVelocity = F("_lift_velocity", 300),
                GroundEffectLoad = F("_ground_effect_load"),
                GroundEffectVelocity = F("_ground_effect_velocity", 300),
                MaxLatFrictionFront = F("_max_lateral_friction_front", 1.5f),
                MaxLatFrictionRear = F("_max_lateral_friction_rear", 1.5f),
                MaxLongFrictionFront = F("_max_longitudinal_friction_front", 1.5f),
                MaxLongFrictionRear = F("_max_longitudinal_friction_rear", 1.5f),
                MaxNormalFrictionFront = F("_max_normal_friction_front", 1.5f),
                MaxNormalFrictionRear = F("_max_normal_friction_rear", 1.5f),
                WetFrictionPercent = F("_wet_friction_percent", 80),
                DiffTypeFront = n.I("_differential_type_front", 1),
                DiffTypeRear = n.I("_differential_type_rear", 1),
                DiffTypeCentral = n.I("_differential_type_central", 1),
                DiffValueFront = F("_differential_value_front", 0),
                DiffValueRear = F("_differential_value_rear", 0),
                DiffValueCentral = F("_differential_value_central", 50),
                TransmissionPrimacy = F("_transmission_primacy"),
                Abs = n.B("_abs", true),
                TractionControl = n.B("_traction_control", true),
                AbsSlipSecure = F("_abs_slip_ratio_secure", -0.08f),
                AbsSlipSport = F("_abs_slip_ratio_sport", -0.1f),
                AbsSlipHyper = F("_abs_slip_ratio_hypersport", -0.15f),
                AbsSlipOff = F("_abs_slip_ratio_off", -0.2f),
                TcSlipSecure = F("_traction_control_slip_ratio_secure", 0.1f),
                TcSlipSport = F("_traction_control_slip_ratio_sport", 0.8f),
                TcSlipHyper = F("_traction_control_slip_ratio_hypersport", 10f),
                TcSlipOff = F("_traction_control_slip_ratio_off", -1f),
                HandBrakeSlipRatio = F("_hand_brake_slip_ratio", -0.2f),
                WheelMassFront = F("_wheel_mass_front", 20),
                WheelMassRear = F("_wheel_mass_rear", 20),
                TireRadius = F("_tire_radius", 64),
                MaxTheoricalSpeed = F("_max_theorical_speed", 250),
                Accel0To100 = F("_acceleration_0_100_kmh", 6),
                ThrottleRatioNormal = F("_throttle_ratio_normal", 100),
                ThrottleRatioSport = F("_throttle_ratio_sport", 100),
                CameraId = n.I("_camera"),
                DefaultRims = n.I("_default_rims"),
                TiresPhysics = n.I("_tires_physics"),
                StabilityManagement = F("_stability_management"),
            };
            for (int i = 0; i < 11; i++) c.GearRatios[i] = F("_gear_ratio" + (i + 1));
            c.IsBike = n.F("_max_lean_angle") > 0f;
            if (c.WheelMassFront <= 0) c.WheelMassFront = 20; if (c.WheelMassRear <= 0) c.WheelMassRear = 20;
            return c;
        }

        public override string ToString() => $"{ModelName} ({FileName}, #{Id})";
    }

    /// <summary>
    /// Fahrzeugdatenbank aus Euro/Bnk/database/db_data.cpr (XTEA-verschlüsseltes XMBF).
    /// Tabellen: DBCarPhysicsData, DBBrands (Markennamen + Logos).
    /// </summary>
    public sealed class CarDatabase
    {
        public readonly List<CarPhysics> Cars = new List<CarPhysics>();
        public readonly Dictionary<int, CarPhysics> ById = new Dictionary<int, CarPhysics>();
        /// <summary>Verkehrsautos (Marke 40): 2001-2034 Hawaii, 3001-3014 Ibiza.</summary>
        public readonly List<CarPhysics> Traffic = new List<CarPhysics>();
        public readonly Dictionary<int, CarPhysics> TrafficById = new Dictionary<int, CarPhysics>();

        public static string FindDatabase(string bnkDir)
        {
            var p = Path.Combine(bnkDir, "database", "db_data.cpr");
            return File.Exists(p) ? p : null;
        }

        public static CarDatabase Load(string dbDataCpr)
        {
            var root = XmbFile.Parse(CprCrypto.Decrypt(File.ReadAllBytes(dbDataCpr)));
            var db = new CarDatabase();

            var phys = root.Get("DBCarPhysicsData");
            if (phys != null)
                foreach (var it in phys.Items)
                {
                    var c = CarPhysics.From(it);
                    if (it.I("_car_brand") == 40) { db.Traffic.Add(c); if (!db.TrafficById.ContainsKey(c.Id)) db.TrafficById[c.Id] = c; continue; }
                    if (string.IsNullOrEmpty(c.FileName) || c.FileName == "##") continue;
                    db.Cars.Add(c);
                    if (!db.ById.ContainsKey(c.Id)) db.ById[c.Id] = c;
                }

            var brands = root.Get("DBBrands");
            if (brands != null)
            {
                var byId = new Dictionary<int, string>();
                var logoById = new Dictionary<int, int>();
                foreach (var r in brands.Items) { byId[r.I("_hashcode")] = r.S("_manufacturer_name", ""); logoById[r.I("_hashcode")] = r.I("_logo_global_index", -1); }
                foreach (var c in db.Cars)
                {
                    if (c.Raw == null) continue;
                    int bid = c.Raw.I("_car_brand");
                    if (byId.TryGetValue(bid, out var bn) && !string.IsNullOrEmpty(bn)) c.Brand = bn;
                    if (logoById.TryGetValue(bid, out var li) && li >= 0 && li < 62) c.LogoIndex = li;
                }
            }
            return db;
        }
    }
}
