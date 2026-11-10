using System.Collections.Generic;
using UnityEngine;

/// The GARAGE screen's 3D set (Oct 30): the "Taller Racing Colombia" workshop from Blender
/// (Resources/Garage/Taller.fbx, turntable centre = origin) built far above the circuit, a still copy
/// of the player's kart on the turntable with the PEAK pilot standing next to it (both turn with the
/// platter), its own warm lights, and the Blender showroom camera (Resources/Garage/garage_camera.json).
/// While it is shown the circuit's sun, fog and ambient are swapped out and restored on Hide.
/// Also renders the kart / pilot thumbnails used by the garage cards.
public class GarageStage : MonoBehaviour
{
    static GarageStage instance;
    public static readonly Vector3 Origin = new Vector3(0f, 1500f, 0f);
    const float PlatterTop = 0.245f;
    const float StartYaw = 150f;

    Transform platter, kartCopy;
    Vector3 kartScale = Vector3.one;
    Coroutine pop;
    PeakPilot pilot;
    int pilotIndex = -1;
    readonly List<Light> lights = new List<Light>();
    Vector3 camPos = new Vector3(0f, 2.22f, 5.85f), camFwd = new Vector3(0f, -0.139f, -0.99f);
    float camFov = 55f;
    float yaw, spinVel;

    // world state swapped while shown
    bool shown;
    readonly List<(Light l, bool on)> sceneLights = new List<(Light, bool)>();
    bool fog;
    UnityEngine.Rendering.SphericalHarmonicsL2 probe;
    UnityEngine.Rendering.AmbientMode ambMode;
    Color ambSky, ambEq, ambGround;

    [System.Serializable] class CamJson { public float[] position; public float[] forward; public float vfov; }

    public static GarageStage Get()
    {
        if (instance != null) return instance;
        var go = new GameObject("GarageStage");
        instance = go.AddComponent<GarageStage>();
        instance.Build();
        return instance;
    }

    void Build()
    {
        transform.position = Origin;
        var prefab = Resources.Load<GameObject>("Garage/Taller");
        if (prefab != null)
        {
            var room = Instantiate(prefab, transform, false);
            room.name = "Taller";
            foreach (var r in room.GetComponentsInChildren<MeshRenderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // the roof must not darken the set
                r.receiveShadows = true;
            }
        }
        var cj = Resources.Load<TextAsset>("Garage/garage_camera");
        if (cj != null)
        {
            var c = JsonUtility.FromJson<CamJson>(cj.text);
            if (c.position != null && c.position.Length == 3) camPos = new Vector3(c.position[0], c.position[1], c.position[2]);
            if (c.forward != null && c.forward.Length == 3) camFwd = new Vector3(c.forward[0], c.forward[1], c.forward[2]).normalized;
            if (c.vfov > 1f) camFov = c.vfov;
        }
        platter = new GameObject("Platter").transform;
        platter.SetParent(transform, false);
        platter.localPosition = new Vector3(0f, PlatterTop, 0f);

        // Blender lights (TRC_Light_*), Blender (x, y, z) - turntable -> Unity (-x, z, -y)
        AddLight("Key", LightType.Directional, Vector3.zero, new Color(1f, 0.88f, 0.72f), 1.1f, 0f, Quaternion.Euler(52f, 160f, 0f), true);
        AddLight("TurntableWarm", LightType.Spot, new Vector3(0f, 3.6f, 0.6f), new Color(1f, 0.82f, 0.6f), 9f, 9f, Quaternion.Euler(84f, 180f, 0f), true);
        AddLight("SunsetDoor", LightType.Point, new Vector3(0f, 1.35f, -4.55f), new Color(1f, 0.55f, 0.25f), 6f, 8f, Quaternion.identity, false);
        AddLight("NeonLeft", LightType.Point, new Vector3(2.9f, 3.1f, 1.55f), new Color(1f, 0.35f, 0.55f), 3f, 6f, Quaternion.identity, false);
        AddLight("RightWall", LightType.Point, new Vector3(-2.9f, 2.5f, 0.15f), new Color(1f, 0.85f, 0.55f), 3f, 6f, Quaternion.identity, false);
        AddLight("FrontFill", LightType.Point, new Vector3(0f, 2.1f, 4.55f), new Color(0.85f, 0.9f, 1f), 4f, 8f, Quaternion.identity, false);
        gameObject.SetActive(false);
    }

    void AddLight(string name, LightType type, Vector3 pos, Color c, float intensity, float range, Quaternion rot, bool shadows)
    {
        var go = new GameObject("Light " + name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        var l = go.AddComponent<Light>();
        l.type = type; l.color = c; l.intensity = intensity;
        if (type != LightType.Directional) l.range = range;
        if (type == LightType.Spot) { l.spotAngle = 70f; l.innerSpotAngle = 40f; }
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        l.renderMode = LightRenderMode.ForcePixel;
        lights.Add(l);
    }

    // ── show / hide ──────────────────────────────────────────
    public void Show()
    {
        if (shown) return;
        shown = true;
        sceneLights.Clear();
        foreach (var l in FindObjectsByType<Light>())
            if (l.type == LightType.Directional && !lights.Contains(l)) { sceneLights.Add((l, l.enabled)); l.enabled = false; }
        fog = RenderSettings.fog; RenderSettings.fog = false;
        probe = RenderSettings.ambientProbe; ambMode = RenderSettings.ambientMode;
        ambSky = RenderSettings.ambientSkyColor; ambEq = RenderSettings.ambientEquatorColor; ambGround = RenderSettings.ambientGroundColor;
        ProceduralTrack.SetAmbient(new Color(0.55f, 0.45f, 0.38f), new Color(0.42f, 0.32f, 0.26f), new Color(0.22f, 0.16f, 0.12f));
        gameObject.SetActive(true);
        yaw = StartYaw; spinVel = 0f;
    }

    public void Hide()
    {
        if (!shown) return;
        shown = false;
        gameObject.SetActive(false);
        foreach (var (l, on) in sceneLights) if (l != null) l.enabled = on;
        RenderSettings.fog = fog;
        RenderSettings.ambientMode = ambMode;
        RenderSettings.ambientSkyColor = ambSky; RenderSettings.ambientEquatorColor = ambEq; RenderSettings.ambientGroundColor = ambGround;
        RenderSettings.ambientProbe = probe;
    }

    public static void HideIfShown() { if (instance != null) instance.Hide(); }
    public static bool Shown => instance != null && instance.shown;

    /// The showroom camera. menu = main menu framing: the platter sits on the right of the screen
    /// (menu list + hero card on the left), a little closer.
    public void PlaceCamera(Camera cam, bool menu)
    {
        if (cam == null) return;
        if (menu != menuView) { menuView = menu; PlacePilot(); }
        Vector3 target = Origin + new Vector3(0f, 0.6f, 0f);
        Vector3 pos = Origin + camPos;
        if (menu) pos += new Vector3(2.15f, -0.35f, -1.1f);         // Unity +X = screen left here: kart moves right
        Vector3 fwd = Vector3.Lerp(camFwd, (target - (Origin + camPos)).normalized, 0.6f);
        float k = 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime);
        bool jump = (cam.transform.position - pos).sqrMagnitude > 25f;     // coming from the circuit: cut
        cam.transform.position = jump ? pos : Vector3.Lerp(cam.transform.position, pos, k);
        cam.transform.rotation = jump ? Quaternion.LookRotation(fwd) : Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(fwd), k);
        cam.fieldOfView = jump ? camFov * 0.82f : Mathf.Lerp(cam.fieldOfView, camFov * 0.82f, k);
    }

    // ── kart + pilot on the platter ──────────────────────────
    /// Still copy of the kart's visual model (paint, parts) on the turntable, pilot removed.
    public void SetKart(VehicleController kart)
    {
        if (kart == null || kart.kartModel == null) return;
        if (kartCopy != null) Destroy(kartCopy.gameObject);
        var src = kart.kartModel;
        var holder = new GameObject("Holder"); holder.SetActive(false);
        var copy = Instantiate(src.gameObject, holder.transform);
        copy.name = "GarageKart";
        var from = src.GetComponentsInChildren<Renderer>(true);
        var to = copy.GetComponentsInChildren<Renderer>(true);
        var block = new MaterialPropertyBlock();
        for (int i = 0; i < from.Length && i < to.Length; i++)
        {
            from[i].GetPropertyBlock(block);
            to[i].SetPropertyBlock(block);
            to[i].enabled = from[i].enabled && from[i].gameObject.activeInHierarchy;
        }
        foreach (Transform c in copy.transform) if (c.name == "PeakPilot") Destroy(c.gameObject);
        foreach (var c in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(c);
        foreach (var c in copy.GetComponentsInChildren<TrailRenderer>(true)) DestroyImmediate(c);
        foreach (var c in copy.GetComponentsInChildren<ParticleSystemRenderer>(true)) DestroyImmediate(c);
        foreach (var c in copy.GetComponentsInChildren<ParticleSystem>(true)) DestroyImmediate(c);
        foreach (var c in copy.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
        foreach (var c in copy.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(c);
        foreach (var c in copy.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(c);
        foreach (var c in copy.GetComponentsInChildren<Light>(true)) DestroyImmediate(c);
        copy.transform.SetParent(platter, false);
        copy.transform.localRotation = Quaternion.identity;
        copy.transform.localScale = src.lossyScale;
        copy.transform.localPosition = Vector3.zero;
        Destroy(holder);
        // Centre the footprint on the platter (kart beside the pilot) and stand it on the top
        var b = Bounds(copy.transform);
        Vector3 local = platter.InverseTransformPoint(b.center);
        copy.transform.localPosition = new Vector3(-local.x, 0f, -local.z);
        b = Bounds(copy.transform);
        copy.transform.position += Vector3.up * (platter.position.y - b.min.y);
        kartCopy = copy.transform;
        kartScale = kartCopy.localScale;
        Rev();
    }

    /// TEST ENGINE: the kart bounces on its springs.
    public void Rev()
    {
        if (kartCopy == null || !isActiveAndEnabled) return;
        if (pop != null) StopCoroutine(pop);
        pop = StartCoroutine(Pop(kartCopy));
    }

    System.Collections.IEnumerator Pop(Transform t)
    {
        Vector3 s = kartScale;
        for (float a = 0f; a < 1f && t != null; a += Time.unscaledDeltaTime / 0.35f)
        {
            float k = 1f + Mathf.Sin(a * Mathf.PI * 2.5f) * 0.08f * (1f - a);
            t.localScale = new Vector3(s.x * (2f - k), s.y * k, s.z * (2f - k));
            yield return null;
        }
        if (t != null) t.localScale = s;
    }

    /// The pilot standing on the platter next to the kart; waves when changed.
    public void SetPilot(int index, float kartScale)
    {
        if (pilot != null && pilotIndex == index) return;
        if (pilot != null) Destroy(pilot.gameObject);
        // On the platter's front edge (screen right of the kart), facing the camera; the kart turns, the pilot doesn't
        pilot = PeakPilot.Spawn(index, transform, "Idle");
        pilotIndex = index;
        if (pilot == null) return;
        PlacePilot();
        pilot.transform.localScale = Vector3.one * kartScale;
        if (shown) pilot.Hello();
    }

    bool menuView;

    /// Garage: on the platter's front edge right of the kart; main menu: left of it (the kart sits on
    /// the right of the screen there). Always facing the camera; the kart turns, the pilot doesn't.
    void PlacePilot()
    {
        if (pilot == null) return;
        pilot.transform.localPosition = menuView ? new Vector3(1.2f, PlatterTop, 1.15f) : new Vector3(-1.12f, PlatterTop, 1.08f);
        pilot.transform.localRotation = Quaternion.Euler(0f, menuView ? 22f : -18f, 0f);
    }

    public void Spin(float degreesPerSecond, bool idle)
    {
        if (Mathf.Abs(degreesPerSecond) > 1f) spinVel = degreesPerSecond;
        else spinVel = Mathf.Lerp(spinVel, idle ? 9f : 0f, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
    }

    void Update()
    {
        yaw += spinVel * Time.unscaledDeltaTime;
        if (platter != null) platter.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    static Bounds Bounds(Transform root)
    {
        var b = new Bounds(root.position, Vector3.zero); bool first = true;
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    // ── thumbnails for the garage cards ──────────────────────
    static readonly Dictionary<string, Sprite> thumbs = new Dictionary<string, Sprite>();

    /// Picture of a garage body (Resources/Vehicles/...) or a pilot portrait ("pilot:N"), rendered once.
    public static Sprite Thumbnail(string key, int w = 256, int h = 160)
    {
        if (thumbs.TryGetValue(key, out var s) && s != null) return s;
        bool pilotShot = key.StartsWith("pilot:");
        GameObject subject;
        var rig = new GameObject("ThumbRig");
        rig.transform.position = Origin + new Vector3(60f, 0f, 0f);
        if (pilotShot)
        {
            int i = int.Parse(key.Substring(6));
            var p = PeakPilot.Spawn(i, rig.transform, "Idle");
            subject = p != null ? p.gameObject : null;
        }
        else
        {
            var prefab = Resources.Load<GameObject>("Vehicles/" + key);
            subject = prefab != null ? Instantiate(prefab, rig.transform, false) : null;
            if (subject != null) subject.transform.localRotation = Quaternion.Euler(0f, 215f, 0f);
        }
        if (subject == null) { Destroy(rig); return null; }
        var anim = subject.GetComponentInChildren<Animation>();
        if (anim != null) { anim.Play("Idle"); anim.Sample(); }
        var b = Bounds(subject.transform);
        var camGo = new GameObject("ThumbCam");
        camGo.transform.SetParent(rig.transform, false);
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.1f, 0.12f, 0.2f, 1f);
        cam.fieldOfView = 30f;
        cam.cullingMask = ~0;
        Vector3 focus = pilotShot ? new Vector3(b.center.x, b.max.y - b.size.y * 0.28f, b.center.z) : b.center;
        float size = pilotShot ? b.size.y * 0.3f : Mathf.Max(b.size.x, b.size.z) * 0.36f;
        Vector3 dir = pilotShot ? new Vector3(0f, 0.08f, 1f).normalized : new Vector3(0.1f, 0.42f, 1f).normalized;
        camGo.transform.position = focus + dir * size / Mathf.Tan(15f * Mathf.Deg2Rad);
        camGo.transform.LookAt(focus);
        var lightGo = new GameObject("ThumbLight"); lightGo.transform.SetParent(rig.transform, false);
        lightGo.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
        var l = lightGo.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.2f;
        var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        bool fogWas = RenderSettings.fog; RenderSettings.fog = false;
        cam.Render();
        RenderSettings.fog = fogWas;
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = prev;
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        rig.SetActive(false);
        Destroy(rig);
        s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        thumbs[key] = s;
        return s;
    }
}

