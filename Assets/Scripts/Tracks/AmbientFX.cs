using UnityEngine;

/// Ambient particles around the active camera, per track theme:
/// falling snow, jungle fireflies, desert dust, neon motes, beach sea spray.
public class AmbientFX : MonoBehaviour
{
    ParticleSystem ps;
    TrackTheme theme;

    public void Configure(TrackTheme t)
    {
        theme = t;
        if (ps != null) Destroy(ps.gameObject);

        string tex = t == TrackTheme.Snow ? "circle_05" : t == TrackTheme.Jungle || t == TrackTheme.NeonCity ? "star_04" : "circle_05";
        bool additive = t != TrackTheme.Canyon;
        var mat = additive ? VFXLib.Additive(tex) : VFXLib.Alpha("smoke_04");
        ps = VFXLib.System("Ambient_" + t, transform, Vector3.zero, mat, true, 1200);

        var main = ps.main;
        var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box;
        var em = ps.emission;
        var noise = ps.noise;

        switch (t)
        {
            case TrackTheme.Snow:
                sh.scale = new Vector3(80f, 2f, 80f);
                main.startLifetime = 6f; main.startSpeed = 0f; main.gravityModifier = 0.06f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
                main.startColor = new Color(1f, 1f, 1f, 0.9f);
                em.rateOverTime = 260f;
                noise.enabled = true; noise.strength = 0.8f; noise.frequency = 0.3f;
                break;
            case TrackTheme.Jungle:
                sh.scale = new Vector3(70f, 8f, 70f);
                main.startLifetime = 4f; main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
                main.startColor = new Color(0.8f, 1f, 0.4f, 0.9f);
                em.rateOverTime = 40f;
                noise.enabled = true; noise.strength = 1.2f; noise.frequency = 0.5f;
                VFXLib.Fade(ps, Color.white, Color.white, 0.3f);
                break;
            case TrackTheme.NeonCity:
                sh.scale = new Vector3(70f, 10f, 70f);
                main.startLifetime = 5f; main.startSpeed = 0f; main.gravityModifier = -0.01f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.3f, 0.9f, 0.8f), new Color(0.2f, 0.9f, 1f, 0.8f));
                em.rateOverTime = 50f;
                noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.4f;
                VFXLib.Fade(ps, Color.white, Color.white, 0.3f);
                break;
            case TrackTheme.Beach:
                sh.scale = new Vector3(70f, 4f, 70f);
                main.startLifetime = 3f; main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
                main.startColor = new Color(1f, 1f, 0.9f, 0.6f);
                em.rateOverTime = 30f;
                noise.enabled = true; noise.strength = 1f; noise.frequency = 0.6f;
                VFXLib.Fade(ps, Color.white, Color.white, 0.3f);
                break;
            default: // Canyon: drifting dust
                sh.scale = new Vector3(70f, 3f, 70f);
                main.startLifetime = 5f; main.startSpeed = 0f;
                sh.scale = new Vector3(70f, 1f, 70f);
                main.startSize = new ParticleSystem.MinMaxCurve(1f, 2.2f);
                main.startColor = new Color(0.9f, 0.7f, 0.5f, 0.05f);
                em.rateOverTime = 10f;
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(2f, 4f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);   // all axes must share a curve mode
                VFXLib.Fade(ps, Color.white, Color.white, 0.3f);
                break;
        }
    }

    void LateUpdate()
    {
        if (ps == null) return;
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 p = cam.transform.position + cam.transform.forward * 18f;
        float yOff = theme == TrackTheme.Snow ? 12f : theme == TrackTheme.Canyon ? -1.2f : 2f;
        ps.transform.position = new Vector3(p.x, cam.transform.position.y + yOff, p.z);
    }
}

/// Slowly scrolls a water material.
public class WaterScroll : MonoBehaviour
{
    public Material mat;
    void Update()
    {
        if (mat != null) mat.mainTextureOffset = new Vector2(Time.time * 0.01f, Time.time * 0.006f);
    }
}
