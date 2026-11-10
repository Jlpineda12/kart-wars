using System.Collections.Generic;
using UnityEngine;

/// Builds a complete race track at runtime from a closed spline of control points:
/// banked road with kerbs, grass verges (slow), walls, embankments, ground,
/// start line, a jump ramp, AI waypoints, checkpoints and decoration from the
/// CartoonTracks pack. Deterministic (same result on every machine for online play).
public enum TrackTheme { Canyon, Beach, Jungle, Snow, NeonCity }

public partial class ProceduralTrack : MonoBehaviour
{
    [Header("Identity")]
    public string trackName = "Sunset Canyon";
    public TrackTheme theme = TrackTheme.Canyon;
    [Tooltip("Order in the track list and the Grand Prix")]
    public int cupOrder = 0;
    public Vector3 origin = new Vector3(1600f, 0f, 0f);
    public float groundSize = 1400f;

    [Header("Layout (x, height, z) — closed loop, driven in this order")]
    public Vector3[] controlPoints =
    {
        new Vector3(   0, 0,  -40), new Vector3(   0, 0,   80), new Vector3(  25, 1,  150),
        new Vector3(  90, 5,  185), new Vector3( 160, 9,  170), new Vector3( 205, 7,  115),
        new Vector3( 200, 3,   50), new Vector3( 150, 0,   20), new Vector3( 150, 0,  -30),
        new Vector3( 190, 0,  -80), new Vector3( 170, 2, -150), new Vector3( 110, 6, -175),
        new Vector3(  40, 3, -160), new Vector3( -10, 0, -120),
    };

    [Header("Cross-section")]
    public float roadHalfWidth = 8f;
    public float kerbWidth     = 1.2f;
    public float vergeWidth    = 3.6f;
    public float wallHeight    = 1.1f;
    public float wallThickness = 0.7f;
    public float maxBank       = 9f;
    public float sampleStep    = 2f;

    [Header("Features (fractions of the lap)")]
    public float[] boostPadFractions = { 0.04f, 0.42f, 0.83f };
    public float rampFraction = 0.66f;          // < 0 = no ramp
    public float rampHeight = 1.5f;
    public bool  autoShortcut = true;
    public float[] extraRampFractions = { };
    [Tooltip("Obstacles that make karts crash (pillars, sliding gates, sweepers)")]
    public int hazardCount = 4;
    [Tooltip("F1 pit lane on the right verge of the start straight")]
    public bool pitLane = true;

    [Header("Decoration prefabs (optional)")]
    public GameObject[] trees;
    public GameObject[] balloons;
    public GameObject grandstand;
    public GameObject startLine;
    public GameObject cone;
    public int seed = 7;

    [Header("Mood")]
    public Vector3 sunEuler = new Vector3(16f, 235f, 0f);
    public Color sunColor = new Color(1f, 0.78f, 0.55f);
    public float sunIntensity = 1.25f;
    public Color fogColor = new Color(0.96f, 0.72f, 0.52f);

    public AIWaypointPath Path { get; private set; }
    public PitLane Pit { get; private set; }
    /// Centre line → outside of the walls (beyond this a kart is off the circuit).
    public float DriveHalfWidth => W2 + wallThickness + 1f;
    public Vector3 ShortcutStart { get; private set; }
    public Vector3 ShortcutEnd { get; private set; }
    public CheckpointManager Checkpoints { get; private set; }
    public bool IsBuilt => built;

    readonly List<Vector3> pos = new List<Vector3>();
    readonly List<Vector3> fwd = new List<Vector3>();
    readonly List<Vector3> rgt = new List<Vector3>();
    readonly List<Vector3> up  = new List<Vector3>();
    readonly List<float>   dist = new List<float>();
    float length;
    bool built;
    Transform geo;

    float W2 => roadHalfWidth + kerbWidth + vergeWidth;   // inner face of the walls

    // Shortcut (auto-detected): two samples close in space but far apart along the lap
    public bool HasShortcut { get; private set; }
    public string ShortcutReport { get; private set; } = "";
    int scA = -1, scB = -1, sideA, sideB;
    const int GapHalf = 6;   // samples (≈ 12 m) of wall removed each side of an entrance
    float GroundY => origin.y - 1.2f;

    // ════════════════════════════════════════════════════════════
    public void Build()
    {
        if (built) { gameObject.SetActive(true); return; }
        built = true;
        gameObject.SetActive(true);

        Sample();
        geo = new GameObject("Geometry").transform;
        geo.SetParent(transform, false);

        // Materials (themed)
        var pal   = GetPalette();
        var road  = Lit(AsphaltTexture(pal.asphalt, pal.edge, pal.centre), 0.25f + pal.wet);
        var kerb  = Lit(StripeTexture(pal.kerbA, pal.kerbB), 0.2f);
        var verge = Lit(NoiseTexture(pal.verge, 0.08f), pal.theme == TrackTheme.Snow ? 0.4f : 0f);
        var wall  = Lit(StripeTexture(pal.wallA, pal.wallB), 0.1f);
        var earth = Lit(NoiseTexture(pal.earth, 0.12f), 0f);
        var grass = Lit(NoiseTexture(pal.ground, 0.1f), pal.theme == TrackTheme.Snow ? 0.4f : 0f);
        if (pal.glow > 0f) { Glow(kerb, pal.glow); Glow(wall, pal.glow * 0.8f); Glow(road, pal.glow * 0.6f); }
        if (Biome) BiomeMaterials(ref road, ref kerb, ref verge, ref wall, ref earth, ref grass);     // the Blender kit (ProceduralTrack.Biome.cs)

        float w = roadHalfWidth, k = kerbWidth, t = wallThickness, h = wallHeight, W = W2;

        // Surfaces (A → B, left to right so normals face up)
        System.Func<int, bool> offRoad = i => InHole(i) || InTrail(i);
        if (Biome) { PlanFord(); BuildBiomeRoad(offRoad); }     // one surface per act of the lap + the river ford
        else Part("Road_TARMAC", Strip(-w, 0f, w, 0f, 16f, offRoad), road, 0);
        System.Func<int, bool> kerbSkip = i => offRoad(i) || NaturalEdge(i);
        Part("Kerbs_L", Strip(-w - k, 0.04f, -w, 0.02f, 3f, kerbSkip), kerb, 0);
        Part("Kerbs_R", Strip(w, 0.02f, w + k, 0.04f, 3f, kerbSkip), kerb, 0);
        Part("GRASS_verge_L", Strip(-W, -0.06f, -w - k, 0.03f, 6f, InHole), verge, 0);
        Part("GRASS_verge_R", Strip(w + k, 0.03f, W, -0.06f, 6f, InHole), verge, 0);

        // Walls (layer 7 = Obstacles, used by AI wall sensors)
        if (autoShortcut) FindShortcut();
        FindBounceRoute();
        System.Func<int, bool> gapR = i => InGap(i, 1) || InHole(i) || InBounceMouth(i, 1), gapL = i => InGap(i, -1) || InHole(i) || InBounceMouth(i, -1);
        System.Func<int, bool> wallR = i => gapR(i) || InTrail(i) || NaturalEdge(i), wallL = i => gapL(i) || InTrail(i) || NaturalEdge(i);
        Part("Wall_R_Inner", Strip(W, -0.06f, W, h, 6f, wallR), wall, 7);
        Part("Wall_R_Top",   Strip(W, h, W + t, h, 6f, wallR), wall, 7);
        Part("Wall_L_Inner", Strip(-W, h, -W, -0.06f, 6f, wallL), wall, 7);
        Part("Wall_L_Top",   Strip(-W - t, h, -W, h, 6f, wallL), wall, 7);
        // (a skirt from the road down to the ground level: under water that would be a wall going UP)
        System.Func<int, bool> skirtR = i => gapR(i) || InUnderwater(i), skirtL = i => gapL(i) || InUnderwater(i);
        Part("Embankment_R", Strip(W + t, h, W + t, float.NegativeInfinity, 6f, skirtR), earth, 7);
        Part("Embankment_L", Strip(-W - t, float.NegativeInfinity, -W - t, h, 6f, skirtL), earth, 7);
        if (Biome) BuildNaturalWalls(wall);
        if (HasShortcut) BuildShortcut(earth);

        if (Guatape) GuatapeLand(grass, earth); else if (Biome) BiomeTerrain(grass); else Ground(grass);
        if (Biome) BiomeLiquid(); else if (theme == TrackTheme.Beach) Water();
        StartLineStrip();
        DressCircuit();
        BuildAdventure(pal, kerb, wall);     // trail through the scenery + jump over the river / gap
        if (rampFraction >= 0f) Ramp(kerb, rampFraction, true);      // big jump: the whole road takes off
        if (extraRampFractions != null) foreach (float f in extraRampFractions) Ramp(kerb, f, false);
        Hazards(pal);
        if (pitLane) BuildPitLane(pal);
        BuildWaypoints();
        BuildCheckpoints();
        Decorate();
        BuildSections();     // tunnels, gorges, forests, city blocks, named arches, apex pads
        if (Guatape) BuildGuatape();     // Blender kit: El Peñol, town, lake (ProceduralTrack.Guatape.cs)
        if (Biome)
        {
            BuildBounceRoute(verge);
            BuildFord(road);
            BuildUnderwater();
            BuildBiomeWorld();           // the user's Blender kit: landmark, mountains, villages, wildlife, sky
            BuildFauna();                // animated birds, dolphins, flamingos (ProceduralTrack.Liquids.cs)
        }
    }

    // ── Spline sampling (closed Catmull-Rom, resampled by arc length) ──
    void Sample()
    {
        var dense = new List<Vector3>();
        int n = controlPoints.Length;
        for (int i = 0; i < n; i++)
        {
            Vector3 p0 = controlPoints[(i - 1 + n) % n], p1 = controlPoints[i], p2 = controlPoints[(i + 1) % n], p3 = controlPoints[(i + 2) % n];
            for (int s = 0; s < 60; s++) dense.Add(origin + CatmullRom(p0, p1, p2, p3, s / 60f));
        }

        var cum = new float[dense.Count + 1];
        for (int i = 0; i < dense.Count; i++) cum[i + 1] = cum[i] + Vector3.Distance(dense[i], dense[(i + 1) % dense.Count]);
        length = cum[dense.Count];

        int samples = Mathf.Max(16, Mathf.RoundToInt(length / sampleStep));
        int j = 0;
        for (int s = 0; s < samples; s++)
        {
            float d = s * length / samples;
            while (j < dense.Count - 1 && cum[j + 1] < d) j++;
            float segLen = cum[j + 1] - cum[j];
            float a = segLen > 0.0001f ? (d - cum[j]) / segLen : 0f;
            pos.Add(Vector3.Lerp(dense[j], dense[(j + 1) % dense.Count], a));
            dist.Add(d);
        }
        ApplyAdventure();    // off-road trail + gap jump (ProceduralTrack.Adventure.cs)
        ApplyUnderwater();   // Colombian water maps: the road dives under the lake (ProceduralTrack.Colombia2.cs)
        ApplyCrests();       // rollercoaster hills (ProceduralTrack.Sections.cs)

        int m = pos.Count;
        for (int i = 0; i < m; i++)
        {
            Vector3 f = pos[(i + 1) % m] - pos[(i - 1 + m) % m];
            fwd.Add(f.normalized);
        }

        // Bank into corners (smoothed)
        var bank = new float[m];
        for (int i = 0; i < m; i++)
        {
            Vector3 a = Flat(fwd[(i - 5 + m) % m]), b = Flat(fwd[(i + 5) % m]);
            float turn = Vector3.SignedAngle(a, b, Vector3.up) / (10f * sampleStep);   // deg per metre, + = right
            bank[i] = -Mathf.Clamp(turn * 18f, -maxBank, maxBank);
        }
        for (int i = 0; i < m; i++)
        {
            float acc = 0f;
            for (int o = -6; o <= 6; o++) acc += bank[(i + o + m) % m];
            float b = acc / 13f;
            Vector3 u = Quaternion.AngleAxis(b, fwd[i]) * Vector3.up;
            u = Vector3.ProjectOnPlane(u, fwd[i]).normalized;
            up.Add(u);
            rgt.Add(Vector3.Cross(u, fwd[i]).normalized);
        }
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.normalized; }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    Vector3 At(int i, float offset, float height)
    {
        i = (i % pos.Count + pos.Count) % pos.Count;
        if (float.IsNegativeInfinity(height))
        {
            Vector3 top = pos[i] + rgt[i] * offset;
            top.y = GroundY;
            return top;
        }
        return pos[i] + rgt[i] * offset + up[i] * height;
    }

    // ── Mesh building ──────────────────────────────────────────
    Mesh Strip(float offA, float hA, float offB, float hB, float vScale, System.Func<int, bool> skip = null)
    {
        int m = pos.Count;
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        for (int i = 0; i <= m; i++)
        {
            float v = (i < m ? dist[i] : length) / vScale;
            verts.Add(At(i, offA, hA) - transform.position);
            verts.Add(At(i, offB, hB) - transform.position);
            uvs.Add(new Vector2(0f, v)); uvs.Add(new Vector2(1f, v));
            if (i == m) break;
            if (skip != null && skip(i)) continue;
            int a = i * 2, b = a + 1, a1 = a + 2, b1 = a + 3;
            tris.AddRange(new[] { a, a1, b1, a, b1, b });
        }
        var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        SafeNormals(mesh); mesh.RecalculateBounds();
        return mesh;
    }

    /// RecalculateNormals, then replace degenerate (zero) normals with up.
    /// A zero normal becomes NaN in the shader and bloom smears it over the whole screen.
    static void SafeNormals(Mesh mesh)
    {
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();   // builds shade tangent-less meshes black (the ground did)
        var n = mesh.normals;
        bool changed = false;
        for (int i = 0; i < n.Length; i++)
            if (n[i].sqrMagnitude < 0.25f || float.IsNaN(n[i].x)) { n[i] = Vector3.up; changed = true; }
        if (changed) mesh.normals = n;
    }

    bool InGap(int i, int side)
    {
        if (!HasShortcut) return false;
        int m = pos.Count;
        int dA = Mathf.Abs(((i - scA) % m + m + m / 2) % m - m / 2);
        int dB = Mathf.Abs(((i - scB) % m + m + m / 2) % m - m / 2);
        return (dA <= GapHalf && side == sideA) || (dB <= GapHalf && side == sideB);
    }

    /// Finds the best corner-cut: far apart along the lap, close in space, a clear
    /// straight line between them, and no checkpoint skipped (laps keep counting).
    void FindShortcut()
    {
        int m = pos.Count;
        int[] checkpoints = { 0 };   // only the finish line matters: other checkpoints move out of the shortcut's way
        float bestSave = 45f;
        float wallOut = W2 + wallThickness;
        int cCp = 0, cSpan = 0, cHeight = 0, cFacing = 0, cSave = 0, cLine = 0;
        for (int i = 0; i < m; i += 2)
        {
            for (int j = i + Mathf.RoundToInt(110f / sampleStep); j < i + m * 0.45f; j += 2)
            {
                int jj = j % m;
                bool skipsCp = false;
                foreach (int cp in checkpoints) { int rel = ((cp - i) % m + m) % m; if (rel > 0 && rel < j - i) { skipsCp = true; break; } }
                if (skipsCp) { cCp++; continue; }

                Vector3 a = pos[i], b = pos[jj];
                Vector3 flat = b - a; flat.y = 0f;
                float span = flat.magnitude;
                if (span < wallOut * 2f + 6f || span > wallOut * 2f + 90f) { cSpan++; continue; }
                if (Mathf.Abs(b.y - a.y) > 3f) { cHeight++; continue; }        // nearly flat: no dirt bridges up to another level
                int sa = Vector3.Dot(flat, rgt[i]) > 0f ? 1 : -1;
                int sb = Vector3.Dot(-flat, rgt[jj]) > 0f ? 1 : -1;
                // Diagonal cut: peel off forwards and merge forwards (25°–65° to both roads), never a 90° turn
                float exitDot = Vector3.Dot(flat.normalized, Flat(fwd[i])), mergeDot = Vector3.Dot(flat.normalized, Flat(fwd[jj]));
                if (exitDot < 0.42f || exitDot > 0.9f || mergeDot < 0.42f || mergeDot > 0.9f) { cFacing++; continue; }
                float save = (j - i) * sampleStep - span;
                if (save <= bestSave || save > length * 0.15f) { cSave++; continue; }   // useful but not race-breaking
                if (!ClearLine(a + rgt[i] * sa * wallOut, b + rgt[jj] * sb * wallOut, i, jj)) { cLine++; continue; }
                bestSave = save; scA = i; scB = jj; sideA = sa; sideB = sb;
            }
        }
        HasShortcut = scA >= 0;
        ShortcutReport = HasShortcut ? $"saves {bestSave:F0} m" : $"none (rejected: cp={cCp} span={cSpan} height={cHeight} facing={cFacing} save={cSave} line={cLine})";
    }

    bool ClearLine(Vector3 from, Vector3 to, int ia, int ib)
    {
        int m = pos.Count;
        int guard = Mathf.RoundToInt(30f / sampleStep);
        for (float t = 0f; t <= 1f; t += 0.05f)
        {
            Vector3 p = Vector3.Lerp(from, to, t);
            for (int k = 0; k < m; k += 2)
            {
                int da = Mathf.Abs(((k - ia) % m + m + m / 2) % m - m / 2);
                int db = Mathf.Abs(((k - ib) % m + m + m / 2) % m - m / 2);
                if (da < guard || db < guard) continue;
                Vector3 d = pos[k] - p; d.y = 0f;
                if (d.magnitude < W2 + 3f) return false;
            }
        }
        return true;
    }

    /// Dirt path between the two wall gaps (slow unless boosting), marked with cones and an item box.
    void BuildShortcut(Material earth)
    {
        float edge = roadHalfWidth + kerbWidth;
        Vector3 a = At(scA, sideA * edge, 0.04f), b = At(scB, sideB * edge, 0.04f);
        ShortcutStart = a; ShortcutEnd = b;
        Vector3 dir = b - a; Vector3 flatDir = new Vector3(dir.x, 0f, dir.z).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, flatDir);
        const float half = 5.5f; const int seg = 24;
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        for (int s2 = 0; s2 <= seg; s2++)
        {
            float t = s2 / (float)seg;
            Vector3 c = Vector3.Lerp(a, b, t) - transform.position;
            verts.Add(c - side * half); verts.Add(c + side * half);
            uvs.Add(new Vector2(0f, t * dir.magnitude / 6f)); uvs.Add(new Vector2(1f, t * dir.magnitude / 6f));
            if (s2 == seg) break;
            int i0 = s2 * 2;
            tris.AddRange(new[] { i0, i0 + 2, i0 + 3, i0, i0 + 3, i0 + 1 });
        }
        var mesh = new Mesh();
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        SafeNormals(mesh);
        // Make sure it faces up
        if (Vector3.Dot(mesh.normals[0], Vector3.up) < 0f) { tris.Reverse(); mesh.SetTriangles(tris, 0); SafeNormals(mesh); }
        var dirt = Lit(NoiseTexture(new Color(0.55f, 0.42f, 0.28f), 0.15f), 0f);
        Part("DIRT_Shortcut", mesh, dirt, 0);

        // Skirts down to the ground on both sides
        for (int sideSign = -1; sideSign <= 1; sideSign += 2)
        {
            var sv = new List<Vector3>(); var st = new List<int>();
            for (int s2 = 0; s2 <= seg; s2++)
            {
                float t = s2 / (float)seg;
                Vector3 top = Vector3.Lerp(a, b, t) + side * half * sideSign - transform.position;
                Vector3 bottom = new Vector3(top.x, GroundY - transform.position.y, top.z);
                sv.Add(top); sv.Add(bottom);
                if (s2 == seg) break;
                int i0 = s2 * 2;
                if (sideSign > 0) st.AddRange(new[] { i0, i0 + 1, i0 + 3, i0, i0 + 3, i0 + 2 });
                else st.AddRange(new[] { i0, i0 + 2, i0 + 3, i0, i0 + 3, i0 + 1 });
            }
            var skirt = new Mesh(); skirt.SetVertices(sv); skirt.SetTriangles(st, 0); SafeNormals(skirt);
            var go = new GameObject("ShortcutSkirt");
            go.transform.SetParent(geo, false);
            go.AddComponent<MeshFilter>().sharedMesh = skirt;
            var twoSided = new Material(earth);
            if (twoSided.HasProperty("_Cull")) twoSided.SetFloat("_Cull", 0f);
            go.AddComponent<MeshRenderer>().sharedMaterial = twoSided;
        }

        // Markers: cones at both entrances, an item box in the middle
        if (cone != null)
            foreach (var (idx, sd) in new[] { (scA, sideA), (scB, sideB) })
                for (int k = -1; k <= 1; k += 2)
                {
                    var c = Instantiate(cone, geo);
                    c.transform.position = At(idx + k * (GapHalf + 1), sd * (W2 - 0.5f), 0f);
                }
        Shortcut = (Vector3.Lerp(a, b, 0.5f) + Vector3.up * 1.1f, flatDir);
    }

    /// Middle of the shortcut (item box spot) — used by the item spawner.
    public (Vector3 point, Vector3 dir) Shortcut { get; private set; }

    GameObject Part(string name, Mesh mesh, Material mat, int layer)
    {
        var go = new GameObject(name);
        go.layer = layer;
        go.transform.SetParent(geo, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }

    void Ground(Material mat)
    {
        Vector3 c = Vector3.zero;
        foreach (var p in pos) c += p;
        c /= pos.Count;
        // Tessellated grid (large single triangles hurt physics query stability)
        float size = groundSize; int cells = Mathf.Clamp(Mathf.RoundToInt(size / 50f), 8, 40);
        float cell = size * 2f / cells, uvScale = 1f / 12f;
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        for (int z = 0; z <= cells; z++)
        for (int x = 0; x <= cells; x++)
        {
            var v = new Vector3(-size + x * cell, 0f, -size + z * cell);
            verts.Add(v); uvs.Add(new Vector2(v.x, v.z) * uvScale);
            if (x < cells && z < cells)
            {
                int i = z * (cells + 1) + x;
                tris.AddRange(new[] { i, i + cells + 1, i + cells + 2, i, i + cells + 2, i + 1 });
            }
        }
        var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        // Explicit up normals + tangents: the plane rendered black in builds without them
        var up = new Vector3[verts.Count]; for (int i = 0; i < up.Length; i++) up[i] = Vector3.up;
        mesh.normals = up;
        mesh.RecalculateTangents();
        var go = Part("GRASS_ground", mesh, mat, 0);
        go.transform.position = new Vector3(c.x, GroundY, c.z);
        FlatRenderer(go, mesh);
    }

    // A huge flat plane: give its bounds some height and keep it out of shadows
    // (light probes stay on: with LightProbeUsage.Off the ambient light is lost too).
    static void FlatRenderer(GameObject go, Mesh mesh)
    {
        var b = mesh.bounds; b.Expand(new Vector3(0f, 2f, 0f)); mesh.bounds = b;
        var r = go.GetComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    void StartLineStrip()
    {
        var mat = Lit(CheckerTexture(), 0.2f);
        var verts = new List<Vector3>(); var uvs = new List<Vector2>();
        for (int s = 0; s <= 1; s++)
        {
            int i = s;   // sample 0..1 ≈ 2 m long
            verts.Add(At(i, -roadHalfWidth, 0.03f) - transform.position);
            verts.Add(At(i, roadHalfWidth, 0.03f) - transform.position);
            uvs.Add(new Vector2(0, s)); uvs.Add(new Vector2(8, s));
        }
        var mesh = new Mesh();
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs);
        mesh.SetTriangles(new[] { 0, 2, 3, 0, 3, 1 }, 0);
        SafeNormals(mesh);
        var go = new GameObject("StartLine");
        go.transform.SetParent(geo, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;

        if (startLine != null)
        {
            var sl = Instantiate(startLine, geo);
            sl.transform.SetPositionAndRotation(pos[0], Quaternion.LookRotation(Flat(fwd[0])));
        }
    }

    void Ramp(Material mat, float fraction, bool wide)
    {
        int i0 = Mathf.RoundToInt(fraction * pos.Count) % pos.Count;
        // Karts fly ~30 m: move the ramp back until the landing zone is straight,
        // otherwise they sail over the wall on the next corner
        int mm = pos.Count;
        for (int k = 0; k < 20; k++)
        {
            float turn = Vector3.Angle(Flat(fwd[i0]), Flat(fwd[(i0 + 22) % mm]));
            if (turn < 9f) break;
            i0 = (i0 - 2 + mm) % mm;
        }
        // Side kicker (one lane, optional) or a full-width big jump everybody takes
        int steps = wide ? 5 : 4;          // samples × 2 m long
        float lateral = wide ? 0f : roadHalfWidth * 0.5f * (Mathf.RoundToInt(fraction * 100f) % 2 == 0 ? 1f : -1f);
        float half = wide ? roadHalfWidth + kerbWidth : Mathf.Max(3.2f, roadHalfWidth * 0.34f), height = wide ? rampHeight * 0.85f : rampHeight;
        var verts = new List<Vector3>(); var tris = new List<int>(); var uvs = new List<Vector2>();
        for (int s = 0; s <= steps; s++)
        {
            float hgt = height * s / steps;
            int i = i0 + s;
            verts.Add(At(i, lateral - half, hgt) - transform.position);
            verts.Add(At(i, lateral + half, hgt) - transform.position);
            verts.Add(At(i, lateral - half, 0f) - transform.position);
            verts.Add(At(i, lateral + half, 0f) - transform.position);
            uvs.Add(new Vector2(0, s)); uvs.Add(new Vector2(1, s)); uvs.Add(new Vector2(0, s)); uvs.Add(new Vector2(1, s));
            if (s == steps) break;
            int b = s * 4, n = b + 4;
            tris.AddRange(new[] { b, n, n + 1, b, n + 1, b + 1 });             // top slope
            tris.AddRange(new[] { b + 2, n + 2, n, b + 2, n, b });             // left side
            tris.AddRange(new[] { b + 1, n + 1, n + 3, b + 1, n + 3, b + 3 }); // right side
        }
        int e = steps * 4;
        tris.AddRange(new[] { e + 2, e + 1, e, e + 2, e + 3, e + 1 });         // back face
        var mesh = new Mesh();
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        SafeNormals(mesh);
        Part("JumpRamp", mesh, mat, 0);

        BoostPad.Create(geo, At(i0 - 4, lateral, 0f), fwd[(i0 - 4 + pos.Count) % pos.Count], up[(i0 - 4 + pos.Count) % pos.Count], 5f, 4f);
        if (wide) return;
        if (cone != null)
            for (int c = -1; c <= 1; c += 2)
            {
                var go = Instantiate(cone, geo);
                go.transform.position = At(i0 - 7, lateral + c * (half + 0.8f), 0f);
            }
    }

    // ── Hazards ────────────────────────────────────────────────
    /// Fractions of the lap that are free for an obstacle: away from the start
    /// straight (grid, pit lane, DRS), ramps, pads, item rows, the shortcut and
    /// the apex of tight corners.
    List<float> HazardSpots(int count, float back = 10f, float ahead = 30f)
    {
        int m = pos.Count;
        // Everything in metres (laps are 1.4–4 km): an obstacle covers [spot - back, spot + ahead] and NONE of
        // that may touch a ramp, jump, pad, item row, ford, shortcut, trail or underwater dive (a pillar rock
        // used to stand on the canyon ramp: only the spot itself was checked, the slalom reaches 36 m further)
        float L = Mathf.Max(1f, length);
        var blocked = new List<Vector2> { new Vector2(-0.08f, 260f / L), new Vector2(1f - 120f / L, 1.08f) };
        void Block(float f, float metres) { blocked.Add(new Vector2(f - metres / L, f + metres / L)); }
        if (rampFraction >= 0f) Block(rampFraction, 90f);
        if (extraRampFractions != null) foreach (float f in extraRampFractions) Block(f, 40f);
        if (boostPadFractions != null) foreach (float f in boostPadFractions) Block(f, 14f);
        foreach (float f in ItemBoxSpawner.RowFractions(length)) Block(f, 14f);    // item box rows
        if (uwA >= 0) blocked.Add(new Vector2((uwA - 20) / (float)m, (uwB + 20) / (float)m));   // underwater dive
        if (fordA >= 0) blocked.Add(new Vector2((fordA - 12) / (float)m, (fordB + 12) / (float)m));   // the river ford
        if (HasShortcut) blocked.Add(new Vector2((scA - 10) / (float)m, (scB + 10) / (float)m));
        foreach (var tr in trails) blocked.Add(new Vector2((tr.i0 - 10) / (float)m, (tr.i1 + 10) / (float)m));
        foreach (var jp in jumps) blocked.Add(new Vector2((jp.climb - 15) / (float)m, (jp.land + 15) / (float)m));
        if (HasBounceRoute) blocked.Add(new Vector2((bnA - 15) / (float)m, (bnB + 15) / (float)m));

        bool Free(float f)
        {
            for (float o = -back; o <= ahead + 0.1f; o += 4f)
            {
                float g = f + o / L;
                foreach (var b in blocked) if ((g > b.x && g < b.y) || (g - 1f > b.x && g - 1f < b.y) || (g + 1f > b.x && g + 1f < b.y)) return false;
            }
            int i = Mathf.RoundToInt(f * m) % m;
            float turn = Vector3.Angle(Flat(fwd[(i - 6 + m) % m]), Flat(fwd[(i + 6) % m])) / (12f * sampleStep);
            return turn < 1.3f;    // deg per metre: skip hairpin apexes (radius < ~45 m)
        }

        var free = new List<float>();
        for (float f = 0f; f < 1f; f += 0.005f) if (Free(f)) free.Add(f);
        var picked = new List<float>();
        for (int k = 0; k < count && free.Count > 0; k++)
        {
            // farthest-point sampling: spread the obstacles over the lap
            float best = -1f, bestF = free[0];
            foreach (float f in free)
            {
                float d = 1f;
                foreach (float p in picked) { float x = Mathf.Abs(f - p); d = Mathf.Min(d, Mathf.Min(x, 1f - x)); }
                if (picked.Count == 0) d = -Mathf.Abs(f - 0.45f);      // first one mid-lap
                if (d > best) { best = d; bestF = f; }
            }
            if (picked.Count > 0 && best * L < 170f) break;
            picked.Add(bestF);
        }
        picked.Sort();
        return picked;
    }

    void Hazards(Palette pal)
    {
        if (hazardCount <= 0) return;
        var root = new GameObject("Hazards").transform;
        root.SetParent(geo, false);
        var stripes = Lit(StripeTexture(new Color(1f, 0.82f, 0.1f), new Color(0.08f, 0.08f, 0.1f)), 0.3f);
        var body = Lit(NoiseTexture(pal.theme == TrackTheme.Snow ? new Color(0.65f, 0.85f, 1f) : pal.theme == TrackTheme.NeonCity ? new Color(0.15f, 0.9f, 1f) : pal.earth, 0.12f),
                       pal.theme == TrackTheme.Snow ? 0.7f : 0.15f);
        if (pal.glow > 0f) { Glow(stripes, pal.glow); Glow(body, pal.glow); }

        HazardKind[] order = { HazardKind.Gate, HazardKind.Pillars, HazardKind.Sweeper, HazardKind.Pillars, HazardKind.Gate };
        // Colombian circuits: the map's own two dangers lead (crossings, crushers, rollers, bombs, geysers),
        // one per ~420 m of lap (Mario Kart: plenty to dodge)
        if (Biome) order = Sig.order;
        var spots = HazardSpots(Biome ? Mathf.Clamp(Mathf.RoundToInt(length / 420f), 6, 10) : hazardCount, 12f, Biome ? 48f : 42f);
        int m = pos.Count;
        var assigned = Biome ? AssignKinds(spots, order) : null;
        for (int k = 0; k < spots.Count; k++)
        {
            int i = Mathf.RoundToInt(spots[k] * m) % m;
            var kind = Biome ? assigned[k] : order[(k + (int)theme) % order.Length];
            var h = new GameObject($"Hazard_{kind}_{k}").AddComponent<TrackHazard>();
            h.transform.SetParent(root, false);
            h.kind = kind;
            h.phase = k * 1.37f;
            h.along = dist[i];
            h.roadHalfWidth = roadHalfWidth;
            Quaternion rot = Quaternion.LookRotation(fwd[i], up[i]);

            switch (kind)
            {
                case HazardKind.Pillars:
                    // staggered slalom: left, right, centre
                    float[] lat = { -roadHalfWidth * 0.5f, roadHalfWidth * 0.5f, 0f };
                    for (int c = 0; c < 3; c++)
                    {
                        int j = i + c * 9;      // 18 m apart: a readable slalom
                        h.columns.Add(new Vector2(dist[(j % m + m) % m], lat[c]));
                        int jj = (j % m + m) % m;
                        var col = Solid(PrimitiveType.Cylinder, h.transform, At(j, lat[c], 1.3f), Quaternion.LookRotation(fwd[jj], up[jj]),
                                        new Vector3(1.8f, 1.3f, 1.8f), c == 1 ? stripes : body);
                        // CC0 prop look per theme (the cylinder keeps the collider)
                        var look = PillarProp(c);
                        GameObject prop = look.path != null
                            ? PropLib.Spawn(look.path, h.transform, At(j, lat[c], 0f), Quaternion.Euler(0f, (k * 47 + c * 113) % 360, 0f), 2.1f, false, look.tint)
                            : null;
                        if (prop != null) PropLib.HideRenderer(col);
                        else Solid(PrimitiveType.Sphere, h.transform, col.transform.position + up[jj] * 1.35f, col.transform.rotation, new Vector3(1.1f, 0.5f, 1.1f), stripes, false);
                    }
                    break;

                case HazardKind.Gate:
                {
                    // Moving root (collider + rigidbody) with the look as children
                    var gate = new GameObject("Gate");
                    gate.layer = 7;
                    gate.transform.SetParent(h.transform, false);
                    gate.transform.SetPositionAndRotation(At(i, 0f, 0.85f), rot);
                    Vector3 gsize = new Vector3(roadHalfWidth * 0.75f, 1.7f, 1.2f);
                    gate.AddComponent<BoxCollider>().size = gsize;
                    // Colombian circuits: the kit's runaway minecart (P45) / yipao (P47) slides across instead
                    var look = Biome && KitPrefab(45) != null
                        ? PropLib.SpawnBox(KitPath(k % 2 == 0 ? 45 : 47), gate.transform, At(i, 0f, 0f), rot * Quaternion.Euler(0f, 90f, 0f), new Vector3(gsize.z * 1.6f, 2.2f, gsize.x))
                        : PropLib.SpawnBox(k % 2 == 0 ? "Racing/barrierRed" : "Racing/barrierWhite", gate.transform, At(i, 0f, 0f), rot, gsize);
                    if (look == null) Solid(PrimitiveType.Cube, gate.transform, gate.transform.position, rot, gsize, stripes, false);
                    else
                    {
                        // hazard stripe band on top so it reads from far away
                        Solid(PrimitiveType.Cube, gate.transform, gate.transform.position + up[i] * 0.95f, rot, new Vector3(gsize.x, 0.18f, 1.25f), stripes, false);
                        foreach (int sgn in new[] { -1, 1 })
                            PropLib.Spawn("Racing/pylon", gate.transform, At(i, sgn * (gsize.x * 0.5f + 0.4f), 0f), rot, 0.9f);
                    }
                    h.amplitude = roadHalfWidth * 0.62f;
                    h.period = 3.4f + (k % 2) * 0.8f;
                    h.gateHalfWidth = roadHalfWidth * 0.375f;
                    h.SetMover(gate.transform, rgt[i]);
                    // posts at the road edges show where the gate travels
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                        Solid(PrimitiveType.Cube, h.transform, At(i, sgn * (W2 - 0.4f), 1.5f), rot, new Vector3(0.6f, 3f, 0.6f), body, false);
                    break;
                }

                case HazardKind.Sweeper:
                {
                    // Post on one road edge, arm sweeping that half of the road: the other half is always open
                    int side = k % 2 == 0 ? 1 : -1;
                    float postLat = side * (roadHalfWidth - 0.4f);
                    h.sweeperSide = side;
                    Solid(PrimitiveType.Cylinder, h.transform, At(i, postLat, 1.4f), rot, new Vector3(1.2f, 1.4f, 1.2f), body);
                    var hub = new GameObject("Arm");
                    hub.transform.SetParent(h.transform, false);
                    hub.transform.SetPositionAndRotation(At(i, postLat, 0.75f), rot);
                    float armLen = roadHalfWidth + 0.6f;
                    Solid(PrimitiveType.Cube, hub.transform, hub.transform.position - rgt[i] * side * armLen * 0.5f, rot,
                          new Vector3(armLen, 0.55f, 0.7f), stripes);
                    h.spinSpeed = side * 70f;
                    h.SetMover(hub.transform, Vector3.zero);
                    break;
                }

                default:
                    BuildColombiaHazard(h, kind, i, k);      // ProceduralTrack.Colombia2.cs
                    break;
            }
        }
    }

    // ── Themed scenery (Kenney Nature Kit, CC0) ────────────────
    void ScatterNature(Transform deco, System.Random rng, float clear, System.Func<Vector3, float, bool> farFromTrack)
    {
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        (string path, float min, float max, bool byHeight, Color? tint)[] set;
        Color canyon = new Color(0.95f, 0.6f, 0.4f), snow = new Color(0.85f, 0.92f, 1f);
        switch (theme)
        {
            case TrackTheme.Canyon: set = new (string, float, float, bool, Color?)[] {
                ("Nature/rock_tallA", 9f, 22f, true, canyon), ("Nature/rock_tallG", 8f, 18f, true, canyon), ("Nature/rock_tallC", 6f, 14f, true, canyon),
                ("Nature/cactus_tall", 3.5f, 6f, true, null), ("Nature/cactus_short", 2f, 3.5f, true, null), ("Nature/rock_largeC", 6f, 12f, false, canyon) }; break;
            case TrackTheme.Beach: set = new (string, float, float, bool, Color?)[] {
                ("Nature/tree_palmTall", 8f, 12f, true, null), ("Nature/tree_palmBend", 7f, 10f, true, null), ("Nature/tree_palmDetailedTall", 8f, 12f, true, null),
                ("Nature/rock_largeE", 3f, 7f, false, null), ("Racing/tent", 6f, 8f, false, null) }; break;
            case TrackTheme.Jungle: set = new (string, float, float, bool, Color?)[] {
                ("Nature/tree_detailed_dark", 9f, 15f, true, null), ("Nature/tree_oak_dark", 8f, 13f, true, null), ("Nature/statue_obelisk", 5f, 9f, true, null),
                ("Nature/statue_head", 3f, 6f, true, null), ("Nature/statue_columnDamaged", 4f, 7f, true, null), ("Nature/plant_bushLarge", 2f, 4f, false, null),
                ("Nature/stump_oldTall", 1.5f, 3f, true, null), ("Nature/log_large", 3f, 5f, false, null),
                ("Vehicles/Colombia/Props/Prop_Map_08_Palma_Cera_Cafetera", 10f, 16f, true, null) }; break;
            case TrackTheme.Snow: set = new (string, float, float, bool, Color?)[] {
                ("Nature/tree_pineTallA_detailed", 9f, 16f, true, null), ("Nature/tree_pineTallC_detailed", 9f, 15f, true, null), ("Nature/tree_pineRoundC", 6f, 10f, true, null),
                ("Nature/stone_largeB", 4f, 9f, false, snow), ("Nature/stone_tallB", 4f, 9f, true, snow) }; break;
            default: set = new (string, float, float, bool, Color?)[] {
                ("Racing/billboardLow", 9f, 12f, false, null), ("Racing/bannerTowerRed", 3f, 4f, false, null), ("Racing/bannerTowerGreen", 3f, 4f, false, null),
                ("Racing/lightPostModern", 7f, 9f, true, null) }; break;
        }
        if (!PropLib.Has(set[0].path)) return;

        int m = pos.Count, count = 0, target = Mathf.RoundToInt(70f * Mathf.Max(1f, length / 1000f));
        for (int tries = 0; tries < target * 9; tries++)
        {
            int i = rng.Next(m);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            Vector3 p = pos[i] + rgt[i] * side * R(clear + 4f, clear + 70f) + fwd[i] * R(-6f, 6f);
            p.y = GroundY;
            if (!farFromTrack(p, clear + 2f)) continue;
            var e = set[rng.Next(set.Length)];
            var go = PropLib.Spawn(e.path, deco, p, Quaternion.Euler(0f, R(0f, 360f), 0f), R(e.min, e.max), e.byHeight, e.tint);
            if (go != null) count++;
        }
    }

    // ── Circuit dressing (Kenney Racing Kit, CC0) ───────────────
    void DressCircuit()
    {
        if (!PropLib.Has("Racing/overheadLights")) return;
        var root = new GameObject("CircuitDressing").transform;
        root.SetParent(geo, false);
        int m = pos.Count;
        float span = (W2 + wallThickness) * 2f + 1.5f;

        // Start gantry with the race lights + chequered flags
        PropLib.SpawnBox("Racing/overheadLights", root, At(0, 0f, 0f), Quaternion.LookRotation(Flat(fwd[0])), new Vector3(span, 8f, 2f));
        foreach (int sgn in new[] { -1, 1 })
            PropLib.Spawn("Racing/flagCheckers", root, OnGround(m - 3, sgn * (W2 + wallThickness + 1.2f)), Quaternion.LookRotation(Flat(fwd[m - 3])), 7.5f, true);

        if (Biome) return;      // the Blender kit dresses the arena (BuildBiomeWorld)
        // Grandstands opposite the pits, facing the start straight
        for (int g = 0; g < 3; g++)
        {
            int ig = (6 + g * 7) % m;
            Vector3 gp = OnGround(ig, -(W2 + wallThickness + 7.5f));
            PropLib.Spawn(g == 1 ? "Racing/grandStandCovered" : "Racing/grandStandAwning", root, gp, Quaternion.LookRotation(Flat(rgt[ig])), 13f);
        }
        // Colombian fan corner after the grandstands (Blender map kit): corner shop, crates, tables,
        // empanada cart and a tejo court, facing the start straight
        const string kit = "Vehicles/Colombia/Props/";
        if (PropLib.Has(kit + "Prop_Map_01_Tienda_Esquina_CocaCola"))
        {
            float side = -(W2 + wallThickness);
            (string name, int at, float off, float size)[] corner =
            {
                ("Prop_Map_01_Tienda_Esquina_CocaCola", 30, 8f, 6.5f), ("Prop_Map_02_Canastas_Gaseosa_Stack", 27, 4f, 2.2f),
                ("Prop_Map_03_Mesa_Sillas_Tienda", 33, 4.5f, 3f), ("Prop_Map_04_Carrito_Empanadas_Callejero", 36, 4f, 3f),
                ("Prop_Map_07_Cancha_Tejo_Explosiva", 40, 5f, 2.6f), ("Prop_Map_08_Palma_Cera_Cafetera", 44, 6f, 11f),
            };
            foreach (var c in corner)
            {
                if (c.at >= m / 4) continue;
                PropLib.Spawn(kit + c.name, root, OnGround(c.at, side - c.off), Quaternion.LookRotation(Flat(rgt[c.at])), c.size, c.name.Contains("Palma"));
            }
        }
        // Light posts and banner towers along the straight (left side, pits are on the right)
        for (int i = 4; i < 70 && i < m / 4; i += 12)
            PropLib.Spawn("Racing/lightPostLarge", root, OnGround(i, -(W2 + wallThickness + 1f)), Quaternion.LookRotation(Flat(rgt[i])), 7f, true);
        PropLib.Spawn("Racing/bannerTowerRed", root, OnGround(m - 12, -(W2 + wallThickness + 3f)), Quaternion.LookRotation(Flat(rgt[m - 12])), 3.2f);
        PropLib.Spawn("Racing/camera_exclusive", root, OnGround(m - 6, (W2 + wallThickness + 1.5f)), Quaternion.LookRotation(Flat(-fwd[m - 6])), 3.2f, true);

        // Billboards on the outside of a few corners
        var rng = new System.Random(seed * 7 + 3);
        int placed = 0;
        for (int i = m / 6; i < m - 20 && placed < 4; i += 9)
        {
            Vector3 a = Flat(fwd[(i - 6 + m) % m]), b = Flat(fwd[(i + 6) % m]);
            float turn = Vector3.SignedAngle(a, b, Vector3.up);
            if (Mathf.Abs(turn) < 25f) continue;
            float outside = -Mathf.Sign(turn);
            Vector3 p = At(i, outside * (W2 + wallThickness + 6f), 0f); p.y = GroundY;
            bool clearOfTrack = true;
            for (int j = 0; j < m; j += 3) { Vector3 d = pos[j] - p; d.y = 0f; if (d.sqrMagnitude < (W2 + 4f) * (W2 + 4f)) { clearOfTrack = false; break; } }
            if (!clearOfTrack) continue;
            PropLib.Spawn(rng.NextDouble() < 0.5 ? "Racing/billboard" : "Racing/billboardLow", root, p, Quaternion.LookRotation(Flat(rgt[i] * -outside)), 10f);
            placed++;
            i += 30;
        }
    }

    Vector3 OnGround(int i, float lateral)
    {
        Vector3 p = At(i, lateral, 0f);
        p.y = GroundY;
        return p;
    }

    // ── Pit lane ───────────────────────────────────────────────
    void BuildPitLane(Palette pal)
    {
        var lane = new PitLane { laneOffset = roadHalfWidth + kerbWidth + vergeWidth * 0.5f };
        float step = length / pos.Count;
        int i0 = Mathf.RoundToInt((lane.entry - 6f) / step), i1 = Mathf.RoundToInt((lane.exit + 4f) / step);
        if (i1 >= pos.Count / 3) return;          // start straight too short
        Pit = lane;

        var root = new GameObject("PitLane").transform;
        root.SetParent(geo, false);
        float inner = roadHalfWidth + kerbWidth + 0.15f, outer = W2 - 0.15f;

        // Lane surface (visual only: the verge underneath stays the collider)
        var surface = Lit(AsphaltTexture(pal.theme == TrackTheme.NeonCity ? new Color(0.12f, 0.1f, 0.18f) : new Color(0.3f, 0.3f, 0.33f),
                                         Color.white, new Color(0.3f, 0.3f, 0.33f)), 0.3f);
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        for (int i = i0; i <= i1; i++)
        {
            float vIn = Mathf.Lerp(0.03f, -0.06f, (inner - roadHalfWidth - kerbWidth) / vergeWidth) + 0.05f;
            float vOut = Mathf.Lerp(0.03f, -0.06f, (outer - roadHalfWidth - kerbWidth) / vergeWidth) + 0.05f;
            verts.Add(At(i, inner, vIn) - transform.position);
            verts.Add(At(i, outer, vOut) - transform.position);
            float v = (i - i0) * step / 8f;
            uvs.Add(new Vector2(0f, v)); uvs.Add(new Vector2(1f, v));
            if (i == i1) break;
            int a = (i - i0) * 2;
            tris.AddRange(new[] { a, a + 2, a + 3, a, a + 3, a + 1 });
        }
        var mesh = new Mesh();
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        SafeNormals(mesh);
        var go = new GameObject("PitLane_Surface");
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = surface;

        // Glowing box, garage canopy and PIT boards at entry / exit
        int ib = Mathf.RoundToInt(lane.box / step);
        var boxMat = Lit(StripeTexture(new Color(1f, 0.85f, 0.15f), new Color(1f, 0.6f, 0.1f)), 0.2f);
        Glow(boxMat, 1.2f);
        // (the per-team box markings are painted at race start: PitLane.DecorateBoxes)

        var garageMat = Lit(StripeTexture(pal.kerbA, pal.kerbB), 0.3f);
        if (pal.glow > 0f) Glow(garageMat, pal.glow * 0.7f);
        // Pit garages (Kenney Racing Kit) behind the pit wall, facing the lane
        bool garages = false;
        // One open garage straight behind each team box (PitLane.BoxDOf), so every box has its own cubicle
        for (int g = 0; g < PitLane.Boxes; g++)
        {
            int ig = Mathf.Clamp(Mathf.RoundToInt((PitLane.FirstBox + g * PitLane.BoxSpacing) / step), 0, pos.Count - 1);
            Vector3 gp = OnGround(ig, W2 + wallThickness + 5.6f);
            garages |= PropLib.Spawn("Racing/pitsGarage", root, gp, Quaternion.LookRotation(Flat(rgt[ig])), 9.6f) != null;   // open side faces the lane
        }
        if (garages)
        {
            int io = Mathf.Clamp(Mathf.RoundToInt((PitLane.FirstBox + PitLane.Boxes * PitLane.BoxSpacing + 3f) / step), 0, pos.Count - 1);
            PropLib.Spawn("Racing/pitsOffice", root, OnGround(io, W2 + wallThickness + 5.6f), Quaternion.LookRotation(Flat(rgt[io])), 9.6f);
        }
        if (garages)
        {
            PropLib.Spawn("Racing/radarEquipment", root, OnGround(ib + 16, W2 + wallThickness + 4f), Quaternion.LookRotation(Flat(-rgt[ib])), 4f);
            PropLib.Spawn("Racing/bannerTowerGreen", root, OnGround(i1 + 4, W2 + wallThickness + 3f), Quaternion.LookRotation(Flat(-rgt[i1])), 3.2f);
        }
        else
        {
            Solid(PrimitiveType.Cube, root, At(ib, W2 + 5.5f, 3.2f), Quaternion.LookRotation(fwd[ib], up[ib]), new Vector3(7f, 0.4f, 34f), garageMat, false);   // canopy
            Solid(PrimitiveType.Cube, root, At(ib, W2 + 8.6f, 1.6f), Quaternion.LookRotation(fwd[ib], up[ib]), new Vector3(0.6f, 3.2f, 34f), garageMat, false); // back wall
        }
        // Boost pad where the lane rejoins the track: leave the pits at full speed
        int ix = Mathf.Clamp(Mathf.RoundToInt(lane.exit / step) + 2, 0, pos.Count - 1);
        BoostPad.Create(root, At(ix, roadHalfWidth * 0.55f, 0.03f), fwd[ix], up[ix], 5f, 4f);
        // Team arch over the pit entry (Blender map kit)
        PropLib.Spawn("Vehicles/Colombia/Props/Prop_Map_05_Arco_Pits_Escuderia", root, OnGround(i0 + 3, lane.laneOffset), Quaternion.LookRotation(Flat(fwd[i0 + 3])), vergeWidth + 0.6f);
        foreach (int k in new[] { i0, i1 })
        {
            var board = Solid(PrimitiveType.Cube, root, At(k, W2 + 0.9f, 2.6f), Quaternion.LookRotation(fwd[k], up[k]), new Vector3(0.25f, 1.2f, 2.6f), boxMat, false);
            Solid(PrimitiveType.Cube, root, At(k, W2 + 0.9f, 1f), Quaternion.LookRotation(fwd[k], up[k]), new Vector3(0.25f, 2f, 0.25f), garageMat, false);
            board.name = k == i0 ? "PitEntryBoard" : "PitExitBoard";
        }
    }

    (string path, Color? tint) PillarProp(int c)
    {
        if (Biome && KitPrefab(41) != null) return (KitPath(c == 1 ? 45 : 41), null);     // kit statue / minecart
        switch (theme)
        {
            case TrackTheme.Canyon: return (new[] { "Nature/rock_tallA", "Nature/rock_tallG", "Nature/rock_tallC" }[c % 3], new Color(0.95f, 0.62f, 0.42f));
            case TrackTheme.Beach:  return ("Nature/statue_head", (Color?)null);
            case TrackTheme.Jungle: return (new[] { "Nature/statue_column", "Nature/statue_obelisk", "Nature/statue_columnDamaged" }[c % 3], (Color?)null);
            case TrackTheme.Snow:   return ("Nature/stone_tallB", new Color(0.82f, 0.92f, 1f));
            default:                return (null, null);    // Neon City keeps its glowing pillars
        }
    }

    static GameObject Solid(PrimitiveType type, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale, Material mat, bool collide = true)
    {
        var go = GameObject.CreatePrimitive(type);
        go.layer = 7;
        go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(position, rotation);
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (!collide) Object.Destroy(go.GetComponent<Collider>());
        return go;
    }

    void BuildWaypoints()
    {
        var go = new GameObject("AIWaypoints_" + trackName);
        go.SetActive(false);
        go.transform.SetParent(transform, false);
        int every = Mathf.Max(1, Mathf.RoundToInt(16f / sampleStep));
        int idx = 0;
        for (int i = 0; i < pos.Count; i += every)
        {
            var wp = new GameObject(idx == 0 ? "WP_" : $"WP_ ({idx})");
            wp.transform.SetParent(go.transform, false);
            wp.transform.position = pos[i] + up[i] * 0.2f;
            idx++;
        }
        Path = go.AddComponent<AIWaypointPath>();
        go.SetActive(true);
    }

    void BuildCheckpoints()
    {
        var go = new GameObject("CheckPoints_" + trackName);
        go.SetActive(false);
        go.transform.SetParent(transform, false);
        float[] fractions = { 0.25f, 0.5f, 0.75f, 0f };   // last one = finish line
        int m = pos.Count;
        var placed = new List<int>();
        for (int c = 0; c < fractions.Length; c++)
        {
            int i = Mathf.RoundToInt(fractions[c] * m) % m;
            // Keep checkpoints outside the shortcut so taking it never breaks lap counting
            if (HasShortcut && c < 3 && i > scA - 3 && i < scB + 3)
            {
                int before = Mathf.Max(1, scA - 4), after = Mathf.Min(m - 2, scB + 4);
                i = (i - before < after - i && (placed.Count == 0 || before > placed[placed.Count - 1])) ? before : after;
            }
            while (placed.Contains(i)) i = (i + 3) % m;   // never stack two checkpoints
            placed.Add(i);
            var cp = new GameObject($"CP_{c}");
            cp.transform.SetParent(go.transform, false);
            cp.transform.SetPositionAndRotation(pos[i] + up[i] * 3f, Quaternion.LookRotation(fwd[i], up[i]));
            var box = cp.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(W2 * 2f + 4f, 10f, 3f);
            cp.AddComponent<Checkpoint>();
        }
        Checkpoints = go.AddComponent<CheckpointManager>();
        go.SetActive(true);
    }

    void Decorate()
    {
        var rng = new System.Random(seed);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var deco = new GameObject("Decoration").transform;
        deco.SetParent(transform, false);

        bool FarFromTrack(Vector3 p, float clearance)
        {
            for (int i = 0; i < pos.Count; i += 3)
            {
                Vector3 d = pos[i] - p; d.y = 0f;
                if (d.sqrMagnitude < clearance * clearance) return false;
            }
            return true;
        }

        Vector3 Grounded(Vector3 p)
        {
            p.y = GroundY;
            return p;
        }

        float clear = W2 + wallThickness + 3f;
        if (trees != null && trees.Length > 0)
        {
            for (int i = 0; i < pos.Count; i += 6)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    if (rng.NextDouble() < 0.35) continue;
                    Vector3 p = Grounded(pos[i] + rgt[i] * side * R(clear + 2f, clear + 26f) + fwd[i] * R(-4f, 4f));
                    if (!FarFromTrack(p, clear)) continue;
                    var prefab = trees[rng.Next(trees.Length)];
                    if (prefab == null) continue;
                    var tr = Instantiate(prefab, deco);
                    tr.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, R(0f, 360f), 0f));
                    tr.transform.localScale *= R(0.8f, 1.3f);
                }
            }
        }

        if (balloons != null && balloons.Length > 0)
        {
            for (int i = 0; i < pos.Count; i += 25)
            {
                Vector3 a = Flat(fwd[(i - 6 + pos.Count) % pos.Count]), b = Flat(fwd[(i + 6) % pos.Count]);
                float turn = Vector3.SignedAngle(a, b, Vector3.up);
                if (Mathf.Abs(turn) < 12f) continue;
                float outside = -Mathf.Sign(turn);
                Vector3 p = Grounded(pos[i] + rgt[i] * outside * (clear + 6f));
                if (!FarFromTrack(p, clear)) continue;
                var bl = Instantiate(balloons[rng.Next(balloons.Length)], deco);
                bl.transform.position = p;
            }
        }

        if (!Guatape && !Biome)
        {
            DecorateTheme(deco, rng, clear, FarFromTrack);
            ScatterNature(deco, rng, clear, FarFromTrack);
        }

        if (grandstand != null)
        {
            for (int s = 0; s < 2; s++)
            {
                int i = (s * 18 + pos.Count - 10) % pos.Count;
                Vector3 p = Grounded(pos[i] - rgt[i] * (clear + 6f));
                var gs = Instantiate(grandstand, deco);
                gs.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Flat(rgt[i])));
            }
        }
    }

    // ── Mood ───────────────────────────────────────────────────
    public void ApplyMood()
    {
        // the lake surface for underwater driving (VehicleController / UnderwaterLook); NaN = no water
        VehicleController.WaterSurfaceY = Biome && BDef.liquid == "water" ? WaterLevel : float.NaN;
        if (Biome) { var wl = LookFor(BiomeId); UnderwaterLook.Tint = Color.Lerp(wl.mid, wl.deep, 0.45f); }
        if (Biome)
        {
            BiomeMood();
            var ambB = GetComponent<AmbientFX>();
            if (ambB == null) ambB = gameObject.AddComponent<AmbientFX>();
            ambB.Configure(theme);
            return;
        }
        var sun = RenderSettings.sun != null ? RenderSettings.sun : FindAnyObjectByType<Light>();
        if (sun != null && sun.type == LightType.Directional)
        {
            sun.transform.rotation = Quaternion.Euler(sunEuler);
            sun.color = sunColor;
            sun.intensity = sunIntensity;
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogStartDistance = theme == TrackTheme.Jungle ? 60f : theme == TrackTheme.NeonCity ? 90f : 160f;
        RenderSettings.fogEndDistance   = theme == TrackTheme.Jungle ? 380f : theme == TrackTheme.NeonCity ? 520f : 700f;

        // Sky + ambient per theme (work on a copy so the skybox asset is never modified)
        var sky = TrackSelector.OriginalSkybox;
        if (sky != null)
        {
            var copy = new Material(sky) { name = sky.name + " (" + trackName + ")" };
            void SetF(string p, float v) { if (copy.HasProperty(p)) copy.SetFloat(p, v); }
            void SetC(string p, Color c) { if (copy.HasProperty(p)) copy.SetColor(p, c); }
            switch (theme)
            {
                case TrackTheme.Canyon:   SetC("_SkyTint", new Color(0.75f, 0.55f, 0.45f)); SetF("_AtmosphereThickness", 1.6f); SetF("_Exposure", 1.2f); break;
                case TrackTheme.Beach:    SetC("_SkyTint", new Color(0.35f, 0.55f, 0.9f)); SetF("_AtmosphereThickness", 0.8f); SetF("_Exposure", 1.35f); break;
                case TrackTheme.Jungle:   SetC("_SkyTint", new Color(0.45f, 0.6f, 0.45f)); SetF("_AtmosphereThickness", 1.3f); SetF("_Exposure", 1f); break;
                case TrackTheme.Snow:     SetC("_SkyTint", new Color(0.6f, 0.7f, 0.85f)); SetF("_AtmosphereThickness", 0.7f); SetF("_Exposure", 1.4f); break;
                case TrackTheme.NeonCity: SetC("_SkyTint", new Color(0.25f, 0.1f, 0.45f)); SetF("_AtmosphereThickness", 0.4f); SetF("_Exposure", 0.18f); SetC("_GroundColor", new Color(0.05f, 0.03f, 0.1f)); break;
            }
            if (Guatape) { SetC("_SkyTint", new Color(0.4f, 0.58f, 0.95f)); SetF("_AtmosphereThickness", 0.9f); SetF("_Exposure", 1.3f); }
            RenderSettings.skybox = copy;
        }
        DynamicGI.UpdateEnvironment();
        // Explicit gradient ambient, set after UpdateEnvironment: works in builds
        // without baked lighting (the skybox ambient probe is black in a player)
        switch (theme)
        {
            case TrackTheme.Canyon:   SetAmbient(new Color(0.75f, 0.62f, 0.55f), new Color(0.7f, 0.5f, 0.38f), new Color(0.35f, 0.27f, 0.2f)); break;
            case TrackTheme.Beach:    SetAmbient(new Color(0.6f, 0.75f, 0.95f), new Color(0.75f, 0.78f, 0.75f), new Color(0.55f, 0.5f, 0.38f)); break;
            case TrackTheme.Jungle:   SetAmbient(new Color(0.45f, 0.58f, 0.45f), new Color(0.38f, 0.5f, 0.32f), new Color(0.18f, 0.24f, 0.12f)); break;
            case TrackTheme.Snow:     SetAmbient(new Color(0.72f, 0.8f, 0.95f), new Color(0.75f, 0.8f, 0.9f), new Color(0.6f, 0.65f, 0.72f)); break;
            case TrackTheme.NeonCity: SetAmbient(new Color(0.22f, 0.12f, 0.38f), new Color(0.18f, 0.12f, 0.3f), new Color(0.08f, 0.06f, 0.12f)); break;
        }

        if (Guatape)
        {
            // Cairn look: warm light, violet-blue shadows, hazy lake air
            SetAmbient(new Color(0.62f, 0.72f, 0.95f), new Color(0.7f, 0.68f, 0.74f), new Color(0.45f, 0.38f, 0.52f));
            RenderSettings.fogStartDistance = 220f;
            RenderSettings.fogEndDistance = 1250f;
        }
        var amb = GetComponent<AmbientFX>();
        if (amb == null) amb = gameObject.AddComponent<AmbientFX>();
        amb.Configure(theme);
    }

    public static void SetAmbient(Color sky, Color equator, Color ground)
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = sky;
        RenderSettings.ambientEquatorColor = equator;
        RenderSettings.ambientGroundColor = ground;
        // Players never recompute the ambient probe from these colours (only the
        // editor does), so write the spherical harmonics directly: without this,
        // shadows and the ground rendered pure black in builds.
        var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
        const float boost = 1.25f;   // arcade look: readable shadows
        sh.AddAmbientLight(equator * boost);
        sh.AddDirectionalLight(Vector3.up, (sky - equator) * 0.9f * boost, 1f);
        sh.AddDirectionalLight(Vector3.down, (ground - equator) * 0.9f * boost, 1f);
        RenderSettings.ambientProbe = sh;
    }

    // ── Themes ─────────────────────────────────────────────────
    struct Palette
    {
        public TrackTheme theme;
        public Color asphalt, edge, centre, kerbA, kerbB, verge, wallA, wallB, earth, ground;
        public float glow, wet;
    }

    Palette GetPalette()
    {
        var p = new Palette { theme = theme, asphalt = new Color(0.2f, 0.2f, 0.21f), edge = new Color(0.95f, 0.95f, 0.95f), centre = new Color(0.95f, 0.9f, 0.6f) };
        switch (theme)
        {
            case TrackTheme.Beach:
                p.asphalt = new Color(0.33f, 0.33f, 0.35f); p.kerbA = new Color(1f, 0.55f, 0.15f); p.kerbB = Color.white;
                p.verge = new Color(0.95f, 0.86f, 0.6f); p.wallA = new Color(1f, 0.42f, 0.4f); p.wallB = new Color(1f, 0.95f, 0.85f);
                p.earth = new Color(0.85f, 0.72f, 0.5f); p.ground = new Color(0.96f, 0.88f, 0.64f); break;
            case TrackTheme.Jungle:
                p.asphalt = new Color(0.22f, 0.2f, 0.17f); p.kerbA = new Color(0.3f, 0.75f, 0.2f); p.kerbB = new Color(1f, 0.85f, 0.2f);
                p.verge = new Color(0.2f, 0.42f, 0.14f); p.wallA = new Color(0.5f, 0.5f, 0.44f); p.wallB = new Color(0.32f, 0.45f, 0.25f);
                p.earth = new Color(0.35f, 0.27f, 0.18f); p.ground = new Color(0.18f, 0.36f, 0.12f); p.centre = new Color(0.9f, 0.85f, 0.5f); break;
            case TrackTheme.Snow:
                p.asphalt = new Color(0.27f, 0.29f, 0.34f); p.kerbA = new Color(0.2f, 0.45f, 1f); p.kerbB = Color.white;
                p.verge = new Color(0.92f, 0.95f, 1f); p.wallA = new Color(0.6f, 0.85f, 1f); p.wallB = Color.white;
                p.earth = new Color(0.55f, 0.58f, 0.65f); p.ground = new Color(0.93f, 0.96f, 1f); p.wet = 0.25f; break;
            case TrackTheme.NeonCity:
                p.asphalt = new Color(0.06f, 0.06f, 0.09f); p.edge = new Color(0.2f, 1f, 1f); p.centre = new Color(1f, 0.25f, 0.9f);
                p.kerbA = new Color(1f, 0.15f, 0.8f); p.kerbB = new Color(0.1f, 0.9f, 1f);
                p.verge = new Color(0.07f, 0.07f, 0.11f); p.wallA = new Color(0.08f, 0.08f, 0.14f); p.wallB = new Color(0.2f, 0.9f, 1f);
                p.earth = new Color(0.08f, 0.08f, 0.12f); p.ground = new Color(0.09f, 0.09f, 0.13f); p.glow = 1.6f; p.wet = 0.45f; break;
            default: // Canyon
                p.kerbA = new Color(0.85f, 0.12f, 0.1f); p.kerbB = Color.white;
                p.verge = new Color(0.36f, 0.62f, 0.22f); p.wallA = new Color(0.15f, 0.35f, 0.85f); p.wallB = Color.white;
                p.earth = new Color(0.72f, 0.48f, 0.3f); p.ground = new Color(0.42f, 0.6f, 0.25f); break;
        }
        if (Guatape) GuatapePalette(ref p);
        return p;
    }

    static void Glow(Material m, float intensity)
    {
        if (!m.HasProperty("_EmissionColor")) return;
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        m.SetTexture("_EmissionMap", m.mainTexture);
        m.SetColor("_EmissionColor", Color.white * intensity);
    }

    void Water()
    {
        var mat = Lit(NoiseTexture(Guatape ? new Color(0.1f, 0.48f, 0.6f) : new Color(0.1f, 0.62f, 0.75f), 0.06f), 0.92f);
        Vector3 c = Vector3.zero; foreach (var p in pos) c += p; c /= pos.Count;
        float size = 3000f, uv = size / 30f;
        var mesh = new Mesh();
        mesh.vertices = new[] { new Vector3(-size, 0, -size), new Vector3(size, 0, -size), new Vector3(-size, 0, size), new Vector3(size, 0, size) };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(uv, 0), new Vector2(0, uv), new Vector2(uv, uv) };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        SafeNormals(mesh);
        var go = new GameObject("Water");
        go.transform.SetParent(geo, false);
        go.transform.position = new Vector3(c.x, GroundY - 0.4f, c.z);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var wr = go.AddComponent<MeshRenderer>();
        wr.sharedMaterial = mat;
        wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        wr.receiveShadows = false;
        go.AddComponent<WaterScroll>().mat = mat;
    }

    void DecorateTheme(Transform deco, System.Random rng, float clear, System.Func<Vector3, float, bool> farFromTrack)
    {
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var shader = Shader.Find("Universal Render Pipeline/Lit");

        if (theme == TrackTheme.NeonCity)
        {
            // City blocks with lit windows
            var mats = new Material[4];
            Color[] neon = { new Color(1f, 0.3f, 0.9f), new Color(0.2f, 0.9f, 1f), new Color(1f, 0.8f, 0.3f), new Color(0.5f, 0.4f, 1f) };
            for (int m = 0; m < mats.Length; m++)
            {
                mats[m] = Lit(WindowTexture(neon[m], seed + m), 0.6f);
                mats[m].color = new Color(0.5f, 0.5f, 0.6f);
                Glow(mats[m], 1.3f);
            }
            for (int i = 0; i < pos.Count; i += 9)
            for (int side = -1; side <= 1; side += 2)
            {
                if (rng.NextDouble() < 0.25) continue;
                float w = R(12f, 22f), h = R(18f, 70f);
                Vector3 p = pos[i] + rgt[i] * side * R(clear + w * 0.5f + 4f, clear + w * 0.5f + 30f);
                if (!farFromTrack(p, clear + w * 0.7f)) continue;
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = "Building";
                Destroy(b.GetComponent<Collider>());
                b.transform.SetParent(deco, false);
                b.transform.position = new Vector3(p.x, GroundY + h * 0.5f, p.z);
                b.transform.localScale = new Vector3(w, h, R(12f, 22f));
                b.transform.rotation = Quaternion.LookRotation(Flat(fwd[i]));
                var mat = new Material(mats[rng.Next(mats.Length)]);
                mat.mainTextureScale = new Vector2(Mathf.Max(1f, Mathf.Round(w / 10f)), Mathf.Max(1f, Mathf.Round(h / 10f)));
                b.GetComponent<Renderer>().sharedMaterial = mat;
            }
        }
        else if (theme == TrackTheme.Jungle)
        {
            // Mossy ruins: broken pillars and blocks
            var stone = Lit(NoiseTexture(new Color(0.55f, 0.55f, 0.48f), 0.18f), 0.05f);
            var moss  = Lit(NoiseTexture(new Color(0.3f, 0.45f, 0.2f), 0.2f), 0f);
            for (int i = 0; i < pos.Count; i += 11)
            {
                int side = rng.NextDouble() < 0.5 ? -1 : 1;
                Vector3 p = pos[i] + rgt[i] * side * R(clear + 3f, clear + 18f);
                if (!farFromTrack(p, clear)) continue;
                var prim = GameObject.CreatePrimitive(rng.NextDouble() < 0.6 ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                prim.name = "Ruin";
                Destroy(prim.GetComponent<Collider>());
                prim.transform.SetParent(deco, false);
                float h = R(3f, 11f);
                prim.transform.position = new Vector3(p.x, GroundY + h * 0.5f, p.z);
                prim.transform.localScale = new Vector3(R(1.5f, 3f), h * 0.5f, R(1.5f, 3f));
                prim.transform.rotation = Quaternion.Euler(R(-8f, 8f), R(0f, 360f), R(-8f, 8f));
                prim.GetComponent<Renderer>().sharedMaterial = rng.NextDouble() < 0.7 ? stone : moss;
            }
        }
        else if (theme == TrackTheme.Snow)
        {
            // Snowy boulders
            var rock = Lit(NoiseTexture(new Color(0.75f, 0.78f, 0.85f), 0.2f), 0.2f);
            for (int i = 0; i < pos.Count; i += 8)
            {
                int side = rng.NextDouble() < 0.5 ? -1 : 1;
                Vector3 p = pos[i] + rgt[i] * side * R(clear + 3f, clear + 30f);
                if (!farFromTrack(p, clear)) continue;
                var r = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                r.name = "Boulder";
                Destroy(r.GetComponent<Collider>());
                r.transform.SetParent(deco, false);
                float sz = R(2f, 7f);
                r.transform.position = new Vector3(p.x, GroundY + sz * 0.2f, p.z);
                r.transform.localScale = new Vector3(sz, sz * R(0.5f, 0.9f), sz * R(0.7f, 1.2f));
                r.transform.rotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
                r.GetComponent<Renderer>().sharedMaterial = rock;
            }
        }
    }

    /// 4x4 windows per tile on a dark facade, ~40% lit, slight colour variation.
    static Texture2D WindowTexture(Color lit, int seed)
    {
        var rng = new System.Random(seed);
        const int n = 128, cells = 4, cell = n / cells;
        var t = NewTex(n);
        t.filterMode = FilterMode.Bilinear;
        var on = new bool[cells, cells]; var tint = new float[cells, cells];
        for (int i = 0; i < cells; i++) for (int j = 0; j < cells; j++) { on[i, j] = rng.NextDouble() < 0.4; tint[i, j] = 0.6f + (float)rng.NextDouble() * 0.4f; }
        Color facade = new Color(0.04f, 0.04f, 0.07f);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            int cx = x / cell, cy = y / cell, lx = x % cell, ly = y % cell;
            bool window = lx > cell * 0.25f && lx < cell * 0.75f && ly > cell * 0.3f && ly < cell * 0.8f;
            Color c = window ? (on[cx, cy] ? lit * tint[cx, cy] : new Color(0.07f, 0.07f, 0.11f)) : facade;
            c.a = 1f;
            t.SetPixel(x, y, c);
        }
        t.Apply();
        return t;
    }

    // ── Procedural textures / materials ────────────────────────
    static Material Lit(Texture2D tex, float smoothness)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var m = new Material(shader) { mainTexture = tex, color = Color.white };
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        return m;
    }

    static Texture2D NewTex(int n)
    {
        return new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
    }

    static Texture2D AsphaltTexture(Color baseCol, Color edge, Color centre)
    {
        const int n = 256;
        var t = NewTex(n);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float u = x / (float)n, v = y / (float)n;
            float g = 1f + (Mathf.PerlinNoise(x * 0.35f, y * 0.35f) - 0.5f) * 0.3f + (Random.value - 0.5f) * 0.15f;
            Color c = baseCol * g; c.a = 1f;
            if (u < 0.025f || u > 0.975f) c = edge;                                   // edge lines
            else if (Mathf.Abs(u - 0.5f) < 0.008f && v < 0.5f) c = centre;            // dashed centre
            t.SetPixel(x, y, c);
        }
        t.Apply();
        return t;
    }

    static Texture2D StripeTexture(Color a, Color b)
    {
        var t = NewTex(32);
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) t.SetPixel(x, y, y < 16 ? a : b);
        t.Apply();
        return t;
    }

    static Texture2D NoiseTexture(Color baseColor, float amount)
    {
        const int n = 128;
        var t = NewTex(n);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float f = (Mathf.PerlinNoise(x * 0.12f, y * 0.12f) - 0.5f) * amount * 2f + (Random.value - 0.5f) * amount;
            t.SetPixel(x, y, baseColor * (1f + f));
        }
        t.Apply();
        return t;
    }

    static Texture2D CheckerTexture()
    {
        var t = NewTex(16);
        t.filterMode = FilterMode.Point;
        for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
            t.SetPixel(x, y, ((x / 8) + (y / 8)) % 2 == 0 ? Color.white : new Color(0.08f, 0.08f, 0.08f));
        t.Apply();
        return t;
    }
}
