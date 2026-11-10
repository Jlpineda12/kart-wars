using System.Collections.Generic;
using UnityEngine;

/// Damage / collision effects for one kart (added by KartVFX). All particles live in shared
/// world-space systems, so a burst keeps flying when the kart drives away.
///  • Contact (wall, obstacle, kart): sparks sprayed along the surface at the contact point,
///    a flash, and loose bits of bodywork in the kart's own livery on hard hits.
///  • Crash: debris explosion (livery chunks + dark chassis bits that bounce on the road),
///    dust cloud, shockwave ring, then the engine smokes for a few seconds.
///  • Item hit / spin-out: smoke puff and a few panels flying off.
///  • Puncture: bang of rubber chunks, then the bare rim scrapes sparks while you limp to the pits.
///  • Hard landing: undercarriage scrape sparks. Overheated tyres: white smoke wisps.
///  • Online karts: a sudden big speed drop plays a crash, so you see other players' accidents too.
public class KartCrashFX : MonoBehaviour
{
    VehicleController v;
    Transform model;
    float smokeUntil, smokeTimer, rimTimer, hotTimer;
    float remoteSpeed, remoteDropTimer, remoteCooldown;
    Color[] livery;
    Transform liveryFrom;

    static ParticleSystem debris, sparks, smoke, dust, ring, flash, rubber;
    static readonly Color Spark = new Color(1f, 0.78f, 0.32f);
    static readonly Color Chassis = new Color(0.16f, 0.17f, 0.2f);

    void Awake() { v = GetComponent<VehicleController>(); model = v != null && v.kartModel != null ? v.kartModel : transform; }

    void Start()
    {
        if (v == null) { enabled = false; return; }
        EnsureSystems();
        v.OnImpact   += Impact;
        v.OnCrash    += Crash;
        v.OnSpinOut  += SpinOut;
        v.OnPuncture += Puncture;
        v.OnLand     += Land;
    }

    void OnDestroy()
    {
        if (v == null) return;
        v.OnImpact -= Impact; v.OnCrash -= Crash; v.OnSpinOut -= SpinOut; v.OnPuncture -= Puncture; v.OnLand -= Land;
    }

    // ── Shared systems ─────────────────────────────────────────
    static void EnsureSystems()
    {
        if (debris != null) return;
        var holder = new GameObject("VFX Crash").transform;
        Object.DontDestroyOnLoad(holder.gameObject);

        // Chunky bodywork pieces: lit-looking cubes (unlit particle material, per-particle colour)
        var cubeGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var cube = cubeGo.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(cubeGo);
        var solid = new Material(VFXLib.Alpha("smoke_07")) { name = "CrashSolid" };
        solid.SetTexture("_BaseMap", Texture2D.whiteTexture); solid.mainTexture = Texture2D.whiteTexture;

        debris = VFXLib.System("Debris", holder, Vector3.zero, solid, true, 500);
        MeshParticles(debris, cube, 2.6f, new ParticleSystem.MinMaxCurve(0.9f, 1.7f));
        rubber = VFXLib.System("Rubber", holder, Vector3.zero, solid, true, 300);
        MeshParticles(rubber, cube, 2.2f, new ParticleSystem.MinMaxCurve(0.6f, 1.2f));

        sparks = VFXLib.System("CrashSparks", holder, Vector3.zero, VFXLib.Additive("trace_01_rotated"), true, 600);
        var sm = sparks.main; sm.gravityModifier = 1.4f; sm.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
        var sr = sparks.GetComponent<ParticleSystemRenderer>(); sr.renderMode = ParticleSystemRenderMode.Stretch; sr.velocityScale = 0.06f; sr.lengthScale = 1.2f;
        VFXLib.Size(sparks, 1f, 0.3f);

        smoke = VFXLib.System("CrashSmoke", holder, Vector3.zero, VFXLib.Alpha("smoke_07"), true, 400);
        var smm = smoke.main; smm.gravityModifier = -0.12f; smm.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2f);
        smm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        VFXLib.Size(smoke, 0.6f, 2.2f);
        var rot = smoke.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1f, 1f);

        dust = VFXLib.System("CrashDust", holder, Vector3.zero, VFXLib.Alpha("smoke_07"), true, 300);
        var dm = dust.main; dm.gravityModifier = 0.05f; dm.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
        VFXLib.Size(dust, 0.7f, 1.8f);
        var dl = dust.limitVelocityOverLifetime; dl.enabled = true; dl.limit = 1.5f; dl.dampen = 0.15f;

        ring = VFXLib.System("CrashRing", holder, Vector3.zero, VFXLib.Additive("light_03"), true, 30);
        var rm = ring.main; rm.startLifetime = 0.35f;
        ring.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        VFXLib.Size(ring, 0.25f, 1f);

        flash = VFXLib.System("CrashFlash", holder, Vector3.zero, VFXLib.Additive("star_06"), true, 40);
        var fm = flash.main; fm.startLifetime = 0.14f;
        VFXLib.Size(flash, 1f, 0.3f);
    }

    static void MeshParticles(ParticleSystem ps, Mesh mesh, float gravity, ParticleSystem.MinMaxCurve life)
    {
        var m = ps.main;
        m.startSize3D = true;
        m.gravityModifier = gravity;
        m.startLifetime = life;
        m.startRotation3D = true;
        m.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var rot = ps.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
        rot.x = new ParticleSystem.MinMaxCurve(-8f, 8f); rot.y = new ParticleSystem.MinMaxCurve(-8f, 8f); rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = mesh;
        r.alignment = ParticleSystemRenderSpace.World;
        // Bounce on the road / walls (karts are ignored so pieces don't stick to them)
        var col = ps.collision; col.enabled = true;
        col.type = ParticleSystemCollisionType.World;
        col.mode = ParticleSystemCollisionMode.Collision3D;
        col.quality = ParticleSystemCollisionQuality.Low;
        col.collidesWith = ~(1 << 6);
        col.bounce = 0.45f; col.dampen = 0.35f; col.lifetimeLoss = 0.1f;
        var size = ps.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)));
    }

    // ── Livery colours (sampled from the garage kart's materials) ──
    Color[] Livery()
    {
        var shell = model.Find("BodyShell");
        if (livery != null && liveryFrom == shell) return livery;
        liveryFrom = shell;
        var cols = new List<Color>();
        var root = shell != null ? shell : model;
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.enabled) continue;
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || !m.HasProperty("_BaseColor")) continue;
                string n = m.name.ToLowerInvariant();
                if (n.Contains("outline") || n.Contains("tire") || n.Contains("rubber")) continue;
                Color c = m.GetColor("_BaseColor");
                if (n.Contains("paint") || n.Contains("flag") || cols.Count < 3) cols.Add(c);
                if (cols.Count >= 8) break;
            }
            if (cols.Count >= 8) break;
        }
        if (cols.Count == 0) { var id = KartIdentity.For(v); cols.Add(id != null ? id.color : Color.white); }
        livery = cols.ToArray();
        return livery;
    }

    void Pieces(Vector3 pos, int count, float speed, Vector3 bias, float sizeMin, float sizeMax, bool chassisToo)
    {
        var cols = Livery();
        var ep = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            bool dark = chassisToo && i % 3 == 2;
            ep.position = pos + Random.insideUnitSphere * 0.35f;
            ep.startColor = dark ? Chassis : cols[Random.Range(0, cols.Length)];
            float s = Random.Range(sizeMin, sizeMax);
            ep.startSize3D = new Vector3(s, s * Random.Range(0.25f, 0.6f), s * Random.Range(0.5f, 1.2f));
            ep.velocity = Random.onUnitSphere * speed + bias + Vector3.up * Random.Range(1.5f, 4f);
            debris.Emit(ep, 1);
        }
    }

    // ── Events ─────────────────────────────────────────────────
    void Impact(Vector3 point, Vector3 normal, float speed, VehicleController other)
    {
        float k = Mathf.Clamp01(speed / 16f);
        // Sparks sprayed along the surface (away from the wall, in the travel direction)
        Vector3 along = Vector3.ProjectOnPlane(v.sphere != null ? v.sphere.linearVelocity : transform.forward, normal);
        Vector3 bias = normal * 2.5f + along.normalized * (3f + 6f * k) + Vector3.up * 1.5f;
        VFXLib.Burst(sparks, point + Vector3.up * 0.15f, 8 + (int)(k * 34), Spark, 0.12f, 0.3f, 4f + 4f * k, bias);
        VFXLib.Burst(flash, point + Vector3.up * 0.2f, 1, new Color(1f, 0.85f, 0.55f), 1.1f + k * 1.6f, 1.6f + k * 2f, 0f);
        if (other != null)
        {
            // Bumper cars: a little star ring between the karts
            VFXLib.Burst(ring, point + Vector3.up * 0.4f, 1, new Color(1f, 0.95f, 0.7f, 0.7f), 1.2f + k * 1.5f, 1.4f + k * 1.5f, 0f);
            if (k > 0.35f) Pieces(point + Vector3.up * 0.3f, 2 + (int)(k * 4), 2.5f, normal * 2f, 0.06f, 0.14f, false);
            return;
        }
        if (k > 0.45f)
        {
            Pieces(point + Vector3.up * 0.3f, 3 + (int)(k * 6), 3f, normal * 3f, 0.07f, 0.16f, true);
            VFXLib.Burst(dust, point, 3 + (int)(k * 5), new Color(0.78f, 0.74f, 0.68f, 0.6f), 0.5f, 1f, 1.2f, normal);
        }
    }

    void Crash()
    {
        Vector3 p = transform.position + Vector3.up * 0.4f;
        Vector3 back = -transform.forward;
        Pieces(p + transform.forward * 0.6f, 18, 4.5f, back * 2f, 0.08f, 0.22f, true);
        VFXLib.Burst(sparks, p, 40, Spark, 0.15f, 0.35f, 8f, Vector3.up * 2f);
        VFXLib.Burst(flash, p, 2, new Color(1f, 0.8f, 0.45f), 2.6f, 3.6f, 0f);
        VFXLib.Burst(ring, transform.position + Vector3.down * 0.3f, 1, new Color(1f, 0.9f, 0.75f, 0.85f), 7f, 7f, 0f);
        VFXLib.Burst(dust, transform.position, 16, new Color(0.8f, 0.75f, 0.66f, 0.75f), 0.8f, 1.6f, 3.5f, Vector3.up * 0.8f);
        VFXLib.Burst(smoke, p + Vector3.up * 0.3f, 6, new Color(0.25f, 0.25f, 0.27f, 0.55f), 0.6f, 1.1f, 1.4f, Vector3.up * 1.2f);
        smokeUntil = Time.time + 3.2f;
    }

    void SpinOut()
    {
        Vector3 p = transform.position + Vector3.up * 0.5f;
        VFXLib.Burst(smoke, p, 6, new Color(0.35f, 0.35f, 0.38f, 0.7f), 0.5f, 1f, 1.5f, Vector3.up);
        Pieces(p, 5, 3f, Vector3.zero, 0.06f, 0.14f, false);
        VFXLib.Burst(sparks, p, 12, Spark, 0.12f, 0.25f, 5f, Vector3.up * 2f);
        smokeUntil = Mathf.Max(smokeUntil, Time.time + 1.2f);
    }

    void Puncture()
    {
        Vector3 p = RearWheel();
        var ep = new ParticleSystem.EmitParams();
        for (int i = 0; i < 14; i++)
        {
            ep.position = p + Random.insideUnitSphere * 0.15f;
            ep.startColor = new Color(0.12f, 0.12f, 0.13f);
            float s = Random.Range(0.05f, 0.13f);
            ep.startSize3D = new Vector3(s, s * 0.3f, s * 1.4f);
            ep.velocity = Random.onUnitSphere * 4f + Vector3.up * 3f - transform.forward * 2f;
            rubber.Emit(ep, 1);
        }
        VFXLib.Burst(flash, p, 1, Color.white, 2f, 2.6f, 0f);
        VFXLib.Burst(smoke, p, 10, new Color(0.9f, 0.9f, 0.92f, 0.7f), 0.4f, 0.9f, 2.5f, Vector3.up);
        VFXLib.Burst(sparks, p, 20, Spark, 0.12f, 0.3f, 6f, Vector3.up);
    }

    void Land(float impact)
    {
        if (impact < 0.6f) return;
        Vector3 p = transform.position + Vector3.down * 0.3f;
        VFXLib.Burst(sparks, p, (int)(10 + impact * 18), Spark, 0.12f, 0.28f, 5f, transform.forward * 5f + Vector3.up);
        VFXLib.Burst(flash, p, 1, new Color(1f, 0.85f, 0.55f), 1.2f, 1.8f, 0f);
    }

    Vector3 RearWheel()
    {
        Transform best = null;
        if (v.backWheels != null)
            foreach (Transform w in v.backWheels) { best = w; break; }
        return best != null ? best.position : transform.position - transform.forward * 0.6f;
    }

    /// Test flag -kwcrashfx: the local human's kart plays crash / contact / puncture effects in turn (visual only).
    static int demo = -1;
    float demoTimer = 2f; int demoStep;

    void Demo()
    {
        if (demo < 0) demo = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-kwcrashfx") >= 0 ? 1 : 0;
        var id = KartIdentity.For(v);
        if (demo == 0 || id == null || !id.IsLocalHuman || RaceManager.Instance == null || RaceManager.Instance.state != RaceState.Racing) return;
        demoTimer -= Time.deltaTime;
        if (demoTimer > 0f) return;
        demoTimer = 1.6f;
        Vector3 front = transform.position + transform.forward * 1f + Vector3.up * 0.1f;
        switch (demoStep++ % 4)
        {
            case 0: Crash(); break;
            case 1: Impact(front + transform.right * 0.6f, -transform.right, 14f, null); break;
            case 2: Puncture(); break;
            default: SpinOut(); break;
        }
    }

    // ── Per frame ──────────────────────────────────────────────
    void Update()
    {
        float dt = Time.deltaTime;
        Demo();
        // Engine smoke after a crash / hit
        if (Time.time < smokeUntil)
        {
            smokeTimer -= dt;
            if (smokeTimer <= 0f)
            {
                smokeTimer = 0.1f;
                float left = (smokeUntil - Time.time) / 3.2f;
                Vector3 p = transform.position + Vector3.up * 0.6f - transform.forward * 0.3f;
                VFXLib.Burst(smoke, p, 1, new Color(0.22f, 0.22f, 0.24f, 0.2f + 0.3f * left), 0.35f, 0.7f, 0.6f, Vector3.up * 1.4f);
            }
        }

        // Punctured: the rim scrapes the road
        if (v.punctured && v.isGrounded && v.currentSpeedKmh > 8f)
        {
            rimTimer -= dt;
            if (rimTimer <= 0f)
            {
                rimTimer = 0.03f;
                Vector3 p = RearWheel() + Vector3.down * 0.15f;
                VFXLib.Burst(sparks, p, 2, Spark, 0.1f, 0.22f, 2.5f, -transform.forward * 4f + Vector3.up * 1.5f);
            }
        }

        // Overheated tyres: white smoke wisps from the rear wheels
        if (PitLane.Current != null && Tyres.HeatState(v.tyreCompound, v.tyreHeat) > 0 && v.isGrounded && !v.remoteControlled)
        {
            hotTimer -= dt;
            if (hotTimer <= 0f)
            {
                hotTimer = 0.12f;
                VFXLib.Burst(smoke, RearWheel(), 1, new Color(0.95f, 0.95f, 0.97f, 0.35f), 0.3f, 0.55f, 0.4f, Vector3.up * 0.8f, 0.9f);
            }
        }

        // Online karts: their collisions run on the owner's machine. A sudden big drop in speed = a crash.
        if (v.remoteControlled)
        {
            remoteCooldown -= dt;
            remoteDropTimer -= dt;
            float s = v.currentSpeedKmh;
            if (remoteDropTimer <= 0f) { remoteDropTimer = 0.15f; remoteSpeed = s; }
            else if (remoteCooldown <= 0f && remoteSpeed > 45f && s < remoteSpeed * 0.45f)
            {
                remoteCooldown = 1.5f;
                Crash();
            }
        }
    }
}
