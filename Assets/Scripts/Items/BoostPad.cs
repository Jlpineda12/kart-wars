using UnityEngine;

/// Dash panel: driving over it gives a strong boost. Glowing scrolling chevrons.
public class BoostPad : MonoBehaviour
{
    public float multiplier = 1.4f;
    public float duration   = 1.1f;
    public float kick       = 6f;

    Material mat;

    public static BoostPad Create(Transform parent, Vector3 position, Vector3 forward, Vector3 up, float width = 5f, float length = 4f)
    {
        // Sit ON the real road surface (banked corners: the centre-line height left inside pads
        // buried in the asphalt or fighting with the white edge lines = "white" pads).
        // The tilt comes from the plane through the four corners, never from the single triangle under the
        // centre: a crease in the road mesh (Sunset Canyon, start of the canyon-leap climb in a bend) gave
        // a 37° normal and the pad's kick launched karts straight up.
        int mask = ~(1 << 6);
        if (Physics.Raycast(position + up * 2.5f, -up, out RaycastHit hit, 6f, mask, QueryTriggerInteraction.Ignore))
        {
            position = hit.point;
            Vector3 side = Vector3.Cross(up, forward).normalized;
            var c = new Vector3[4]; int got = 0;
            for (int k = 0; k < 4; k++)
            {
                Vector3 o = position + side * ((k & 1) == 0 ? -0.45f : 0.45f) * width + forward * ((k & 2) == 0 ? -0.45f : 0.45f) * length;
                if (Physics.Raycast(o + up * 2.5f, -up, out RaycastHit h2, 6f, mask, QueryTriggerInteraction.Ignore)) { c[k] = h2.point; got++; }
            }
            Vector3 n = got == 4 ? Vector3.Cross(((c[2] + c[3]) - (c[0] + c[1])), ((c[1] + c[3]) - (c[0] + c[2]))).normalized : hit.normal;
            if (Vector3.Dot(n, up) < 0f) n = -n;
            if (Vector3.Angle(n, up) < 20f) up = n;              // otherwise keep the road's own up
            forward = Vector3.ProjectOnPlane(forward, up).normalized;
        }
        var go = new GameObject("BoostPad");
        go.transform.SetParent(parent, true);
        go.transform.position = position + up * 0.06f;
        go.transform.rotation = Quaternion.LookRotation(forward, up);

        var pad = go.AddComponent<BoostPad>();
        // Base panel (dark, hazard-striped sides) + an opaque scrolling arrows panel in the middle
        // (opaque on purpose: no transparency sorting / variants to go wrong)
        Quad(go.transform, "Base", width, length, 0f, BaseMaterial());
        pad.mat = ArrowMaterial();
        Quad(go.transform, "Arrows", width * 0.74f, length * 0.86f, 0.012f, pad.mat);

        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 0.8f, 0f);
        box.size = new Vector3(width, 1.6f, length);
        return pad;
    }

    static void Quad(Transform parent, string name, float width, float length, float lift, Material m)
    {
        var mesh = new Mesh { name = "BoostPad" + name };
        float w = width * 0.5f, l = length * 0.5f;
        mesh.vertices = new[] { new Vector3(-w, lift, -l), new Vector3(w, lift, -l), new Vector3(-w, lift, l), new Vector3(w, lift, l) };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        var vis = new GameObject(name);
        vis.transform.SetParent(parent, false);
        vis.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = vis.AddComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.sharedMaterial = m;
    }

    static Material baseMat;
    static Material BaseMaterial()
    {
        if (baseMat != null) return baseMat;
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        baseMat = new Material(shader) { name = "BoostPadBase" };
        baseMat.SetTexture("_BaseMap", BaseTexture());
        baseMat.SetColor("_BaseColor", Color.white);
        return baseMat;
    }

    static Material ArrowMaterial()
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "BoostPadArrows" };
        m.SetTexture("_BaseMap", Chevrons());
        m.SetColor("_BaseColor", Color.white);
        return m;
    }

    // Toon look (Oct 30, v3): bright purple panel, thick sky-blue rim with light bulbs, ink border;
    // fat chevrons with an ink outline, alternating sunny (yellow -> orange) and candy (pink -> magenta)
    // with a white cartoon highlight. Colours stay below pure white so bloom never washes them out.
    static readonly Color Ink = new Color(0.07f, 0.04f, 0.16f);
    static readonly Color PanelDeep = new Color(0.25f, 0.12f, 0.58f), PanelLight = new Color(0.4f, 0.2f, 0.82f);

    static Texture2D baseTex;
    static Texture2D BaseTexture()
    {
        if (baseTex != null) return baseTex;
        const int w = 128, h = 128;
        baseTex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var rim = new Color(0.2f, 0.78f, 1f);
        var rimLight = new Color(0.65f, 0.93f, 1f);
        var bulb = new Color(1f, 0.93f, 0.45f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1), v = y / (float)(h - 1);
                float side = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v) * 0.8f);
                Color c;
                if (side < 0.025f) c = Ink;                                        // ink border
                else if (side < 0.11f)
                {
                    c = side < 0.045f ? rimLight : rim;                            // rim with a toon highlight
                    // light bulbs along the long sides
                    float along = Mathf.Repeat(v * 9f, 1f);
                    float across = (Mathf.Min(u, 1f - u) - 0.068f) / 0.03f;
                    if (Mathf.Min(u, 1f - u) < 0.11f && (along - 0.5f) * (along - 0.5f) * 3.2f + across * across < 1f) c = bulb;
                }
                else if (side < 0.125f) c = Ink;                                   // inner ink line
                else c = Color.Lerp(PanelDeep, PanelLight, v);
                baseTex.SetPixel(x, y, c);
            }
        baseTex.Apply(true);
        return baseTex;
    }

    static Texture2D chevrons;
    static Texture2D Chevrons()
    {
        if (chevrons != null) return chevrons;
        const int n = 128;
        chevrons = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        Color[] tailA = { new Color(1f, 0.55f, 0.08f), new Color(1f, 0.3f, 0.6f) };
        Color[] tipA = { new Color(1f, 0.9f, 0.22f), new Color(1f, 0.6f, 0.9f) };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = Mathf.Abs(x / (float)(n - 1) - 0.5f) * 2f;                 // 0 centre .. 1 edge
                float raw = y / (float)n * 2f + u * 0.55f;
                int which = Mathf.FloorToInt(raw) & 1;                                 // alternate sunny / candy
                float band = Mathf.Repeat(raw, 1f);
                Color bg = Color.Lerp(PanelDeep, PanelLight, y / (float)n);
                Color c = bg;
                const float body = 0.5f, ink = 0.06f;
                if (u < 0.94f && band < body + ink)
                {
                    if (band > body || band < ink * 0.6f || u > 0.88f) c = Ink;       // fat ink outline
                    else
                    {
                        float k = (band - ink) / (body - ink);
                        c = Color.Lerp(tailA[which], tipA[which], k);
                        if (k > 0.72f && k < 0.86f) c = Color.Lerp(c, new Color(1f, 0.98f, 0.9f), 0.75f);   // toon highlight
                        if (k < 0.18f) c *= 0.85f;                                                         // shadow edge
                        c.a = 1f;
                    }
                }
                chevrons.SetPixel(x, y, c);
            }
        chevrons.Apply(true);
        return chevrons;
    }

    void Update()
    {
        if (mat == null) return;
        mat.SetTextureOffset("_BaseMap", new Vector2(0f, -Time.time * 1.6f));
        // gentle colour pulse so the panel reads as "alive" from far away
        float p = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
        mat.SetColor("_BaseColor", Color.Lerp(new Color(0.9f, 0.9f, 0.9f), Color.white, p));
    }

    void OnTriggerEnter(Collider other)
    {
        var rb = other.attachedRigidbody;
        if (rb == null) return;
        foreach (var v in VehicleController.All)
        {
            if (v == null || v.sphere != rb) continue;
            var id = v.GetComponent<KartIdentity>();
            if (id != null && !id.isLocal) return;
            // forwards along the road, never a launch: at most a small upward share (climbs)
            Vector3 dir = transform.forward;
            dir.y = Mathf.Min(dir.y, 0.15f);
            rb.AddForce(dir.normalized * kick, ForceMode.VelocityChange);
            v.ApplyExternalBoost(multiplier, duration);
            v.ChainBoost();
            if (id != null && id.IsLocalHuman) Sfx.Play("BoostPad", 0.7f);
            return;
        }
    }
}
