using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Track minimap with live kart positions (works offline, split-screen and online,
/// since remote karts exist locally as ghosts). Track outline is rasterised once
/// per circuit from the AI racing line.
public class MinimapUI : MonoBehaviour
{
    public VehicleController owner;     // highlighted kart (the HUD's player)

    RectTransform rect;
    RawImage map;
    readonly Dictionary<VehicleController, Image> dots = new Dictionary<VehicleController, Image>();
    AIWaypointPath builtFor;
    Rect bounds;
    Image finishMark;

    static readonly Dictionary<AIWaypointPath, (Texture2D tex, Rect bounds)> cache = new Dictionary<AIWaypointPath, (Texture2D, Rect)>();

    public static MinimapUI Create(Transform parent, VehicleController owner, Vector2 anchor, Vector2 pos, float size)
    {
        var bg = UIFactory.Panel("Minimap", parent, new Color(0.05f, 0.06f, 0.1f, 0.45f));
        bg.rectTransform.Place(anchor, anchor, pos, new Vector2(size, size));
        var mm = bg.gameObject.AddComponent<MinimapUI>();
        mm.owner = owner;
        mm.rect = bg.rectTransform;
        var raw = UIFactory.Rect("Track", bg.transform).Stretch(10f);
        mm.map = raw.gameObject.AddComponent<RawImage>();
        mm.map.raycastTarget = false;
        return mm;
    }

    void LateUpdate()
    {
        var path = AIWaypointPath.Get();
        if (path == null || path.Count < 2) return;
        if (path != builtFor) Rebuild(path);

        var rt = map.rectTransform;
        Vector2 size = rt.rect.size;

        // Remove dots for karts that are gone
        var gone = new List<VehicleController>();
        foreach (var kv in dots) if (kv.Key == null || !kv.Key.isActiveAndEnabled) gone.Add(kv.Key);
        foreach (var g in gone) { if (dots[g] != null) Destroy(dots[g].gameObject); dots.Remove(g); }

        foreach (var k in VehicleController.All)
        {
            if (k == null) continue;
            if (!dots.TryGetValue(k, out var dot) || dot == null)
            {
                // Marker = the driver's face (PEAK portrait) in a ring of the kart / team colour
                dot = UIFactory.Panel("Dot", rt, Color.white, false);
                dot.sprite = KWTheme.Circle;
                dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = Vector2.zero;
                var outline = dot.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);
                var mask = UIFactory.Panel("Mask", dot.transform, Color.white, false);
                mask.sprite = KWTheme.Circle;
                mask.rectTransform.anchorMin = new Vector2(0.14f, 0.14f); mask.rectTransform.anchorMax = new Vector2(0.86f, 0.86f);
                mask.rectTransform.offsetMin = mask.rectTransform.offsetMax = Vector2.zero;
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                var face = UIFactory.Panel("Face", mask.transform, Color.white, false);
                face.rectTransform.anchorMin = Vector2.zero; face.rectTransform.anchorMax = Vector2.one;
                face.rectTransform.offsetMin = face.rectTransform.offsetMax = Vector2.zero;
                face.preserveAspect = true; face.enabled = false;
                dots[k] = dot;
            }
            SetFace(k, dot);
            bool parked = RelayRace.IsBenched(k);          // relay: driver on the pit wall
            if (dot.gameObject.activeSelf == parked) dot.gameObject.SetActive(!parked);
            if (parked) continue;
            var id = KartIdentity.For(k);
            bool me = k == owner;
            float s = me ? 40f : id.isHuman ? 34f : 28f;
            dot.rectTransform.sizeDelta = new Vector2(s, s);
            dot.color = id.color;
            if (me) dot.transform.SetAsLastSibling();

            Vector3 p = k.transform.position;
            Vector2 uv = new Vector2((p.x - bounds.xMin) / bounds.width, (p.z - bounds.yMin) / bounds.height);
            dot.rectTransform.anchoredPosition = new Vector2(uv.x * size.x, uv.y * size.y);
            if (me) dot.transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 6f) * 0.12f);
        }
    }

    readonly Dictionary<VehicleController, int> faceShown = new Dictionary<VehicleController, int>();

    /// The portrait of the PEAK pilot sitting in kart k (works online too: every kart carries its
    /// driver's PeakPilot, built from the roster's character).
    void SetFace(VehicleController k, Image dot)
    {
        int idx = -1;
        if (k.kartModel != null)
            foreach (Transform c in k.kartModel)
                if (c.name == "PeakPilot") { var p = c.GetComponent<PeakPilot>(); if (p != null && c.gameObject.activeSelf) idx = p.index; break; }
        if (faceShown.TryGetValue(k, out int shownIdx) && shownIdx == idx) return;
        faceShown[k] = idx;
        var face = dot.transform.Find("Mask/Face").GetComponent<Image>();
        var sp = idx >= 0 ? GarageStage.Thumbnail("pilot:" + idx, 96, 96) : null;
        face.sprite = sp;
        face.enabled = sp != null;
    }

    void Rebuild(AIWaypointPath path)
    {
        builtFor = path;
        if (!cache.TryGetValue(path, out var entry) || entry.tex == null)
        {
            entry = Rasterize(path);
            cache[path] = entry;
        }
        map.texture = entry.tex;
        bounds = entry.bounds;

        // Keep the map square-correct inside the panel
        float aspect = bounds.width / bounds.height;
        var rt = map.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        float pad = 10f;
        if (aspect > 1f) { float h = (1f - 1f / aspect) * 0.5f; rt.anchorMin = new Vector2(0f, h); rt.anchorMax = new Vector2(1f, 1f - h); }
        else { float w = (1f - aspect) * 0.5f; rt.anchorMin = new Vector2(w, 0f); rt.anchorMax = new Vector2(1f - w, 1f); }
        rt.offsetMin = new Vector2(pad, pad); rt.offsetMax = new Vector2(-pad, -pad);
    }

    static (Texture2D, Rect) Rasterize(AIWaypointPath path)
    {
        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        var pts = new List<Vector2>();
        for (float d = 0f; d < path.TotalLength; d += 2f)
        {
            Vector3 p = path.GetPointAtDistance(d);
            pts.Add(new Vector2(p.x, p.z));
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
            minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
        }
        float margin = Mathf.Max(maxX - minX, maxZ - minZ) * 0.06f + 5f;
        var b = Rect.MinMaxRect(minX - margin, minZ - margin, maxX + margin, maxZ + margin);

        const int res = 256;
        var tex = new Texture2D(res, res, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[res * res];
        float scale = res / Mathf.Max(b.width, b.height);
        Vector2 Map(Vector2 w) => new Vector2((w.x - b.xMin) / b.width * res, (w.y - b.yMin) / b.height * res);

        void Stamp(Vector2 c, float r, Color32 col)
        {
            int x0 = Mathf.Max(0, (int)(c.x - r - 1)), x1 = Mathf.Min(res - 1, (int)(c.x + r + 1));
            int y0 = Mathf.Max(0, (int)(c.y - r - 1)), y1 = Mathf.Min(res - 1, (int)(c.y + r + 1));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                float a = Mathf.Clamp01(r - d + 0.5f);
                if (a <= 0f) continue;
                int i = y * res + x;
                byte na = (byte)Mathf.Max(px[i].a, a * col.a);
                px[i] = new Color32(col.r, col.g, col.b, na);
            }
        }

        foreach (var p in pts) Stamp(Map(p), 6.5f, new Color32(20, 22, 40, 230));      // outline
        foreach (var p in pts) Stamp(Map(p), 4f, new Color32(245, 245, 250, 255));    // road

        // Start / finish marker
        var rm = RaceManager.Instance;
        float fd = rm != null ? rm.FinishLineDistance : 0f;
        Vector3 f = path.GetPointAtDistance(fd);
        Stamp(Map(new Vector2(f.x, f.z)), 5f, new Color32(255, 200, 40, 255));

        tex.SetPixels32(px);
        tex.Apply();
        return (tex, b);
    }
}
