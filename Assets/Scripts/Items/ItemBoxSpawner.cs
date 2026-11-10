using UnityEngine;

/// Places rows of item boxes along the racing line when the scene has none,
/// so the track always has items without manual setup.
public static class ItemBoxSpawner
{
    static readonly float[] rowFractions = { 0.12f, 0.37f, 0.62f, 0.86f };

    /// Item rows for a lap of this length: about one every 300 m (4 on the old 1 km circuits).
    public static float[] RowFractions(float lapLength)
    {
        int n = Mathf.Clamp(Mathf.RoundToInt(lapLength / 300f), 4, 6);
        if (n == 4) return rowFractions;
        var f = new float[n];
        for (int i = 0; i < n; i++) f[i] = 0.12f + i * (0.86f - 0.12f) / (n - 1);
        return f;
    }

    /// Boxes across the road (wider roads get one more)
    static float[] Lateral(float roadHalf) => roadHalf >= 10f
        ? new[] { -roadHalf * 0.62f, -roadHalf * 0.31f, 0f, roadHalf * 0.31f, roadHalf * 0.62f }
        : new[] { -4.5f, -1.5f, 1.5f, 4.5f };

    static GameObject runtimeRoot;

    /// Boost pads placed on straights (fractions of the lap) when a track has none.
    public static float[] BoostPadFractions = { 0.04f, 0.5f };

    /// Rebuilds item boxes and boost pads for the active track.
    public static void Rebuild()
    {
        if (runtimeRoot != null) Object.Destroy(runtimeRoot);
        runtimeRoot = null;
        EnsureItemBoxes(true);
    }

    public static void EnsureItemBoxes(bool force = false)
    {
        if (!force && Object.FindAnyObjectByType<ItemBox>() != null) return;
        var path = AIWaypointPath.Get();
        if (path == null || path.Count < 2) return;

        var root = new GameObject("ItemBoxes (runtime)");
        runtimeRoot = root;
        float finish = RaceManager.Instance != null ? RaceManager.Instance.FinishLineDistance : 0f;
        if (force || Object.FindAnyObjectByType<BoostPad>() == null)
        {
            foreach (float f in BoostPadFractions)
            {
                float d = finish + f * path.TotalLength + 40f;
                Vector3 p = path.GetPointAtDistance(d);
                Vector3 t = path.GetTangentAtDistance(d);
                Vector3 up = Vector3.up;
                if (Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out RaycastHit h, 20f, ~(1 << 6), QueryTriggerInteraction.Ignore))
                { p = h.point; up = h.normal; }
                BoostPad.Create(root.transform, p, Vector3.ProjectOnPlane(t, up).normalized, up);
            }
        }
        var mat  = MakeMaterial();

        var active = TrackSelector.Active;
        var lateral = Lateral(active != null ? active.roadHalfWidth : 8f);
        foreach (float frac in RowFractions(path.TotalLength))
        {
            float d = finish + frac * path.TotalLength;
            Vector3 centre  = path.GetPointAtDistance(d);
            Vector3 tangent = path.GetTangentAtDistance(d);
            Vector3 right   = Vector3.Cross(Vector3.up, tangent).normalized;

            foreach (float off in lateral)
            {
                Vector3 p = centre + right * off;
                if (Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out RaycastHit hit, 20f, ~(1 << 6), QueryTriggerInteraction.Ignore))
                    p = hit.point;
                CreateBox(root.transform, p + Vector3.up * 1.1f, mat);
            }
        }

        // Reward for taking the shortcut
        var track = TrackSelector.Active;
        if (track != null && track.HasShortcut) CreateBox(root.transform, track.Shortcut.point, mat);
    }

    static void CreateBox(Transform parent, Vector3 pos, Material mat)
    {
        var box = new GameObject("ItemBox");
        box.transform.SetParent(parent, false);
        box.transform.position = pos;
        var col = box.AddComponent<BoxCollider>();
        col.size = new Vector3(1.8f, 2f, 1.8f);

        // Cel-shaded box from Blender (Resources/Items/ItemBox: Panels / Frame / Question), cube fallback
        GameObject visual;
        Renderer glass;
        var model = Resources.Load<GameObject>("Items/ItemBox");
        if (model != null)
        {
            visual = Object.Instantiate(model, box.transform, false);
            visual.name = "Visual";
            var p = visual.transform.Find("Panels");
            glass = p != null ? p.GetComponent<Renderer>() : visual.GetComponentInChildren<Renderer>();
            foreach (var r in visual.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var q = visual.transform.Find("Question");
            if (q != null) q.gameObject.AddComponent<ItemBoxQuestion>();
        }
        else
        {
            visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Visual";
            Object.Destroy(visual.GetComponent<Collider>());
            visual.transform.SetParent(box.transform, false);
            visual.transform.localScale = Vector3.one * 1.1f;
            glass = visual.GetComponent<Renderer>();
            glass.sharedMaterial = mat;
        }
        visual.transform.localRotation = Quaternion.Euler(20f, 45f, 20f);

        // Configure while inactive so ItemBox.Awake sees the visual reference
        box.SetActive(false);
        var item = box.AddComponent<ItemBox>();
        item.visual = visual.transform;
        item.respawnTime = 3f;
        box.AddComponent<ItemBoxRainbow>().target = glass;
        box.SetActive(true);
    }

    static Material MakeMaterial()
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var m = new Material(shader) { name = "ItemBox (runtime)" };
        m.color = new Color(0.4f, 0.8f, 1f);
        if (m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0.3f, 0.6f, 1f) * 0.8f);
        }
        return m;
    }
}

/// The "?" inside the box: keeps standing upright and turns the other way, so it reads from the road.
public class ItemBoxQuestion : MonoBehaviour
{
    float phase;
    void Awake() => phase = Random.value * 360f;
    void LateUpdate()
    {
        transform.rotation = Quaternion.Euler(0f, phase - Time.time * 70f, 0f);
        transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 4f + phase) * 0.06f);
    }
}

/// Cycles the item box colour through the rainbow.
public class ItemBoxRainbow : MonoBehaviour
{
    public Renderer target;
    MaterialPropertyBlock block;
    float offset;

    void Awake() { block = new MaterialPropertyBlock(); offset = Random.value; }

    void Update()
    {
        if (target == null || !target.enabled) return;
        if (block == null) block = new MaterialPropertyBlock();   // survives a script reload in Play mode
        Color c = Color.HSVToRGB(Mathf.Repeat(Time.time * 0.25f + offset, 1f), 0.45f, 1f);
        target.GetPropertyBlock(block);
        block.SetColor("_BaseColor", c);
        block.SetColor("_Color", c);
        block.SetColor("_EmissionColor", c * 0.9f);
        target.SetPropertyBlock(block);
    }
}
