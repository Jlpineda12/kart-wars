using System.Collections.Generic;
using UnityEngine;

/// Adventure stretches: the race leaves the tarmac.
///  • TRAIL — the road becomes a dirt / sand / ice / building-site track through the scenery:
///            no kerbs or painted walls (an invisible wall keeps karts in, trees / rocks /
///            barriers line it) and obstacles stand IN the racing line (tree stumps, boulders,
///            palms, ice rocks, barriers). Hitting one = crash. The AI steers around them.
///  • JUMP  — the road climbs, a boosted ramp launches the karts over a river / lagoon /
///            canyon / crevasse / rooftop gap. Too slow (~70 km/h) = into the water: the drone
///            drops you on the far side (time lost).
/// Planned on the centre line before anything is built (heights change) and deterministic.
public partial class ProceduralTrack
{
    [Header("Adventure (off-road trails + gap jumps)")]
    public bool adventure = true;

    struct Trail { public int i0, i1; public string name; }
    struct Jump { public int climb, ramp, gap0, gap1, land; public string name; public float rampTop; public bool giant; }
    readonly List<Trail> trails = new List<Trail>();
    readonly List<Jump> jumps = new List<Jump>();
    /// Lap distances (m) of the jump gaps, for the rescue drone (never respawn over a hole).
    public readonly List<Vector2> HoleRanges = new List<Vector2>();

    const int RampSteps = 5;           // 10 m ramp
    const int GapSamples = 6;          // 12 m gap
    const float JumpRise = 6f, RampTop = 2.6f;

    bool InTrail(int i) { int m = pos.Count; i = ((i % m) + m) % m; foreach (var t in trails) if (Within(i, t.i0, t.i1)) return true; return false; }
    bool InHole(int i) { int m = pos.Count; i = ((i % m) + m) % m; foreach (var j in jumps) if (Within(i, j.gap0, j.gap1 - 1)) return true; return false; }
    bool Within(int i, int a, int b) { int m = pos.Count; int len = ((b - a) % m + m) % m; int d = ((i - a) % m + m) % m; return d <= len; }
    bool InAdventure(int i, int margin)
    {
        foreach (var t in trails) if (Within(i, t.i0 - margin, t.i1 + margin)) return true;
        foreach (var j in jumps) if (Within(i, j.climb - margin, j.land + margin)) return true;
        return false;
    }

    (string trail, string jump) AdventureNames()
    {
        if (Guatape) return ("CAMINO DE HERRADURA", "SALTO DEL EMBALSE");
        if (Biome) return (BDef.trail, BDef.jump);
        switch (theme)
        {
            case TrackTheme.Beach: return ("SAND TRACK", "LAGOON JUMP");
            case TrackTheme.Jungle: return ("JUNGLE TRAIL", "RIVER JUMP");
            case TrackTheme.Snow: return ("FROZEN RIVER", "CREVASSE");
            case TrackTheme.NeonCity: return ("CONSTRUCTION ZONE", "ROOFTOP GAP");
            default: return ("DUSTY WASH", "CANYON LEAP");
        }
    }

    /// Height profile of a planned jump: rise, plateau through the ramp and the gap, landing lower, back down.
    void ApplyJump(int start, int climb, int gapN, int landLen, float rise, float drop, bool giant, string name)
    {
        int m = pos.Count, total = climb + RampSteps + gapN + landLen;
        var j = new Jump { climb = start, ramp = start + climb, gap0 = start + climb + RampSteps, gap1 = start + climb + RampSteps + gapN, land = start + total,
                           name = name, rampTop = giant ? 4.2f : RampTop, giant = giant };
        for (int k = 0; k <= total; k++)
        {
            int i = (j.climb + k) % m;
            float h;
            if (k < climb) h = rise * Mathf.SmoothStep(0f, 1f, k / (float)climb);
            else if (k < climb + RampSteps + gapN) h = rise;
            else h = (rise - drop) * (1f - Mathf.SmoothStep(0f, 1f, (k - climb - RampSteps - gapN) / (float)landLen));
            pos[i] = pos[i] + Vector3.up * h;
        }
        jumps.Add(j);
    }

    // ════════════════════════════════════════════════════════════
    //  Planning (on the sampled centre line, before fwd / banking)
    // ════════════════════════════════════════════════════════════
    void ApplyAdventure()
    {
        trails.Clear(); jumps.Clear(); HoleRanges.Clear();
        int m = pos.Count;
        if (!adventure || m < 300) return;
        var flatF = new Vector3[m];
        for (int i = 0; i < m; i++) flatF[i] = Flat(pos[(i + 1) % m] - pos[(i - 1 + m) % m]);
        float Turn(int a, int b) => Vector3.Angle(flatF[((a % m) + m) % m], flatF[((b % m) + m) % m]);
        bool Free(int i, bool forJump)
        {
            i = ((i % m) + m) % m;
            float f = i / (float)m;
            if (f < 0.12f || f > 0.9f || NearRamp(f, 0.07f)) return false;
            if (forJump && i % 3 == 0 && OtherPartNear(i, 70f)) return false;
            return true;
        }
        var names = AdventureNames();

        // JUMP: a straight run of climb (30 samples) + ramp + gap + landing (25 samples).
        // The Colombian circuits get two: the river / canyon jump and a GIANT jump (Nov 2026 second pass):
        // a climb to +10 m, a steep lip, turbo pads wall to wall on the climb and a 56 m abyss that only a
        // turbo clears (VehicleController.TurboJumpMinSpeed), landing 5 m lower.
        int bestJ = -1; float bestScore = float.MaxValue;
        for (int jn = 0; jn < (Biome ? 2 : 1); jn++, bestJ = -1, bestScore = float.MaxValue)
        {
        bool giant = Biome && jn == 1;
        for (int attempt = 0; attempt < (giant ? 3 : 1) && bestJ < 0; attempt++)
        {
        // giant jump: full size first, then shorter variants on twisty maps (Comuna 13)
        int climb = giant ? 45 - attempt * 6 : 30, landLen = giant ? 36 - attempt * 4 : 25, gapN = giant ? 28 - attempt * 4 : GapSamples;
        float rise = giant ? 10f - attempt : JumpRise, drop = giant ? 5f : 1.5f;
        float zoneLimit = giant ? 12f + attempt * 6f : 6f;
        int total = climb + RampSteps + gapN + landLen;
        for (int s = 0; s < m; s += 4)
        {
            bool ok = true;
            for (int k = 0; k <= total && ok; k += 2) if (!Free(s + k, true) || (jn > 0 && InAdventure(s + k, 45))) ok = false;
            if (!ok) continue;
            float turn = Turn(s, s + total / 2) + Turn(s + total / 2, s + total);
            float rampZone = Turn(s + climb - 6, s + climb + RampSteps + gapN + 10);
            if (rampZone > zoneLimit) continue;
            float score = turn + Mathf.Abs((s + total * 0.5f) / m - (jn == 0 ? 0.62f : 0.33f)) * 40f;
            if (score < bestScore) { bestScore = score; bestJ = s; }
        }
        if (bestJ >= 0)
        {
            ApplyJump(bestJ, climb, gapN, landLen, rise, drop, giant, jn == 0 ? names.jump : Biome ? GiantName(BiomeId) : "SALTO AL ABISMO");
        }
        }
        }

        // TRAIL: 180–220 m (falls back to shorter) of normal bends (no hairpins), away from the jump.
        // Side ramps may sit inside it: a jump in the jungle is welcome.
        foreach (float metres in new[] { theme == TrackTheme.Jungle ? 220f : 190f, 160f, 120f })
        {
            int len = Mathf.RoundToInt(metres / sampleStep);
            int bestT = -1; bestScore = float.MaxValue;
            for (int s = 0; s < m; s += 3)
            {
                bool ok = true;
                for (int k = 0; k <= len && ok; k += 2)
                {
                    int i = ((s + k) % m + m) % m; float f = i / (float)m;
                    if (f < 0.11f || f > 0.91f || InAdventure(i, 20) || (rampFraction >= 0f && Mathf.Abs(f - rampFraction) < 0.03f)) ok = false;
                }
                if (!ok) continue;
                float worst = 0f;
                for (int k = 0; k < len; k += 4) worst = Mathf.Max(worst, Turn(s + k - 6, s + k + 6));
                if (worst > 75f) continue;                  // hairpins stay on tarmac
                float score = Mathf.Abs((s + len * 0.5f) / m - 0.3f) * 40f + worst * 0.2f;
                if (score < bestScore) { bestScore = score; bestT = s; }
            }
            if (bestT >= 0) { trails.Add(new Trail { i0 = bestT, i1 = bestT + len, name = names.trail }); break; }
        }
    }

    /// After sampling: hole lap distances for the rescue drone.
    void RegisterHoles()
    {
        HoleRanges.Clear();
        int m = pos.Count;
        foreach (var j in jumps)
        {
            float a = dist[(j.ramp % m + m) % m], b = dist[((j.gap1 + 3) % m + m) % m];
            HoleRanges.Add(new Vector2(a, b));
        }
    }

    // ════════════════════════════════════════════════════════════
    //  Building
    // ════════════════════════════════════════════════════════════
    void BuildAdventure(Palette pal, Material kerbMat, Material wallMat)
    {
        if (trails.Count == 0 && jumps.Count == 0) return;
        var root = new GameObject("Adventure").transform;
        root.SetParent(geo, false);
        var rng = new System.Random(seed * 31 + 9);
        foreach (var t in trails) BuildTrail(root, t, pal, wallMat, rng);
        foreach (var j in jumps) BuildJump(root, j, pal, kerbMat, rng);
        RegisterHoles();
        FlushBlocks(root);
        int m = pos.Count;
        foreach (var t in trails) Debug.Log($"[KW] {trackName}: {t.name} {t.i0 / (float)m:0.00}-{t.i1 / (float)m:0.00}");
        foreach (var j in jumps) Debug.Log($"[KW] {trackName}: {j.name} ramp {j.ramp / (float)m:0.00}");
    }

    /// Lap distance just before a trail / jump (test flag -kwwarp).
    public float WarpDistance(bool jump)
    {
        int m = pos.Count;
        if (jump && jumps.Count > 0) return dist[((jumps[0].climb - 25) % m + m) % m];
        if (!jump && trails.Count > 0) return dist[((trails[0].i0 - 12) % m + m) % m];
        return -1f;
    }

    // ── TRAIL ──────────────────────────────────────────────────
    void BuildTrail(Transform root, Trail t, Palette pal, Material wallMat, System.Random rng)
    {
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        int m = pos.Count;
        Color dirtC; bool icy = false;
        switch (theme)
        {
            case TrackTheme.Beach: dirtC = new Color(0.93f, 0.83f, 0.58f); break;
            case TrackTheme.Jungle: dirtC = new Color(0.4f, 0.29f, 0.18f); break;
            case TrackTheme.Snow: dirtC = new Color(0.72f, 0.86f, 0.97f); icy = true; break;
            case TrackTheme.NeonCity: dirtC = new Color(0.45f, 0.42f, 0.38f); break;
            default: dirtC = new Color(0.7f, 0.45f, 0.28f); break;
        }
        var dirt = Lit(RutTexture(dirtC), icy ? 0.85f : 0.05f);
        float w = roadHalfWidth + kerbWidth;
        // Surface (wider than the road: the kerbs are gone) + invisible walls
        var surf = Part("Trail_" + (icy ? "ICE" : "PATH"), Strip(-w, 0.01f, w, 0.01f, 10f, i => !InTrail(i)), dirt, 0);
        surf.transform.SetParent(root, true);
        foreach (int side in new[] { -1, 1 })
        {
            int sd = side;
            System.Func<int, bool> skip = i => !InTrail(i) || InGap(i, sd);      // shortcut mouths stay open
            var inv = Part("Wall_trail_" + (side < 0 ? "L" : "R"), side < 0 ? Strip(-W2, wallHeight + 1.2f, -W2, -0.06f, 6f, skip) : Strip(W2, -0.06f, W2, wallHeight + 1.2f, 6f, skip), wallMat, 7);
            inv.GetComponent<MeshRenderer>().enabled = false;
            inv.transform.SetParent(root, true);
        }

        // Natural walls: props right on the wall line, both sides
        string[] side1; Color? tint = null;
        switch (theme)
        {
            case TrackTheme.Beach: side1 = new[] { "Nature/tree_palmTall", "Nature/tree_palmBend", "Nature/rock_largeE", "Nature/plant_bushLarge" }; break;
            case TrackTheme.Jungle: side1 = new[] { "Nature/tree_detailed_dark", "Nature/tree_oak_dark", "Nature/plant_bushLarge", "Nature/log_large", "Nature/plant_bushLarge" }; break;
            case TrackTheme.Snow: side1 = new[] { "Nature/tree_pineTallA_detailed", "Nature/stone_largeB", "Nature/tree_pineRoundC" }; tint = new Color(0.88f, 0.94f, 1f); break;
            case TrackTheme.NeonCity: side1 = new[] { "Racing/barrierRed", "Racing/barrierWhite", "Racing/pylon", "Racing/barrierRed" }; break;
            default: side1 = new[] { "Nature/rock_tallA", "Nature/cactus_tall", "Nature/rock_largeC", "Nature/cactus_short" }; tint = new Color(0.95f, 0.6f, 0.4f); break;
        }
        if (Biome && KitPrefab(12) != null) { side1 = new[] { KitPath(12), KitPath(14), KitPath(17), KitPath(20), KitPath(15) }; tint = null; }
        for (int r = t.i0; r <= t.i1; r += 2)
        {
            int i = r % m;
            foreach (int side in new[] { -1, 1 })
            {
                if (InGap(i, side)) continue;
                string prop = side1[rng.Next(side1.Length)];
                if (!PropLib.Has(prop)) continue;
                bool small = prop.Contains("bush") || prop.Contains("short") || prop.Contains("pylon") || prop.Contains("barrier") || prop.Contains("log") || prop.Contains("Cesped");
                Vector3 p = OnGround(i, side * (W2 + R(0.2f, 2.5f)));
                p.y = pos[i].y;
                float size = prop.Contains("barrier") ? 3.2f : small ? R(2.2f, 3.6f) : R(7f, 13f);
                Color? tt = prop.Contains("rock") || prop.Contains("stone") ? tint : null;
                PropLib.Spawn(prop, root, p, Quaternion.LookRotation(Flat(fwd[i])) * Quaternion.Euler(0f, prop.Contains("barrier") ? 0f : R(0f, 360f), 0f), size, !small && !prop.Contains("rock"), tt);
                if (rng.NextDouble() < 0.55)
                {
                    Vector3 q = OnGround(i, side * (W2 + R(4f, 10f)));
                    if (ClearOfRoad(q, 1f) && !prop.Contains("barrier")) PropLib.Spawn(prop, root, q, Quaternion.Euler(0f, R(0f, 360f), 0f), small ? size : R(8f, 15f), !small && !prop.Contains("rock"), tt);
                }
            }
        }

        // Obstacles IN the trail: a TrackHazard "pillars" set so karts crash and the AI dodges
        var h = new GameObject("Trail obstacles").AddComponent<TrackHazard>();
        h.transform.SetParent(root, false);
        h.kind = HazardKind.Pillars;
        h.roadHalfWidth = roadHalfWidth;
        h.along = dist[(t.i0 + 10) % m];
        string[] obst;
        switch (theme)
        {
            case TrackTheme.Beach: obst = new[] { "Nature/tree_palmTall", "Nature/rock_largeE" }; break;
            case TrackTheme.Jungle: obst = new[] { "Nature/stump_oldTall", "Nature/tree_oak_dark", "Nature/statue_columnDamaged" }; break;
            case TrackTheme.Snow: obst = new[] { "Nature/stone_tallB", "Nature/tree_pineRoundC" }; break;
            case TrackTheme.NeonCity: obst = new[] { "Racing/barrierRed", "Racing/pylon" }; break;
            default: obst = new[] { "Nature/rock_tallC", "Nature/cactus_tall" }; break;
        }
        if (Biome && KitPrefab(41) != null) obst = new[] { KitPath(41), KitPath(17), KitPath(48) };
        var trunkMat = Lit(NoiseTexture(new Color(0.35f, 0.25f, 0.16f), 0.2f), 0.05f);
        float[] lanes = { -0.5f, 0.45f, 0f, -0.2f, 0.55f, -0.55f, 0.25f };
        var patch = Lit(NoiseTexture(dirtC * 0.6f, 0.2f), 0.1f);
        int n = 0;
        for (int r = t.i0 + 10; r < t.i1 - 6; r += 13)
        {
            int i = r % m;
            float lat = lanes[n % lanes.Length] * roadHalfWidth;
            n++;
            h.columns.Add(new Vector2(dist[i], lat));
            var col = Solid(PrimitiveType.Cylinder, h.transform, At(i, lat, 1.3f), Quaternion.LookRotation(fwd[i], up[i]), new Vector3(1.6f, 1.3f, 1.6f), trunkMat);
            string prop = obst[(n + (int)theme) % obst.Length];
            bool tall = prop.Contains("tree") || prop.Contains("Flora");
            GameObject look = PropLib.Has(prop)
                ? PropLib.Spawn(prop, h.transform, At(i, lat, -0.05f), Quaternion.Euler(0f, R(0f, 360f), 0f), prop.Contains("barrier") ? 3f : tall ? R(9f, 12f) : R(2.6f, 3.6f), tall || prop.Contains("stump") || prop.Contains("column") || prop.Contains("cactus") || prop.Contains("stone_tall") || prop.Contains("Obstaculo") || prop.Contains("Interactivo"), prop.Contains("rock") || prop.Contains("stone") ? tint : null)
                : null;
            if (look != null) PropLib.HideRenderer(col);
            // A warning sign of mud splashes: a darker patch under each obstacle reads from far away
            Blk(At(i, lat, 0.03f), Quaternion.LookRotation(fwd[i], up[i]), new Vector3(3.6f, 0.02f, 3.6f), patch);
        }
        Gate(root, t.i0 - 3, t.name);
    }

    /// Dirt texture with two darker tyre ruts.
    static Texture2D RutTexture(Color baseC)
    {
        const int n = 128;
        var tex = NewTex(n);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float u = x / (float)n;
            float g = 1f + (Mathf.PerlinNoise(x * 0.11f, y * 0.11f) - 0.5f) * 0.35f + (Random.value - 0.5f) * 0.12f;
            float rut = Mathf.Exp(-Mathf.Pow((u - 0.3f) / 0.04f, 2f)) + Mathf.Exp(-Mathf.Pow((u - 0.7f) / 0.04f, 2f));
            Color c = baseC * g * (1f - 0.22f * rut); c.a = 1f;
            tex.SetPixel(x, y, c);
        }
        tex.Apply();
        return tex;
    }

    // ── JUMP ───────────────────────────────────────────────────
    void BuildJump(Transform root, Jump j, Palette pal, Material kerbMat, System.Random rng)
    {
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        int m = pos.Count;
        float w = roadHalfWidth + kerbWidth, W = W2 + wallThickness;

        // Ramp (named JumpRamp: launches count as real jumps for tricks)
        var verts = new List<Vector3>(); var tris = new List<int>(); var uvs = new List<Vector2>();
        for (int s = 0; s <= RampSteps; s++)
        {
            float hgt = j.rampTop * Mathf.Pow(s / (float)RampSteps, 1.3f);
            int i = j.ramp + s;
            verts.Add(At(i, -w, hgt) - transform.position); verts.Add(At(i, w, hgt) - transform.position);
            verts.Add(At(i, -w, 0f) - transform.position);  verts.Add(At(i, w, 0f) - transform.position);
            uvs.Add(new Vector2(0, s)); uvs.Add(new Vector2(1, s)); uvs.Add(new Vector2(0, s)); uvs.Add(new Vector2(1, s));
            if (s == RampSteps) break;
            int b = s * 4, nx = b + 4;
            tris.AddRange(new[] { b, nx, nx + 1, b, nx + 1, b + 1, b + 2, nx + 2, nx, b + 2, nx, b, b + 1, nx + 1, nx + 3, b + 1, nx + 3, b + 3 });
        }
        int e = RampSteps * 4;
        tris.AddRange(new[] { e + 2, e + 1, e, e + 2, e + 3, e + 1 });
        var mesh = new Mesh(); mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0); SafeNormals(mesh);
        var ramp = Part("JumpRamp_" + j.name, mesh, kerbMat, 0);
        ramp.transform.SetParent(root, true);
        // Boost pads on the approach: full speed = you make it. The giant jump takes a turbo: three
        // rows wall to wall, so the only way to miss it is to arrive spun out
        for (int k = 0; k < (j.giant ? 3 : 2); k++)
        {
            int i = (j.ramp - 6 - k * 10 + m) % m;
            BoostPad.Create(root, At(i, 0f, 0.02f), fwd[i], up[i], j.giant ? roadHalfWidth * 2f : roadHalfWidth * 1.4f, 4f);
        }

        // Below the gap: river / lagoon / icy water / neon street (named Water*: the drone rescues you)
        Color floorC; float glow = 0f;
        switch (theme)
        {
            case TrackTheme.Snow: floorC = new Color(0.45f, 0.7f, 0.9f); break;
            case TrackTheme.NeonCity: floorC = new Color(0.9f, 0.15f, 0.8f); glow = 1.4f; break;
            case TrackTheme.Canyon: floorC = new Color(0.1f, 0.45f, 0.5f); break;
            default: floorC = new Color(0.1f, 0.6f, 0.72f); break;
        }
        var water = Lit(NoiseTexture(floorC, 0.08f), 0.92f);
        if (glow > 0f) Glow(water, glow);
        int mid = (j.gap0 + j.gap1) / 2 % m;
        Vector3 c = pos[mid]; c.y = GroundY + 0.35f;
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Water_" + j.name;
        floor.transform.SetParent(root, true);
        floor.transform.SetPositionAndRotation(c, Quaternion.LookRotation(Flat(fwd[mid])));
        int gapN = ((j.gap1 - j.gap0) % m + m) % m;
        floor.transform.localScale = new Vector3(140f, 0.2f, (gapN + 8) * sampleStep);
        floor.GetComponent<Renderer>().sharedMaterial = water;
        if (Biome)
        {
            // a sheet of the map's liquid at the bottom of the gap (lava burns: VehicleController crashes a kart that lands in it)
            c.y = LiquidY;
            floor.transform.position = c - Vector3.up * 0.1f;
            water = BDef.liquid == "lava" ? LavaMaterial() : WaterMaterial();
            floor.GetComponent<Renderer>().sharedMaterial = water;
            floor.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (BDef.liquid == "lava") floor.name = "Water_Lava_" + j.name;
        }
        else if (theme != TrackTheme.NeonCity) floor.AddComponent<WaterScroll>().mat = water;
        // River banks running away on both sides (it really is a river, not a puddle)
        var bank = Lit(NoiseTexture(pal.earth, 0.18f), 0.05f);
        foreach (int s in new[] { -1, 1 })
            Blk(c + Flat(fwd[mid]) * s * ((gapN + 8) * sampleStep * 0.5f + 1.5f) + Vector3.up * 0.3f, Quaternion.LookRotation(Flat(fwd[mid])), new Vector3(140f, 1.2f, 3f), bank);

        // Cliff faces at both lips of the gap (road edge down to the water) + rocks / pillars
        var rock = Lit(NoiseTexture(theme == TrackTheme.Snow ? new Color(0.8f, 0.88f, 0.98f) : theme == TrackTheme.NeonCity ? new Color(0.12f, 0.12f, 0.16f) : new Color(0.55f, 0.36f, 0.24f), 0.25f), 0.1f);
        if (Biome) rock = TerrainMaterial(rock);      // same painted rock as the hills around it
        foreach (int lip in new[] { j.gap0, j.gap1 })
        {
            int i = lip % m;
            Vector3 top = At(i, 0f, 0f);
            float depth = top.y - GapFloorY;
            Blk(new Vector3(top.x, GapFloorY + depth * 0.5f, top.z), Quaternion.LookRotation(Flat(fwd[i])), new Vector3(W * 2f, depth, 1.2f), rock);
        }
        string dec = theme == TrackTheme.Snow ? "Nature/stone_tallB" : theme == TrackTheme.NeonCity ? null : "Nature/rock_tallA";
        if (dec != null && PropLib.Has(dec))
            foreach (int s in new[] { -1, 1 })
                for (int k = 0; k < 4; k++)
                {
                    Vector3 p = c + Flat(rgt[mid]) * s * R(W + 6f, W + 40f) + Flat(fwd[mid]) * R(-6f, 6f);
                    p.y = GroundY;
                    PropLib.Spawn(dec, root, p, Quaternion.Euler(0f, R(0f, 360f), 0f), R(6f, 14f), true, theme == TrackTheme.Canyon ? new Color(0.95f, 0.6f, 0.4f) : (Color?)null);
                }
        // Warning chevrons on the ramp's approach walls
        var warn = Emissive(new Color(1f, 0.75f, 0.1f), 1.6f);
        foreach (int s in new[] { -1, 1 })
            for (int k = 0; k < 3; k++)
            {
                int i = (j.ramp - 4 - k * 6 + m) % m;
                Blk(At(i, s * (W2 - 0.05f), 1.6f), Quaternion.LookRotation(fwd[i], up[i]), new Vector3(0.12f, 1.1f, 2.2f), warn);
            }
        Gate(root, j.ramp - 14, j.name);
    }
}
