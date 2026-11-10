using System.Collections.Generic;
using UnityEngine;

/// GUATAPÉ (Colombia) — the first circuit dressed with the Blender kit (Blender/kw_guatape.py →
/// Resources/Guatape/*.fbx, hand-painted / Cairn style). Everything is placed procedurally from the
/// track's seed: a peninsula of land around the lap in the middle of the reservoir, El Peñol in the
/// infield, a town of zócalo houses lining a straight (plaza, church, fountain), trees, shoreline
/// rocks, docks with bobbing boats, islands and distant hills.
public partial class ProceduralTrack
{
    [Header("Scenery kit (Blender)")]
    public string scenery = "";          // "Guatape" = Blender kit from Resources/Guatape
    [Tooltip("Off = kept out of the menu / Grand Prix (work in progress; test flag -kwwip shows it)")]
    public bool inRotation = true;
    bool Guatape => scenery == "Guatape";

    readonly List<Vector3> shore = new List<Vector3>();     // outer land edge (world)
    Vector3 penolPos; float penolRadius = 48f;
    int townA = -1, townB = -1;

    const string PenolTunnel = "TUNEL DEL PEÑOL";
    static GameObject Kit(string n) => Resources.Load<GameObject>("Guatape/" + n);

    static GameObject KitSpawn(string n, Transform parent, Vector3 p, Quaternion r, float scale = 1f)
    {
        var pf = Kit(n);
        if (pf == null) return null;
        var go = Instantiate(pf, p, r, parent);
        go.name = n;
        go.transform.localScale = Vector3.one * scale;
        return go;
    }

    void GuatapePalette(ref Palette p)
    {
        p.asphalt = new Color(0.34f, 0.33f, 0.34f); p.edge = new Color(0.97f, 0.95f, 0.9f); p.centre = new Color(1f, 0.85f, 0.25f);
        p.kerbA = new Color(1f, 0.82f, 0.12f); p.kerbB = new Color(0.13f, 0.32f, 0.85f);          // Colombian yellow / blue
        p.verge = new Color(0.4f, 0.62f, 0.26f); p.wallA = new Color(0.86f, 0.2f, 0.22f); p.wallB = new Color(0.97f, 0.95f, 0.9f);
        p.earth = new Color(0.62f, 0.5f, 0.38f); p.ground = new Color(0.42f, 0.63f, 0.27f);
    }

    // ── Land: an irregular peninsula around the lap, shore skirt into the water ──
    void GuatapeLand(Material grass, Material earth)
    {
        int m = pos.Count;
        Vector3 c = Vector3.zero; foreach (var p in pos) c += p; c /= m;
        c.y = GroundY;
        shore.Clear();
        float W = W2 + wallThickness;
        for (int i = 0; i < m; i += 3)
        {
            Vector3 o = Vector3.Dot(rgt[i], Flat(pos[i] - c)) > 0f ? rgt[i] : -rgt[i];
            o.y = 0f; o.Normalize();
            float extra = 38f + 30f * Mathf.PerlinNoise(i * 0.013f + seed, 0.37f);
            Vector3 s = pos[i] + o * (W + extra); s.y = GroundY;
            shore.Add(s);
        }
        // Smooth the ring so folds don't cross
        for (int pass = 0; pass < 3; pass++)
            for (int k = 0; k < shore.Count; k++)
                shore[k] = Vector3.Lerp(shore[k], (shore[(k - 1 + shore.Count) % shore.Count] + shore[(k + 1) % shore.Count]) * 0.5f, 0.5f);

        // Fan from the centre (the lap is close to star-shaped around its centroid)
        var verts = new List<Vector3> { c - c }; var uvs = new List<Vector2> { new Vector2(c.x, c.z) / 12f }; var tris = new List<int>();
        foreach (var s in shore) { verts.Add(s - c); uvs.Add(new Vector2(s.x, s.z) / 12f); }
        int n = shore.Count;
        for (int k = 0; k < n; k++)
        {
            int a = 1 + k, b = 1 + (k + 1) % n;
            // winding so the normal faces up
            Vector3 cr = Vector3.Cross(verts[a] - verts[0], verts[b] - verts[0]);
            if (cr.y >= 0f) tris.AddRange(new[] { 0, a, b }); else tris.AddRange(new[] { 0, b, a });
        }
        var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        var ups = new Vector3[verts.Count]; for (int i = 0; i < ups.Length; i++) ups[i] = Vector3.up;
        mesh.normals = ups; mesh.RecalculateTangents(); mesh.RecalculateBounds();
        var go = Part("GRASS_ground", mesh, grass, 0);
        go.transform.position = c;
        FlatRenderer(go, mesh);

        // Shore skirt: from the land edge down under the water, a little outwards
        var sv = new List<Vector3>(); var su = new List<Vector2>(); var st = new List<int>();
        for (int k = 0; k <= n; k++)
        {
            Vector3 s = shore[k % n], o = Flat(s - c);
            Vector3 low = s + o * 7f + Vector3.down * 3.2f;
            float u = k * 2.5f;
            sv.Add(s); su.Add(new Vector2(u, 0f)); sv.Add(low); su.Add(new Vector2(u, 1f));
            if (k < n)
            {
                int i0 = k * 2;
                Vector3 cr = Vector3.Cross(shore[(k + 1) % n] - s, low - s);      // normal of tri (s, next, low)
                if (Vector3.Dot(cr, o) >= 0f) st.AddRange(new[] { i0, i0 + 2, i0 + 1, i0 + 1, i0 + 2, i0 + 3 });
                else st.AddRange(new[] { i0, i0 + 1, i0 + 2, i0 + 1, i0 + 3, i0 + 2 });
            }
        }
        var skirt = new Mesh(); skirt.SetVertices(sv); skirt.SetUVs(0, su); skirt.SetTriangles(st, 0);
        SafeNormals(skirt);
        var sk = new GameObject("Shore");
        sk.transform.SetParent(geo, false);
        sk.AddComponent<MeshFilter>().sharedMesh = skirt;
        sk.AddComponent<MeshRenderer>().sharedMaterial = earth;
    }

    bool InsideShore(Vector3 p)
    {
        bool inside = false; int n = shore.Count;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            Vector3 a = shore[i], b = shore[j];
            if ((a.z > p.z) != (b.z > p.z) && p.x < (b.x - a.x) * (p.z - a.z) / (b.z - a.z) + a.x) inside = !inside;
        }
        return inside;
    }

    float DistToTrack(Vector3 p, int stride = 3)
    {
        float best = float.MaxValue;
        for (int i = 0; i < pos.Count; i += stride) { Vector3 d = pos[i] - p; d.y = 0f; best = Mathf.Min(best, d.sqrMagnitude); }
        return Mathf.Sqrt(best);
    }

    static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a; ab.y = 0f; Vector3 ap = p - a; ap.y = 0f;
        float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(0.001f, ab.sqrMagnitude));
        Vector3 q = a + ab * t; q.y = p.y;
        return Vector3.Distance(Flat2(p), Flat2(q));
    }
    static Vector3 Flat2(Vector3 v) { v.y = 0f; return v; }

    // ════════════════════════════════════════════════════════════
    void BuildGuatape()
    {
        if (Kit("Penol") == null) return;
        var root = new GameObject("Guatape").transform;
        root.SetParent(geo, false);
        var rng = new System.Random(seed * 7 + 3);
        int m = pos.Count;
        float clear = W2 + wallThickness + 3f;
        var occupied = new List<(Vector3 p, float r)>();

        // ── El Peñol ──
        Vector3 c = Vector3.zero; foreach (var p in pos) c += p; c /= m;
        // The road goes THROUGH the rock: the tunnel span sits under the Peñol's base, the rock
        // centred towards the infield so the tunnel cuts its outer flank.
        int tunnel = placed.FindIndex(s => s.name == PenolTunnel);
        Debug.Log($"[KW] {trackName}: Peñol {(tunnel >= 0 ? $"over the tunnel {placed[tunnel].i0 / (float)m:0.00}-{placed[tunnel].i1 / (float)m:0.00}" : "in the infield (no tunnel span)")}");
        if (tunnel >= 0)
        {
            var span = placed[tunnel];
            int ic = ((span.i0 + span.i1) / 2) % m;
            float spanLen = (span.i1 - span.i0) * length / m;
            float side = Vector3.Dot(rgt[ic], Flat(c - pos[ic])) > 0f ? 1f : -1f;
            const float s = 1.3f;
            float baseR = 45f * s;                                         // rock radius near the road
            float chord = Mathf.Max(30f, spanLen - 14f);                   // portals just outside the rock
            float d = Mathf.Sqrt(Mathf.Max(0f, baseR * baseR - chord * chord * 0.25f));
            Vector3 at = pos[ic] + rgt[ic] * side * d; at.y = GroundY - 2.5f;
            Vector3 face = Flat(pos[(span.i0 - 50 + m) % m] - at);           // the stair faces the approach
            penolPos = at;
            var rockT = KitSpawn("Penol", root, at, Quaternion.LookRotation(face), s);
            if (rockT != null) occupied.Add((at, baseR + 6f));
            BuildTown(root, rng, occupied);
            GuatapeScatter(root, rng, occupied, c, s);
            return;
        }
        float best = 0f; penolPos = c;
        for (float x = -320f; x <= 320f; x += 6f)
        for (float z = -320f; z <= 320f; z += 6f)
        {
            var p = new Vector3(c.x + x, GroundY, c.z + z);
            if (!InsideLap(p)) continue;
            float d = DistToTrack(p);
            if (HasShortcut) d = Mathf.Min(d, DistToSegment(p, ShortcutStart, ShortcutEnd) + 10f);
            if (d > best) { best = d; penolPos = p; }
        }
        float scale = Mathf.Clamp((best - clear - 6f) / penolRadius, 0.55f, 1.15f);
        Vector3 look = Flat(pos[m / 12] - penolPos);                 // the stair faces the start straight
        var penol = KitSpawn("Penol", root, penolPos + Vector3.down * 2.5f, Quaternion.LookRotation(look), scale);
        if (penol != null)
        {
            var rock = penol.transform.Find("Penol");
            if (rock != null) { var mc = rock.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = rock.GetComponent<MeshFilter>().sharedMesh; rock.gameObject.layer = 7; }
            occupied.Add((penolPos, penolRadius * scale + 8f));
        }

        // ── The town: zócalo houses both sides of the longest free straight ──
        BuildTown(root, rng, occupied);
        GuatapeScatter(root, rng, occupied, c, scale);
    }

    void GuatapeScatter(Transform root, System.Random rng, List<(Vector3 p, float r)> occupied, Vector3 c, float scale)
    {
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        int m = pos.Count;
        float clear = W2 + wallThickness + 3f;
        bool Free(Vector3 p, float r)
        {
            foreach (var o in occupied) if (Vector3.Distance(Flat2(p), Flat2(o.p)) < r + o.r) return false;
            return true;
        }

        // ── Trees and rocks on the land ──
        int trees = Mathf.RoundToInt(150f * Mathf.Max(1f, length / 1400f));
        for (int t = 0, tries = 0; t < trees && tries < trees * 12; tries++)
        {
            int i = rng.Next(m);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            Vector3 p = pos[i] + rgt[i] * side * R(clear + 2f, clear + 70f) + fwd[i] * R(-5f, 5f);
            p.y = GroundY;
            if (!InsideShore(p) || DistToTrack(p, 2) < clear + 1f || !Free(p, 4f)) continue;
            if (HasShortcut && DistToSegment(p, ShortcutStart, ShortcutEnd) < 12f) continue;
            KitSpawn("Tree_" + rng.Next(6), root, p, Quaternion.Euler(0f, R(0f, 360f), 0f), R(0.9f, 1.5f));
            occupied.Add((p, 2.5f)); t++;
        }
        // Infield clusters around the rock
        for (int k = 0; k < 40; k++)
        {
            float a = R(0f, Mathf.PI * 2f), r = penolRadius * scale + R(6f, 40f);
            Vector3 p = penolPos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r; p.y = GroundY;
            if (!InsideShore(p) || DistToTrack(p, 2) < clear + 2f || !Free(p, 3f)) continue;
            if (HasShortcut && DistToSegment(p, ShortcutStart, ShortcutEnd) < 12f) continue;
            if (rng.NextDouble() < 0.3) KitSpawn("Rock_" + rng.Next(3), root, p, Quaternion.Euler(0f, R(0f, 360f), 0f), R(0.8f, 2.2f));
            else KitSpawn("Tree_" + rng.Next(6), root, p, Quaternion.Euler(0f, R(0f, 360f), 0f), R(1f, 1.6f));
            occupied.Add((p, 3f));
        }
        // Shoreline boulders
        for (int k = 0; k < shore.Count; k += 2)
        {
            if (rng.NextDouble() < 0.45) continue;
            Vector3 o = Flat(shore[k] - c);
            Vector3 p = shore[k] + o * R(1f, 6f) + Vector3.down * R(0.5f, 1.5f);
            if (DistToTrack(p, 2) < clear + 4f) continue;
            KitSpawn("Rock_" + rng.Next(3), root, p, Quaternion.Euler(0f, R(0f, 360f), 0f), R(0.9f, 2.4f));
        }

        // ── Docks and boats along the shore ──
        int docks = 0;
        for (int k = rng.Next(6); k < shore.Count && docks < 7; k += 9 + rng.Next(8))
        {
            Vector3 o = Flat(shore[k] - c);
            Vector3 p = shore[k] + o * 2f; p.y = GroundY + 0.4f;
            if (DistToTrack(p, 2) < clear + 6f) continue;
            KitSpawn("Dock", root, p, Quaternion.LookRotation(o));
            Vector3 side = Vector3.Cross(Vector3.up, o);
            for (int b = 0; b < 2; b++)
            {
                Vector3 bp = p + o * R(6f, 20f) + side * (b == 0 ? 3.6f : -3.6f); bp.y = GroundY - 0.6f;
                var boat = KitSpawn("Boat_" + rng.Next(4), root, bp, Quaternion.LookRotation(o) * Quaternion.Euler(0f, R(-8f, 8f), 0f));
                if (boat != null) boat.AddComponent<BoatBob>();
            }
            docks++;
        }
        // Boats out on the reservoir
        for (int k = 0; k < 12; k++)
        {
            float a = R(0f, Mathf.PI * 2f);
            Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * R(330f, 560f); p.y = GroundY - 0.6f;
            if (InsideShore(p)) continue;
            var boat = KitSpawn("Boat_" + rng.Next(4), root, p, Quaternion.Euler(0f, R(0f, 360f), 0f));
            if (boat != null) boat.AddComponent<BoatBob>();
        }

        // ── Islands in the reservoir, hills on the horizon ──
        for (int k = 0, tries = 0; k < 14 && tries < 200; tries++)
        {
            float a = R(0f, Mathf.PI * 2f);
            Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * R(330f, 720f); p.y = GroundY - 0.8f;
            float s = R(0.8f, 1.6f);
            if (InsideShore(p) || DistToTrack(p, 4) < 160f + 50f * s || !Free(p, 60f * s)) continue;
            KitSpawn("Island_" + rng.Next(3), root, p, Quaternion.Euler(0f, R(0f, 360f), 0f), s);
            occupied.Add((p, 60f * s)); k++;
        }
        for (int k = 0; k < 9; k++)
        {
            float a = k / 9f * Mathf.PI * 2f + R(-0.2f, 0.2f);
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 p = c + dir * R(820f, 980f); p.y = GroundY - 4f;
            KitSpawn("Hill_" + rng.Next(3), root, p, Quaternion.LookRotation(-dir) * Quaternion.Euler(0f, 90f, 0f), R(1f, 1.6f));
        }
    }

    bool InsideLap(Vector3 p)
    {
        bool inside = false; int n = pos.Count;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            Vector3 a = pos[i], b = pos[j];
            if ((a.z > p.z) != (b.z > p.z) && p.x < (b.x - a.x) * (p.z - a.z) / (b.z - a.z) + a.x) inside = !inside;
        }
        return inside;
    }

    void BuildTown(Transform root, System.Random rng, List<(Vector3 p, float r)> occupied)
    {
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        int m = pos.Count;
        var busy = new bool[m];
        for (int i = 0; i < m; i++)
        {
            float f = i / (float)m;
            busy[i] = f < 0.12f || f > 0.93f || InAdventure(i, 14) || NearRamp(f, 0.04f);
            Vector3 a = Flat(fwd[(i - 8 + m) % m]), b = Flat(fwd[(i + 8) % m]);
            if (Mathf.Abs(Vector3.SignedAngle(a, b, Vector3.up)) > 14f) busy[i] = true;     // straights only
        }
        foreach (var s in placed) for (int k = s.i0 - 12; k <= s.i1 + 12; k++) busy[(k + m) % m] = true;
        if (HasShortcut) foreach (int sc in new[] { scA, scB }) for (int k = -16; k <= 16; k++) busy[(sc + k + m) % m] = true;
        int bestStart = -1, bestLen = 0;
        for (int i = 0; i < m; i++)
        {
            if (busy[i] || busy[(i - 1 + m) % m] == false) continue;
            int len = 0; while (len < m && !busy[(i + len) % m]) len++;
            if (len > bestLen) { bestLen = len; bestStart = i; }
        }
        if (bestStart < 0 || bestLen < 35) return;
        int span = Mathf.Min(bestLen, 95);
        townA = bestStart + (bestLen - span) / 2; townB = townA + span;
        Gate(root, townA, "GUATAPÉ");

        float baseOff = W2 + wallThickness + 1.6f;
        Vector3 c = Vector3.zero; foreach (var p in pos) c += p; c /= m;
        int plazaAt = townA + span / 2;
        float plazaSide = Vector3.Dot(rgt[plazaAt % m], Flat(c - pos[plazaAt % m])) > 0 ? 1f : -1f;    // plaza on the infield side
        for (int side = -1; side <= 1; side += 2)
        {
            float run = 0f;
            int k = 0;
            for (int i = townA; i < townB; i++)
            {
                int ii = i % m;
                float step = Vector3.Distance(pos[ii], pos[(ii + 1) % m]);
                run -= step;
                if (run > 0f) continue;
                bool plaza = side == (int)plazaSide && Mathf.Abs(i - plazaAt) < 14;
                if (plaza) { run = 0f; continue; }
                string house = "House_0" + rng.Next(8);
                var pf = Kit(house); if (pf == null) continue;
                float w = 9.5f, d = 9.2f;
                Vector3 p = pos[ii] + rgt[ii] * side * (baseOff + d / 2f + R(0f, 1.2f)); p.y = GroundY;
                var h = KitSpawn(house, root, p, Quaternion.LookRotation(-rgt[ii] * side));
                occupied.Add((p, 6f));
                run = w + (++k % 4 == 0 ? 4.5f : 0.2f);                         // an alley every few houses
            }
        }
        // Plaza: church set back, fountain in front
        int pi = plazaAt % m;
        Vector3 toPlaza = rgt[pi] * plazaSide;
        Vector3 church = pos[pi] + toPlaza * (baseOff + 22f); church.y = GroundY;
        KitSpawn("Church", root, church, Quaternion.LookRotation(-toPlaza));
        occupied.Add((church, 16f));
        Vector3 fountain = pos[pi] + toPlaza * (baseOff + 7f); fountain.y = GroundY;
        KitSpawn("Fountain", root, fountain, Quaternion.identity);
        occupied.Add((fountain, 5f));
        for (int t = -1; t <= 1; t += 2)
        {
            Vector3 tp = fountain + fwd[pi] * t * 9f; tp.y = GroundY;
            KitSpawn("Tree_2", root, tp, Quaternion.identity, 1.1f);
        }
    }
}

/// Moored / drifting boats bob and roll gently.
public class BoatBob : MonoBehaviour
{
    Vector3 basePos; Quaternion baseRot; float phase;
    void Start() { basePos = transform.position; baseRot = transform.rotation; phase = Random.value * 10f; }
    void Update()
    {
        float t = Time.time + phase;
        transform.position = basePos + Vector3.up * Mathf.Sin(t * 1.3f) * 0.18f;
        transform.rotation = baseRot * Quaternion.Euler(Mathf.Sin(t * 0.9f) * 2.5f, 0f, Mathf.Sin(t * 1.1f) * 3.5f);
    }
}
