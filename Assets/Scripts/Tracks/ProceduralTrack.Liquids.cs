using UnityEngine;

/// Stylised liquids and terrain of the Colombian circuits (Nov 4, 2026, after the look of a tropical
/// island game the user sent): materials in Resources/Water (Editor/WaterKit.cs builds them, masks
/// baked from Blender nodes in Blender/kw_water_textures.py), one colour set per place.
public partial class ProceduralTrack
{
    struct LiquidLook
    {
        public Color shallow, mid, deep, sand, wet, bed;
        public float clarity, depthDeep;
    }

    static LiquidLook LookFor(string id)
    {
        switch (id)
        {
            case "M02": return new LiquidLook { shallow = new Color(0.66f, 0.95f, 0.66f), mid = new Color(0.14f, 0.66f, 0.46f), deep = new Color(0.06f, 0.34f, 0.3f),
                sand = new Color(0.86f, 0.64f, 0.42f), wet = new Color(0.56f, 0.32f, 0.26f), bed = new Color(0.8f, 0.3f, 0.3f), clarity = 2.4f, depthDeep = 8f };   // red macarenia on the bed
            case "M03": return new LiquidLook { shallow = new Color(0.56f, 0.98f, 0.87f), mid = new Color(0.03f, 0.72f, 0.7f), deep = new Color(0.02f, 0.34f, 0.5f),
                sand = new Color(0.96f, 0.84f, 0.6f), wet = new Color(0.72f, 0.58f, 0.4f), bed = new Color(0.96f, 0.86f, 0.62f), clarity = 2.6f, depthDeep = 8f };
            case "M07": return new LiquidLook { shallow = new Color(0.74f, 0.7f, 0.42f), mid = new Color(0.4f, 0.42f, 0.22f), deep = new Color(0.14f, 0.21f, 0.16f),
                sand = new Color(0.76f, 0.58f, 0.38f), wet = new Color(0.46f, 0.34f, 0.24f), bed = new Color(0.56f, 0.44f, 0.3f), clarity = 1.8f, depthDeep = 6f };    // brown Amazon water
            case "M10": return new LiquidLook { shallow = new Color(0.6f, 0.96f, 0.92f), mid = new Color(0.06f, 0.62f, 0.76f), deep = new Color(0.02f, 0.22f, 0.5f),
                sand = new Color(0.97f, 0.8f, 0.56f), wet = new Color(0.72f, 0.54f, 0.36f), bed = new Color(0.95f, 0.84f, 0.62f), clarity = 2.4f, depthDeep = 8f };
            case "M01": return new LiquidLook { shallow = new Color(0.42f, 0.88f, 0.72f), mid = new Color(0.05f, 0.55f, 0.52f), deep = new Color(0.02f, 0.24f, 0.34f),
                sand = new Color(0.85f, 0.66f, 0.46f), wet = new Color(0.52f, 0.38f, 0.28f), bed = new Color(0.68f, 0.56f, 0.4f), clarity = 2f, depthDeep = 7f };
            case "M05": return new LiquidLook { shallow = new Color(0.5f, 0.86f, 0.74f), mid = new Color(0.12f, 0.52f, 0.5f), deep = new Color(0.04f, 0.26f, 0.3f),
                sand = new Color(0.7f, 0.62f, 0.44f), wet = new Color(0.44f, 0.38f, 0.28f), bed = new Color(0.56f, 0.5f, 0.38f), clarity = 3f, depthDeep = 7f };
            case "M06": return new LiquidLook { shallow = new Color(0.8f, 0.64f, 0.46f), mid = new Color(0.56f, 0.38f, 0.28f), deep = new Color(0.3f, 0.2f, 0.18f),
                sand = new Color(0.86f, 0.5f, 0.3f), wet = new Color(0.56f, 0.32f, 0.22f), bed = new Color(0.66f, 0.38f, 0.26f), clarity = 1.5f, depthDeep = 5f };    // muddy desert pool
            case "M08": return new LiquidLook { shallow = new Color(0.32f, 0.5f, 0.74f), mid = new Color(0.12f, 0.2f, 0.5f), deep = new Color(0.05f, 0.07f, 0.26f),
                sand = new Color(0.4f, 0.38f, 0.44f), wet = new Color(0.24f, 0.22f, 0.3f), bed = new Color(0.3f, 0.28f, 0.36f), clarity = 2f, depthDeep = 6f };       // night canal
            default: return new LiquidLook { shallow = new Color(0.52f, 0.96f, 0.96f), mid = new Color(0.06f, 0.66f, 0.74f), deep = new Color(0.02f, 0.28f, 0.42f),
                sand = new Color(0.72f, 0.7f, 0.68f), wet = new Color(0.46f, 0.46f, 0.48f), bed = new Color(0.8f, 0.82f, 0.84f), clarity = 4f, depthDeep = 8f };      // Zipaquirá brine
        }
    }

    /// Height of the liquid at the bottom of a jump gap.
    float LiquidY => WaterLevel;
    /// Lowest ground in a gap: the sheet of liquid sits on top of it.
    float GapFloorY => WaterLevel - 5f;

    Material WaterMaterial()
    {
        var src = Resources.Load<Material>("Water/KW_Water");
        var mat = src != null ? new Material(src) : Lit(NoiseTexture(new Color(0.1f, 0.6f, 0.75f), 0.06f), 0.9f);
        if (src == null) return mat;
        var l = LookFor(BiomeId);
        mat.SetColor("_Shallow", l.shallow); mat.SetColor("_Mid", l.mid); mat.SetColor("_Deep", l.deep);
        mat.SetFloat("_Clarity", l.clarity); mat.SetFloat("_DepthDeep", l.depthDeep);
        mat.SetColor("_Horizon", Color.Lerp(BDef.fog, l.mid, 0.78f));
        // shadows on the water lean to the colour of the deep
        mat.SetColor("_ShadowTint", Color.Lerp(l.deep, Color.white, 0.55f));
        if (BDef.sun.b < BDef.sun.r * 0.7f) mat.SetColor("_FoamColor", Color.Lerp(Color.white, BDef.sun, 0.25f));
        return mat;
    }

    Material LavaMaterial()
    {
        var src = Resources.Load<Material>("Water/KW_Lava");
        if (src != null) return new Material(src);
        var mat = Lit(NoiseTexture(new Color(0.9f, 0.3f, 0.05f), 0.2f), 0.2f);
        return mat;
    }

    /// The ground, with colour patches, rock slopes and (with water) a beach at the water line.
    Material TerrainMaterial(Material ground)
    {
        var src = Resources.Load<Material>("Water/KW_Terrain");
        if (src == null) return ground;
        var mat = new Material(src);
        if (ground.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", ground.GetTexture("_BaseMap")); mat.SetTextureScale("_BaseMap", ground.GetTextureScale("_BaseMap")); }
        if (ground.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", ground.GetColor("_BaseColor"));
        if (BDef.liquid == "water")
        {
            var l = LookFor(BiomeId);
            mat.SetFloat("_WaterY", WaterLevel);
            mat.SetColor("_Sand", l.sand); mat.SetColor("_Wet", l.wet); mat.SetColor("_Bed", l.bed);
        }
        else if (BDef.liquid == "lava")
        {
            // scorched basalt around the lava
            mat.SetFloat("_WaterY", WaterLevel);
            mat.SetColor("_Sand", new Color(0.2f, 0.16f, 0.17f)); mat.SetColor("_Wet", new Color(0.34f, 0.1f, 0.05f)); mat.SetColor("_Bed", new Color(0.14f, 0.1f, 0.1f));
        }
        return mat;
    }

    /// Terrain never fills a jump gap: it drops away to the liquid at the bottom, like a real gorge.
    float CarveGaps(float wx, float wz, float h)
    {
        int m = pos.Count;
        foreach (var j in jumps)
        {
            int gapN = ((j.gap1 - j.gap0) % m + m) % m;
            int mid = (j.gap0 + gapN / 2) % m;
            Vector3 c = pos[mid];
            Vector3 f = Flat(pos[(mid + 2) % m] - pos[(mid - 2 + m) % m]);
            float dx = wx - c.x, dz = wz - c.z;
            float along = Mathf.Abs(dx * f.x + dz * f.z), across = Mathf.Abs(dx * f.z - dz * f.x);
            float half = gapN * sampleStep * 0.5f;
            float k = Mathf.Max((along - half) / 7f, (across - 34f) / 42f);      // ≤ 0 = the gorge itself
            if (k >= 1f) continue;
            h = Mathf.Lerp(GapFloorY, h, Mathf.SmoothStep(0f, 1f, k));
        }
        return h;
    }

    // ════════════════════════════════════════════════════════════
    //  Life: animated fauna + reefs from Blender (Blender/kw_fauna.py)
    // ════════════════════════════════════════════════════════════
    void BuildFauna()
    {
        var root = new GameObject("Fauna").transform;
        root.SetParent(geo, false);
        var rng = new System.Random(seed * 71 + 5);
        float Rn(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        Vector3 c = Vector3.zero; foreach (var p in pos) c += p; c /= pos.Count;

        // flying: soar over the lap, high enough never to pass in front of the road's corners
        void Birds(string model, string clip, int n, float height, float scale, float clipSpeed)
        {
            for (int k = 0; k < n; k++)
            {
                var f = FaunaLife.Spawn(model, root, FaunaLife.Motion.Circle, c + new Vector3(Rn(-180f, 180f), 0f, Rn(-180f, 180f)), scale, clip, clipSpeed);
                if (f == null) return;
                f.radius = Rn(140f, 380f); f.height = height + Rn(-6f, 12f); f.speed = Rn(0.7f, 1.1f); f.phase = Rn(0f, 300f);
            }
        }
        // a flock turns together: same orbit, small offsets
        void Flock(string model, string clip, int n, float height, float scale)
        {
            Vector3 fc = c + new Vector3(Rn(-120f, 120f), 0f, Rn(-120f, 120f));
            float radius = Rn(160f, 300f), ph = Rn(0f, 200f);
            for (int k = 0; k < n; k++)
            {
                var f = FaunaLife.Spawn(model, root, FaunaLife.Motion.Circle, fc + new Vector3(Rn(-9f, 9f), 0f, Rn(-9f, 9f)), scale, clip, Rn(0.9f, 1.2f));
                if (f == null) return;
                f.radius = radius + Rn(-6f, 6f); f.height = height + Rn(-4f, 4f); f.speed = 1.6f; f.phase = ph + Rn(-4f, 4f);
            }
        }
        // dolphins leap in open water, well away from the road
        void Leapers(string model, int n, float scale)
        {
            for (int k = 0; k < n; k++)
            {
                Vector3 p = WaterSpot(rng);
                if (float.IsNaN(p.x)) return;
                var f = FaunaLife.Spawn(model, root, FaunaLife.Motion.Leap, p, scale, "Swim", 1.6f);
                if (f == null) return;
                f.surfaceY = WaterLevel; f.radius = 14f; f.jumpHeight = Rn(2.6f, 4.4f); f.jumpLength = Rn(12f, 17f); f.pause = Rn(2.5f, 5.5f); f.phase = Rn(0f, 50f);
            }
        }
        switch (BiomeId)
        {
            case "M01": Birds("Fauna_Condor", "Soar", 2, 60f, 2.2f, 1f); Leapers("Fauna_Fish", 3, 2.4f); break;
            case "M02": Flock("Fauna_Macaw", "Flap", 7, 26f, 1.7f); Leapers("Fauna_Fish", 3, 2.2f); break;
            case "M03": Flock("Fauna_Macaw", "Flap", 5, 30f, 1.5f); Leapers("Fauna_Dolphin", 4, 1f); break;
            case "M04": Birds("Fauna_Condor", "Soar", 4, 80f, 2.6f, 1f); break;
            case "M05": Birds("Fauna_Condor", "Soar", 2, 70f, 2.2f, 1f); Flock("Fauna_Macaw", "Flap", 6, 32f, 1.5f); break;
            case "M06": Birds("Fauna_Condor", "Flap", 2, 48f, 1.6f, 0.5f); break;
            case "M07": Flock("Fauna_Macaw", "Flap", 9, 28f, 1.7f); Flock("Fauna_Macaw", "Flap", 6, 34f, 1.5f); Leapers("Fauna_Dolphin", 5, 1f); break;
            case "M10": Leapers("Fauna_Dolphin", 3, 1f); Flamingos(root, rng); break;
        }
        if (BiomeId == "M01" || BiomeId == "M02" || BiomeId == "M07") Waterfall(root, rng);
    }

    int fallIndex = -1;

    /// A waterfall on the shore, facing the road (rock + sheet from Blender, the sheet runs on the
    /// KartWars/Waterfall shader), with spray at its foot.
    void Waterfall(Transform root, System.Random rng)
    {
        var src = Resources.Load<GameObject>("Fauna/Scene_Cascada");
        var sheet = Resources.Load<Material>("Water/KW_Waterfall");
        if (src == null || sheet == null) return;
        int m = pos.Count; float bestD = float.MaxValue; int bestI = -1; float bestSide = 1f;
        for (int k = 0; k < 400; k++)
        {
            int i = rng.Next(m); float side = rng.Next(2) == 0 ? -1f : 1f;
            if (InUnderwater(i) || InAdventure(i, 20)) continue;
            Vector3 foot = pos[i] + Flat(rgt[i]) * side * 95f;
            if (TerrainY(foot) > WaterLevel + 0.5f || InDrivable(foot)) continue;
            // the rock behind the foot must not sit on another part of the lap
            bool clear = true;
            foreach (float d in new[] { 0f, 25f, -25f })
                for (float b = 0f; b <= 40f && clear; b += 10f)
                    if (InDrivable(foot + Flat(rgt[i]) * side * b + Flat(fwd[i]) * d)) clear = false;
            if (!clear) continue;
            float score = Mathf.Abs(TerrainY(foot) - WaterLevel) + (float)rng.NextDouble();
            if (score < bestD) { bestD = score; bestI = i; bestSide = side; }
        }
        fallIndex = bestI;
        if (bestI < 0) return;
        Vector3 at = pos[bestI] + Flat(rgt[bestI]) * bestSide * 95f;
        at.y = WaterLevel - 1.5f;
        var holder = new GameObject("Cascada").transform;
        holder.SetParent(root, false);
        holder.SetPositionAndRotation(at, Quaternion.LookRotation(Flat(rgt[bestI]) * -bestSide));   // +Z of the holder looks at the road
        var go = Instantiate(src, holder);
        go.transform.localPosition = Vector3.zero;
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        var water = new Material(sheet);
        var look = LookFor(BiomeId);
        water.SetColor("_Deep", Color.Lerp(look.mid, look.shallow, 0.5f));
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.name.Contains("Water")) continue;
            r.sharedMaterial = water;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        // mist at the foot
        var ps = VFXLib.System("CascadaMist", holder, new Vector3(0f, 2f, 4f), VFXLib.Alpha("smoke_07"), true, 120);
        var main = ps.main; main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.6f); main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(5f, 10f); main.startColor = new Color(1f, 1f, 1f, 0.32f); main.gravityModifier = -0.02f;
        var em = ps.emission; em.rateOverTime = 26f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(22f, 1f, 3f);
        VFXLib.Fade(ps, new Color(1f, 1f, 1f, 0.34f), new Color(1f, 1f, 1f, 0f), 0.15f);
        ps.Play();
        if (System.Environment.CommandLine.Contains("-kwcamfall"))
        {
            // test flag: a fixed camera on the fall (with -kwshot)
            var cam = new GameObject("DevFallCam").AddComponent<Camera>();
            cam.transform.SetParent(holder, false);
            cam.transform.localPosition = new Vector3(14f, 13f, 62f);
            cam.transform.LookAt(holder.position + Vector3.up * 11f);
            cam.depth = 60f; cam.farClipPlane = 2500f;
        }
    }

    /// A point of open water, away from the road (NaN if the map has none).
    Vector3 WaterSpot(System.Random rng)
    {
        for (int t = 0; t < 60; t++)
        {
            int i = rng.Next(pos.Count);
            Vector3 p = pos[i] + Flat(rgt[i]) * ((rng.Next(2) == 0 ? -1f : 1f) * (40f + (float)rng.NextDouble() * 120f));
            p.y = WaterLevel;
            if (TerrainY(p) < WaterLevel - 2.5f && !InDrivable(p)) return p;
        }
        return new Vector3(float.NaN, 0f, 0f);
    }

    /// La Guajira: pink groups feeding in the shallows, close to the shore.
    void Flamingos(Transform root, System.Random rng)
    {
        for (int g = 0; g < 4; g++)
        {
            Vector3 at = Vector3.zero; bool found = false;
            for (int t = 0; t < 200 && !found; t++)
            {
                int i = rng.Next(pos.Count);
                Vector3 p = pos[i] + Flat(rgt[i]) * ((rng.Next(2) == 0 ? -1f : 1f) * (14f + (float)rng.NextDouble() * 70f));
                float d = WaterLevel - TerrainY(p);
                if (d > 0.1f && d < 0.7f && !InDrivable(p)) { p.y = TerrainY(p); at = p; found = true; }
            }
            if (!found) return;
            for (int k = 0; k < 7; k++)
            {
                Vector3 p = at + new Vector3((float)rng.NextDouble() * 12f - 6f, 0f, (float)rng.NextDouble() * 12f - 6f);
                p.y = TerrainY(p);
                var f = FaunaLife.Spawn("Fauna_Flamingo", root, FaunaLife.Motion.Wade, p, 1.3f, "Idle", 0.7f + (float)rng.NextDouble() * 0.5f);
                if (f == null) return;
                f.radius = 0.6f; f.phase = (float)rng.NextDouble() * 100f;
                f.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            }
        }
    }

    /// Reef decor on the bed of the dive; Caño Cristales gets its red macarenia all along the river.
    GameObject Reef(string model, Transform parent, Vector3 p, float scale, System.Random rng)
    {
        var src = Resources.Load<GameObject>("Fauna/" + model);
        if (src == null) return null;
        var go = Instantiate(src, parent);
        go.transform.position = p;
        go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * go.transform.rotation;
        go.transform.localScale *= scale;
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }
}
