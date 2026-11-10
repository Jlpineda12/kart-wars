using System.Collections.Generic;
using UnityEngine;

/// Aim preview for held items (humans): dotted trajectory (with wall bounces for the green shell,
/// an arc for bombs / thrown bananas), the landing ring (bomb = blast radius) and a lock-on
/// reticle over the red shell's target.
public class ItemAim : MonoBehaviour
{
    LineRenderer path, ring, reticle;
    float reticleSpin;

    public static ItemAim For(VehicleController v)
    {
        var a = v.GetComponent<ItemAim>();
        return a != null ? a : v.gameObject.AddComponent<ItemAim>();
    }

    static Material dotMat, glowMat;

    LineRenderer NewLine(string name, Material m, float width, bool loop)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = m;
        lr.useWorldSpace = true;
        lr.loop = loop;
        lr.widthMultiplier = width;
        lr.numCapVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.textureMode = loop ? LineTextureMode.Stretch : LineTextureMode.Tile;
        lr.enabled = false;
        return lr;
    }

    void Build()
    {
        if (path != null) return;
        if (dotMat == null) dotMat = new Material(VFXLib.Additive("trace_01")) { mainTexture = DotTexture() };
        if (glowMat == null) glowMat = new Material(VFXLib.Additive("trace_01")) { mainTexture = StripTexture() };
        path = NewLine("AimPath", dotMat, 0.85f, false);
        path.textureScale = new Vector2(0.8f, 1f);           // a dot every 1.25 m
        ring = NewLine("AimRing", glowMat, 0.55f, true);
        reticle = NewLine("AimReticle", glowMat, 0.3f, true);
    }

    /// A round dot that repeats along the line (Tile mode).
    static Texture2D DotTexture()
    {
        const int n = 32, w = 64;                             // dot in the first half, gap in the second
        var t = new Texture2D(w, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        var px = new Color[w * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < w; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.42f);
            float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a);
            px[y * w + x] = new Color(1f, 1f, 1f, a);
        }
        t.SetPixels(px); t.Apply();
        return t;
    }

    /// Constant along the line, soft across it (rings / reticle).
    static Texture2D StripTexture()
    {
        const int n = 32;
        var t = new Texture2D(4, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        var px = new Color[4 * n];
        for (int y = 0; y < n; y++)
        {
            float v = 1f - Mathf.Abs((y + 0.5f) / n * 2f - 1f);
            float a = Mathf.Clamp01(v * 1.6f);
            for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color(1f, 1f, 1f, a);
        }
        t.SetPixels(px); t.Apply();
        return t;
    }

    public void Show(Color c, List<Vector3> points, Vector3? landing, float ringRadius, VehicleController target)
    {
        Build();
        path.enabled = points != null && points.Count > 1;
        if (path.enabled)
        {
            path.positionCount = points.Count;
            path.SetPositions(points.ToArray());
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c * 1.6f, 0f), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.35f, 1f) });
            path.colorGradient = g;
        }
        float pulse = 1f + 0.08f * Mathf.Sin(Time.time * 10f);
        ring.enabled = landing.HasValue;
        if (ring.enabled) Circle(ring, landing.Value + Vector3.up * 0.25f, ringRadius * pulse, 40, c * 1.5f, 0f);
        reticle.enabled = target != null;
        if (reticle.enabled)
        {
            reticleSpin += Time.deltaTime * 140f;
            Circle(reticle, target.sphere.position + Vector3.up * 0.4f, 2.4f * pulse, 6, new Color(1.6f, 0.3f, 0.25f), reticleSpin);
        }
    }

    static void Circle(LineRenderer lr, Vector3 c, float r, int n, Color col, float spinDeg)
    {
        lr.positionCount = n;
        for (int i = 0; i < n; i++)
        {
            float a = (spinDeg + 360f * i / n) * Mathf.Deg2Rad;
            lr.SetPosition(i, c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
        }
        lr.startColor = lr.endColor = col;
    }

    public void Hide()
    {
        if (path == null) return;
        path.enabled = ring.enabled = reticle.enabled = false;
    }

    void OnDisable() => Hide();
}

/// A planned throw / shot (computed every frame while aiming).
public struct AimShot
{
    public bool valid, backwards, thrown;
    public Vector3 dir, vel, landing;
    public VehicleController target;
    public List<Vector3> points;
}
