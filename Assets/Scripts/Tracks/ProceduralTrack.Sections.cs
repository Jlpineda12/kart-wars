using System.Collections.Generic;
using UnityEngine;
using TMPro;

/// Mario Kart style "places" along the lap instead of one open road:
///  • TUNNEL  — rock cave / old mine / temple / ice cave / neon tube, with ribs, light strips
///              and a mountain ridge on top (no colliders: purely visual, karts can't get stuck)
///  • GORGE   — tall cliff faces right behind the walls
///  • FOREST  — dense trees / palms / pines hugging the walls (+ vine arches in the jungle)
///  • CITY    — skyscrapers flush with the walls + neon sign bridges over the road
///  • HILLS   — rollercoaster crests that throw the karts in the air (real jumps → tricks)
/// Every place starts with a named arch ("TEMPLE OF ROOTS"). Skill: boost pads on the apex
/// of a few corners (only the clean line gets them). Deterministic (same on every machine).
public partial class ProceduralTrack
{
    [Header("Places (sections)")]
    public bool sections = true;
    [Tooltip("Rollercoaster crests (metres high); 0 = flat")]
    public float crestHeight = 2.1f;

    enum Place { Tunnel, Gorge, Forest, City }
    struct Span { public int i0, i1; public string name; }
    readonly List<Span> crestZones = new List<Span>();
    readonly List<Span> placed = new List<Span>();

    // ════════════════════════════════════════════════════════════
    //  Crests (applied to the sampled centre line before anything is built)
    // ════════════════════════════════════════════════════════════
    void ApplyCrests()
    {
        crestZones.Clear();
        int m = pos.Count;
        if (!sections || crestHeight <= 0.05f || m < 200) return;

        var tmpF = new Vector3[m];
        for (int i = 0; i < m; i++) tmpF[i] = Flat(pos[(i + 1) % m] - pos[(i - 1 + m) % m]);
        var ok = new bool[m];
        for (int i = 0; i < m; i++)
        {
            float f = i / (float)m;
            bool good = f > 0.13f && f < 0.9f && !NearRamp(f, 0.075f);
            if (good)
            {
                // gentle bends only (flying out of a corner = over the wall)
                float turn = Vector3.Angle(tmpF[(i - 12 + m) % m], tmpF[(i + 12) % m]);
                good = turn < 14f;
            }
            if (good) good = !InAdventure(i, 15);
            if (good && i % 2 == 0) good = !OtherPartNear(i, 75f);
            else if (good) good = ok[i - 1];
            ok[i] = good;
        }

        // Longest free runs (≥ 130 m), at most two zones, ~190 m each
        var runs = new List<(int start, int len)>();
        for (int i = 0; i < m;)
        {
            if (!ok[i]) { i++; continue; }
            int j = i; while (j < m && ok[j]) j++;
            if ((j - i) * sampleStep >= 130f) runs.Add((i, j - i));
            i = j;
        }
        runs.Sort((a, b) => b.len.CompareTo(a.len));
        string[] names = CrestNames();
        int zones = 0;
        foreach (var r in runs)
        {
            if (zones >= 2) break;
            int len = Mathf.Min(r.len, Mathf.RoundToInt(200f / sampleStep));
            int i0 = r.start + (r.len - len) / 2;
            float wave = 46f;                         // metres between crests
            int bumps = Mathf.Max(2, Mathf.FloorToInt(len * sampleStep / wave));
            float zoneLen = bumps * wave;
            for (int k = 0; k < len; k++)
            {
                float s = k * sampleStep;
                if (s > zoneLen) break;
                float h = crestHeight * Mathf.Pow(Mathf.Sin(Mathf.PI * s / wave), 2f);
                int idx = (i0 + k) % m;
                pos[idx] = pos[idx] + Vector3.up * h;
            }
            crestZones.Add(new Span { i0 = i0, i1 = i0 + Mathf.RoundToInt(zoneLen / sampleStep), name = names[zones % names.Length] });
            zones++;
        }
    }

    bool NearRamp(float f, float r)
    {
        bool Near(float x) { float d = Mathf.Abs(f - x); return Mathf.Min(d, 1f - d) < r; }
        if (rampFraction >= 0f && Near(rampFraction)) return true;
        if (extraRampFractions != null) foreach (float x in extraRampFractions) if (Near(x)) return true;
        return false;
    }

    /// Another part of the lap (not this stretch) passes within `radius` metres.
    bool OtherPartNear(int i, float radius)
    {
        int m = pos.Count; int far = Mathf.RoundToInt(m * 0.08f);
        Vector3 p = pos[i];
        for (int j = 0; j < m; j += 3)
        {
            int d = Mathf.Abs(j - i); d = Mathf.Min(d, m - d);
            if (d < far) continue;
            Vector3 v = pos[j] - p; v.y = 0f;
            if (v.sqrMagnitude < radius * radius) return true;
        }
        return false;
    }

    /// A world point is clear of every part of the road (+ margin) except stretch `i` itself.
    bool ClearOfRoad(Vector3 p, float margin)
    {
        float r = W2 + wallThickness + margin;
        for (int j = 0; j < pos.Count; j += 2)
        {
            Vector3 v = pos[j] - p; v.y = 0f;
            if (v.sqrMagnitude < r * r) return false;
        }
        return true;
    }

    string[] CrestNames()
    {
        if (Guatape) return new[] { "LOMAS DEL PEÑOL", "LA REPRESA" };
        if (Biome) return new[] { "LAS LOMAS", "MONTAÑA RUSA" };
        switch (theme)
        {
            case TrackTheme.Beach: return new[] { "WAVE RIDGE", "DUNE HOPS" };
            case TrackTheme.Jungle: return new[] { "VINE HILLS", "ROOT BUMPS" };
            case TrackTheme.Snow: return new[] { "MOGUL RUN", "FROST HILLS" };
            case TrackTheme.NeonCity: return new[] { "SKYLINE RISE", "HIGHWAY HOPS" };
            default: return new[] { "COPPER HILLS", "DUST BUMPS" };
        }
    }

    // ════════════════════════════════════════════════════════════
    //  Places
    // ════════════════════════════════════════════════════════════
    void BuildSections()
    {
        placed.Clear();
        if (!sections) return;
        var root = new GameObject("Places").transform;
        root.SetParent(geo, false);
        var rng = new System.Random(seed * 13 + 5);
        int m = pos.Count;

        // Busy samples: start / pits / grid, shortcut mouths
        var busy = new bool[m];
        for (int i = 0; i < m; i++) { float f = i / (float)m; busy[i] = f < 0.1f || f > 0.93f; }
        if (HasShortcut) foreach (int c in new[] { scA, scB }) for (int k = -14; k <= 14; k++) busy[(c + k + m) % m] = true;
        var noRoof = new bool[m];               // tunnels never over a ramp or a crest
        for (int i = 0; i < m; i++) noRoof[i] = NearRamp(i / (float)m, 0.05f);
        foreach (var z in crestZones) for (int k = z.i0 - 10; k <= z.i1 + 10; k++) noRoof[(k + m) % m] = true;
        foreach (var z in crestZones) for (int k = z.i0; k <= z.i1; k++) busy[(k + m) % m] = true;
        for (int i = 0; i < m; i++) if (InAdventure(i, 12)) busy[i] = true;

        foreach (var (place, metres, name, centre) in Plan())
        {
            int len = Mathf.RoundToInt(metres / sampleStep);
            int start = FindSpan(len, centre, place == Place.Tunnel, busy, noRoof);
            if (start < 0) continue;
            for (int k = -12; k < len + 12; k++) busy[(start + k + m) % m] = true;
            var span = new Span { i0 = start, i1 = start + len, name = name };
            placed.Add(span);
            switch (place)
            {
                case Place.Tunnel: Tunnel(root, span, rng); break;
                case Place.Gorge:  Gorge(root, span, rng); Gate(root, span.i0, name); break;
                case Place.Forest: Forest(root, span, rng); Gate(root, span.i0, name); break;
                case Place.City:   City(root, span, rng); Gate(root, span.i0, name); break;
            }
        }
        foreach (var z in crestZones) Gate(root, z.i0 - 4, z.name);
        ApexPads(root);
        FlushBlocks(root);
    }

    IEnumerable<(Place, float, string, float)> Plan()
    {
        if (Guatape) { yield return (Place.Tunnel, 100f, PenolTunnel, 0.62f); yield break; }
        if (Biome) yield break;       // the Blender kit brings its own tunnel / canyon / arch (BuildBiomeWorld)
        switch (theme)
        {
            case TrackTheme.Beach:
                yield return (Place.Forest, 210f, "PALM GROVE", 0.3f);
                yield return (Place.Tunnel, 120f, "SEA CAVE", 0.62f); break;
            case TrackTheme.Jungle:
                yield return (Place.Forest, 240f, "THE CANOPY", 0.3f);
                yield return (Place.Tunnel, 130f, "TEMPLE OF ROOTS", 0.62f); break;
            case TrackTheme.Snow:
                yield return (Place.Forest, 200f, "PINE FOREST", 0.28f);
                yield return (Place.Tunnel, 130f, "ICE CAVE", 0.55f);
                yield return (Place.Gorge, 170f, "AVALANCHE PASS", 0.8f); break;
            case TrackTheme.NeonCity:
                yield return (Place.City, 240f, "DOWNTOWN", 0.3f);
                yield return (Place.Tunnel, 140f, "NEON TUBE", 0.62f); break;
            default:
                yield return (Place.Gorge, 220f, "THE GORGE", 0.3f);
                yield return (Place.Tunnel, 120f, "OLD MINE", 0.62f); break;
        }
    }

    /// First free run of `len` samples nearest to `centre` (fraction of the lap).
    int FindSpan(int len, float centre, bool roof, bool[] busy, bool[] noRoof)
    {
        int m = pos.Count, c = Mathf.RoundToInt(centre * m);
        for (int off = 0; off < m / 2; off += 3)
            foreach (int sgn in new[] { 1, -1 })
            {
                int start = (c + sgn * off - len / 2 + m) % m;
                bool free = true;
                for (int k = 0; k < len && free; k++)
                {
                    int i = (start + k) % m;
                    if (busy[i] || (roof && noRoof[i])) free = false;
                    // tunnels: not on a hairpin
                    if (free && roof && k % 4 == 0 && Vector3.Angle(Flat(fwd[(i - 6 + m) % m]), Flat(fwd[(i + 6) % m])) > 32f) free = false;
                }
                if (free) return start;
            }
        return -1;
    }

    // ── Shared bits ────────────────────────────────────────────
    GameObject Deco(Transform parent, string name, Mesh mesh, Material mat, bool shadows = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.TwoSided : UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    static GameObject Block(Transform parent, Vector3 p, Quaternion q, Vector3 scale, Material mat, PrimitiveType type = PrimitiveType.Cube)
    {
        var g = GameObject.CreatePrimitive(type);
        Object.Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.SetPositionAndRotation(p, q);
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        return g;
    }

    // Small parts (ribs, vines, leaves, gate pieces) are merged into one mesh per material
    readonly Dictionary<Material, List<CombineInstance>> batch = new Dictionary<Material, List<CombineInstance>>();
    static Mesh cubeMesh, sphereMesh;

    void Blk(Vector3 p, Quaternion q, Vector3 scale, Material mat, bool sphere = false)
    {
        if (cubeMesh == null)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube); cubeMesh = c.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(c);
            var sp = GameObject.CreatePrimitive(PrimitiveType.Sphere); sphereMesh = sp.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(sp);
        }
        if (!batch.TryGetValue(mat, out var list)) batch[mat] = list = new List<CombineInstance>();
        list.Add(new CombineInstance { mesh = sphere ? sphereMesh : cubeMesh, transform = Matrix4x4.TRS(p - transform.position, q, scale) });
    }

    void FlushBlocks(Transform root)
    {
        foreach (var kv in batch)
        {
            for (int start = 0; start < kv.Value.Count; start += 2000)
            {
                var part = kv.Value.GetRange(start, Mathf.Min(2000, kv.Value.Count - start));
                var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(part.ToArray(), true, true);
                mesh.RecalculateBounds();
                Deco(root, "Parts " + kv.Key.name, mesh, kv.Key);
            }
        }
        batch.Clear();
    }

    static Material Emissive(Color c, float intensity)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var m = new Material(shader) { color = c };
        if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; m.SetColor("_EmissionColor", c * intensity); }
        return m;
    }

    /// Mesh of a surface swept along the lap: `profile(k)` gives (lateral, height) for each of
    /// its points; one ring per sample in [i0, i1]. Two-sided (inside and outside).
    Mesh Sweep(int i0, int i1, int profilePoints, System.Func<int, int, Vector2> profile, float uScale)
    {
        int m = pos.Count;
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        int rings = i1 - i0 + 1;
        for (int side = 0; side < 2; side++)
        {
            int baseV = verts.Count;
            for (int r = 0; r < rings; r++)
            {
                int i = ((i0 + r) % m + m) % m;
                for (int k = 0; k < profilePoints; k++)
                {
                    Vector2 lh = profile(i, k);
                    verts.Add(At(i, lh.x, lh.y) - transform.position);
                    uvs.Add(new Vector2(k / (float)(profilePoints - 1) * uScale, r * sampleStep / 8f));
                }
            }
            for (int r = 0; r < rings - 1; r++)
            for (int k = 0; k < profilePoints - 1; k++)
            {
                int a = baseV + r * profilePoints + k, b = a + 1, c = a + profilePoints, d = c + 1;
                if (side == 0) tris.AddRange(new[] { a, c, b, b, c, d });
                else tris.AddRange(new[] { a, b, c, b, d, c });
            }
        }
        var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        SafeNormals(mesh); mesh.RecalculateBounds();
        return mesh;
    }

    // ── Named arch at the entry of a place ─────────────────────
    void Gate(Transform root, int i, string label)
    {
        int m = pos.Count; i = ((i % m) + m) % m;
        float half = W2 + wallThickness + 1.2f, top = 9.5f;
        Color main, accent;
        switch (theme)
        {
            case TrackTheme.Beach: main = new Color(0.55f, 0.36f, 0.2f); accent = new Color(0.2f, 0.85f, 0.9f); break;
            case TrackTheme.Jungle: main = new Color(0.45f, 0.44f, 0.38f); accent = new Color(1f, 0.8f, 0.25f); break;
            case TrackTheme.Snow: main = new Color(0.7f, 0.82f, 0.95f); accent = new Color(0.3f, 0.65f, 1f); break;
            case TrackTheme.NeonCity: main = new Color(0.08f, 0.08f, 0.12f); accent = new Color(1f, 0.25f, 0.85f); break;
            default: main = new Color(0.5f, 0.3f, 0.18f); accent = new Color(1f, 0.6f, 0.2f); break;
        }
        if (Guatape) { main = new Color(0.96f, 0.94f, 0.88f); accent = new Color(0.86f, 0.2f, 0.22f); }
        if (Biome) { main = new Color(0.95f, 0.91f, 0.82f); accent = BDef.accent; }
        var mat = Lit(NoiseTexture(main, 0.15f), 0.2f);
        var glow = Emissive(accent, 2.2f);
        Quaternion q = Quaternion.LookRotation(Flat(fwd[i]));
        var g = new GameObject("Gate " + label).transform;
        g.SetParent(root, false);
        float baseY = pos[i].y;
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 p = At(i, s * half, 0f); p.y = GroundY + (baseY + top - GroundY) * 0.5f;
            Blk(p, q, new Vector3(1.6f, baseY + top - GroundY, 1.6f), mat);
            Vector3 cap = At(i, s * half, 0f); cap.y = baseY + top + 0.9f;
            Blk(cap, q, new Vector3(2.2f, 0.6f, 2.2f), glow);
        }
        Vector3 c = At(i, 0f, top + 0.6f);
        Blk(c, q, new Vector3(half * 2f + 3f, 1.5f, 1.4f), mat);
        Blk(c - Flat(fwd[i]) * 0.75f, q, new Vector3(half * 2f - 2f, 0.18f, 0.12f), glow);
        // Name board facing the drivers
        Vector3 boardPos = c - Flat(fwd[i]) * 0.8f + Vector3.up * 1.6f;
        float boardW = Mathf.Min(half * 2f - 4f, 3f + label.Length * 1.35f);
        Blk(boardPos, q, new Vector3(boardW, 2.2f, 0.25f), BoardMat);
        var tgo = new GameObject("Name");
        tgo.transform.SetParent(g, false);
        tgo.transform.SetPositionAndRotation(boardPos - Flat(fwd[i]) * 0.16f, q);
        var tmp = tgo.AddComponent<TextMeshPro>();
        if (KWTheme.Display != null) tmp.font = KWTheme.Display;
        tmp.text = label;
        tmp.fontSize = 14f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = accent * 1.4f;
        tmp.rectTransform.sizeDelta = new Vector2(boardW, 2.2f);
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.enableAutoSizing = true; tmp.fontSizeMin = 4f; tmp.fontSizeMax = 14f;
    }

    Material boardMat;
    Material BoardMat => boardMat != null ? boardMat : (boardMat = Emissive(new Color(0.05f, 0.06f, 0.1f), 0.3f));

    // ── TUNNEL ─────────────────────────────────────────────────
    void Tunnel(Transform root, Span s, System.Random rng)
    {
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        float rx = W2 + wallThickness + 0.3f, crown = 10f, spring = wallHeight;
        const int seg = 14;
        Color shell, rib, light; string ribProp = null;
        switch (theme)
        {
            case TrackTheme.Beach: shell = new Color(0.42f, 0.38f, 0.34f); rib = new Color(0.3f, 0.27f, 0.25f); light = new Color(0.2f, 0.9f, 1f); break;
            case TrackTheme.Jungle: shell = new Color(0.46f, 0.45f, 0.38f); rib = new Color(0.62f, 0.55f, 0.36f); light = new Color(1f, 0.75f, 0.2f); break;
            case TrackTheme.Snow: shell = new Color(0.62f, 0.78f, 0.95f); rib = new Color(0.8f, 0.92f, 1f); light = new Color(0.35f, 0.7f, 1f); break;
            case TrackTheme.NeonCity: shell = new Color(0.07f, 0.07f, 0.1f); rib = new Color(0.1f, 0.1f, 0.14f); light = new Color(1f, 0.2f, 0.9f); break;
            default: shell = new Color(0.55f, 0.32f, 0.2f); rib = new Color(0.35f, 0.22f, 0.12f); light = new Color(1f, 0.65f, 0.3f); ribProp = "wood"; break;
        }
        var shellMat = Lit(NoiseTexture(shell, 0.22f), theme == TrackTheme.Snow ? 0.75f : 0.1f);
        if (theme == TrackTheme.Snow) Glow(shellMat, 0.25f);
        var ribMat = theme == TrackTheme.NeonCity ? Emissive(new Color(0.2f, 0.9f, 1f), 3f) : Lit(NoiseTexture(rib, 0.2f), 0.15f);
        var lightMat = Emissive(light, 3.2f);

        // Shell: elliptic arch from wall top to wall top
        Vector2 Arch(int i, int k, float shrink)
        {
            float a = Mathf.PI * (1f - k / (float)seg);        // π (left) → 0 (right)
            return new Vector2(Mathf.Cos(a) * (rx - shrink), spring + (crown - spring - shrink) * Mathf.Sin(a));
        }
        Deco(root, "Tunnel " + s.name, Sweep(s.i0, s.i1, seg + 1, (i, k) => Arch(i, k, 0f), 4f), shellMat);
        // Light strips along the ceiling
        foreach (float at in new[] { 0.33f, 0.67f })
        {
            int k0 = Mathf.RoundToInt(at * seg);
            Deco(root, "TunnelLight", Sweep(s.i0, s.i1, 2, (i, k) =>
            {
                Vector2 c = Arch(i, k0, 0.15f); float w = 0.35f;
                return new Vector2(c.x + (k == 0 ? -w : w), c.y);
            }, 1f), lightMat, false);
        }
        // Ribs every ~12 m (mine timbers / temple frames / ice bands / neon rings)
        int m = pos.Count;
        for (int r = s.i0 + 3; r < s.i1; r += 6)
        {
            int i = r % m;
            Quaternion q = Quaternion.LookRotation(fwd[i]);
            for (int k = 0; k < seg; k++)
            {
                Vector3 a = At(i, Arch(i, k, 0.2f).x, Arch(i, k, 0.2f).y), b = At(i, Arch(i, k + 1, 0.2f).x, Arch(i, k + 1, 0.2f).y);
                Vector3 d = b - a;
                Blk((a + b) * 0.5f, Quaternion.LookRotation(fwd[i], Vector3.Cross(d, fwd[i]).normalized), new Vector3(d.magnitude + 0.15f, 0.55f, ribProp != null ? 0.9f : 0.7f), ribMat);
            }
        }
        // Portals: thick frame + mountain on top (caves) / statues (temple) / neon frame (city)
        foreach (int end in new[] { s.i0, s.i1 })
        {
            int i = end % m;
            for (int k = 0; k < seg; k++)
            {
                Vector3 a = At(i, Arch(i, k, -0.6f).x, Arch(i, k, -0.6f).y), b = At(i, Arch(i, k + 1, -0.6f).x, Arch(i, k + 1, -0.6f).y);
                Vector3 d = b - a;
                Blk((a + b) * 0.5f, Quaternion.LookRotation(fwd[i], Vector3.Cross(d, fwd[i]).normalized), new Vector3(d.magnitude + 0.3f, 1.6f, 2.4f), theme == TrackTheme.NeonCity ? lightMat : ribMat);
            }
            if (theme == TrackTheme.Jungle && PropLib.Has("Nature/statue_head"))
                foreach (int sd in new[] { -1, 1 })
                    PropLib.Spawn("Nature/statue_head", root, OnGround(i, sd * (rx + 4f)), Quaternion.LookRotation(Flat(-fwd[i])), 7f, true);
        }
        // Name on the entry portal
        Gate(root, s.i0 - 2, s.name);

        // Mountain ridge over caves (rocks sit above the crown: nothing pokes inside)
        string rock = theme == TrackTheme.Snow ? "Nature/stone_largeB" : "Nature/rock_largeC";
        Color? tint = theme == TrackTheme.Snow ? new Color(0.88f, 0.94f, 1f) : theme == TrackTheme.Canyon ? new Color(0.95f, 0.6f, 0.4f) : (Color?)null;
        if (theme != TrackTheme.NeonCity && !Guatape && PropLib.Has(rock))     // Guatapé: El Peñol itself is the mountain
            for (int r = s.i0; r <= s.i1; r += 5)
            {
                int i = r % m;
                foreach (float lat in new[] { -rx * 0.55f, 0f, rx * 0.55f })
                {
                    if (rng.NextDouble() < 0.25) continue;
                    PropLib.Spawn(rock, root, At(i, lat + R(-1.5f, 1.5f), crown - 0.8f), Quaternion.Euler(0f, R(0f, 360f), 0f), R(9f, 15f), false, tint);
                }
            }
    }

    // ── GORGE ──────────────────────────────────────────────────
    void Gorge(Transform root, Span s, System.Random rng)
    {
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        Color rockC = theme == TrackTheme.Snow ? new Color(0.86f, 0.9f, 0.97f) : new Color(0.72f, 0.38f, 0.24f);
        var mat = Lit(NoiseTexture(rockC, 0.28f), theme == TrackTheme.Snow ? 0.5f : 0.05f);
        int m = pos.Count, len = s.i1 - s.i0;
        float baseOff = W2 + wallThickness + 0.4f;
        // Heights per sample: ramps up at both ends, noisy top, lower where another road is near
        var hgt = new float[len + 1];
        for (int k = 0; k <= len; k++)
        {
            int i = (s.i0 + k) % m;
            float env = Mathf.Clamp01(Mathf.Min(k, len - k) / 14f);
            float h = (13f + 7f * Mathf.PerlinNoise(seed * 0.37f, k * 0.09f)) * Mathf.SmoothStep(0f, 1f, env);
            if (k % 2 == 0 && OtherPartNear(i, baseOff * 2f + 18f)) h = Mathf.Min(h, 3f);
            hgt[k] = Mathf.Max(wallHeight, h);
        }
        foreach (int side in new[] { -1, 1 })
        {
            Deco(root, "Cliff", Sweep(s.i0, s.i1, 4, (i, k) =>
            {
                int kk = Mathf.Clamp(((i - s.i0) % m + m) % m, 0, len);
                float h = hgt[kk];
                float wob = (Mathf.PerlinNoise(i * 0.21f, side * 3.1f) - 0.5f) * 2.2f;
                switch (k)
                {
                    case 0: return new Vector2(side * baseOff, wallHeight);
                    case 1: return new Vector2(side * (baseOff + 1.2f + wob * 0.5f), h * 0.55f);
                    case 2: return new Vector2(side * (baseOff + 2.6f + wob), h);
                    default: return new Vector2(side * (baseOff + 9f), Mathf.Max(wallHeight, h - 2.5f));
                }
            }, 3f), mat);
            // Boulders on the rim and a few cacti / pines on top
            for (int k = 2; k < len - 2; k += 7)
            {
                int i = (s.i0 + k) % m;
                if (hgt[k] < 6f || rng.NextDouble() < 0.4) continue;
                string prop = theme == TrackTheme.Snow ? "Nature/tree_pineTallA_detailed" : rng.NextDouble() < 0.5 ? "Nature/rock_tallC" : "Nature/cactus_tall";
                if (!PropLib.Has(prop)) continue;
                Vector3 p = At(i, side * (baseOff + R(4f, 8f)), hgt[k] - 2.4f);
                PropLib.Spawn(prop, root, p, Quaternion.Euler(0f, R(0f, 360f), 0f), R(4f, 9f), true, theme == TrackTheme.Canyon && prop.Contains("rock") ? new Color(0.95f, 0.6f, 0.4f) : (Color?)null);
            }
        }
    }

    // ── FOREST (palm grove / jungle canopy / pine forest) ──────
    void Forest(Transform root, Span s, System.Random rng)
    {
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        string[] set;
        switch (theme)
        {
            case TrackTheme.Beach: set = new[] { "Nature/tree_palmTall", "Nature/tree_palmBend", "Nature/tree_palmDetailedTall", "Nature/plant_bushLarge" }; break;
            case TrackTheme.Snow: set = new[] { "Nature/tree_pineTallA_detailed", "Nature/tree_pineTallC_detailed", "Nature/tree_pineRoundC" }; break;
            default: set = new[] { "Nature/tree_detailed_dark", "Nature/tree_oak_dark", "Nature/plant_bushLarge", "Nature/tree_detailed_dark", "Nature/stump_oldTall" }; break;
        }
        if (!PropLib.Has(set[0])) return;
        int m = pos.Count;
        float wallOut = W2 + wallThickness;
        for (int r = s.i0; r <= s.i1; r += 2)
        {
            int i = r % m;
            foreach (int side in new[] { -1, 1 })
                for (int row = 0; row < 5; row++)
                {
                    if (rng.NextDouble() < 0.1 + row * 0.12) continue;
                    float lat = wallOut + 1f + row * R(3.5f, 5.5f) + R(0f, 1.5f);
                    Vector3 p = OnGround(i, side * lat) + fwd[i] * R(-1f, 1f);
                    if (!ClearOfRoad(p, 0.8f)) continue;
                    string prop = set[rng.Next(set.Length)];
                    bool big = !prop.Contains("bush") && !prop.Contains("stump");
                    PropLib.Spawn(prop, root, p, Quaternion.Euler(0f, R(0f, 360f), 0f), big ? R(10f, 17f) : R(2.5f, 5f), true);
                }
        }
        if (theme != TrackTheme.Snow && PropLib.Has("Nature/plant_bushLarge"))
            for (int r = s.i0; r <= s.i1; r += 2)
                foreach (int side in new[] { -1, 1 })
                {
                    int i = r % m;
                    Vector3 p = OnGround(i, side * (wallOut + R(0.6f, 2f)));
                    if (ClearOfRoad(p, 0.4f)) PropLib.Spawn("Nature/plant_bushLarge", root, p, Quaternion.Euler(0f, R(0f, 360f), 0f), R(2.5f, 4.5f), false);
                }
        // Jungle: vine arches over the road (green canopy); palm grove: leaning palms arch over the walls
        if (theme == TrackTheme.Jungle)
        {
            var vine = Lit(NoiseTexture(new Color(0.18f, 0.36f, 0.12f), 0.3f), 0f);
            var leaf = Lit(NoiseTexture(new Color(0.22f, 0.5f, 0.16f), 0.3f), 0f);
            float rx = wallOut + 0.5f;
            for (int r = s.i0 + 4; r < s.i1; r += 9)
            {
                int i = r % m;
                const int seg = 10;
                float crown = R(8.5f, 11f);
                for (int k = 0; k < seg; k++)
                {
                    float a0 = Mathf.PI * (1f - k / (float)seg), a1 = Mathf.PI * (1f - (k + 1) / (float)seg);
                    Vector3 a = At(i, Mathf.Cos(a0) * rx, wallHeight + (crown - wallHeight) * Mathf.Sin(a0));
                    Vector3 b = At(i, Mathf.Cos(a1) * rx, wallHeight + (crown - wallHeight) * Mathf.Sin(a1));
                    Vector3 d = b - a;
                    Blk((a + b) * 0.5f, Quaternion.LookRotation(fwd[i], Vector3.Cross(d, fwd[i]).normalized), new Vector3(d.magnitude + 0.1f, 0.35f, 0.35f), vine);
                    if (k > 1 && k < seg - 2 && rng.NextDouble() < 0.7)
                        Blk((a + b) * 0.5f + Vector3.up * 0.5f, Quaternion.Euler(R(0f, 30f), R(0f, 360f), 0f), new Vector3(R(2.5f, 4f), R(0.8f, 1.4f), R(2.5f, 4f)), leaf, true);
                }
            }
        }
    }

    // ── CITY (street canyon) ───────────────────────────────────
    void City(Transform root, Span s, System.Random rng)
    {
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var mats = new Material[4];
        Color[] neon = { new Color(1f, 0.3f, 0.9f), new Color(0.2f, 0.9f, 1f), new Color(1f, 0.8f, 0.3f), new Color(0.5f, 0.4f, 1f) };
        for (int k = 0; k < mats.Length; k++) { mats[k] = Lit(WindowTexture(neon[k], seed + 31 + k), 0.6f); mats[k].color = new Color(0.5f, 0.5f, 0.6f); Glow(mats[k], 1.3f); }
        int m = pos.Count;
        float wallOut = W2 + wallThickness;
        foreach (int side in new[] { -1, 1 })
            for (int r = s.i0; r < s.i1;)
            {
                int i = r % m;
                float w = R(12f, 22f), d = R(12f, 20f), h = R(28f, 85f);
                Vector3 p = OnGround(i, side * (wallOut + 1.5f + d * 0.5f));
                if (ClearOfRoad(p, d * 0.5f - 0.5f))
                {
                    var b = Block(root, new Vector3(p.x, GroundY + h * 0.5f, p.z), Quaternion.LookRotation(Flat(fwd[i])), new Vector3(d, h, w), null);
                    var mat = new Material(mats[rng.Next(mats.Length)]);
                    mat.mainTextureScale = new Vector2(Mathf.Max(1f, Mathf.Round(w / 10f)), Mathf.Max(1f, Mathf.Round(h / 10f)));
                    b.GetComponent<Renderer>().sharedMaterial = mat;
                    b.name = "Skyscraper";
                }
                r += Mathf.Max(3, Mathf.RoundToInt((w + R(1f, 4f)) / sampleStep));
            }
        // Neon sign bridges across the street
        var beam = Lit(NoiseTexture(new Color(0.12f, 0.12f, 0.16f), 0.1f), 0.5f);
        var signMats = new Material[neon.Length];
        for (int k = 0; k < neon.Length; k++) signMats[k] = Emissive(neon[k], 2.6f);
        for (int r = s.i0 + 8; r < s.i1 - 4; r += 22)
        {
            int i = r % m;
            Quaternion q = Quaternion.LookRotation(Flat(fwd[i]));
            float span = (wallOut + 2f) * 2f;
            Blk(At(i, 0f, 8.5f), q, new Vector3(span, 0.8f, 1.2f), beam);
            Blk(At(i, 0f, 10.2f) - Flat(fwd[i]) * 0.3f, q, new Vector3(span * 0.6f, 2.4f, 0.3f), signMats[rng.Next(signMats.Length)]);
        }
    }

    // ── Skill: boost pads on the apex of a few corners ─────────
    void ApexPads(Transform root)
    {
        int m = pos.Count, placedPads = 0;
        var taken = new List<float>();
        if (boostPadFractions != null) taken.AddRange(boostPadFractions);
        taken.AddRange(ItemBoxSpawner.RowFractions(length));
        for (int i = Mathf.RoundToInt(m * 0.12f); i < m * 0.9f && placedPads < 3; i++)
        {
            float f = i / (float)m;
            if (NearRamp(f, 0.05f)) continue;
            bool near = false; foreach (float t in taken) { float d = Mathf.Abs(f - t); if (Mathf.Min(d, 1f - d) < 0.05f) near = true; }
            if (near) continue;
            if (HasShortcut && (Mathf.Abs(i - scA) < 20 || Mathf.Abs(i - scB) < 20)) continue;
            float turn = Vector3.SignedAngle(Flat(fwd[(i - 8 + m) % m]), Flat(fwd[(i + 8) % m]), Vector3.up);
            if (Mathf.Abs(turn) < 32f || Mathf.Abs(turn) > 110f) continue;
            float inside = Mathf.Sign(turn);      // + = right turn → inside is the right side
            BoostPad.Create(root, At(i, inside * roadHalfWidth * 0.62f, 0.03f), fwd[i], up[i], 3.2f, 4f);
            taken.Add(f);
            placedPads++;
            i += m / 8;
        }
    }
}
