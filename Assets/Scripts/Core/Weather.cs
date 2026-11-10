using System.Collections.Generic;
using UnityEngine;

public enum WeatherKind : byte { Clear, Rain, Storm, Snow, Dust, Fog }

/// Race weather (Oct 2026). RACE SETTINGS > WEATHER: RANDOM (per circuit odds) or a fixed one.
/// The pick is a pure function of (setting, circuit, cup race, laps), and online the host's setting
/// travels in the start message, so every machine races in the same weather.
///
/// Looks: overcast light (sun, ambient, sky exposure, fog), camera-following particle weather
/// (rain streaks + road splashes, snow flakes, wind-blown dust), storm lightning flashes with
/// thunder. Gameplay: wet / icy roads have less grip (GripFactor).
public class Weather : MonoBehaviour
{
    public static readonly string[] Names = { "CLEAR", "RAIN", "STORM", "SNOW", "DUST STORM", "FOG" };
    /// 0 = RANDOM, 1.. = WeatherKind + 1. Pref kw_weather (online guests: the host's, session only).
    public static int Setting
    {
        get { if (setting < 0) setting = Mathf.Clamp(PlayerPrefs.GetInt("kw_weather", 0), 0, Names.Length); return setting; }
        set { setting = ((value % (Names.Length + 1)) + Names.Length + 1) % (Names.Length + 1); }
    }
    static int setting = -1;
    public static void SaveSetting() => PlayerPrefs.SetInt("kw_weather", Setting);
    public static string SettingLabel => Setting == 0 ? "RANDOM" : Names[Setting - 1];

    public static WeatherKind Current { get; private set; }
    public static float GripFactor => Current == WeatherKind.Rain ? 0.93f : Current == WeatherKind.Storm ? 0.9f : Current == WeatherKind.Snow ? 0.9f : 1f;

    static Weather instance;
    readonly Dictionary<Camera, ParticleSystem[]> perCam = new Dictionary<Camera, ParticleSystem[]>();
    Light sun;
    float sunBase, flash, nextFlash, thunderAt = -1f;
    Material skyCopy; float skyExposure = -1f;

    /// Picks and applies the weather for the race about to start (RaceManager.BeginRace / ResumeRace).
    public static void ForRace()
    {
        var rm = RaceManager.Instance;
        int laps = rm != null ? rm.totalLaps : 3;
        Apply(Pick(Setting, TrackSelector.Current, GrandPrix.Active ? GrandPrix.Race : 0, laps));
    }

    public static WeatherKind Pick(int setting, int track, int cupRace, int laps)
    {
        if (setting > 0) return (WeatherKind)(setting - 1);
        var t = TrackSelector.Active;
        var theme = t != null ? t.theme : TrackTheme.Beach;
        // weights: clear, rain, storm, snow, dust, fog
        float[] w = theme switch
        {
            TrackTheme.Snow     => new[] { 40f, 0f, 0f, 45f, 0f, 15f },
            TrackTheme.Canyon   => new[] { 55f, 10f, 0f, 0f, 35f, 0f },
            TrackTheme.Jungle   => new[] { 30f, 35f, 25f, 0f, 0f, 10f },
            TrackTheme.NeonCity => new[] { 35f, 40f, 10f, 0f, 0f, 15f },
            _                   => new[] { 55f, 25f, 15f, 0f, 0f, 5f },
        };
        var rng = new System.Random(track * 7919 + cupRace * 131 + laps * 17 + 3);
        float total = 0f; foreach (float x in w) total += x;
        float r = (float)rng.NextDouble() * total;
        for (int i = 0; i < w.Length; i++) { r -= w[i]; if (r < 0f) return (WeatherKind)i; }
        return WeatherKind.Clear;
    }

    public static void Apply(WeatherKind kind)
    {
        if (instance == null) instance = new GameObject("Weather").AddComponent<Weather>();
        instance.Set(kind);
    }

    /// Back to the menu: clear sky and the circuit's own light.
    public static void Stop() { if (instance != null) instance.Set(WeatherKind.Clear); }

    void Set(WeatherKind kind)
    {
        Current = kind;
        var track = TrackSelector.Active;
        if (track != null) track.ApplyMood();          // the circuit's base light first
        foreach (var kv in perCam) foreach (var ps in kv.Value) if (ps != null) Destroy(ps.gameObject);
        perCam.Clear();
        sun = RenderSettings.sun != null ? RenderSettings.sun : FindAnyObjectByType<Light>();
        sunBase = sun != null ? sun.intensity : 1f;
        skyCopy = RenderSettings.skybox; skyExposure = skyCopy != null && skyCopy.HasProperty("_Exposure") ? skyCopy.GetFloat("_Exposure") : -1f;
        if (kind == WeatherKind.Clear) return;

        // Overcast: dimmer, greyer sun, flatter ambient, nearer fog
        float dim = kind == WeatherKind.Storm ? 0.42f : kind == WeatherKind.Rain ? 0.6f : kind == WeatherKind.Fog ? 0.7f : kind == WeatherKind.Snow ? 0.8f : 0.85f;
        Color tint = kind == WeatherKind.Dust ? new Color(1f, 0.78f, 0.55f) : kind == WeatherKind.Snow ? new Color(0.85f, 0.9f, 1f) : new Color(0.72f, 0.78f, 0.88f);
        if (sun != null) { sun.intensity = sunBase * dim; sun.color = Color.Lerp(sun.color, tint, 0.6f); sunBase = sun.intensity; }
        Color fogTint = kind == WeatherKind.Dust ? new Color(0.82f, 0.62f, 0.42f) : kind == WeatherKind.Snow ? new Color(0.86f, 0.9f, 0.96f) : new Color(0.52f, 0.56f, 0.62f);
        RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, fogTint, kind == WeatherKind.Fog || kind == WeatherKind.Dust ? 0.85f : 0.6f);
        float near = kind == WeatherKind.Fog ? 0.12f : kind == WeatherKind.Dust ? 0.2f : kind == WeatherKind.Storm ? 0.35f : 0.5f;
        RenderSettings.fogStartDistance *= near;
        RenderSettings.fogEndDistance *= Mathf.Lerp(near, 1f, 0.35f);
        if (skyExposure > 0f) { skyCopy.SetFloat("_Exposure", skyExposure * dim); skyExposure *= dim; }
        if (skyCopy != null && skyCopy.HasProperty("_AtmosphereThickness")) skyCopy.SetFloat("_AtmosphereThickness", Mathf.Min(5f, skyCopy.GetFloat("_AtmosphereThickness") * 1.6f));
        Color sky = Color.Lerp(RenderSettings.ambientSkyColor, fogTint, 0.5f) * Mathf.Lerp(dim, 1f, 0.4f);
        Color eq = Color.Lerp(RenderSettings.ambientEquatorColor, fogTint, 0.5f) * Mathf.Lerp(dim, 1f, 0.4f);
        Color gr = RenderSettings.ambientGroundColor * Mathf.Lerp(dim, 1f, 0.5f);
        ProceduralTrack.SetAmbient(sky, eq, gr);
        nextFlash = Time.time + Random.Range(5f, 10f);
    }

    void LateUpdate()
    {
        if (Current == WeatherKind.Clear || Current == WeatherKind.Fog) return;
        // One particle rig per game camera (split-screen: every view gets its own weather)
        foreach (var cam in Camera.allCameras)
        {
            if (cam == null || !cam.enabled || cam.targetTexture != null) continue;
            if (!perCam.TryGetValue(cam, out var rig) || rig[0] == null) perCam[cam] = rig = Build(cam);
            Vector3 f = cam.transform.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            rig[0].transform.parent.position = cam.transform.position + f * 12f + Vector3.up * (Current == WeatherKind.Dust ? 2f : 16f);
            if (rig.Length > 1 && rig[1] != null && (Current == WeatherKind.Rain || Current == WeatherKind.Storm))
            {
                // Splashes on the road around the camera's kart
                var kc = cam.GetComponent<KartCamera>();
                Vector3 g = kc != null && kc.target != null ? kc.target.position : cam.transform.position - Vector3.up * 3f;
                rig[1].transform.position = new Vector3(cam.transform.position.x, g.y - 0.35f, cam.transform.position.z) + f * 10f;
            }
        }
        if (Current != WeatherKind.Storm || sun == null) return;
        // Storm: lightning flash (double flicker) and thunder a moment later
        if (Time.time >= nextFlash)
        {
            nextFlash = Time.time + Random.Range(6f, 14f);
            flash = 1f;
            thunderAt = Time.time + Random.Range(0.4f, 1.6f);
        }
        if (thunderAt > 0f && Time.time >= thunderAt) { thunderAt = -1f; Sfx.Play("Explosion", 0.22f); }
        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 3.2f);
        float flicker = flash > 0.55f ? 1f : flash > 0.4f ? 0.2f : flash;
        sun.intensity = sunBase * (1f + flicker * 3.5f);
        if (skyCopy != null && skyExposure > 0f) skyCopy.SetFloat("_Exposure", skyExposure * (1f + flicker * 4f));
    }

    ParticleSystem[] Build(Camera cam)
    {
        var list = new List<ParticleSystem>();
        var root = new GameObject("Weather " + cam.name).transform;
        root.SetParent(transform, false);
        switch (Current)
        {
            case WeatherKind.Rain:
            case WeatherKind.Storm:
            {
                bool storm = Current == WeatherKind.Storm;
                var rain = VFXLib.System("Rain", root, Vector3.zero, VFXLib.Additive("trace_01_rotated"), true, storm ? 5000 : 3200);
                var m = rain.main; m.startLifetime = 0.9f; m.startSpeed = storm ? 30f : 24f; m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
                m.startColor = new Color(0.75f, 0.82f, 0.95f, storm ? 0.42f : 0.32f);
                var sh = rain.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(46f, 1f, 46f);
                sh.rotation = new Vector3(90f + (storm ? 12f : 5f), 0f, 0f);       // emit downwards, slanted in the wind
                var em = rain.emission; em.rateOverTime = storm ? 4200f : 2600f;
                var r = rain.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.045f; r.lengthScale = 1.5f;
                list.Add(rain);
                var splash = VFXLib.System("Splashes", root, Vector3.zero, VFXLib.Additive("circle_05"), true, 600);
                var sm = splash.main; sm.startLifetime = 0.25f; sm.startSpeed = 0f; sm.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
                sm.startColor = new Color(0.8f, 0.88f, 1f, 0.35f);
                var ssh = splash.shape; ssh.enabled = true; ssh.shapeType = ParticleSystemShapeType.Box; ssh.scale = new Vector3(30f, 0.1f, 30f);
                var sem = splash.emission; sem.rateOverTime = storm ? 650f : 420f;
                VFXLib.Size(splash, 0.3f, 1f);
                splash.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                list.Add(splash);
                break;
            }
            case WeatherKind.Snow:
            {
                var snow = VFXLib.System("Snow", root, Vector3.zero, VFXLib.Alpha("circle_05"), true, 3000);
                var m = snow.main; m.startLifetime = 5f; m.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4f); m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
                m.startColor = new Color(1f, 1f, 1f, 0.9f);
                var sh = snow.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(50f, 1f, 50f); sh.rotation = new Vector3(90f, 0f, 0f);
                var em = snow.emission; em.rateOverTime = 520f;
                var noise = snow.noise; noise.enabled = true; noise.strength = 1.2f; noise.frequency = 0.35f;
                list.Add(snow);
                break;
            }
            case WeatherKind.Dust:
            {
                var dust = VFXLib.System("Dust", root, Vector3.zero, VFXLib.Alpha("smoke_07"), true, 400);
                var m = dust.main; m.startLifetime = 3f; m.startSpeed = new ParticleSystem.MinMaxCurve(9f, 15f); m.startSize = new ParticleSystem.MinMaxCurve(3f, 7f);
                m.startColor = new Color(0.85f, 0.62f, 0.4f, 0.16f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                var sh = dust.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(4f, 6f, 50f); sh.rotation = new Vector3(0f, 90f, 0f);
                sh.position = new Vector3(-22f, 0f, 0f);
                var em = dust.emission; em.rateOverTime = 70f;
                list.Add(dust);
                var grit = VFXLib.System("Grit", root, Vector3.zero, VFXLib.Additive("trace_01_rotated"), true, 600);
                var gm = grit.main; gm.startLifetime = 1.4f; gm.startSpeed = 26f; gm.startSize = 0.05f; gm.startColor = new Color(1f, 0.8f, 0.55f, 0.35f);
                var gsh = grit.shape; gsh.enabled = true; gsh.shapeType = ParticleSystemShapeType.Box; gsh.scale = new Vector3(4f, 5f, 40f); gsh.rotation = new Vector3(0f, 90f, 0f); gsh.position = new Vector3(-20f, 0f, 0f);
                var gem = grit.emission; gem.rateOverTime = 300f;
                var gr = grit.GetComponent<ParticleSystemRenderer>(); gr.renderMode = ParticleSystemRenderMode.Stretch; gr.velocityScale = 0.05f;
                list.Add(grit);
                break;
            }
        }
        foreach (var ps in list) { var r = ps.GetComponent<ParticleSystemRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        return list.ToArray();
    }
}
