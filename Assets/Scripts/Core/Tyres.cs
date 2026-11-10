using UnityEngine;

public enum TyreCompound : byte { Soft, Medium, Hard }

/// F1-style tyre compounds. Life is a share of the race (Life): soft ~27%, medium ~37%,
/// hard ~50%, so every race needs at least one stop. Worn tyres lose top speed and grip
/// (the kart slides), so a pit stop for fresh tyres becomes a real decision.
public static class Tyres
{
    public struct Spec
    {
        public string name;
        public char letter;
        public Color color;
        public float speed, grip, steer, wearPerLap;
    }

    static readonly Spec[] specs =
    {
        new Spec { name = "SOFT",   letter = 'S', color = new Color(1f, 0.22f, 0.2f),  speed = 1.05f,  grip = 1.16f, steer = 1.07f, wearPerLap = 0.40f },
        new Spec { name = "MEDIUM", letter = 'M', color = new Color(1f, 0.85f, 0.15f), speed = 1.015f, grip = 1.04f, steer = 1.02f, wearPerLap = 0.27f },
        new Spec { name = "HARD",   letter = 'H', color = new Color(0.95f, 0.95f, 0.95f), speed = 0.975f, grip = 0.93f, steer = 0.97f, wearPerLap = 0.17f },
    };

    /// Laps of the race being set up / run. Tyre life is a SHARE OF THE RACE, so the decision is the
    /// same puzzle in a 3, 6 or 20-lap race: a hard lasts about half the race (6 laps → ~3), a medium
    /// about 37%, a soft about 27%. Nobody reaches the flag on one set: you are the engineer, you
    /// decide when to box (softs = fast but 2–3 stops, hards = 1 stop but slower).
    public static int RaceLaps = 3;
    static readonly float[] lifeShare = { 0.27f, 0.37f, 0.50f };    // share of the race a set really lasts
    // Laps. Every set reaches at least the next pit entry (once a lap): a worn-out set now crawls
    // at 20 km/h instead of being flown to the pits, so a 0.8-lap soft was a trap in short races.
    static readonly float[] lifeMin   = { 1.2f, 1.5f, 2.0f };

    /// Typical driving (drifts, boosts, kerbs) wears ~1.6× the plain figure: the wear per metre is
    /// divided by this so Life() is what a set REALLY lasts for a normal driver.
    public const float DrivingWear = 1.6f;

    /// Laps a fresh set really lasts in this race (gentle driving: a bit more; drift spam: less).
    public static float Life(TyreCompound c)
    {
        int k = Mathf.Clamp((int)c, 0, 2);
        return Mathf.Max(lifeMin[k], lifeShare[k] * Mathf.Max(1, RaceLaps));
    }
    /// Kept for older callers: how much longer tyres last than in a 5-lap sprint.
    public static float LifeScale => Life(TyreCompound.Medium) / 1.85f;

    public static Spec Get(TyreCompound c)
    {
        var s = specs[Mathf.Clamp((int)c, 0, specs.Length - 1)];
        s.wearPerLap = 1f / Life(c);
        return s;
    }
    public static string Hex(TyreCompound c) => ColorUtility.ToHtmlStringRGB(Get(c).color);

    /// 0 while the tyres are fine, rising to 1 as they go off the cliff (≥ 60% wear).
    public static float Cliff(float wear) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, wear));

    // Degradation is felt from the first lap (linear) and then falls off the cliff: fresh rubber
    // is clearly faster, so the stop / undercut decides races.
    public static float SpeedFactor(TyreCompound c, float wear) => Get(c).speed * (1f - 0.07f * wear - 0.10f * Cliff(wear));
    public static float GripFactor(TyreCompound c, float wear)  => Get(c).grip * (1f - 0.22f * wear - 0.40f * Cliff(wear));
    public static float SteerFactor(TyreCompound c, float wear) => Get(c).steer * (1f - 0.06f * wear - 0.12f * Cliff(wear));

    /// Seconds per lap this set loses against the same compound new (lap of `lapSeconds`).
    public static float LapLoss(TyreCompound c, float wear, float lapSeconds) => lapSeconds * (Get(c).speed / Mathf.Max(0.5f, SpeedFactor(c, wear)) - 1f);
    /// Seconds per lap a fresh set of `to` gains over the current worn set.
    public static float FreshGain(TyreCompound from, float wear, TyreCompound to, float lapSeconds) => lapSeconds * (Get(to).speed / Mathf.Max(0.5f, SpeedFactor(from, wear)) - 1f);

    // ── Temperature (0 = stone cold … 1.2 = cooking) ──────────
    // Every compound has a working window. A fresh set out of the pits is COLD: less grip and a
    // little less speed until it is driven up to temperature (speed and drifting heat it). Softs
    // warm up in seconds but overheat if you chain long drifts (they then wear much faster);
    // hards need most of a sector to switch on. The out-lap after a stop is never free.
    static readonly float[] heatMin  = { 0.45f, 0.50f, 0.58f };
    static readonly float[] heatMax  = { 0.97f, 1.02f, 1.08f };
    static readonly float[] heatRate = { 0.050f, 0.034f, 0.021f };   // per second, towards the target
    public const float ColdFitHeat = 0.18f;     // a new set from the pits
    public const float GridHeat = 0.62f;        // tyre blankets on the grid

    public static float HeatMin(TyreCompound c) => heatMin[Mathf.Clamp((int)c, 0, 2)];
    public static float HeatMax(TyreCompound c) => heatMax[Mathf.Clamp((int)c, 0, 2)];

    /// Heat the tyres are driven towards: speed warms them, drifting / boosting cook them, grass cools.
    public static float HeatTarget(float speedNorm, bool drifting, bool boosting, bool offroad)
        => 0.24f + 0.48f * Mathf.Clamp01(speedNorm) + (drifting ? 0.5f : 0f) + (boosting ? 0.18f : 0f) - (offroad ? 0.12f : 0f);

    public static float StepHeat(TyreCompound c, float heat, float target, bool drifting, float dt)
    {
        float rate = heatRate[Mathf.Clamp((int)c, 0, 2)];
        if (target > heat) rate *= drifting ? 1.8f : 1f;
        else rate = Mathf.Max(rate, 0.035f);                         // they cool at a steady pace
        return Mathf.MoveTowards(heat, target, rate * dt);
    }

    /// -1 = cold, 0 = in the window, 1 = overheating.
    public static int HeatState(TyreCompound c, float heat) => heat < HeatMin(c) ? -1 : heat > HeatMax(c) ? 1 : 0;
    static float Cold(TyreCompound c, float heat) => Mathf.Clamp01(1f - heat / HeatMin(c));        // 0 warm .. 1 frozen
    static float Hot(TyreCompound c, float heat) => Mathf.Clamp01((heat - HeatMax(c)) / 0.2f);      // 0 ok .. 1 cooked
    public static float HeatGrip(TyreCompound c, float heat)  => 1f - 0.24f * Cold(c, heat) - 0.08f * Hot(c, heat);
    public static float HeatSpeed(TyreCompound c, float heat) => 1f - 0.045f * Cold(c, heat);
    public static float HeatWear(TyreCompound c, float heat)  => 1f + 1.1f * Hot(c, heat);

    // ── Punctures ─────────────────────────────────────────────
    // Tyres past 75% wear can burst when the kart crashes or is hit: limp to the pits.
    public const float PunctureFrom = 0.75f;
    public const float PunctureSpeed = 0.58f, PunctureGrip = 0.55f;
    public static float PunctureChance(float wear, bool crash) => wear < PunctureFrom ? 0f : (crash ? 0.9f : 0.6f) * Mathf.InverseLerp(PunctureFrom, 1f, wear) + 0.15f;

    /// CPU strategy for a race of n laps (deterministic per grid slot).
    /// Laps a compound really lasts for a CPU (kept a little short: they box before the cliff).
    public static float CpuLife(TyreCompound c) => 0.92f / Mathf.Max(0.01f, Get(c).wearPerLap);

    public static TyreCompound CpuStart(int laps, int slot)
    {
        // A mix of strategies on every grid: soft = 2–3 stops, medium = 2, hard = 1
        switch (slot % 4)
        {
            case 0: case 2: return TyreCompound.Soft;   // aggressive: one stop
            case 1: return TyreCompound.Medium;
            default: return TyreCompound.Hard;          // long first stint
        }
    }
}
