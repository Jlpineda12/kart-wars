using System.Collections.Generic;
using UnityEngine;

/// Circuit map for the main menu HERO card: the AI racing line drawn as a thick white ribbon with
/// a dark outline, the start line in gold. Rendered once per circuit into a small texture.
public static class TrackThumb
{
    static readonly Dictionary<int, Sprite> cache = new Dictionary<int, Sprite>();

    public static Sprite For(AIWaypointPath path, int key, int w = 420, int h = 230)
    {
        if (path == null || path.TotalLength < 1f) return null;
        if (cache.TryGetValue(key, out var s) && s != null) return s;
        const int samples = 400;
        var line = new List<Vector3>(samples);
        for (int i = 0; i < samples; i++) line.Add(path.GetPointAtDistance(path.TotalLength * i / samples));
        return For(line, key, w, h);
    }

    /// Same map from a centre line (a circuit that is not built yet: ProceduralTrack.PreviewPoints).
    public static Sprite For(List<Vector3> line, int key, int w = 420, int h = 230)
    {
        if (line == null || line.Count < 3) return null;
        if (cache.TryGetValue(key, out var s) && s != null) return s;
        int samples = line.Count;
        var pts = new Vector2[samples];
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
        for (int i = 0; i < samples; i++)
        {
            Vector3 p = line[i];
            pts[i] = new Vector2(p.x, p.z);
            min = Vector2.Min(min, pts[i]); max = Vector2.Max(max, pts[i]);
        }
        const float pad = 18f;
        float scale = Mathf.Min((w - 2 * pad) / Mathf.Max(1f, max.x - min.x), (h - 2 * pad) / Mathf.Max(1f, max.y - min.y));
        Vector2 off = new Vector2((w - (max.x - min.x) * scale) * 0.5f, (h - (max.y - min.y) * scale) * 0.5f);
        for (int i = 0; i < samples; i++) pts[i] = (pts[i] - min) * scale + off;

        var px = new Color32[w * h];
        Stroke(px, w, h, pts, 7.5f, new Color32(12, 14, 26, 255));
        Stroke(px, w, h, pts, 4.5f, new Color32(245, 247, 255, 255));
        // start / finish
        Disc(px, w, h, pts[0], 8f, new Color32(255, 199, 38, 255));

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px);
        tex.Apply();
        s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        cache[key] = s;
        return s;
    }

    static void Stroke(Color32[] px, int w, int h, Vector2[] pts, float r, Color32 c)
    {
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 a = pts[i], b = pts[(i + 1) % pts.Length];
            int steps = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / (r * 0.5f)));
            for (int k = 0; k < steps; k++) Disc(px, w, h, Vector2.Lerp(a, b, k / (float)steps), r, c);
        }
    }

    static void Disc(Color32[] px, int w, int h, Vector2 p, float r, Color32 c)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt(p.x - r - 1)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(p.x + r + 1));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(p.y - r - 1)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(p.y + r + 1));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), p);
                float a = Mathf.Clamp01(r + 0.5f - d);
                if (a <= 0f) continue;
                int i = y * w + x;
                var o = px[i];
                px[i] = new Color32((byte)Mathf.Lerp(o.r, c.r, a), (byte)Mathf.Lerp(o.g, c.g, a), (byte)Mathf.Lerp(o.b, c.b, a), (byte)Mathf.Max(o.a, a * 255f));
            }
    }
}
