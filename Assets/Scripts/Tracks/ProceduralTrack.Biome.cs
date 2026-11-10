using System.Collections.Generic;
using UnityEngine;

/// The 10 Colombian circuits (Nov 2026, Circuitos.md "El mundo ES la pista"), dressed with the
/// user's Blender kits in Resources/Kits_10_Mapas (80 props per map, same P01..P80 roles in every kit,
/// track surface materials M_Track2K_*, skyboxes). Same race machinery as every circuit (pits,
/// shortcut, adventure trail + jump, crests, hazards, checkpoints, AI path), plus:
///  • 4 ACTS: each quarter of the lap has its own drivable surface (cobbles, dirt, sand, snow, wood,
///    basalt, salt…; never an off-road keyword = full speed) and a named arch.
///  • NATURAL EDGES: in acts 2 and 3 the painted walls / kerbs are gone (invisible walls) and the
///    road is framed by the kit's berms, flora, torches and fences.
///  • SCULPTED TERRAIN under the road (hills under the climbs, valleys between), the kit's
///    landmark + crater in the infield, mountain rings, villages, wildlife, balloons, blimp, clouds.
///  • SALTARINAS: a bounce route across the inside of a big corner (BouncePad chain over heavy mud).
/// Deterministic from the seed (same world on every machine).
public partial class ProceduralTrack
{
    [Header("Colombia biome (Resources/Kits_10_Mapas)")]
    [Tooltip("Kit folder, e.g. M04_Volcan_Nevado_Ruiz_Lava (empty = classic circuit)")]
    public string biome = "";
    public bool Biome => !string.IsNullOrEmpty(biome);
    string BiomeId => biome.Length >= 3 ? biome.Substring(0, 3) : "";

    const string KitRoot = "Kits_10_Mapas/";
    const string KitMats = KitRoot + "Materials_URP/";

    class BiomeDef
    {
        public string sky;
        public string[] surface;       // M_Track2K_<x> per act
        public string[] surfaceName;   // collider names (no GRASS / SAND / DIRT / MUD / GRAVEL)
        public string[] acts;          // arch names per act
        public string liquid;          // "water", "lava" or null
        public string saltarina;       // Items/Saltarina_*
        public string trail, jump;     // adventure names
        public string giant = "SALTO GIGANTE";   // the turbo jump
        public Color sun, fog, ambSky, ambEq, ambGnd, accent;
        public Vector3 sunEuler;
        public float fogStart = 170f, fogEnd = 1150f;
    }

    static BiomeDef Def(string id)
    {
        switch (id)
        {
            case "M01": return new BiomeDef { sky = "Sky_02_Mediodia_Tropical_Colombia", liquid = "water", saltarina = "Saltarina_Toldo",
                surface = new[] { "cobblestone_2k", "road_tierra_2k", "wood_planks_2k", "granite_penol_2k" },
                surfaceName = new[] { "Road_ADOQUIN", "Road_TIERRA", "Road_MADERA", "Road_GRANITO" },
                acts = new[] { "PUEBLO DE ZÓCALOS", "CAMINO DE HERRADURA", "MUELLE DEL EMBALSE", "BAJADA DEL PEÑOL" },
                trail = "CAMINO DE HERRADURA", jump = "SALTO DEL EMBALSE",
                sun = new Color(1f, 0.96f, 0.88f), sunEuler = new Vector3(44f, 215f, 0f), fog = new Color(0.74f, 0.88f, 0.98f),
                ambSky = new Color(0.62f, 0.76f, 0.96f), ambEq = new Color(0.7f, 0.7f, 0.74f), ambGnd = new Color(0.42f, 0.44f, 0.38f), accent = new Color(1f, 0.82f, 0.1f) };
            case "M02": return new BiomeDef { sky = "Sky_01_Amanecer_Andino_Dorado", liquid = "water", saltarina = "Saltarina_Hongo",
                surface = new[] { "cobblestone_2k", "cano_cristales_bed_2k", "wood_planks_2k", "road_tierra_2k" },
                surfaceName = new[] { "Road_ADOQUIN", "Road_LECHO_RIO", "Road_PASARELA", "Road_TIERRA" },
                acts = new[] { "LA MACARENA", "RÍO DE CINCO COLORES", "PASARELA DEL CAÑO", "SABANA DEL META" },
                trail = "SENDERO DEL CAÑO", jump = "SALTO DEL RÍO",
                sun = new Color(1f, 0.9f, 0.74f), sunEuler = new Vector3(24f, 195f, 0f), fog = new Color(0.98f, 0.84f, 0.66f),
                ambSky = new Color(0.68f, 0.76f, 0.88f), ambEq = new Color(0.74f, 0.66f, 0.68f), ambGnd = new Color(0.38f, 0.42f, 0.32f), accent = new Color(0.95f, 0.22f, 0.52f) };
            case "M03": return new BiomeDef { sky = "Sky_02_Mediodia_Tropical_Colombia", liquid = "water", saltarina = "Saltarina_Tambor",
                surface = new[] { "cobblestone_2k", "road_arena_2k", "wood_planks_2k", "road_asfalto_colombia_2k" },
                surfaceName = new[] { "Road_ADOQUIN", "Road_PLAYA", "Road_MUELLE", "Road_ASFALTO" },
                acts = new[] { "CIUDAD AMURALLADA", "PLAYA DE BOCAGRANDE", "MUELLE DE LOS PEGASOS", "CASTILLO SAN FELIPE" },
                trail = "PLAYA BLANCA", jump = "SALTO DE LA BAHÍA",
                sun = new Color(1f, 0.96f, 0.86f), sunEuler = new Vector3(50f, 225f, 0f), fog = new Color(0.7f, 0.92f, 0.98f),
                ambSky = new Color(0.62f, 0.78f, 0.96f), ambEq = new Color(0.74f, 0.74f, 0.76f), ambGnd = new Color(0.5f, 0.46f, 0.38f), accent = new Color(0.98f, 0.76f, 0.22f) };
            case "M04": return new BiomeDef { sky = "Sky_06_Tormenta_Volcanica_Magma", liquid = "lava", saltarina = "Saltarina_Geiser",
                surface = new[] { "road_asfalto_colombia_2k", "road_nieve_hielo_2k", "road_basalto_2k", "road_nieve_hielo_2k" },
                surfaceName = new[] { "Road_ASFALTO", "Road_NIEVE_HIELO", "Road_BASALTO", "Road_NIEVE" },
                acts = new[] { "CAMPAMENTO BASE", "GLACIAR DEL RUIZ", "RÍOS DE LAVA", "DESCENSO DEL NEVADO" },
                trail = "SENDERO DEL GLACIAR", jump = "GRIETA DE LAVA",
                sun = new Color(1f, 0.78f, 0.6f), sunEuler = new Vector3(24f, 165f, 0f), fog = new Color(0.82f, 0.32f, 0.14f),
                ambSky = new Color(0.58f, 0.64f, 0.8f), ambEq = new Color(0.68f, 0.52f, 0.48f), ambGnd = new Color(0.42f, 0.26f, 0.22f), accent = new Color(1f, 0.44f, 0.08f) };
            case "M05": return new BiomeDef { sky = "Sky_01_Amanecer_Andino_Dorado", liquid = null, saltarina = "Saltarina_Hongo",
                surface = new[] { "cobblestone_2k", "road_tierra_2k", "wood_planks_2k", "road_tierra_2k" },
                surfaceName = new[] { "Road_ADOQUIN", "Road_TIERRA", "Road_PUENTE", "Road_CAFETAL" },
                acts = new[] { "CALLE REAL DE SALENTO", "VALLE DE LAS PALMAS", "PUENTES COLGANTES", "HACIENDA CAFETERA" },
                trail = "CAMINO DEL CAFÉ", jump = "SALTO DEL QUINDÍO",
                sun = new Color(1f, 0.93f, 0.78f), sunEuler = new Vector3(30f, 205f, 0f), fog = new Color(0.9f, 0.93f, 0.88f),
                ambSky = new Color(0.64f, 0.8f, 0.78f), ambEq = new Color(0.72f, 0.74f, 0.64f), ambGnd = new Color(0.34f, 0.44f, 0.28f), accent = new Color(0.18f, 0.68f, 0.28f) };
            case "M06": return new BiomeDef { sky = "Sky_04_Crepusculo_Magico_Tatacoa", liquid = null, saltarina = "Saltarina_Geiser",
                surface = new[] { "road_asfalto_colombia_2k", "road_arena_2k", "road_tierra_2k", "road_arena_2k" },
                surfaceName = new[] { "Road_ASFALTO", "Road_DUNAS", "Road_CAÑON_ROJO", "Road_DESIERTO" },
                acts = new[] { "OBSERVATORIO", "LOS HOYOS GRISES", "CAÑÓN DEL CUZCO", "ESTATUAS DE SAN AGUSTÍN" },
                trail = "LABERINTO DE CÁRCAVAS", jump = "SALTO DEL CAÑÓN",
                sun = new Color(1f, 0.74f, 0.52f), sunEuler = new Vector3(16f, 250f, 0f), fog = new Color(0.98f, 0.56f, 0.42f),
                ambSky = new Color(0.58f, 0.52f, 0.76f), ambEq = new Color(0.76f, 0.56f, 0.46f), ambGnd = new Color(0.42f, 0.28f, 0.22f), accent = new Color(0.92f, 0.42f, 0.16f) };
            case "M07": return new BiomeDef { sky = "Sky_01_Amanecer_Andino_Dorado", liquid = "water", saltarina = "Saltarina_Hongo",
                surface = new[] { "wood_planks_2k", "road_tierra_2k", "granite_penol_2k", "wood_planks_2k" },
                surfaceName = new[] { "Road_PALAFITO", "Road_TROCHA", "Road_TEPUY", "Road_MALECON" },
                acts = new[] { "MALECÓN DE LETICIA", "TROCHA DEL JAGUAR", "TEPUYES DE CHIRIBIQUETE", "RÍO AMAZONAS" },
                trail = "TROCHA AMAZÓNICA", jump = "SALTO DEL AMAZONAS",
                sun = new Color(1f, 0.94f, 0.8f), sunEuler = new Vector3(40f, 185f, 0f), fog = new Color(0.84f, 0.94f, 0.86f),
                ambSky = new Color(0.54f, 0.74f, 0.62f), ambEq = new Color(0.58f, 0.68f, 0.52f), ambGnd = new Color(0.26f, 0.36f, 0.22f), accent = new Color(0.16f, 0.92f, 0.74f), fogEnd = 900f };
            case "M08": return new BiomeDef { sky = "Sky_05_Noche_Estrellada_Neon", liquid = null, saltarina = "Saltarina_Toldo",
                surface = new[] { "road_asfalto_colombia_2k", "cobblestone_2k", "granite_penol_2k", "road_asfalto_colombia_2k" },
                surfaceName = new[] { "Road_ASFALTO", "Road_ADOQUIN", "Road_CONCRETO", "Road_AUTOPISTA" },
                acts = new[] { "AVENIDA EL POBLADO", "ESCALERAS DE LA 13", "METROCABLE", "FERIA DE LAS FLORES" },
                trail = "GRAFITITOUR", jump = "SALTO DE LOS TECHOS",
                sun = new Color(0.84f, 0.9f, 1f), sunEuler = new Vector3(26f, 220f, 0f), fog = new Color(0.4f, 0.18f, 0.46f),
                ambSky = new Color(0.4f, 0.38f, 0.64f), ambEq = new Color(0.48f, 0.4f, 0.56f), ambGnd = new Color(0.26f, 0.22f, 0.32f), accent = new Color(0.12f, 0.92f, 1f), fogEnd = 950f };
            case "M09": return new BiomeDef { sky = "Sky_05_Noche_Estrellada_Neon", liquid = null, saltarina = "Saltarina_Geiser",
                surface = new[] { "cobblestone_2k", "road_halita_sal_2k", "granite_penol_2k", "road_halita_sal_2k" },
                surfaceName = new[] { "Road_ADOQUIN", "Road_HALITA", "Road_GALERIA", "Road_SALMUERA" },
                acts = new[] { "PLAZA DE ZIPAQUIRÁ", "CATEDRAL DE SAL", "MINAS DE MUZO", "SANTUARIO DE LAS LAJAS" },
                trail = "GALERÍA DE SAL", jump = "SALTO DEL GUÁITARA",
                sun = new Color(0.86f, 0.94f, 1f), sunEuler = new Vector3(26f, 200f, 0f), fog = new Color(0.3f, 0.2f, 0.56f),
                ambSky = new Color(0.44f, 0.38f, 0.7f), ambEq = new Color(0.4f, 0.54f, 0.6f), ambGnd = new Color(0.24f, 0.2f, 0.34f), accent = new Color(0.16f, 0.96f, 0.64f), fogEnd = 900f };
            default: return new BiomeDef { sky = "Sky_03_Atardecer_Llanero_Caribe", liquid = "water", saltarina = "Saltarina_Tambor",
                surface = new[] { "road_tierra_2k", "road_arena_2k", "wood_planks_2k", "road_tierra_2k" },
                surfaceName = new[] { "Road_TIERRA", "Road_DESIERTO", "Road_MUELLE", "Road_LLANO" },
                acts = new[] { "LLANOS DEL ORINOCO", "CABO DE LA VELA", "PUERTO DE LA GUAJIRA", "CARNAVAL DE BARRANQUILLA" },
                trail = "TROCHA LLANERA", jump = "SALTO DEL PILÓN DE AZÚCAR",
                sun = new Color(1f, 0.8f, 0.56f), sunEuler = new Vector3(38f, 240f, 0f), fog = new Color(0.96f, 0.9f, 0.76f),
                ambSky = new Color(0.78f, 0.68f, 0.82f), ambEq = new Color(0.86f, 0.7f, 0.54f), ambGnd = new Color(0.54f, 0.42f, 0.3f), accent = new Color(0.98f, 0.22f, 0.68f) };
        }
    }

    // Audit access (Dev/TrackAudit.cs): the exact surface frame of the circuit
    public int SampleCount => pos.Count;
    public Vector3 SurfacePoint(int i, float lateral) => At(i, lateral, 0f);
    public float SampleDistance(int i) => dist[((i % pos.Count) + pos.Count) % pos.Count];
    public float VergeEdge => W2;

    BiomeDef biomeDef;
    /// Names of the four acts of the lap (intro card), null for a classic circuit.
    public string[] ActNames => Biome ? BDef.acts : null;
    BiomeDef BDef => biomeDef ?? (biomeDef = Def(BiomeId));

    // ── Kit access ─────────────────────────────────────────────
    GameObject[] kit;          // kit[1..80] = P01..P80
    GameObject KitPrefab(int p)
    {
        if (kit == null)
        {
            kit = new GameObject[81];
            foreach (var g in Resources.LoadAll<GameObject>(KitRoot + biome))
            {
                int at = g.name.IndexOf("_P");
                if (at >= 0 && at + 4 <= g.name.Length && int.TryParse(g.name.Substring(at + 2, 2), out int n) && n >= 1 && n <= 80) kit[n] = g;
            }
        }
        return p >= 1 && p <= 80 ? kit[p] : null;
    }

    /// Resources path of a kit model (for PropLib, which scales by bounds).
    string KitPath(int p) { var g = KitPrefab(p); return g != null ? KitRoot + biome + "/" + g.name : null; }

    /// Kit model at its native size (pivot on the ground). Solid ones (buildings, trees, statues,
    /// rocks, stands...) get box colliders from their mesh bounds (layer 7) so karts never drive
    /// through them; trees only at the trunk. Arches over the road, sky and grass stay ghosts.
    GameObject KitSpawn(int p, Transform parent, Vector3 at, Quaternion rot, float scale)
    {
        var prefab = KitPrefab(p);
        if (prefab == null) return null;
        var go = Instantiate(prefab, at, rot, parent);
        go.transform.localScale = prefab.transform.localScale * scale;
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
        if (Grounded(p) && !SinkToTerrain(go, at, p))
        { Destroy(go); return null; }
        if (SolidProp(p))
        {
            bool trunk = p >= 12 && p <= 18;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || mf.gameObject.name.StartsWith("FX_")) continue;
                var b = mf.sharedMesh.bounds;
                var box = mf.gameObject.AddComponent<BoxCollider>();
                if (trunk) { box.center = new Vector3(b.center.x, b.min.y + b.size.y * 0.3f, b.center.z); box.size = new Vector3(b.size.x * 0.22f, b.size.y * 0.6f, b.size.z * 0.22f); }
                else { box.center = b.center; box.size = b.size; }
                mf.gameObject.layer = 7;
            }
            // nothing solid may reach the drivable area (road + verges), whatever its real shape / scale
            Physics.SyncTransforms();
            foreach (var box in go.GetComponentsInChildren<BoxCollider>())
            {
                Bounds b = box.bounds;
                float roadY = NearestRoadY(b.center);
                if (b.max.y < roadY - 1f || b.min.y > roadY + 3.5f) continue;     // under the road / high overhead
                // the real (rotated) footprint: corners, edge midpoints and centre, tested at kart height
                Transform bt = box.transform; Vector3 c0 = box.center, hs = box.size * 0.5f;
                for (int gx = -2; gx <= 2; gx++)
                for (int gz = -2; gz <= 2; gz++)
                {
                    Vector3 q = bt.TransformPoint(c0 + new Vector3(hs.x * gx * 0.5f, 0f, hs.z * gz * 0.5f));
                    q.y = roadY + 0.8f;
                    if (InDrivable(q)) { Destroy(go); return null; }
                }
            }
        }
        return go;
    }

    // Props that stand on the ground (not the sky, arches over the road, the tunnel, piers, bridges)
    static bool Grounded(int p) => !(p == 2 || p == 3 || p == 26 || p == 31 || p == 54 || p == 57 || p == 58 || p == 65 || p == 68 || p == 70 || p == 71 || p == 73 || p == 77 || p == 78 || p == 79 || p == 1);

    Collider terrainCol;

    /// Puts a ground prop on the real terrain (lowest point under its footprint, a little sunk):
    /// props were placed at road height and floated where the ground drops beside the road.
    /// Roadside props (fences, torches) over a deep dip are dropped instead (false).
    bool SinkToTerrain(GameObject go, Vector3 at, int p)
    {
        if (terrainCol == null) return true;
        float r = 0f;
        foreach (var rd in go.GetComponentsInChildren<Renderer>()) r = Mathf.Max(r, Mathf.Min(rd.bounds.extents.x, rd.bounds.extents.z));
        r = Mathf.Min(r * 0.6f, 6f);
        float lowest = float.MaxValue;
        foreach (var o in new[] { Vector3.zero, new Vector3(r, 0, 0), new Vector3(-r, 0, 0), new Vector3(0, 0, r), new Vector3(0, 0, -r) })
            if (terrainCol.Raycast(new Ray(at + o + Vector3.up * 60f, Vector3.down), out RaycastHit h, 200f)) lowest = Mathf.Min(lowest, h.point.y);
        if (lowest == float.MaxValue) return true;
        bool roadside = !FarFromRoadXZ(at, W2 + wallThickness + 6f);
        if (roadside && (p == 49 || p == 50 || p == 74) && at.y - lowest > 2f) return false;
        Vector3 pp = go.transform.position;
        pp.y = lowest - 0.15f;
        go.transform.position = pp;
        return true;
    }

    bool FarFromRoadXZ(Vector3 q, float r)
    {
        for (int j = 0; j < pos.Count; j += 2) { float dx = pos[j].x - q.x, dz = pos[j].z - q.z; if (dx * dx + dz * dz < r * r) return false; }
        return true;
    }

    /// Point within the drivable width (road + kerbs + verges) of any part of the lap, at road height.
    bool InDrivable(Vector3 q)
    {
        float r = W2 + 0.3f;
        for (int j = 0; j < pos.Count; j++)
        {
            float dx = pos[j].x - q.x, dz = pos[j].z - q.z;
            if (dx * dx + dz * dz < r * r && q.y > pos[j].y - 2f && q.y < pos[j].y + 4f && !InHole(j)) return true;
        }
        return false;
    }

    float NearestRoadY(Vector3 q)
    {
        float best = float.MaxValue, y = q.y;
        for (int j = 0; j < pos.Count; j += 3) { float dx = pos[j].x - q.x, dz = pos[j].z - q.z, d = dx * dx + dz * dz; if (d < best) { best = d; y = pos[j].y; } }
        return y;
    }

    // Never anything the road goes THROUGH or under: tunnel P54, arches P02 / P03 / P71 / P77, broken bridge P79,
    // garlands P65, viaduct piers P70 (a box collider would close the road)
    static bool SolidProp(int p) =>
        p == 1 || (p >= 4 && p <= 18) || (p >= 27 && p <= 30) || p == 32 || (p >= 35 && p <= 38) || p == 40 || (p >= 41 && p <= 45) || (p >= 47 && p <= 53) || p == 55 || p == 56
        || p == 64 || p == 66 || p == 67 || p == 69 || p == 72 || p == 73 || p == 74 || p == 75 || p == 76;

    /// Too close to the shortcut or the saltarina route (their props would block the way).
    bool NearCut(Vector3 p, float r)
    {
        bool Seg(Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a; ab.y = 0f; Vector3 ap = p - a; ap.y = 0f;
            float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(1f, ab.sqrMagnitude));
            return (ap - ab * t).sqrMagnitude < r * r;
        }
        return (HasShortcut && Seg(ShortcutStart, ShortcutEnd)) || (HasBounceRoute && Seg(BounceStart, BounceEnd));
    }

    static Material KitMat(string name)
    {
        var m = Resources.Load<Material>(KitMats + name);
        return m;
    }

    /// Surface material of an act (the shared kit material, tiled for the road strip UVs).
    Material SurfaceMat(int act)
    {
        var src = KitMat("M_Track2K_" + BDef.surface[act]);
        if (src == null) return null;
        var m = new Material(src) { name = src.name + " (" + trackName + ")" };
        return m;
    }

    // ── Acts / edges ───────────────────────────────────────────
    int ActOf(int i)
    {
        int m = pos.Count; i = ((i % m) + m) % m;
        return Mathf.Clamp(Mathf.FloorToInt(i * 4f / m), 0, 3);
    }

    /// Acts 2 and 3 (lap 25–75%): no painted walls / kerbs, the world frames the road.
    bool NaturalEdge(int i)
    {
        if (!Biome) return false;
        int a = ActOf(i);
        return a == 1 || a == 2 || InUnderwater(i);
    }

    void BiomeMaterials(ref Material road, ref Material kerb, ref Material verge, ref Material wall, ref Material earth, ref Material grass)
    {
        string id = BiomeId;
        var k = KitMat(id + "_Kerb"); if (k != null) kerb = k;
        var w = KitMat(id + "_Wall"); if (w != null) wall = w;
        var v = KitMat(id + "_Verge2K"); if (v != null) verge = v;
        var g = KitMat(id + "_Ground2K");
        if (g != null)
        {
            grass = new Material(g) { name = g.name + " (terrain)" };
            grass.SetTextureScale("_BaseMap", Vector2.one);
            if (grass.HasProperty("_BumpMap")) grass.SetTextureScale("_BumpMap", Vector2.one);
            earth = grass;
        }
        var r = SurfaceMat(0); if (r != null) road = r;
    }

    // ── River ford (VADO): 36 m of shallow water across the road in act 2 or 3 ──
    int fordA = -1, fordB = -1;
    bool InFord(int i) { if (fordA < 0) return false; int m = pos.Count; i = ((i % m) + m) % m; return Within(i, fordA, fordB); }

    void PlanFord()
    {
        fordA = fordB = -1;
        if (!Biome || !Sig.ford) return;      // river maps only (Caño Cristales, Cocora, Amazonas)
        int m = pos.Count, len = Mathf.RoundToInt(36f / sampleStep);
        float best = float.MaxValue;
        for (int s = m / 4 + 10; s < 3 * m / 4 - len - 10; s += 2)
        {
            if (InUnderwater(s) || InUnderwater(s + len) || InAdventure(s, 14) || InAdventure(s + len, 14) || NearRamp(s / (float)m, 0.035f) || NearRamp((s + len) / (float)m, 0.035f)) continue;
            float turn = Vector3.Angle(Flat(fwd[s]), Flat(fwd[(s + len) % m])) + Mathf.Abs(pos[s].y - pos[(s + len) % m].y) * 4f;
            float score = turn + Mathf.Abs(s / (float)m - 0.55f) * 30f;
            if (score < best) { best = score; fordA = s; fordB = s + len; }
        }
    }

    void BuildFord(Material surface)
    {
        if (fordA < 0) return;
        var water = WaterMaterial();
        water.SetFloat("_FoamWidth", 0.14f); water.SetFloat("_Clarity", 0.5f); water.SetFloat("_DepthMid", 0.22f); water.SetFloat("_DepthDeep", 1f);
        Vector3 across = Flat(rgt[(fordA + fordB) / 2 % pos.Count]);      // the river runs across the road
        water.SetVector("_Flow", new Vector4(across.x, across.z, 0f, 0f) * 0.09f);
        // visual sheet of water a hand above the road, wall to wall (no collider: the riverbed is the road)
        var mesh = Strip(-W2 + 0.2f, 0.18f, W2 - 0.2f, 0.18f, 12f, i => !InFord(i) || !InFord(i + 1));
        var go = new GameObject("FX_Ford_Water");
        go.transform.SetParent(geo, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = water;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Gate(geo, fordA - 6, "VADO DEL RÍO");
    }

    /// Road strip split per act, each with its own surface (full speed everywhere). Every act sits
    /// at exactly the same height and natural acts keep the kerb geometry (in the act's surface):
    /// no step anywhere between two pieces, so no speed cut / little hops at the joins.
    void BuildBiomeRoad(System.Func<int, bool> offRoad)
    {
        float w = roadHalfWidth, k = kerbWidth;
        for (int a = 0; a < 4; a++)
        {
            int act = a;
            var mat = SurfaceMat(act);
            System.Func<int, bool> skip = i => offRoad(i) || ActOf(i) != act || InFord(i);
            // two halves: a vertex line down the middle halves the facet twist of banked, climbing stretches
            Part(BDef.surfaceName[act], Strip(-w, 0f, 0f, 0f, 16f, skip), mat, 0);
            Part(BDef.surfaceName[act], Strip(0f, 0f, w, 0f, 16f, skip), mat, 0);
            if (act != 1 && act != 2) continue;
            Part(BDef.surfaceName[act] + "_L", Strip(-w - k, 0.04f, -w, 0f, 16f, skip), mat, 0);
            Part(BDef.surfaceName[act] + "_R", Strip(w, 0f, w + k, 0.04f, 16f, skip), mat, 0);
        }
        if (fordA >= 0)
        {
            // the riverbed: same height as the road (no step), its own name so the karts feel the water
            System.Func<int, bool> notFord = i => offRoad(i) || !InFord(i);
            var bed = SurfaceMat(ActOf(fordA));
            Part("Road_VADO", Strip(-w, 0f, 0f, 0f, 16f, notFord), bed, 0);
            Part("Road_VADO", Strip(0f, 0f, w, 0f, 16f, notFord), bed, 0);
        }
    }

    /// Invisible walls where the painted ones were removed (keeps karts in, AI wall sensors work).
    void BuildNaturalWalls(Material wallMat)
    {
        foreach (int side in new[] { -1, 1 })
        {
            int sd = side;
            System.Func<int, bool> skip = i => !NaturalEdge(i) || InTrail(i) || InHole(i) || InGap(i, sd) || InBounceMouth(i, sd);
            var inv = Part("Wall_nat_" + (side < 0 ? "L" : "R"),
                side < 0 ? Strip(-W2, wallHeight + 1.4f, -W2, -0.06f, 6f, skip) : Strip(W2, -0.06f, W2, wallHeight + 1.4f, 6f, skip), wallMat, 7);
            inv.GetComponent<MeshRenderer>().enabled = false;
        }
    }

    // ── Sculpted terrain ───────────────────────────────────────
    /// Heightfield under the circuit: hills carry the climbs, valleys between parts of the lap,
    /// rolling foothills outside. Never above the road (clamped near every sample).
    void BiomeTerrain(Material mat)
    {
        Vector3 c = Vector3.zero;
        foreach (var p in pos) c += p;
        c /= pos.Count;
        float size = groundSize; int cells = Mathf.Clamp(Mathf.RoundToInt(size * 2f / 5.5f), 300, 400);   // ≤ ~5.5 m cells: coarser let the slopes cut the road edges
        float cell = size * 2f / cells, uvScale = 1f / 14f;
        float edge = W2 + wallThickness;
        int m = pos.Count, stride = 3;
        var sx = new float[(m + stride - 1) / stride]; var sz = new float[sx.Length]; var sy = new float[sx.Length];
        var rx = new float[sx.Length]; var ry = new float[sx.Length]; var rz = new float[sx.Length];
        for (int s = 0, i = 0; i < m; i += stride, s++) { sx[s] = pos[i].x; sz[s] = pos[i].z; sy[s] = pos[i].y; rx[s] = rgt[i].x; ry[s] = rgt[i].y; rz[s] = rgt[i].z; }
        var rng = new System.Random(seed * 17 + 3);
        float ox = (float)rng.NextDouble() * 100f, oz = (float)rng.NextDouble() * 100f;
        // 3–4 km laps: bucket the samples (40 m cells) and only look at the ones within 160 m of a vertex
        const float bucket = 40f; const int reach = 4;
        int bn = Mathf.CeilToInt(size * 2f / bucket) + 1;
        var buckets = new List<int>[bn * bn];
        for (int q = 0; q < sx.Length; q++)
        {
            int bx = Mathf.Clamp((int)((sx[q] - c.x + size) / bucket), 0, bn - 1), bz = Mathf.Clamp((int)((sz[q] - c.z + size) / bucket), 0, bn - 1);
            (buckets[bz * bn + bx] ??= new List<int>()).Add(q);
        }

        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        for (int z = 0; z <= cells; z++)
        for (int x = 0; x <= cells; x++)
        {
            float wx = c.x - size + x * cell, wz = c.z - size + z * cell;
            float best = 220f, nearH = GroundY, cap = float.MaxValue, hill = BDef.liquid != null ? float.MinValue : GroundY, nearDive = 400f;
            int vbx = (int)((wx - c.x + size) / bucket), vbz = (int)((wz - c.z + size) / bucket);
            for (int bz2 = Mathf.Max(0, vbz - reach); bz2 <= Mathf.Min(bn - 1, vbz + reach); bz2++)
            for (int bx2 = Mathf.Max(0, vbx - reach); bx2 <= Mathf.Min(bn - 1, vbx + reach); bx2++)
            {
            var list = buckets[bz2 * bn + bx2];
            if (list == null) continue;
            foreach (int s in list)
            {
                float dx = sx[s] - wx, dz = sz[s] - wz;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < best) { best = d; nearH = sy[s]; }
                if (d < nearDive && InUnderwater(s * stride)) nearDive = d;
                // height of the (banked) road surface on this side: the low inside edge of a banked corner
                float lat = -(dx * rx[s] + dz * rz[s]);
                float ryS = sy[s] + ry[s] * Mathf.Clamp(lat, -edge, edge) - Mathf.Abs(ry[s]) * 0.8f;
                // shoulders of the road: the ground follows the road down at ~25°
                float shoulder = ryS - 0.75f - Mathf.Max(0f, d - edge - 3f) * (BDef.liquid != null ? 0.3f : 0.45f);
                if (shoulder > hill) hill = shoulder;
                // keep-out cone around the whole road: always well below it, rising gently away from it
                cap = Mathf.Min(cap, d < edge + 3f ? ryS - 1.7f : ryS - 1.7f + (d - edge - 3f) * 0.5f);
            }
            }
            // rolling foothills away from the circuit
            float far = Mathf.Clamp01((best - edge - 30f) / 160f);
            float noise = (Mathf.PerlinNoise(ox + wx * 0.006f, oz + wz * 0.006f) - 0.35f) * 38f + (Mathf.PerlinNoise(ox + wx * 0.02f, oz + wz * 0.02f) - 0.5f) * 7f;
            // lakes / lava fields: basins sink away from the road, a firm bank of ground along it
            // deep enough for the water to go from turquoise to teal; a wide bowl around the underwater dive
            float floor = BDef.liquid != null ? Mathf.Lerp(GroundY, GroundY - 9f, Mathf.SmoothStep(0f, 1f, (best - edge - 10f) / 70f)) : GroundY;
            if (BDef.liquid == "water") floor = Mathf.Min(floor, Mathf.Lerp(WaterLevel - 11.5f, GroundY, Mathf.SmoothStep(0f, 1f, (nearDive - edge - 6f) / 130f)));
            float h = Mathf.Max(hill, floor) + Mathf.Max(0f, noise) * far;
            h = Mathf.Min(h, cap);
            h = CarveGaps(wx, wz, h);
            verts.Add(new Vector3(wx - c.x, h - GroundY, wz - c.z));
            uvs.Add(new Vector2(wx, wz) * uvScale);
            if (x < cells && z < cells)
            {
                int i = z * (cells + 1) + x;
                tris.AddRange(new[] { i, i + cells + 1, i + cells + 2, i, i + cells + 2, i + 1 });
            }
        }
        var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        SafeNormals(mesh); mesh.RecalculateBounds();
        var go = Part("GRASS_ground", mesh, TerrainMaterial(mat), 0);
        go.transform.position = new Vector3(c.x, GroundY, c.z);
        terrainCol = go.GetComponent<Collider>();
        Physics.SyncTransforms();
        terrainMesh = mesh; terrainOrigin = go.transform.position; terrainSize = size; terrainCells = cells;
        var r = go.GetComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    Mesh terrainMesh; Vector3 terrainOrigin; float terrainSize; int terrainCells;

    /// Terrain height at a world point (bilinear on the heightfield), GroundY outside it.
    float TerrainY(Vector3 p)
    {
        if (terrainMesh == null) return GroundY;
        float cell = terrainSize * 2f / terrainCells;
        float fx = (p.x - terrainOrigin.x + terrainSize) / cell, fz = (p.z - terrainOrigin.z + terrainSize) / cell;
        if (fx < 0 || fz < 0 || fx >= terrainCells || fz >= terrainCells) return GroundY;
        if (terrainHeights == null) terrainHeights = terrainMesh.vertices;
        int x = (int)fx, z = (int)fz; float tx = fx - x, tz = fz - z;
        int n = terrainCells + 1;
        float h00 = terrainHeights[z * n + x].y, h10 = terrainHeights[z * n + x + 1].y, h01 = terrainHeights[(z + 1) * n + x].y, h11 = terrainHeights[(z + 1) * n + x + 1].y;
        return terrainOrigin.y + Mathf.Lerp(Mathf.Lerp(h00, h10, tx), Mathf.Lerp(h01, h11, tx), tz);
    }
    Vector3[] terrainHeights;

    Vector3 OnTerrain(Vector3 p) { p.y = TerrainY(p); return p; }

    // ── Water / lava around the world ──────────────────────────
    /// Below the banks along the road (GroundY = road level - 1.2): only the sunken basins are wet.
    float WaterLevel => GroundY - 0.9f;
    void BiomeLiquid()
    {
        if (BDef.liquid == null) return;
        Vector3 c = Vector3.zero; foreach (var p in pos) c += p; c /= pos.Count;
        float size = 3000f;
        var mesh = new Mesh();
        mesh.vertices = new[] { new Vector3(-size, 0, -size), new Vector3(size, 0, -size), new Vector3(-size, 0, size), new Vector3(size, 0, size) };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        SafeNormals(mesh);
        // named Water_*: a kart that falls in is rescued by the drone (lava too)
        var go = new GameObject(BDef.liquid == "lava" ? "Water_Lava" : "Water_Lake");
        go.transform.SetParent(geo, false);
        go.transform.position = new Vector3(c.x, WaterLevel, c.z);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var wr = go.AddComponent<MeshRenderer>();
        wr.sharedMaterial = BDef.liquid == "lava" ? LavaMaterial() : WaterMaterial();
        wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (BDef.liquid == "lava")
        {
            // lava is a solid, burning floor (VehicleController: crash + pop + drone)
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -0.3f, 0f);
            box.size = new Vector3(size * 2f, 0.6f, size * 2f);
        }
        // water is a VOLUME: the road can dive under it (VehicleController.underwater = buoyancy, bubbles,
        // camera fog); a kart that falls in sinks to the basin floor (GRASS_ground) and the drone fetches it.
        // The shader draws both faces, so it reads as a surface from below too.
    }

    // ── Mood ───────────────────────────────────────────────────
    void BiomeMood()
    {
        var d = BDef;
        var sun = RenderSettings.sun != null ? RenderSettings.sun : FindAnyObjectByType<Light>();
        if (sun != null && sun.type == LightType.Directional)
        {
            sun.transform.rotation = Quaternion.Euler(d.sunEuler);
            sun.color = d.sun;
            sun.intensity = 1.3f;
        }
        // painted skies from Blender nodes (Blender/kw_skies.py); the kit's as fallback
        var sky = Resources.Load<Material>("Skies/KW_Sky_" + BiomeId);
        if (sky == null) sky = KitMat("Skyboxes/" + d.sky);
        if (sky != null) RenderSettings.skybox = sky;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = d.fog;
        RenderSettings.fogStartDistance = d.fogStart;
        RenderSettings.fogEndDistance = d.fogEnd;
        DynamicGI.UpdateEnvironment();
        SetAmbient(d.ambSky, d.ambEq, d.ambGnd);
        foreach (var cam in Camera.allCameras) if (cam.farClipPlane < 2400f) cam.farClipPlane = 2400f;
    }

    // ════════════════════════════════════════════════════════════
    //  The world (kit props)
    // ════════════════════════════════════════════════════════════
    void BuildBiomeWorld()
    {
        var root = new GameObject("Biome " + biome).transform;
        root.SetParent(geo, false);
        var rng = new System.Random(seed * 101 + 7);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        int m = pos.Count;
        float edge = W2 + wallThickness;
        Quaternion Yaw(Vector3 dir) => Quaternion.LookRotation(Flat(dir), Vector3.up);
        Quaternion RandYaw() => Quaternion.Euler(0f, R(0f, 360f), 0f);

        // A prop's inner edge (depth towards the road) and both ends stay outside every part of the drivable area
        bool Footprint(Vector3 pivot, Vector3 toRoad, Vector3 along, float depth, float halfLen)
        {
            toRoad.y = 0f; toRoad.Normalize(); along.y = 0f; along.Normalize();
            Vector3 inner = pivot + toRoad * depth;
            foreach (var q in new[] { inner, inner + along * halfLen, inner - along * halfLen, pivot + along * halfLen, pivot - along * halfLen })
                if (!Free(q, W2 + 0.6f)) return false;
            return true;
        }

        bool Free(Vector3 p, float clearance)
        {
            if (NearCut(p, 10f)) return false;
            float sq = clearance * clearance;
            for (int j = 0; j < m; j += 2) { float dx = pos[j].x - p.x, dz = pos[j].z - p.z; if (dx * dx + dz * dz < sq) return false; }
            return true;
        }
        var taken = new List<Vector4>();      // xz + radius of big props already placed
        bool Room(Vector3 p, float r)
        {
            foreach (var t in taken) { float dx = t.x - p.x, dz = t.z - p.z; if (dx * dx + dz * dz < (t.w + r) * (t.w + r)) return false; }
            return true;
        }
        void Take(Vector3 p, float r) => taken.Add(new Vector4(p.x, 0f, p.z, r));

        Vector3 centre = Vector3.zero; foreach (var p in pos) centre += p; centre /= m;

        // 1. Infield: the hero landmark (P01) inside the crater / caldera (P73), the biggest free spot
        Vector3 best = centre; float bestClear = 0f;
        for (int gx = -12; gx <= 12; gx++)
        for (int gz = -12; gz <= 12; gz++)
        {
            Vector3 p = centre + new Vector3(gx * 14f, 0f, gz * 14f);
            if (!InsideLap(p)) continue;
            float d = float.MaxValue;
            for (int j = 0; j < m; j += 3) { float dx = pos[j].x - p.x, dz = pos[j].z - p.z; d = Mathf.Min(d, dx * dx + dz * dz); }
            d = Mathf.Sqrt(d);
            if (d > bestClear) { bestClear = d; best = p; }
        }
        float craterScale = Mathf.Clamp((bestClear - edge - 4f) / 31f, 0.6f, 1.6f);
        Vector3 cp = OnTerrain(best);
        GameObject crater = null;
        for (int tries = 0; tries < 6 && Sig.crater; tries++)      // the caldera only on the volcano (Nov 2026: not on every map)
        {
            if (FarFromRoadXZ(cp, 31f * craterScale + W2 + 1f)) crater = KitSpawn(73, root, cp - Vector3.up * 0.8f, RandYaw(), craterScale);
            if (crater != null) break;
            craterScale *= 0.85f;     // too big for the infield: smaller until it clears the road
        }
        var hero = KitSpawn(1, root, cp + Vector3.up * 0.3f, Yaw(pos[0] - cp), Mathf.Clamp(craterScale * 1.25f, 0.9f, 2f));
        if (NearCut(cp, 31f * craterScale + 8f))       // the shortcut / saltarinas cross the infield: no walls there
            foreach (var g in new[] { crater, hero }) if (g != null) foreach (var c in g.GetComponentsInChildren<Collider>()) Destroy(c);
        Take(cp, 31f * craterScale);
        for (int k = 0; k < 5; k++)
        {
            float a = k / 5f * Mathf.PI * 2f + 0.4f;
            Vector3 p = cp + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (31f * craterScale + 9f);
            if (Free(p, edge + 8f) && Room(p, 6f)) { KitSpawn(k % 2 == 0 ? 55 : 76, root, OnTerrain(p) - Vector3.up * 0.5f, Yaw(cp - p), R(0.8f, 1.1f)); Take(p, 8f); }
        }

        // 2. Mountain rings: hero peaks (P51) 120–260 m out, cordillera (P52) on the horizon
        Vector3 lapExt = Vector3.zero;
        foreach (var p in pos) lapExt = Vector3.Max(lapExt, new Vector3(Mathf.Abs(p.x - centre.x), 0f, Mathf.Abs(p.z - centre.z)));
        float lapR = Mathf.Max(lapExt.x, lapExt.z);
        for (int k = 0; k < 16; k++)
        {
            float a = k / 16f * Mathf.PI * 2f + R(-0.08f, 0.08f);
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 p = centre + dir * (lapR + R(70f, 140f));
            for (int g = 0; g < 6 && !Free(p, edge + 45f); g++) p += dir * 30f;
            if (!Sig.mountains) continue;      // Cartagena: the Caribbean on the horizon
            KitSpawn(51, root, OnTerrain(p) - Vector3.up * 3f, Yaw(-dir), R(1.4f, 2.3f));
            Vector3 q = centre + new Vector3(Mathf.Cos(a + 0.2f), 0f, Mathf.Sin(a + 0.2f)) * (lapR + R(330f, 430f));
            KitSpawn(52, root, new Vector3(q.x, GroundY - 4f, q.z), Yaw(centre - q), R(2.4f, 3.2f));
        }

        // 3. Under the road: viaduct piers (P70) where it flies over the ground; berms (P69) on natural edges
        for (int i = 0; i < m; i += 7)
        {
            if (InHole(i)) continue;
            Vector3 under = OnTerrain(pos[i]);
            float clear = pos[i].y - under.y;
            if (clear > 4f)
            {
                float ys = Mathf.Clamp((clear + 2.5f) / 18f, 0.25f, 3f);
                var pier = KitSpawn(70, root, new Vector3(pos[i].x, pos[i].y - 18f * ys - 0.3f, pos[i].z), Yaw(fwd[i]), 1f);
                if (pier != null) pier.transform.localScale = new Vector3(1.1f, ys, 1f);
            }
        }
        for (int i = 0; i < m; i += 9)
        {
            if (!NaturalEdge(i) || InTrail(i) || InAdventure(i, 6)) continue;
            foreach (int side in new[] { -1, 1 })
            {
                if (InGap(i, side)) continue;
                // P69 slopes 7 m towards the road from its pivot (and is 21.6 m long): pivot far enough out,
                // and both inner corners clear of every part of the lap (tight bends, other stretches)
                Vector3 p = pos[i] + rgt[i] * side * (W2 + 8.4f);
                if (!Free(p, W2 + 6f) || !Footprint(p, -rgt[i] * side, Flat(fwd[i]), 7.6f, 11.5f)) continue;
                p.y = Mathf.Min(pos[i].y - 0.4f, TerrainY(p) + 0.2f);
                var rot = Yaw(fwd[i]) * Quaternion.Euler(0f, side < 0 ? 180f : 0f, 0f);
                if ((i / 9) % 3 != 2) KitSpawn(69, root, p, rot, R(0.85f, 1.05f));
                else KitSpawn(12 + rng.Next(7), root, p, RandYaw(), R(1f, 1.5f));
                Vector3 torch = pos[i] + rgt[i] * side * (W2 + 2.2f) - up[i] * 0.05f;
                if ((i / 9) % 4 == 0 && Footprint(torch, -rgt[i] * side, Flat(fwd[i]), 1.3f, 0.6f)) KitSpawn(49, root, torch, Yaw(-rgt[i] * side), 1f);     // torches light the way
            }
        }
        // Painted acts: fences (P50) and sponsor walls (P74) behind the walls on straights
        for (int i = 6; i < m; i += 8)
        {
            if (NaturalEdge(i) || InAdventure(i, 6) || i < m / 30) continue;
            foreach (int side in new[] { -1, 1 })
            {
                if (InGap(i, side) || (side > 0 && i < m / 4 && Pit != null)) continue;
                Vector3 p = OnGround(i, side * (edge + 2.2f)); p.y = pos[i].y - 0.2f;
                if (!Free(p, edge)) continue;
                if ((i / 8) % 5 == 0) KitSpawn(74, root, p + rgt[i] * side * 2f, Yaw(fwd[i]), 1f);
                else KitSpawn(50, root, p, Yaw(rgt[i]), 1f);
            }
        }

        // 4. Canyon / gorge walls (P72, P53) framing the climb of act 2, natural arch (P71), tunnel (P54) in act 3
        for (int i = m / 4 + 6; i < m / 2 && Sig.canyon; i += 11)
        {
            if (InAdventure(i, 10) || InUnderwater(i)) continue;
            foreach (int side in new[] { -1, 1 })
            {
                if (InGap(i, side)) continue;
                bool cliffKind = (i / 11 + side) % 3 == 0;
                // P72 reaches 11 m towards the road from its pivot (P53 4 m): never into the verges
                Vector3 p = pos[i] + rgt[i] * side * (edge + (cliffKind ? 6f : 12.5f));
                float cs = R(0.95f, 1.2f);
                if (!Free(p, edge + 4f) || !Room(p, 6f) || !Footprint(p, -rgt[i] * side, Flat(fwd[i]), (cliffKind ? 4.7f : 11f) * cs, (cliffKind ? 12.4f : 17.3f) * cs)) continue;
                p.y = Mathf.Min(pos[i].y - 1.5f, TerrainY(p));
                bool cliff = cliffKind;
                var rot = cliff ? Yaw(-rgt[i] * side) : Yaw(fwd[i]) * Quaternion.Euler(0f, side < 0 ? 180f : 0f, 0f);
                KitSpawn(cliff ? 53 : 72, root, p, rot, cs);
            }
        }
        int archAt = StraightestIn(m / 4 + 10, m / 2 - 10);
        if (archAt >= 0 && Sig.natArch) { KitSpawn(71, root, pos[archAt] - up[archAt] * 0.4f, Yaw(fwd[archAt]), (edge * 2f + 6f) / 38f); }
        // tunnels only where they belong (El Peñol, the fort wall, the glacier, three salt-mine galleries)
        for (int tn = 0; tn < Sig.tunnels; tn++)
        {
            int win = m / 2 / Sig.tunnels;
            int tunnelAt = StraightestIn(m / 4 + tn * win + 8, m / 4 + (tn + 1) * win - 8);
            if (tunnelAt < 0 || InUnderwater(tunnelAt)) continue;
            for (int k = -1; k <= 1; k++)
            {
                int i = (tunnelAt + k * 8 + m) % m;
                KitSpawn(54, root, pos[i] - up[i] * 0.3f, Yaw(fwd[i]), (edge * 2f + 4f) / 31f);
            }
        }

        // 5. Start / finish arena: kit arch (P02), portico (P77), stands (P56), jumbotron (P66),
        //    picó (P64), mascot (P67), garlands (P65); village (P75, P04–P11) along act 1
        float span = (edge * 2f + 4f) / 27f;
        KitSpawn(2, root, pos[3 % m] - up[3 % m] * 0.05f, Yaw(fwd[3 % m]), span);
        KitSpawn(77, root, pos[m / 5] - up[m / 5] * 0.05f, Yaw(fwd[m / 5]), span);
        KitSpawn(65, root, pos[m - 22] + up[m - 22] * 6f, Yaw(fwd[m - 22]), span * 1.05f);
        for (int g = 0; g < 4; g++)
        {
            int i = (m - 8 + g * 9) % m;
            Vector3 p = OnGround(i, -(edge + 12f)); p.y = TerrainY(p);
            if (Free(p, edge + 6f)) KitSpawn(56, root, p, Yaw(rgt[i]), 1.25f);
        }
        {
            int i = (m - 40) % m; Vector3 p = OnGround(i, -(edge + 16f)); p.y = TerrainY(p);
            if (Free(p, edge + 6f)) KitSpawn(66, root, p, Yaw(rgt[i] + fwd[i] * 0.4f), 1.2f);
            i = (m - 52) % m; p = OnGround(i, -(edge + 10f)); p.y = TerrainY(p);
            if (Free(p, edge + 5f)) KitSpawn(64, root, p, Yaw(rgt[i]), 1f);
            i = 34 % m; p = OnGround(i, -(edge + 14f)); p.y = TerrainY(p);
            if (Free(p, edge + 6f)) { var masc = KitSpawn(67, root, p, Yaw(rgt[i]), 1.3f); Alive(masc, MarioKartAliveAnimator.AnimKind.CheeringMascot, 1f, 1f); }
        }
        int houses = 0;
        bool city = Sig.houses > 20;      // Cartagena, Comuna 13, Guatapé: streets lined with houses
        for (int i = m / 25; i < (city ? 3 * m / 4 : m / 4) && houses < Sig.houses; i += city ? 5 : 7)
        {
            if (InUnderwater(i) || InAdventure(i, 6)) continue;
            int side = Pit != null && i < m / 5 ? -1 : (i / 7) % 2 == 0 ? -1 : 1;
            Vector3 p = pos[i] + rgt[i] * side * (edge + R(14f, 22f));
            if (!Free(p, edge + 9f) || !Room(p, 7f)) continue;
            p = OnTerrain(p);
            int kind = houses % 5 == 4 ? 75 : 4 + rng.Next(8);
            KitSpawn(kind, root, p, Yaw(-rgt[i] * side), 1f);
            Take(p, kind == 75 ? 13f : 7f); houses++;
        }

        // 6. Wild world: flora groves, grass tufts, wildlife, interactive bits along acts 2–4
        int floraN = Mathf.RoundToInt(260f * Sig.flora * Mathf.Max(1f, length / 1450f));
        for (int k = 0; k < floraN; k++)
        {
            int i = rng.Next(m);
            int side = rng.NextDouble() < 0.5 ? -1 : 1;
            Vector3 p = pos[i] + rgt[i] * side * (edge + R(4f, 70f)) + fwd[i] * R(-5f, 5f);
            if (!Free(p, edge + 3f) || !Room(p, 2f)) continue;
            p = OnTerrain(p);
            if (TerrainY(p) < WaterLevel + 0.3f && BDef.liquid != null) continue;      // under the lake / lava
            int what = k % 13 == 0 ? 26 + rng.Next(7) : k % 5 == 0 ? 19 + rng.Next(7) : 12 + rng.Next(7);
            KitSpawn(what, root, p, RandYaw(), what >= 19 && what <= 25 ? R(1.5f, 3f) : R(0.9f, 1.5f));
        }
        for (int k = 0; k < 6; k++)
        {
            int i = (m / 3 + k * m / 9) % m;
            int side = k % 2 == 0 ? 1 : -1;
            Vector3 p = pos[i] + rgt[i] * side * (edge + R(16f, 30f));
            if (!Free(p, edge + 8f) || !Room(p, 6f)) continue;
            KitSpawn(new[] { 35, 36, 38, 40, 47, 48 }[k], root, OnTerrain(p), Yaw(-rgt[i] * side), 1.1f);
            Take(p, 6f);
        }

        // 7. The sky: balloons (P57), TV blimp (P58), drone cameras (P68), clouds (P78), condor (P26)
        for (int k = 0; k < 5; k++)
        {
            float a = k / 5f * Mathf.PI * 2f;
            Vector3 p = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (lapR * R(0.4f, 0.9f)) + Vector3.up * (pos[0].y + R(38f, 60f));
            Alive(KitSpawn(57, root, p, RandYaw(), R(1.2f, 1.7f)), MarioKartAliveAnimator.AnimKind.SkyBalloon, R(0.7f, 1.2f), R(2f, 4f));
        }
        Alive(KitSpawn(58, root, centre + Vector3.up * (pos[0].y + 75f), Quaternion.identity, 2.2f), MarioKartAliveAnimator.AnimKind.SkyBlimp, 1f, 2f, lapR * 0.7f);
        for (int k = 0; k < 3; k++)
        {
            int i = (k * m / 3 + m / 8) % m;
            Alive(KitSpawn(68, root, pos[i] + rgt[i] * (W2 + 2f) + Vector3.up * 9f, Yaw(-rgt[i]), 1f), MarioKartAliveAnimator.AnimKind.LakituDrone, 1f, 0.6f);
        }
        for (int k = 0; k < 9; k++)
        {
            float a = k / 9f * Mathf.PI * 2f + 0.3f;
            Vector3 p = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (lapR + R(40f, 260f)) + Vector3.up * (pos[0].y + R(55f, 95f));
            Alive(KitSpawn(78, root, p, RandYaw(), R(1.6f, 2.8f)), MarioKartAliveAnimator.AnimKind.DriftCloud, R(0.6f, 1f), 2f, R(15f, 35f));
        }
        for (int k = 0; k < 3; k++)
            Alive(KitSpawn(26, root, centre + Vector3.up * (pos[0].y + R(25f, 40f)), RandYaw(), 2.5f), MarioKartAliveAnimator.AnimKind.SkyBlimp, R(0.8f, 1.4f), 3f, lapR * R(0.3f, 0.6f));

        // Broken-bridge towers (P79) on both lips of the jump gap
        foreach (var j in jumps)
        {
            int a0 = (j.gap0 - 1 + m) % m, a1 = (j.gap1 + 1) % m;
            KitSpawn(79, root, pos[a0] - up[a0] * 0.3f, Yaw(fwd[a0]), (edge * 2f + 2f) / 33f);
            KitSpawn(79, root, pos[a1] - up[a1] * 0.3f, Yaw(-fwd[a1]), (edge * 2f + 2f) / 33f);
        }

        // 8. Act arches: the name of every quarter of the lap
        for (int a = 1; a < 4; a++)
        {
            int i = a * m / 4;
            for (int k = 0; k < 30 && (InAdventure(i, 8) || NearRamp(i / (float)m, 0.02f)); k++) i = (i + 3) % m;
            Gate(root, i, BDef.acts[a]);
        }
    }

    /// Centre line from the control points only (no geometry): menu map + length while browsing
    /// circuits, so picking one never builds its whole world.
    public List<Vector3> PreviewPoints()
    {
        if (previewPts != null) return previewPts;
        previewPts = new List<Vector3>();
        int n = controlPoints.Length;
        for (int i = 0; i < n; i++)
            for (int s = 0; s < 12; s++)
                previewPts.Add(origin + CatmullRom(controlPoints[(i - 1 + n) % n], controlPoints[i], controlPoints[(i + 1) % n], controlPoints[(i + 2) % n], s / 12f));
        PreviewLength = 0f;
        for (int i = 0; i < previewPts.Count; i++) PreviewLength += Vector3.Distance(previewPts[i], previewPts[(i + 1) % previewPts.Count]);
        return previewPts;
    }
    List<Vector3> previewPts;
    public float PreviewLength { get; private set; }

    /// Frees a built biome circuit (hundreds of kit props + terrain) when another one is selected:
    /// a 10-race Grand Prix would otherwise keep every world in memory. Build() makes it again.
    public void Unbuild()
    {
        if (!built) return;
        for (int c = transform.childCount - 1; c >= 0; c--) Destroy(transform.GetChild(c).gameObject);
        pos.Clear(); fwd.Clear(); rgt.Clear(); up.Clear(); dist.Clear();
        trails.Clear(); jumps.Clear(); HoleRanges.Clear(); crestZones.Clear(); placed.Clear(); batch.Clear();
        HasShortcut = false; scA = scB = -1; HasBounceRoute = false; bnA = bnB = -1;
        kit = null; terrainMesh = null; terrainHeights = null; terrainCol = null;
        Pit = null; Path = null; Checkpoints = null;
        built = false;
        gameObject.SetActive(false);
        Resources.UnloadUnusedAssets();
    }

    /// The kits' 2K textures reached the GPU a few at a time (2 ms of upload per frame): the first
    /// look at a map showed blurry / missing textures. Bigger upload slice + buffer, then an offscreen
    /// render from the centre and the start in 6 directions so every material is uploaded and every
    /// shader variant compiled before the player sees the circuit.
    public void Prewarm()
    {
        QualitySettings.asyncUploadBufferSize = Mathf.Max(QualitySettings.asyncUploadBufferSize, 96);
        QualitySettings.asyncUploadTimeSlice = Mathf.Max(QualitySettings.asyncUploadTimeSlice, 12);
        if (!built || pos.Count == 0) return;
        var go = new GameObject("PrewarmCam");
        var cam = go.AddComponent<Camera>();
        cam.enabled = false; cam.farClipPlane = 2600f; cam.fieldOfView = 90f;
        var rt = RenderTexture.GetTemporary(256, 256, 24);
        cam.targetTexture = rt;
        Vector3 c = Vector3.zero; foreach (var p in pos) c += p; c /= pos.Count;
        foreach (var at in new[] { c + Vector3.up * 60f, pos[0] + Vector3.up * 4f, pos[pos.Count / 3] + Vector3.up * 4f, pos[2 * pos.Count / 3] + Vector3.up * 4f })
            foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.down })
            {
                go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(dir, dir == Vector3.down ? Vector3.forward : Vector3.up));
                cam.Render();
            }
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        Destroy(go);
    }

    static void Alive(GameObject go, MarioKartAliveAnimator.AnimKind kind, float speed, float amplitude, float orbit = 30f)
    {
        if (go == null) return;
        var a = go.AddComponent<MarioKartAliveAnimator>();
        a.kind = kind; a.speed = speed; a.amplitude = amplitude; a.orbitRadius = orbit;
        a.phase = Mathf.Abs(go.transform.position.x * 0.13f + go.transform.position.z * 0.07f) % 6.28f;
    }

    /// Sample with the straightest road around it in [a, b], away from ramps / adventure.
    int StraightestIn(int a, int b)
    {
        int m = pos.Count, bestI = -1; float bestT = float.MaxValue;
        for (int i = a; i <= b; i += 2)
        {
            int k = ((i % m) + m) % m;
            if (InAdventure(k, 14) || NearRamp(k / (float)m, 0.03f)) continue;
            float t = Vector3.Angle(Flat(fwd[(k - 8 + m) % m]), Flat(fwd[(k + 8) % m]));
            if (t < bestT) { bestT = t; bestI = k; }
        }
        return bestT < 14f ? bestI : -1;
    }

    // ════════════════════════════════════════════════════════════
    //  SALTARINAS: bounce route across the inside of a big corner
    // ════════════════════════════════════════════════════════════
    public Vector3 BounceStart { get; private set; }
    public Vector3 BounceEnd { get; private set; }
    public bool HasBounceRoute { get; private set; }
    int bnA = -1, bnB = -1, bnSide;

    bool InBounceMouth(int i, int side)
    {
        if (!HasBounceRoute || side != bnSide) return false;
        int m = pos.Count;
        int dA = Mathf.Abs(((i - bnA) % m + m + m / 2) % m - m / 2), dB = Mathf.Abs(((i - bnB) % m + m + m / 2) % m - m / 2);
        return dA <= 5 || dB <= 5;
    }

    /// Picks the corner: 90–200° of turn within 60–130 m of road, chord 45–90 m, clear inside,
    /// nearly flat, in acts 2–4, away from the shortcut, ramps and adventure stretches.
    public string BounceReport { get; private set; } = "";

    void FindBounceRoute()
    {
        HasBounceRoute = false; bnA = bnB = -1; relaxedBounce = false;
        if (!Biome) return;
        int m = pos.Count; float bestScore = 0f;
        int cTurn = 0, cChord = 0, cBusy = 0, cLine = 0;
        for (int i = m / 5; i < m * 9 / 10; i += 2)
        {
            if (InAdventure(i, 6) || NearRamp(i / (float)m, 0.025f)) { cBusy++; continue; }
            float total = 0f;
            int k0 = i;
            for (int len = 2; len <= Mathf.RoundToInt(240f / sampleStep); len += 2)
            {
                total += Vector3.SignedAngle(Flat(fwd[(k0 + len - 2) % m]), Flat(fwd[(k0 + len) % m]), Vector3.up);
                if (len < Mathf.RoundToInt(55f / sampleStep)) continue;
                int j = (i + len) % m;
                if (j > m * 9 / 10 || j < i) break;
                if (Mathf.Abs(total) < 65f || Mathf.Abs(total) > 210f) { cTurn++; continue; }
                Vector3 a = pos[i], b = pos[j];
                Vector3 flat = b - a; flat.y = 0f;
                float chord = flat.magnitude;
                if (chord < 40f || chord > 130f || Mathf.Abs(a.y - b.y) > 4f) { cChord++; continue; }
                if (InAdventure(j, 6) || NearRamp(j / (float)m, 0.025f)) { cBusy++; continue; }
                if (HasShortcut && (Within(i, scA - 30, scB + 30) || Within(j, scA - 30, scB + 30))) { cBusy++; continue; }
                int side = total > 0f ? 1 : -1;       // right-hand corner: the inside is on the right
                Vector3 pa = a + rgt[i] * side * (W2 + wallThickness), pb = b + rgt[j] * side * (W2 + wallThickness);
                if (!ClearLine(pa, pb, i, j)) { cLine++; continue; }
                float save = len * sampleStep - chord;
                if (save > bestScore) { bestScore = save; bnA = i; bnB = j; bnSide = side; }
            }
        }
        // Fast sweeping circuits (Cabo de la Vela): no tight corner qualifies, try the long bends
        if ((bnA < 0 || bestScore <= 20f) && !relaxedBounce) { relaxedBounce = true; FindBounceRouteRelaxed(); return; }
        HasBounceRoute = bnA >= 0 && bestScore > 20f;
        BounceReport = HasBounceRoute ? $"saves {bestScore:F0} m at {bnA / (float)m:0.00}" : $"none (turn={cTurn} chord={cChord} busy={cBusy} line={cLine})";
    }

    bool relaxedBounce;
    void FindBounceRouteRelaxed()
    {
        int m = pos.Count; float bestScore = 0f; bnA = bnB = -1;
        for (int i = m / 5; i < m * 9 / 10; i += 2)
        {
            if (InAdventure(i, 6) || NearRamp(i / (float)m, 0.025f)) continue;
            float total = 0f;
            for (int len = 2; len <= Mathf.RoundToInt(320f / sampleStep); len += 2)
            {
                total += Vector3.SignedAngle(Flat(fwd[(i + len - 2) % m]), Flat(fwd[(i + len) % m]), Vector3.up);
                int j = (i + len) % m;
                if (j > m * 9 / 10 || j < i) break;
                if (len < Mathf.RoundToInt(60f / sampleStep) || Mathf.Abs(total) < 45f || Mathf.Abs(total) > 210f) continue;
                Vector3 flat = pos[j] - pos[i]; flat.y = 0f;
                float chord = flat.magnitude;
                if (chord < 40f || chord > 150f || Mathf.Abs(pos[i].y - pos[j].y) > 4f) continue;
                if (InAdventure(j, 6) || NearRamp(j / (float)m, 0.025f)) continue;
                if (HasShortcut && (Within(i, scA - 30, scB + 30) || Within(j, scA - 30, scB + 30))) continue;
                int side = total > 0f ? 1 : -1;
                if (!ClearLine(pos[i] + rgt[i] * side * (W2 + wallThickness), pos[j] + rgt[j] * side * (W2 + wallThickness), i, j)) continue;
                float save = len * sampleStep - chord;
                if (save > bestScore) { bestScore = save; bnA = i; bnB = j; bnSide = side; }
            }
        }
        HasBounceRoute = bnA >= 0 && bestScore > 12f;
        BounceReport = HasBounceRoute ? $"saves {bestScore:F0} m at {bnA / (float)m:0.00} (long bend)" : "none (no corner or long bend fits)";
    }

    void BuildBounceRoute(Material mud)
    {
        if (!HasBounceRoute) return;
        var root = new GameObject("Saltarinas").transform;
        root.SetParent(geo, false);
        // the mud starts at the wall line, level with the outer edge of the verge (no ledge in the verge)
        Vector3 a = At(bnA + 3, bnSide * W2, -0.09f), b = At(bnB - 3, bnSide * W2, -0.09f);
        BounceStart = a; BounceEnd = b;
        Vector3 dir = b - a; Vector3 flatDir = new Vector3(dir.x, 0f, dir.z).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, flatDir);
        // Heavy mud below the route (MUD = off-road: miss a bounce and you wade, never a crash)
        const float half = 6f; const int seg = 24;
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        for (int s = 0; s <= seg; s++)
        {
            float t = s / (float)seg;
            Vector3 c = Vector3.Lerp(a, b, t) - Vector3.up * 0.02f - transform.position;
            verts.Add(c - side * half); verts.Add(c + side * half);
            uvs.Add(new Vector2(0f, t * dir.magnitude / 8f)); uvs.Add(new Vector2(1f, t * dir.magnitude / 8f));
            if (s == seg) break;
            int i0 = s * 2;
            tris.AddRange(new[] { i0, i0 + 2, i0 + 3, i0, i0 + 3, i0 + 1 });
        }
        var mesh = new Mesh(); mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0); SafeNormals(mesh);
        if (Vector3.Dot(mesh.normals[0], Vector3.up) < 0f) { tris.Reverse(); mesh.SetTriangles(tris, 0); SafeNormals(mesh); }
        Part("MUD_Saltarinas", mesh, mud, 0).transform.SetParent(root, true);

        // The chain: 3 saltarinas, each one aims the kart at the next, the last one back onto the road
        int n = Mathf.Clamp(Mathf.RoundToInt(dir.magnitude / 24f) - 1, 2, 5);     // one every ~24 m
        var pads = new List<BouncePad>();
        for (int k = 1; k <= n; k++)
        {
            Vector3 p = Vector3.Lerp(a, b, k / (float)(n + 1));
            pads.Add(BouncePad.Create(root, p, flatDir, BDef.saltarina));
        }
        for (int k = 0; k < n; k++)
            pads[k].next = k + 1 < n ? pads[k + 1].transform.position + Vector3.up * BouncePad.Top : At(bnB + 4, bnSide * roadHalfWidth * 0.5f, 0.5f);
        // Mouth markers: torches + a small arch board
        foreach (var (idx, s0) in new[] { (bnA, 0), (bnB, 1) })
            for (int k = -1; k <= 1; k += 2)
                KitSpawn(49, root, At(idx + k * 7, bnSide * (W2 + 2.4f), 0f), Quaternion.LookRotation(Flat(fwd[idx])), 1.1f);
        Gate(root, bnA - 2, "SALTARINAS");
    }
}
