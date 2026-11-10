using UnityEngine;

/// FLOW meter: Kart Wars' answer to Mario Kart coins. Clean, committed driving
/// builds it (flat out on the road, drift boosts, tricks, slipstream, overtakes);
/// mistakes cost it (walls, obstacles, getting hit, grass, braking hard, rescues).
/// Every level = +1% top speed and a little acceleration, up to +10% at MAX FLOW.
/// Runs on the kart's owner (online: each machine for its own karts). CPUs use it too.
[DisallowMultipleComponent]
public class KartMomentum : MonoBehaviour
{
    public const int MaxLevel = 10;
    public const float SpeedPerLevel = 0.01f;

    public float Level { get; private set; }               // 0..10 (fractional)
    public int WholeLevel => Mathf.FloorToInt(Level + 0.0001f);
    public bool IsMax => Level >= MaxLevel - 0.001f;
    /// Last change (for the HUD pop): + gained, - lost.
    public float LastDelta { get; private set; }
    public float LastDeltaTime { get; private set; } = -99f;

    public event System.Action<int> OnLevelUp;              // new whole level
    public event System.Action<float> OnLost;               // levels lost

    VehicleController kart;
    int lastWhole, lastPos;

    public static KartMomentum For(VehicleController v)
    {
        var m = v.GetComponent<KartMomentum>();
        return m != null ? m : v.gameObject.AddComponent<KartMomentum>();
    }

    void Awake()
    {
        kart = GetComponent<VehicleController>();
        kart.OnBoostReleased += lvl => Add(0.5f + 0.45f * lvl);          // blue 0.95, orange 1.4, purple 1.85
        kart.OnTrick += () => Add(0.8f);
        kart.OnStartResult += r => { if (r > 0) Add(1.5f); };
        kart.OnBump += s => { if (s > 0.35f) Lose(1f + 2.5f * s); };      // walls / kart contact
        kart.OnCrash += () => Lose(5f);                                    // obstacles, head-on walls
        kart.OnSpinOut += () => Lose(4f);                                  // hit by an item / banana
        kart.OnRespawn += () => Lose(Level);                               // rescue drone: back to zero
    }

    bool lead;
    public void ResetRace() { var id = KartIdentity.For(kart); lead = id != null && id.IsLead; Level = 0f; lastWhole = 0; lastPos = 0; LastDelta = 0f; LastDeltaTime = -99f; Apply(); }

    public void Add(float amount)
    {
        if (amount <= 0f || !Running) return;
        if (lead) amount *= 1.3f;                 // constructors lead: no items, faster FLOW
        Level = Mathf.Min(MaxLevel, Level + amount);
        LastDelta = amount; LastDeltaTime = Time.time;
    }

    public void Lose(float amount)
    {
        if (amount <= 0f || !Running || Level <= 0.01f) return;
        float before = Level;
        Level = Mathf.Max(0f, Level - amount);
        LastDelta = Level - before; LastDeltaTime = Time.time;
        lastWhole = WholeLevel;
        OnLost?.Invoke(before - Level);
    }

    bool Running
    {
        get
        {
            var rm = RaceManager.Instance;
            return kart != null && !kart.remoteControlled && rm != null && rm.state == RaceState.Racing;
        }
    }

    void Update()
    {
        if (kart == null) return;
        if (!Running) { Apply(); return; }
        float dt = Time.deltaTime;
        float top = kart.topSpeedKmh;
        bool onRoad = kart.isGrounded && !kart.isOffroad;

        if (kart.pitOverride) { }                                           // pit lane: frozen
        else if (onRoad && kart.throttleHeld && !kart.brakeHeld && kart.currentSpeedKmh > top * 0.72f)
            Add(0.16f * dt);                                                // flat out, clean: ~60 s to fill
        if (kart.slipstreamCharge01 > 0.05f) Add(0.35f * dt);               // drafting someone
        if (kart.drifting && kart.isGrounded) Add(0.12f * dt);              // holding a drift

        if (kart.isOffroad && kart.isGrounded && !kart.isBoosting && kart.currentSpeedKmh > 15f) Drain(1.2f * dt);
        if (kart.brakeHeld && kart.currentSpeedKmh > 30f) Drain(0.8f * dt);

        // Overtakes: +0.6 per place gained (not in the start scramble)
        var rm = RaceManager.Instance;
        int pos = rm.GetKartPosition(kart);
        if (lastPos > 0 && pos < lastPos && rm.RaceClock > 6f) Add(0.6f * (lastPos - pos));
        lastPos = pos;

        int whole = WholeLevel;
        if (whole > lastWhole) OnLevelUp?.Invoke(whole);
        lastWhole = whole;
        Apply();
    }

    void Drain(float a) { if (Level > 0f) Level = Mathf.Max(0f, Level - a); }

    void Apply() => kart.momentumBoost = 1f + WholeLevel * SpeedPerLevel;
}
