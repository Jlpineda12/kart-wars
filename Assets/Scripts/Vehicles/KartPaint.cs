using UnityEngine;

/// Tints a kart's body and driver with its racer colour (MaterialPropertyBlock,
/// so the shared colormap material is untouched). Makes every racer readable at
/// a glance, like distinct Mario Kart characters.
public static class KartPaint
{
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId   = Shader.PropertyToID("_Color");

    public static void Apply(VehicleController kart, Color color)
    {
        if (kart == null || kart.kartModel == null) return;
        var block = new MaterialPropertyBlock();
        Color body   = Color.Lerp(Color.white, color, 0.92f);
        Color driver = Color.Lerp(Color.white, color, 0.5f);

        foreach (var r in kart.kartModel.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
            string n = r.name.ToLowerInvariant();
            if (n.Contains("wheel")) continue;
            bool shell = r.transform.parent != null && r.transform.parent.name == "BodyShell";
            if (shell && (n.StartsWith("kart_") || n.StartsWith("moto_") || n.StartsWith("miao"))) continue;     // garage karts / motos keep their livery
            Color c = n.Contains("character") ? driver : n.Contains("box") ? body
                    : shell && !n.StartsWith("wheel") ? Color.Lerp(Color.white, color, 0.6f) : Color.white;
            if (c == Color.white) continue;
            r.GetPropertyBlock(block);
            block.SetColor(BaseColor, c);
            block.SetColor(ColorId, c);
            r.SetPropertyBlock(block);
        }
    }
}
