using System.Collections.Generic;
using UnityEngine;

/// Shared particle materials built from the CC0 Kenney Particle Pack textures in
/// Resources/VFX/Kenney (additive for fire/sparks/glows, alpha for smoke/dust).
/// Base materials are the project's URP particle materials so shaders ship in builds.
public static class VFXLib
{
    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
    static Material baseAdd, baseAlpha;
    static Texture2D soft;

    public static Texture2D Tex(string name)
    {
        var t = Resources.Load<Texture2D>("VFX/Kenney/" + name);
        return t != null ? t : Soft();
    }

    public static Material Additive(string tex) => Get(tex, true);
    public static Material Alpha(string tex)    => Get(tex, false);

    static Material Get(string tex, bool additive)
    {
        string key = (additive ? "A:" : "B:") + tex;
        if (cache.TryGetValue(key, out var m) && m != null) return m;
        EnsureBase();
        m = new Material(additive ? baseAdd : baseAlpha) { name = key };
        m.SetTexture("_BaseMap", Tex(tex));
        m.mainTexture = Tex(tex);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
        cache[key] = m;
        return m;
    }

    static void EnsureBase()
    {
        if (baseAdd != null) return;
        // URP Particles/Unlit materials: support per-particle colour (turbo tiers) and ship in builds
        var spark = Resources.Load<Material>("VFX/VFX_Additive");
        var smoke = Resources.Load<Material>("VFX/VFX_Alpha");
        if (spark == null) spark = Resources.Load<Material>("VFX/M_sparks");
        if (smoke == null) smoke = Resources.Load<Material>("VFX/M_Smoke");
        baseAdd   = spark != null ? spark : Fallback(true);
        baseAlpha = smoke != null ? smoke : Fallback(false);
    }

    static Material Fallback(bool additive)
    {
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        var m = new Material(shader);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.SrcAlpha));
        m.SetInt("_DstBlend", (int)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        return m;
    }

    public static Texture2D Soft()
    {
        if (soft != null) return soft;
        const int n = 64;
        soft = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f - 0.5f, n / 2f - 0.5f)) / (n / 2f);
            float a = Mathf.Clamp01(1f - d); a *= a;
            soft.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        soft.Apply();
        return soft;
    }

    // ── Particle system factory ────────────────────────────────
    public static ParticleSystem System(string name, Transform parent, Vector3 localPos, Material mat, bool world, int max = 200)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = max;
        var em = ps.emission; em.rateOverTime = 0f;
        var sh = ps.shape; sh.enabled = false;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    public static void Fade(ParticleSystem ps, Color start, Color end, float alphaIn = 0.05f)
    {
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, alphaIn), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    public static void Size(ParticleSystem ps, float start, float end)
    {
        var sz = ps.sizeOverLifetime; sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, start, 1f, end));
    }

    public static void Burst(ParticleSystem ps, Vector3 worldPos, int count, Color color, float sizeMin, float sizeMax,
                             float speed, Vector3 bias = default, float life = -1f)
    {
        if (ps == null) return;
        var ep = new ParticleSystem.EmitParams();
        bool world = ps.main.simulationSpace == ParticleSystemSimulationSpace.World;
        for (int i = 0; i < count; i++)
        {
            ep.position = world ? worldPos : ps.transform.InverseTransformPoint(worldPos);
            ep.startColor = color;
            ep.startSize = Random.Range(sizeMin, sizeMax);
            ep.rotation = Random.Range(0f, 360f);
            ep.velocity = Random.onUnitSphere * speed + bias;
            if (life > 0f) ep.startLifetime = life * Random.Range(0.7f, 1.2f);
            ps.Emit(ep, 1);
        }
    }
}
