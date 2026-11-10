using System;
using UnityEngine;

/// The selectable racers: the 10 PEAK pilots (Oct 30: they replaced the Kenney Car Kit drivers,
/// whose meshes still live in Resources/CharacterRoster.asset but are no longer used).
[CreateAssetMenu(fileName = "CharacterRoster", menuName = "Kart Wars/Character Roster")]
public class CharacterRoster : ScriptableObject
{
    [Serializable]
    public class Racer
    {
        public string name = "Oodi";
        public string archetype = "Balanced";
        public Mesh body;
        public Mesh driver;
        public Color defaultColor = Color.white;
        [Range(1, 5)] public int speed = 3;      // top speed
        [Range(1, 5)] public int accel = 3;      // acceleration
        [Range(1, 5)] public int handling = 3;   // steering / drift
        [Range(1, 5)] public int weight = 3;     // bumps
    }

    public Racer[] racers = new Racer[0];       // legacy Kenney racers (asset), replaced by the PEAK pilots

    static CharacterRoster cached;
    public static CharacterRoster Load()
    {
        if (cached == null) cached = Resources.Load<CharacterRoster>("CharacterRoster");
        return cached;
    }

    static Racer P(string name, string archetype, string hex, int sp, int ac, int ha, int we)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        return new Racer { name = name, archetype = archetype, defaultColor = c, speed = sp, accel = ac, handling = ha, weight = we };
    }

    /// The 10 PEAK pilots in kart suits (Characters/PeakPilot.cs), same order as PeakPilot.Keys.
    public static readonly Racer[] Pilots =
    {
        P("Azulito",   "Balanced",     "3FA2FF", 3, 3, 3, 3),
        P("Limón",     "Lightweight",  "B8E62E", 2, 5, 4, 1),
        P("Mandarina", "Speedster",    "FF9A2E", 4, 3, 3, 3),
        P("Morita",    "Drifter",      "9B4DFF", 3, 3, 5, 2),
        P("Dorado",    "Heavy",        "FFC81F", 5, 2, 2, 5),
        P("Coral",     "Brawler",      "F0413F", 4, 2, 3, 4),
        P("Menta",     "Technician",   "2ED3B4", 3, 4, 4, 2),
        P("Rosa",      "Featherweight","FF6FB0", 2, 4, 5, 1),
        P("Nieve",     "All-rounder",  "E8ECF5", 3, 4, 3, 3),
        P("Cacao",     "Cruiser",      "3A3FA8", 4, 3, 2, 5),
    };

    public static int Count => Pilots.Length;
    public static Racer Get(int index) => Pilots[((index % Pilots.Length) + Pilots.Length) % Pilots.Length];

    /// Swaps the kart's body + driver meshes and applies the racer's stats.
    public static void Apply(VehicleController kart, int index) => Apply(kart, index, 0, 0);

    /// Driver + body + wheels (KartLook): meshes and combined stats.
    public static void Apply(VehicleController kart, int index, int body, int wheels) => Apply(kart, index, body, wheels, 0);

    /// Driver + body + wheels + aero part: meshes and combined stats.
    public static void Apply(VehicleController kart, int index, int body, int wheels, int aero)
    {
        var racer = Get(index);
        if (kart == null || racer == null || kart.kartModel == null) return;

        foreach (var mf in kart.kartModel.GetComponentsInChildren<MeshFilter>(true))
        {
            string n = mf.name.ToLowerInvariant();
            if (n.Contains("wheel")) continue;
            if (n.Contains("character") && racer.driver != null) mf.sharedMesh = racer.driver;
            else if (n == "box" && racer.body != null) mf.sharedMesh = racer.body;
        }

        KartLook.Apply(kart, body, wheels, aero);
        KartLook.SetPilot(kart, index);
        KartLook.Stats(index, body, wheels, aero, out int sp, out int ac, out int ha, out int we, out int off);
        kart.driftChargeBonus = KartLook.GetAero(aero).driftCharge;

        // Stats: 3 = baseline. Small, readable differences (Mario Kart style).
        // Top speed: stat 3..6 only (KartLook.MinSpeedStat), 2.5% a point, so no combo is out of the race.
        var baseline = StatBaseline.For(kart);
        kart.topSpeedKmh       = baseline.top * (1f + (sp - 4) * 0.025f);     // speed stat 3..6 = -2.5% .. +5%
        kart.accelTime         = baseline.accel * (1f - (ac - 3) * 0.08f);
        float h = 1f + (ha - 3) * 0.06f;
        kart.steerRateLowSpeed = baseline.steerLow * h;
        kart.steerRateTopSpeed = baseline.steerTop * h;
        kart.driftRateInward   = baseline.driftIn * h;
        kart.driftRateNeutral  = baseline.driftNeutral * h;
        kart.driftChargeRate   = baseline.charge * (1f + (ha - 3) * 0.05f);
        kart.weight            = we;
        kart.offroadSpeedFactor = Mathf.Min(0.92f, baseline.offroad + off * 0.07f);
    }
}

/// Remembers a kart's original tuning so applying a racer twice never compounds.
public class StatBaseline : MonoBehaviour
{
    public float top, accel, steerLow, steerTop, driftIn, driftNeutral, charge, offroad;

    public static StatBaseline For(VehicleController v)
    {
        var b = v.GetComponent<StatBaseline>();
        if (b != null) return b;
        b = v.gameObject.AddComponent<StatBaseline>();
        b.top = v.topSpeedKmh; b.accel = v.accelTime;
        b.steerLow = v.steerRateLowSpeed; b.steerTop = v.steerRateTopSpeed;
        b.driftIn = v.driftRateInward; b.driftNeutral = v.driftRateNeutral;
        b.charge = v.driftChargeRate;
        b.offroad = v.offroadSpeedFactor;
        return b;
    }
}

/// The local player's saved choices (PlayerPrefs).
public static class PlayerProfile
{
    // Session-only overrides (command-line test flags never touch saved prefs)
    public static string OverrideName;
    public static int OverrideCharacter = -1, OverrideColor = -1, OverrideBody = -1, OverrideWheels = -1, OverrideAero = -1, OverrideTeam = -1;

    public static string Name
    {
        get => OverrideName ?? PlayerPrefs.GetString("kw_name", "Player");
        set => PlayerPrefs.SetString("kw_name", string.IsNullOrWhiteSpace(value) ? "Player" : value.Trim().Substring(0, Mathf.Min(14, value.Trim().Length)));
    }
    public static int Character
    {
        get => OverrideCharacter >= 0 ? OverrideCharacter : PlayerPrefs.GetInt("kw_char", 1);
        set => PlayerPrefs.SetInt("kw_char", value);
    }
    /// Vehicle body / wheels (KartLook indexes)
    public static int Body
    {
        get => Mathf.Clamp(OverrideBody >= 0 ? OverrideBody : PlayerPrefs.GetInt("kw_body", 0), 0, KartLook.Bodies.Length - 1);
        set => PlayerPrefs.SetInt("kw_body", value);
    }
    public static int Wheels
    {
        get => Mathf.Clamp(OverrideWheels >= 0 ? OverrideWheels : PlayerPrefs.GetInt("kw_wheels", 0), 0, KartLook.WheelSets.Length - 1);
        set => PlayerPrefs.SetInt("kw_wheels", value);
    }
    /// body (low 4 bits) + wheels (high 4 bits), as sent over the network
    public static int Aero
    {
        get => Mathf.Clamp(OverrideAero >= 0 ? OverrideAero : PlayerPrefs.GetInt("kw_aero", 0), 0, KartLook.AeroParts.Length - 1);
        set => PlayerPrefs.SetInt("kw_aero", value);
    }
    /// Constructors: the team ("escudería") this player races for (Teams.Names index).
    /// The LEAD driver of the team is drawn at random before the race.
    public static int Team
    {
        get => Mathf.Clamp(OverrideTeam >= 0 ? OverrideTeam : PlayerPrefs.GetInt("kw_team", 0), 0, Teams.Count - 1);
        set => PlayerPrefs.SetInt("kw_team", ((value % Teams.Count) + Teams.Count) % Teams.Count);
    }
    /// This player's kart look, as sent in the roster.
    public static ushort MyLook() => PackKart(Body, Wheels, Aero);

    /// body (6 bits) + wheels (4 bits) + aero (4 bits), as sent over the network
    public static ushort PackKart(int body, int wheels, int aero = 0) => (ushort)((body & 63) | ((wheels & 15) << 6) | ((aero & 15) << 10));
    public static void UnpackKart(ushort k, out int body, out int wheels, out int aero) { body = k & 63; wheels = (k >> 6) & 15; aero = (k >> 10) & 15; }

    public static TyreCompound Tyre
    {
        get => (TyreCompound)Mathf.Clamp(PlayerPrefs.GetInt("kw_tyre", 1), 0, 2);
        set => PlayerPrefs.SetInt("kw_tyre", (int)value);
    }
    public static int ColorIndex
    {
        get => OverrideColor >= 0 ? OverrideColor : PlayerPrefs.GetInt("kw_color", 0);
        set => PlayerPrefs.SetInt("kw_color", value);
    }
}
