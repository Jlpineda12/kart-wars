using System.Collections.Generic;
using UnityEngine;

/// Mario Kart style per-kart effects, built at runtime from CC0 Kenney textures:
///  • Drift: streak sparks + twinkles + electric crackle + wheel flames + glow,
///    coloured by turbo tier (white → blue → orange → purple), level-up flash
///  • Turbo: stretched exhaust flames coloured by tier, hot core, speed ribbons,
///    wind swirl, release shockwave
///  • Rocket start burst / stalled black smoke, revving puffs on the grid
///  • Tire smoke, off-road dust, skid marks, landing dust ring, hop puff
///  • Impact sparks, spin-out stars, trick sparkle, slipstream wind
///  • Shared world bursts (item boxes, finish confetti)
[RequireComponent(typeof(VehicleController))]
public class KartVFX : MonoBehaviour
{
    public static readonly Color White  = new Color(1f, 1f, 1f);
    public static readonly Color Blue   = new Color(0.25f, 0.6f, 1f);
    public static readonly Color Orange = new Color(1f, 0.5f, 0.08f);
    public static readonly Color Purple = new Color(0.95f, 0.3f, 1f);
    public static readonly Color Fire   = new Color(1f, 0.55f, 0.12f);
    public static readonly Color Wind   = new Color(0.7f, 0.95f, 1f);

    VehicleController v;
    bool built;

    struct Wheel
    {
        public ParticleSystem streaks, twinkles, crackle, flames, glow, smoke;
        public TrailRenderer skid;
    }
    readonly List<Wheel> wheels = new List<Wheel>();
    ParticleSystem exhaustFlame, exhaustCore, swirl, wind, revPuffs;
    ParticleSystem dust, sparksWorld, stars, rings, flash;
    readonly List<TrailRenderer> ribbons = new List<TrailRenderer>();
    Vector3 exhaustLocal;
    Transform model;
    Light underglow, exhaustLight;
    const float Hdr = 2.4f;   // HDR boost so bloom turns glows into neon
    float revTimer;

    static ParticleSystem worldBursts, worldStars;

    public static Color TierColor(int tier) => tier switch
    {
        0 => Wind,
        1 => Blue,
        2 => Orange,
        3 => Purple,
        _ => Fire
    };

    public static Color DriftColor(int level) => level switch
    {
        1 => Blue,
        2 => Orange,
        3 => Purple,
        _ => White
    };

    void Awake() => v = GetComponent<VehicleController>();
    void Start() => Build();

    // ════════════════════════════════════════════════════════════
    void Build()
    {
        if (built) return;
        built = true;
        model = v.kartModel != null ? v.kartModel : transform;

        var rear = new List<Vector3>();
        if (v.backWheels != null)
            foreach (Transform w in v.backWheels) rear.Add(model.InverseTransformPoint(w.position));
        if (rear.Count == 0) { rear.Add(new Vector3(-0.45f, 0.15f, -0.6f)); rear.Add(new Vector3(0.45f, 0.15f, -0.6f)); }

        foreach (var lp in rear)
        {
            Vector3 ground = lp + Vector3.down * 0.1f;
            wheels.Add(new Wheel
            {
                streaks  = Streaks(model, ground),
                twinkles = Twinkles(model, ground),
                crackle  = Crackle(model, ground + Vector3.up * 0.1f),
                flames   = WheelFlames(model, ground),
                glow     = Glow(model, ground + Vector3.up * 0.12f),
                smoke    = Smoke(model, ground),
                skid     = Skid(model, lp),
            });
        }

        Vector3 avg = Vector3.zero; foreach (var lp in rear) avg += lp; avg /= rear.Count;
        exhaustLocal = new Vector3(0f, avg.y + 0.3f, avg.z - 0.3f);
        exhaustFlame = ExhaustFlame(model, exhaustLocal);
        exhaustCore  = ExhaustCore(model, exhaustLocal);
        swirl        = Swirl(model);
        wind         = WindLines(model);
        revPuffs     = RevPuffs(model, exhaustLocal);
        foreach (var lp in rear) ribbons.Add(Ribbon(model, new Vector3(lp.x * 1.1f, lp.y + 0.35f, lp.z - 0.1f)));

        // Neon lights: underglow while drifting, exhaust light while boosting
        underglow    = NeonLight("NeonUnderglow", new Vector3(0f, avg.y + 0.1f, avg.z * 0.5f), 4.5f);
        exhaustLight = NeonLight("NeonExhaust", exhaustLocal + new Vector3(0f, 0.2f, -0.6f), 6f);

        dust        = Bursts("Dust", VFXLib.Alpha("smoke_07"), 0.6f, -0.1f, 300);
        sparksWorld = Bursts("ImpactSparks", VFXLib.Additive("trace_01_rotated"), 0.25f, 1.2f, 200, stretch: true);
        stars       = Bursts("Stars", VFXLib.Additive("star_06"), 0.8f, 0.1f, 100);
        rings       = Bursts("Rings", VFXLib.Additive("light_03"), 0.3f, 0f, 20);
        VFXLib.Size(rings, 0.2f, 1f);
        flash       = Bursts("Flash", VFXLib.Additive("star_06"), 0.15f, 0f, 20);

        v.OnLand        += i =>
        {
            Ring(transform.position + Vector3.down * 0.35f, 2.5f + i * 2f, new Color(0.85f, 0.8f, 0.7f, 0.6f), false);
            VFXLib.Burst(dust, transform.position + Vector3.down * 0.3f, 8 + (int)(i * 16), new Color(0.82f, 0.76f, 0.66f, 0.8f), 0.6f, 1.4f, 2.5f, Vector3.up);
        };
        v.OnHop         += () => VFXLib.Burst(dust, transform.position + Vector3.down * 0.3f, 5, new Color(0.9f, 0.9f, 0.9f, 0.6f), 0.4f, 0.8f, 1.2f);
        // Contacts, crashes, punctures and hits: KartCrashFX (sparks at the real contact point, debris…)
        if (GetComponent<KartCrashFX>() == null) gameObject.AddComponent<KartCrashFX>();
        if (GetComponent<KartWaterFX>() == null) gameObject.AddComponent<KartWaterFX>();    // splashes, wake, bubbles, turbo-jump flash
        v.OnSpinOut     += () => VFXLib.Burst(stars, transform.position + Vector3.up * 1.6f, 14, new Color(1f, 0.95f, 0.35f), 0.35f, 0.6f, 2.5f, Vector3.up * 2f);
        v.OnTrick       += () => { VFXLib.Burst(stars, transform.position + Vector3.up * 0.8f, 16, Wind, 0.3f, 0.6f, 4f); Ring(transform.position, 3f, Wind, true); };
        v.OnDriftLevel  += LevelUp;
        v.OnBoostReleased += lvl => ReleaseBurst(DriftColor(lvl), 0.6f + lvl * 0.25f);
        v.OnStartResult += StartResult;
        v.OnRespawn     += () => { foreach (var w in wheels) w.skid.Clear(); foreach (var r in ribbons) r.Clear(); };
    }

    Light NeonLight(string name, Vector3 local, float range)
    {
        var go = new GameObject(name);
        go.transform.SetParent(model, false);
        go.transform.localPosition = local;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = range;
        l.intensity = 0f;
        l.shadows = LightShadows.None;
        l.renderMode = LightRenderMode.ForcePixel;
        l.enabled = false;
        return l;
    }

    static Color Neon(Color c, float k = Hdr) => new Color(c.r * k, c.g * k, c.b * k, c.a);

    // ── Drift factories ────────────────────────────────────────
    ParticleSystem Streaks(Transform parent, Vector3 pos)
    {
        var ps = VFXLib.System("DriftStreaks", parent, pos, VFXLib.Additive("trace_01_rotated"), true, 300);
        ps.transform.localRotation = Quaternion.Euler(-30f, 180f, 0f);
        var m = ps.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.1f, 0.22f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(5f, 10f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
        m.gravityModifier = 1.5f;
        var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 40f; sh.radius = 0.05f;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.05f; r.lengthScale = 1f;
        VFXLib.Size(ps, 1f, 0.3f);
        return ps;
    }

    ParticleSystem Twinkles(Transform parent, Vector3 pos)
    {
        var ps = VFXLib.System("DriftTwinkles", parent, pos, VFXLib.Additive("star_04"), true, 100);
        var m = ps.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.15f;
        VFXLib.Size(ps, 1f, 0.2f);
        return ps;
    }

    ParticleSystem Crackle(Transform parent, Vector3 pos)
    {
        var ps = VFXLib.System("DriftCrackle", parent, pos, VFXLib.Additive("spark_02"), false, 30);
        var m = ps.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
        m.startSpeed = 0f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        return ps;
    }

    ParticleSystem WheelFlames(Transform parent, Vector3 pos)
    {
        var ps = VFXLib.System("DriftFlames", parent, pos, VFXLib.Additive("flame_05"), false, 80);
        var m = ps.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.2f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
        var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.12f;
        sh.rotation = new Vector3(90f, 0f, 0f);
        VFXLib.Size(ps, 0.6f, 1f);
        return ps;
    }

    ParticleSystem Glow(Transform parent, Vector3 pos)
    {
        var ps = VFXLib.System("DriftGlow", parent, pos, VFXLib.Additive("circle_05"), false, 40);
        var m = ps.main;
        m.startLifetime = 0.08f;
        m.startSpeed = 0f;
        return ps;
    }

    ParticleSystem Smoke(Transform parent, Vector3 pos)
    {
        var ps = VFXLib.System("TireSmoke", parent, pos, VFXLib.Alpha("smoke_04"), true, 160);
        var m = ps.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.2f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.gravityModifier = -0.05f;
        var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.15f;
        var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1f, 1f);
        VFXLib.Size(ps, 0.5f, 2.2f);
        VFXLib.Fade(ps, Color.white, Color.white, 0.1f);
        return ps;
    }

    TrailRenderer Skid(Transform parent, Vector3 wheelPos)
    {
        var go = new GameObject("SkidMark");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(wheelPos.x, wheelPos.y - 0.22f, wheelPos.z);
        go.transform.rotation = Quaternion.LookRotation(Vector3.up);
        var t = go.AddComponent<TrailRenderer>();
        t.sharedMaterial = new Material(VFXLib.Alpha("smoke_04")) { mainTexture = VFXLib.Soft() };
        t.alignment = LineAlignment.TransformZ;
        t.time = 3.5f;
        t.minVertexDistance = 0.25f;
        t.widthMultiplier = 0.26f;
        t.emitting = false;
        t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(0.05f, 0.05f, 0.05f), 0f), new GradientColorKey(new Color(0.05f, 0.05f, 0.05f), 1f) },
                  new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
        t.colorGradient = g;
        return t;
    }

    // ── Turbo factories ────────────────────────────────────────
    ParticleSystem ExhaustFlame(Transform parent, Vector3 pos)
    {
        var ps = VFXLib.System("TurboFlame", parent, pos, VFXLib.Additive("flame_05_rotated"), true, 400);
        ps.transform.localRotation = Quaternion.Euler(-6f, 180f, 0f);
        var m = ps.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.1f, 0.18f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(7f, 12f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.85f);
        var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8f; sh.radius = 0.12f;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 1.6f;
        VFXLib.Size(ps, 1f, 0.25f);
        return ps;
    }

    ParticleSystem ExhaustCore(Transform parent, Vector3 pos)
    {
        var ps = VFXLib.System("TurboCore", parent, pos, VFXLib.Additive("muzzle_01"), false, 60);
        ps.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var m = ps.main;
        m.startLifetime = 0.06f;
        m.startSpeed = 0f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.2f);
        m.startRotation = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
        return ps;
    }

    ParticleSystem Swirl(Transform parent)
    {
        var ps = VFXLib.System("TurboSwirl", parent, new Vector3(0f, 0.6f, 0f), VFXLib.Additive("twirl_01"), false, 30);
        var m = ps.main;
        m.startLifetime = 0.22f;
        m.startSpeed = 0f;
        m.startSize = new ParticleSystem.MinMaxCurve(2.2f, 2.8f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(8f, 12f);
        VFXLib.Size(ps, 0.7f, 1.2f);
        VFXLib.Fade(ps, Color.white, Color.white, 0.2f);
        return ps;
    }

    ParticleSystem WindLines(Transform parent)
    {
        var ps = VFXLib.System("WindLines", parent, new Vector3(0f, 0.6f, 2.5f), VFXLib.Additive("trace_01_rotated"), true, 150);
        ps.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var m = ps.main;
        m.startLifetime = 0.3f;
        m.startSpeed = 16f;
        m.startSize = 0.25f;
        var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.5f; sh.radiusThickness = 0.15f;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.06f; r.lengthScale = 1f;
        VFXLib.Fade(ps, Color.white, Color.white, 0.2f);
        return ps;
    }

    ParticleSystem RevPuffs(Transform parent, Vector3 pos)
    {
        var ps = VFXLib.System("RevPuffs", parent, pos, VFXLib.Alpha("smoke_04"), true, 60);
        ps.transform.localRotation = Quaternion.Euler(-20f, 180f, 0f);
        var m = ps.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
        var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 20f; sh.radius = 0.05f;
        VFXLib.Size(ps, 0.6f, 2f);
        VFXLib.Fade(ps, new Color(0.6f, 0.6f, 0.65f), new Color(0.8f, 0.8f, 0.85f));
        return ps;
    }

    TrailRenderer Ribbon(Transform parent, Vector3 pos)
    {
        var go = new GameObject("SpeedRibbon");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var t = go.AddComponent<TrailRenderer>();
        t.sharedMaterial = new Material(VFXLib.Additive("trace_01")) { mainTexture = VFXLib.Soft() };
        t.time = 0.28f;
        t.minVertexDistance = 0.2f;
        t.widthCurve = AnimationCurve.EaseInOut(0f, 0.22f, 1f, 0f);
        t.emitting = false;
        t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return t;
    }

    ParticleSystem Bursts(string name, Material mat, float life, float gravity, int max, bool stretch = false)
    {
        var ps = VFXLib.System(name, transform, Vector3.zero, mat, true, max);
        var m = ps.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life * 1.3f);
        m.gravityModifier = gravity;
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        if (stretch)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.05f; r.lengthScale = 1f;
        }
        else VFXLib.Size(ps, 1f, 0.4f);
        return ps;
    }

    // ── One-shot effects ───────────────────────────────────────
    void Ring(Vector3 pos, float size, Color color, bool faceCamera)
    {
        if (rings == null) return;
        var r = rings.GetComponent<ParticleSystemRenderer>();
        r.renderMode = faceCamera ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.HorizontalBillboard;
        VFXLib.Burst(rings, pos, 1, color, size, size, 0f, default, 0.3f);
    }

    void LevelUp(int level)
    {
        Color c = DriftColor(level);
        foreach (var w in wheels)
        {
            Vector3 p = w.glow.transform.position;
            VFXLib.Burst(flash, p, 1, c, 1.6f + level * 0.4f, 2f + level * 0.4f, 0f, default, 0.15f);
            VFXLib.Burst(stars, p, 4 + level * 2, c, 0.25f, 0.5f, 3f, Vector3.up * 2f, 0.4f);
        }
    }

    void ReleaseBurst(Color c, float strength)
    {
        Vector3 p = model.TransformPoint(exhaustLocal);
        Ring(p, 2.5f + strength * 2f, c, true);
        VFXLib.Burst(flash, p, 1, c, 2.5f * strength, 3f * strength, 0f, default, 0.18f);
        exhaustFlame.Emit((int)(25 * strength));
        VFXLib.Burst(sparksWorld, p, (int)(14 * strength), c, 0.2f, 0.4f, 8f, -transform.forward * 4f);
    }

    void StartResult(int result)
    {
        Vector3 p = model.TransformPoint(exhaustLocal);
        if (result > 0)
        {
            ReleaseBurst(Fire, 1.6f);
            Ring(transform.position + Vector3.down * 0.3f, 6f, new Color(1f, 0.9f, 0.7f, 0.8f), false);
            VFXLib.Burst(dust, transform.position, 18, new Color(0.85f, 0.8f, 0.7f, 0.8f), 0.8f, 1.6f, 3f, Vector3.up);
        }
        else
        {
            VFXLib.Burst(dust, p + Vector3.up * 0.3f, 22, new Color(0.15f, 0.15f, 0.15f, 0.9f), 0.6f, 1.3f, 1.5f, Vector3.up * 2f);
        }
    }

    // ── Per frame ──────────────────────────────────────────────
    void Update()
    {
        if (!built) return;
        float dt = Time.deltaTime;
        bool groundDrift = v.drifting && v.isGrounded;
        int lvl = v.driftMode;
        Color lc = DriftColor(lvl);

        float streakRate = groundDrift ? (lvl == 0 ? 14f : 50f + lvl * 22f) : 0f;
        float twinkle    = groundDrift && lvl > 0 ? 18f + lvl * 8f : 0f;
        float crackle    = groundDrift && lvl >= 2 ? 14f + lvl * 6f : 0f;
        float flames     = groundDrift && lvl >= 2 ? 26f + lvl * 8f : 0f;
        float glowRate   = groundDrift && lvl > 0 ? 40f : 0f;

        bool dusty = v.isOffroad && v.isGrounded && v.currentSpeedKmh > 20f;
        bool spray = v.inWater && v.isGrounded && v.currentSpeedKmh > 8f;          // river ford: white water at every wheel
        float smokeRate = spray ? 70f + v.currentSpeedKmh * 0.6f : groundDrift ? 16f : dusty ? 22f : 0f;
        Color smokeCol = spray ? new Color(0.78f, 0.92f, 1f, 0.95f) : dusty && !v.drifting ? new Color(0.66f, 0.55f, 0.4f, 0.8f) : new Color(0.92f, 0.92f, 0.95f, 0.55f);

        foreach (var w in wheels)
        {
            Set(w.streaks, streakRate, Neon(lc, 1.8f));
            Set(w.twinkles, twinkle, Neon(Color.Lerp(lc, Color.white, 0.4f), 1.6f));
            Set(w.crackle, crackle, Neon(lc));
            Set(w.flames, flames, Neon(lc, 1.8f));
            Set(w.glow, glowRate, Neon(lc));
            var gm = w.glow.main; gm.startSize = 0.9f + lvl * 0.35f + Mathf.Sin(Time.time * 40f) * 0.1f;
            Set(w.smoke, smokeRate, smokeCol);
            w.skid.emitting = groundDrift && !v.isOffroad;
        }

        // Turbo, coloured by what caused it
        bool boost = v.isBoosting;
        Color tc = TierColor(v.BoostTier);
        float boostFade = Mathf.Clamp01(v.BoostTimeLeft / 0.35f);
        Set(exhaustFlame, boost ? 150f * boostFade + 30f : 0f, Neon(Color.Lerp(tc, Color.white, 0.25f), 1.7f));
        Set(exhaustCore, boost ? 50f : 0f, Neon(Color.Lerp(tc, Color.white, 0.5f)));

        // Neon lights (flicker a little like a real flame / spark)
        float flicker = 0.85f + Mathf.PerlinNoise(Time.time * 18f, 0.3f) * 0.3f;
        bool glowOn = groundDrift && lvl > 0;
        underglow.enabled = glowOn || underglow.intensity > 0.05f;
        underglow.color = lc;
        underglow.intensity = Mathf.MoveTowards(underglow.intensity, glowOn ? (1.5f + lvl * 1.2f) * flicker : 0f, dt * 20f);
        exhaustLight.enabled = boost || exhaustLight.intensity > 0.05f;
        exhaustLight.color = Color.Lerp(tc, Color.white, 0.2f);
        exhaustLight.intensity = Mathf.MoveTowards(exhaustLight.intensity, boost ? 4.5f * flicker * (0.5f + 0.5f * boostFade) : 0f, dt * 25f);
        Set(swirl, boost && v.BoostTier != 0 ? 10f : 0f, new Color(tc.r, tc.g, tc.b, 0.35f));
        foreach (var r in ribbons)
        {
            r.emitting = boost;
            if (boost)
            {
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.Lerp(tc, Color.white, 0.3f), 0f), new GradientColorKey(tc, 1f) },
                          new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
                r.colorGradient = g;
            }
        }

        Set(wind, v.slipstreamCharge01 > 0.2f ? 55f * v.slipstreamCharge01 : 0f, new Color(0.8f, 0.95f, 1f, 0.5f));

        // Revving on the grid: exhaust puffs
        if (v.inputLocked && v.throttleHeld)
        {
            revTimer -= dt;
            if (revTimer <= 0f) { revTimer = 0.12f; revPuffs.Emit(1); }
        }
    }

    static void Set(ParticleSystem ps, float rate, Color color)
    {
        if (ps == null) return;
        var em = ps.emission; em.rateOverTime = rate;
        var m = ps.main; m.startColor = color;
    }

    // ── Shared world bursts (item boxes, confetti) ─────────────
    public static void WorldBurst(Vector3 pos, int count, bool rainbow, float speed = 6f)
    {
        if (worldBursts == null)
        {
            var holder = new GameObject("VFX World Bursts");
            worldBursts = VFXLib.System("Confetti", holder.transform, Vector3.zero, VFXLib.Additive("circle_05"), true, 600);
            var m = worldBursts.main;
            m.gravityModifier = 0.8f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            VFXLib.Size(worldBursts, 1f, 0.3f);
            worldStars = VFXLib.System("Sparkles", holder.transform, Vector3.zero, VFXLib.Additive("star_06"), true, 200);
            var sm = worldStars.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            VFXLib.Size(worldStars, 1f, 0.2f);
        }
        for (int i = 0; i < count; i++)
        {
            Color c = rainbow ? Color.HSVToRGB(Random.value, 0.7f, 1f) : new Color(1f, 0.9f, 0.4f);
            VFXLib.Burst(worldBursts, pos + Random.insideUnitSphere * 0.5f, 1, c, 0.15f, 0.35f, speed, Vector3.up * speed * 0.6f);
        }
        VFXLib.Burst(worldStars, pos, Mathf.Max(3, count / 6), Color.white, 0.6f, 1.2f, speed * 0.5f);
    }
}
