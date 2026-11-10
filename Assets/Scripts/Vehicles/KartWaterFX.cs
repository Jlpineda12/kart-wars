using UnityEngine;

/// Water and big-air effects of a kart (Unity particle systems), added by KartVFX:
///  • UNDER WATER: bubble trail from the wheels, a white splash column when it dives or surfaces.
///  • RIVER FORD: wake rings that open on the surface behind the kart.
///  • TURBO JUMP: flash + speed rings at the lip of a giant ramp, long flame trail while in the air,
///    spray of dust / water at the landing.
/// The underwater camera look (fog, motes) is UnderwaterLook, one per scene.
public class KartWaterFX : MonoBehaviour
{
    VehicleController v;
    ParticleSystem bubbles, splash, rings, trail;
    bool airborneJump;
    float ringTimer;

    void Awake() => v = GetComponent<VehicleController>();

    void Start()
    {
        if (v == null) { enabled = false; return; }
        v.OnUnderwater += Dive;
        v.OnTurboJump += JumpFlash;
        bubbles = VFXLib.System("Bubbles", transform, new Vector3(0f, 0.1f, -0.6f), VFXLib.Alpha("light_03"), true, 160);
        var main = bubbles.main;
        main.startLifetime = 1.6f; main.startSpeed = 1.2f; main.startSize = 0.22f; main.gravityModifier = -0.25f;
        main.startColor = new Color(0.8f, 0.95f, 1f, 0.75f);
        var em = bubbles.emission; em.rateOverTime = 0f;
        var sh = bubbles.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.7f;
        splash = VFXLib.System("Splash", transform, Vector3.zero, VFXLib.Alpha("smoke_07"), true, 120);
        var sm = splash.main; sm.startLifetime = 0.9f; sm.gravityModifier = 1.2f;
        var sem = splash.emission; sem.rateOverTime = 0f;
        // flat rings lying on the water
        rings = VFXLib.System("WakeRings", null, Vector3.zero, VFXLib.Alpha("circle_05"), true, 40);
        rings.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        rings.transform.SetParent(transform, true);
        var rm = rings.main; rm.startLifetime = 1.1f; rm.startSpeed = 0f; rm.startSize = 1f; rm.startColor = new Color(1f, 1f, 1f, 0.55f);
        var rem = rings.emission; rem.rateOverTime = 0f;
        rings.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
        VFXLib.Size(rings, 1f, 6.5f);
        VFXLib.Fade(rings, new Color(1f, 1f, 1f, 0.6f), new Color(1f, 1f, 1f, 0f));
        // long flame while flying over the abyss
        trail = VFXLib.System("JumpTrail", transform, new Vector3(0f, 0.3f, -1f), VFXLib.Additive("flame_05"), true, 160);
        var tm = trail.main; tm.startLifetime = 0.55f; tm.startSpeed = 0.5f; tm.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
        tm.startColor = new Color(2.6f, 1.3f, 0.35f, 0.9f);
        var tem = trail.emission; tem.rateOverTime = 0f;
        VFXLib.Size(trail, 1f, 0.15f);
        UnderwaterLook.Ensure();
    }

    void OnDestroy()
    {
        if (v == null) return;
        v.OnUnderwater -= Dive;
        v.OnTurboJump -= JumpFlash;
    }

    void Dive(bool under)
    {
        Vector3 p = transform.position;
        if (!float.IsNaN(VehicleController.WaterSurfaceY)) p.y = VehicleController.WaterSurfaceY;
        VFXLib.Burst(splash, p + Vector3.up * 0.2f, 44, new Color(0.9f, 0.97f, 1f, 0.95f), 0.6f, 1.6f, 7f, Vector3.up * 5f);
        Ring(p); Ring(p);
        Sfx.Play("BoostPad", 0.35f);
    }

    void Ring(Vector3 at)
    {
        var ep = new ParticleSystem.EmitParams { position = at + Vector3.up * 0.04f, applyShapeToPosition = false };
        rings.Emit(ep, 1);
    }

    void JumpFlash()
    {
        KartVFX.WorldBurst(transform.position + Vector3.up, 26, false, 9f);
        Sfx.Play("BoostPad", 0.8f);
        airborneJump = true;
    }

    void Update()
    {
        if (v == null) return;
        var em = bubbles.emission;
        em.rateOverTime = v.underwater ? 18f + v.currentSpeedKmh * 0.35f : 0f;
        var tem = trail.emission;
        tem.rateOverTime = v.turboJump ? 90f : 0f;
        if (airborneJump && v.isGrounded)
        {
            airborneJump = false;
            KartVFX.WorldBurst(transform.position + Vector3.up * 0.4f, 18, false, 6f);
        }
        if (v.inWater && v.isGrounded && v.currentSpeedKmh > 8f && (ringTimer -= Time.deltaTime) <= 0f)
        {
            ringTimer = 0.14f;
            Ring(transform.position + Vector3.up * 0.15f);
        }
    }
}

/// Underwater camera look: while a race camera is under the lake surface the scene fog turns
/// deep blue-green and close, with motes of plankton drifting around the camera.
public class UnderwaterLook : MonoBehaviour
{
    static UnderwaterLook instance;
    bool active;
    Color fogColor; float fogStart, fogEnd; FogMode fogMode; bool fogOn;
    ParticleSystem motes;
    Camera underCam;
    /// Fog colour under water (per map, set by the circuit).
    public static Color Tint = new Color(0.05f, 0.42f, 0.5f);

    public static void Ensure()
    {
        if (instance != null) return;
        instance = new GameObject("UnderwaterLook").AddComponent<UnderwaterLook>();
    }

    void LateUpdate()
    {
        float y = VehicleController.WaterSurfaceY;
        bool under = false;
        if (!float.IsNaN(y))
            foreach (var kc in FindObjectsByType<KartCamera>())
            {
                var cam = kc.GetComponent<Camera>();
                if (cam != null && cam.enabled && cam.transform.position.y < y) { under = true; underCam = cam; break; }
            }
        if (active && motes != null && underCam != null) motes.transform.position = underCam.transform.position + underCam.transform.forward * 14f;
        if (under == active) return;
        active = under;
        if (under)
        {
            fogColor = RenderSettings.fogColor; fogStart = RenderSettings.fogStartDistance; fogEnd = RenderSettings.fogEndDistance;
            fogMode = RenderSettings.fogMode; fogOn = RenderSettings.fog;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Tint;
            RenderSettings.fogStartDistance = 6f; RenderSettings.fogEndDistance = 150f;
            if (motes == null) motes = BuildMotes();
            motes.Play();
        }
        else
        {
            RenderSettings.fogColor = fogColor; RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.fogMode = fogMode; RenderSettings.fog = fogOn;
            if (motes != null) motes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    ParticleSystem BuildMotes()
    {
        var ps = VFXLib.System("UnderwaterMotes", transform, Vector3.zero, VFXLib.Additive("light_03"), true, 260);
        var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(2f, 4f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.6f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.2f); m.startColor = new Color(0.75f, 1f, 0.95f, 0.6f); m.gravityModifier = -0.02f;
        var em = ps.emission; em.rateOverTime = 90f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(42f, 16f, 42f);
        VFXLib.Fade(ps, new Color(0.75f, 1f, 0.95f, 0.7f), new Color(0.75f, 1f, 0.95f, 0f), 0.2f);
        return ps;
    }
}
