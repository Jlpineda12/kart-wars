using System.Collections.Generic;
using UnityEngine;

/// Colombian circuits, second pass (Nov 2026): the user found every map alike (same tunnel, same lake,
/// same kind of lap). Now each map has its own SIGNATURE:
///  • its two "enemies" (TrackHazard.Colombia.cs, models from Blender/kw_hazards.py) — the Cerrejón coal
///    train in La Guajira, the chiva bus in Guatapé, San Agustín stone heads slamming in Tatacoa, fort
///    cannonballs in Cartagena, lava bombs on the Ruiz, metro + metrocable cabins in Comuna 13…
///  • an UNDERWATER dive where the place has water (Guatapé's drowned old town, Caño Cristales' red
///    river weed, Cartagena's reef, the Amazon, the Guajira sea): the road goes under the lake surface
///  • the GIANT jump name (turbo jump, ProceduralTrack.Adventure.cs)
///  • which world pieces it uses (river ford only on river maps, tunnels only where they belong,
///    crater only on the volcano, canyon walls only in canyons, dense streets in the cities).
public partial class ProceduralTrack
{
    class Signature
    {
        public HazardKind[] order;                  // hazard kinds in lap order (repeats)
        public string crossing, crusher, roller, bomb; // Items/Hazard_* models
        public string[] train;                      // crossing cars, front first
        public float crossSpeed = 14f, rollSpeed = 10f;
        public string underwater;                   // dive name (null = none)
        public bool ford, crater, canyon, natArch, mountains = true;
        public int tunnels, houses = 14;
        public float flora = 1f;
    }
    Signature sig;
    Signature Sig => sig ?? (sig = SigFor(BiomeId));

    static Signature SigFor(string id)
    {
        var C = HazardKind.Crossing; var X = HazardKind.Crusher; var R = HazardKind.Roller; var B = HazardKind.Bombard; var G = HazardKind.Geyser;
        var Gt = HazardKind.Gate; var P = HazardKind.Pillars;
        switch (id)
        {
            case "M01": return new Signature { order = new[] { C, R, Gt, R, C, P, R, C }, train = new[] { "Hazard_Chiva", "Hazard_Chiva" }, crossSpeed = 12f,
                roller = "Hazard_BoulderGranite", underwater = "VIEJO PEÑOL SUMERGIDO", tunnels = 1, houses = 22 };
            case "M02": return new Signature { order = new[] { G, R, G, P, R, G, R, G }, roller = "Hazard_Log", rollSpeed = 8.5f,
                underwater = "BAJO EL RÍO DE COLORES", ford = true, canyon = true, natArch = true, houses = 6, flora = 1.4f };
            case "M03": return new Signature { order = new[] { B, R, B, Gt, R, B, R, B }, bomb = "Hazard_Cannonball", roller = "Hazard_Barrel", rollSpeed = 11f,
                underwater = "ARRECIFE DEL ROSARIO", tunnels = 1, houses = 40, mountains = false, flora = 0.6f };
            case "M04": return new Signature { order = new[] { B, R, B, P, R, B, R, B }, bomb = "Hazard_LavaBomb", roller = "Hazard_Snowball", rollSpeed = 12f,
                crater = true, canyon = true, tunnels = 1, houses = 4, flora = 0.5f };
            case "M05": return new Signature { order = new[] { C, R, C, Gt, R, C, R, C }, train = new[] { "Hazard_Willys", "Hazard_Willys", "Hazard_Willys" }, crossSpeed = 11f,
                roller = "Hazard_Log", rollSpeed = 9f, ford = true, houses = 18, flora = 1.5f };
            case "M06": return new Signature { order = new[] { X, R, X, P, R, X, R, X }, crusher = "Hazard_StoneHead", roller = "Hazard_BoulderRed", rollSpeed = 11f,
                canyon = true, natArch = true, houses = 4, flora = 0.7f };
            case "M07": return new Signature { order = new[] { X, B, X, P, B, X, B, X }, crusher = "Hazard_TepuyBlock", bomb = "Hazard_Coconut",
                underwater = "RÍO DE LOS DELFINES ROSADOS", ford = true, houses = 8, flora = 1.8f };
            case "M08": return new Signature { order = new[] { C, X, C, Gt, X, C, X, C }, train = new[] { "Hazard_MetroCar", "Hazard_MetroCar", "Hazard_MetroCar" }, crossSpeed = 19f,
                crusher = "Hazard_Cabin", houses = 46, flora = 0.5f };
            case "M09": return new Signature { order = new[] { C, X, C, X, Gt, C, X, C }, train = new[] { "Hazard_MineLoco", "Hazard_MineCart", "Hazard_MineCart", "Hazard_MineCart", "Hazard_MineCart" },
                crossSpeed = 11f, crusher = "Hazard_SaltBlock", tunnels = 3, canyon = true, houses = 16, flora = 0.4f };
            default: return new Signature { order = new[] { C, R, C, P, R, C, R, C }, train = new[] { "Hazard_CoalLoco", "Hazard_CoalCar", "Hazard_CoalCar", "Hazard_CoalCar", "Hazard_CoalCar" },
                crossSpeed = 15f, roller = "Hazard_Tumbleweed", rollSpeed = 12f, underwater = "MAR DE LA GUAJIRA", natArch = true, houses = 10, flora = 0.8f };
        }
    }

    static string GiantName(string id)
    {
        switch (id)
        {
            case "M01": return "SALTO GIGANTE DEL EMBALSE";
            case "M02": return "SALTO GIGANTE DE LA MACARENA";
            case "M03": return "SALTO GIGANTE DE LA BAHÍA";
            case "M04": return "SALTO GIGANTE DEL CRÁTER";
            case "M05": return "SALTO GIGANTE DEL QUINDÍO";
            case "M06": return "SALTO GIGANTE DEL DESIERTO";
            case "M07": return "SALTO GIGANTE DEL TEPUY";
            case "M08": return "SALTO GIGANTE DE LOS TECHOS";
            case "M09": return "SALTO GIGANTE DE LAS LAJAS";
            default: return "SALTO GIGANTE DEL PILÓN";
        }
    }

    // ════════════════════════════════════════════════════════════
    //  UNDERWATER: the road dives ~9 m under the lake surface for ~120 m
    // ════════════════════════════════════════════════════════════
    int uwA = -1, uwB = -1;
    public string UnderwaterReport { get; private set; } = "";
    bool InUnderwater(int i) { if (uwA < 0) return false; return Within(((i % pos.Count) + pos.Count) % pos.Count, uwA, uwB); }

    /// On the sampled centre line (Sample(), after the jumps): a gentle stretch, low enough, away from
    /// the start, jumps and trails; dives with ~14% slopes.
    void ApplyUnderwater()
    {
        uwA = uwB = -1; UnderwaterReport = "";
        if (!Biome || Sig.underwater == null || BDef.liquid != "water") { UnderwaterReport = "no water on this map"; return; }
        int m = pos.Count;
        int slope = 55, bottom = 60, total = slope * 2 + bottom;      // 110 m down, 120 m along the bottom, 110 m up
        float bottomY = origin.y - 2.1f - 9f;                          // WaterLevel - 9
        int best = -1; float bestScore = float.MaxValue;
        for (int s = m / 6; s < m * 88 / 100 - total; s += 4)
        {
            bool ok = true; float turn = 0f, hi = 0f;
            for (int k = -10; k <= total + 10 && ok; k += 3)
            {
                int i = (s + k) % m;
                if (InAdventure(i, 25)) ok = false;
                hi = Mathf.Max(hi, pos[i].y - origin.y);
            }
            if (!ok || hi > 18f) continue;
            for (int k = 0; k + 6 < total; k += 6)
            {
                Vector3 a = Flat(pos[(s + k + 3) % m] - pos[(s + k) % m]), b = Flat(pos[(s + k + 6) % m] - pos[(s + k + 3) % m]);
                turn += Vector3.Angle(a, b);
            }
            if (turn > 120f) continue;
            float score = turn + hi * 3f + Mathf.Abs(s / (float)m - 0.6f) * 40f;
            if (score < bestScore) { bestScore = score; best = s; }
        }
        if (best < 0) { UnderwaterReport = "no gentle low stretch"; return; }
        uwA = best; uwB = (best + total) % m;
        for (int k = 0; k <= total; k++)
        {
            int i = (best + k) % m;
            float w = k < slope ? Mathf.SmoothStep(0f, 1f, k / (float)slope) : k > slope + bottom ? Mathf.SmoothStep(0f, 1f, (total - k) / (float)slope) : 1f;
            Vector3 p = pos[i]; p.y = Mathf.Lerp(p.y, bottomY, w); pos[i] = p;
        }
        UnderwaterReport = $"{Sig.underwater} at {best / (float)m:0.00}";
        Debug.Log($"[KW] {trackName}: underwater {UnderwaterReport}");
    }

    /// Decor of the dive: arch with its name at the shore, sunken houses / weed / wildlife along the
    /// bottom, bubble columns and light shafts.
    void BuildUnderwater()
    {
        if (uwA < 0) return;
        var root = new GameObject("Underwater").transform;
        root.SetParent(geo, false);
        var rng = new System.Random(seed * 53 + 1);
        float Rn(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        int m = pos.Count, len = ((uwB - uwA) % m + m) % m;
        Gate(root, (uwA - 4 + m) % m, Sig.underwater);
        float edge = W2 + wallThickness;
        for (int k = 20; k < len - 20; k += 7)
        {
            int i = (uwA + k) % m;
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 p = pos[i] + rgt[i] * side * (edge + Rn(5f, 16f));
                p.y = Mathf.Min(pos[i].y - 0.3f, TerrainY(p));
                if (InDrivable(p)) continue;
                // reefs from Blender's geometry nodes (Rosario, Guajira); macarenia in Caño Cristales
                if (BiomeId != "M01" && BiomeId != "M07" && rng.NextDouble() < 0.72)
                {
                    string reef = BiomeId == "M02" ? "Reef_Macarenia" : rng.NextDouble() < 0.55 ? "Reef_Coral" : "Reef_Fan";
                    Reef(reef, root, p, Rn(0.8f, 1.5f), rng);
                    continue;
                }
                int what = BiomeId == "M01" ? 4 + rng.Next(8)               // the drowned old town of El Peñol
                         : rng.NextDouble() < 0.3 ? 26 + rng.Next(7) : 12 + rng.Next(7);
                var go = KitSpawn(what, root, p, Quaternion.Euler(0f, Rn(0f, 360f), 0f), what >= 26 && what <= 32 ? Rn(0.8f, 1.2f) : Rn(0.7f, 1.1f));
                if (go != null && what >= 26 && what <= 32)
                {
                    // swimming wildlife: no colliders (it circles and would wander onto the road)
                    foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
                    Alive(go, MarioKartAliveAnimator.AnimKind.SkyBlimp, Rn(0.5f, 0.9f), 1.5f, Rn(4f, 7f));
                }
            }
            if (k % 21 == 0)
            {
                // bubble column beside the road
                var ps = VFXLib.System("Bubbles", root, pos[i] + rgt[i] * (W2 + 3f) * (k % 42 == 0 ? 1 : -1), VFXLib.Alpha("circle_05"), true, 80);
                var main = ps.main; main.startLifetime = 4f; main.startSpeed = 2.2f; main.startSize = 0.35f; main.startColor = new Color(0.85f, 0.97f, 1f, 0.6f);
                var em = ps.emission; em.rateOverTime = 9f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.2f; sh.rotation = new Vector3(-90f, 0f, 0f);
                ps.Play();
            }
        }
        // caustics rippling over the tarmac and light shafts from the surface
        var mask = Resources.Load<Material>("Water/KW_Caustics");
        if (mask != null)
        {
            var caus = Part("FX_Road_Caustics", Strip(-W2, 0.06f, W2, 0.06f, 12f, i => !InUnderwater(i) || !InUnderwater(i + 1)), new Material(mask), 0);
            foreach (var co in caus.GetComponents<Collider>()) Destroy(co);
            caus.transform.SetParent(root, true);
            caus.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        var shaftMat = Resources.Load<Material>("Water/KW_Shaft");
        if (shaftMat != null)
            for (int k = 30; k < len - 30; k += 13)
            {
                int i = (uwA + k) % m;
                float top = WaterLevel, low = pos[i].y - 0.5f;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.name = "FX_Shaft";
                q.transform.SetParent(root, false);
                Vector3 p = pos[i] + rgt[i] * Rn(-W2 * 1.2f, W2 * 1.2f);
                float tall = Mathf.Max(3f, top - low) * 1.5f;
                p.y = top - tall * 0.5f;
                q.transform.position = p;
                q.transform.rotation = Quaternion.LookRotation(Flat(fwd[i]) * (k % 2 == 0 ? 1f : -1f), Vector3.up) * Quaternion.Euler(0f, 0f, Rn(-16f, 16f));
                q.transform.localScale = new Vector3(Rn(5f, 11f), tall, 1f);
                var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = shaftMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
    }

    // ════════════════════════════════════════════════════════════
    //  Hazards (kinds are placed by ProceduralTrack.Hazards)
    // ════════════════════════════════════════════════════════════
    /// Crossings and rollers come from outside the road: put them where the edges are natural (no painted
    /// wall for the train / boulder to pass through); the rest anywhere.
    HazardKind[] AssignKinds(List<float> spots, HazardKind[] order)
    {
        var want = new List<HazardKind>();
        for (int k = 0; k < spots.Count; k++) want.Add(order[k % order.Length]);
        var result = new HazardKind[spots.Count];
        var used = new bool[spots.Count];
        int m = pos.Count;
        bool Outside(HazardKind h) => h == HazardKind.Crossing || h == HazardKind.Roller;
        // first the outside kinds on natural spots, then everything else in order
        foreach (bool pass in new[] { true, false })
            for (int s = 0; s < spots.Count; s++)
            {
                if (used[s]) continue;
                bool natural = NaturalEdge(Mathf.RoundToInt(spots[s] * m) % m);
                int pick = -1;
                for (int w = 0; w < want.Count; w++)
                    if (pass ? (Outside(want[w]) && natural) : true) { pick = w; break; }
                if (pick < 0) continue;
                result[s] = want[pick]; want.RemoveAt(pick); used[s] = true;
            }
        return result;
    }

    GameObject HazardModel(string name, Transform parent)
    {
        var src = name != null ? PropLib.Load("Items/" + name) : null;
        if (src == null) return null;
        var go = Instantiate(src, parent);
        go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        return go;
    }

    static Bounds LocalBounds(GameObject go)
    {
        var b = new Bounds(); bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
            var mb = mf.sharedMesh.bounds;
            var m = go.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
            for (int c = 0; c < 8; c++)
            {
                Vector3 p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1)));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        return b;
    }

    static Rigidbody Kinematic(GameObject go)
    {
        var rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
        return rb;
    }

    void BuildColombiaHazard(TrackHazard h, HazardKind kind, int i, int k)
    {
        int m = pos.Count;
        h.centre = At(i, 0f, 0f);
        h.across = Flat(rgt[i]).normalized;
        h.roadUp = up[i];
        h.hazardSeed = seed * 31 + k * 7;
        h.span = kind == HazardKind.Bombard ? 34f : kind == HazardKind.Geyser || kind == HazardKind.Crusher ? 28f : 24f;
        int n = Mathf.RoundToInt(h.span / sampleStep);
        h.roadPts = new List<Vector3>(); h.roadRgt = new List<Vector3>();
        for (int s = -n; s <= n; s++) { int j = ((i + s) % m + m) % m; h.roadPts.Add(At(j, 0f, 0f)); h.roadRgt.Add(rgt[j]); }
        var water = KitMat("M_Track2K_water_stylized_2k");
        var dark = new Material(VFXLib.Alpha("light_03"));

        switch (kind)
        {
            case HazardKind.Crossing:
            {
                h.speed = Sig.crossSpeed; h.halfSpan = 75f;
                Quaternion rot = Quaternion.LookRotation(h.across, Vector3.up);
                foreach (string carName in Sig.train)
                {
                    var car = new GameObject("Car_" + carName); car.layer = 7;
                    car.transform.SetParent(h.transform, false);
                    car.transform.SetPositionAndRotation(h.centre, rot);
                    var model = HazardModel(carName, car.transform);
                    if (model == null) { Destroy(car); continue; }
                    var b = LocalBoundsAfter(model);
                    if (b.size.x > b.size.z) { model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); b = LocalBoundsAfter(model); }
                    if (b.size.x > b.size.z) { model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); b = LocalBounds(model); b = new Bounds(Quaternion.Euler(0f, 90f, 0f) * b.center, new Vector3(b.size.z, b.size.y, b.size.x)); b = LocalBoundsAfter(model); }
                    model.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
                    var box = car.AddComponent<BoxCollider>();
                    box.center = new Vector3(0f, b.size.y * 0.5f, 0f); box.size = new Vector3(b.size.x, b.size.y, b.size.z);
                    Kinematic(car);
                    h.parts.Add(car.transform); h.partLen.Add(b.size.z);
                }
                float trainLen = 0f; foreach (float l in h.partLen) trainLen += l + 1.2f;
                h.period = (h.halfSpan * 2f + trainLen) / h.speed + 4.5f + (k % 3) * 1.2f;
                h.phase = k * 2.9f;
                // rails across the road (flush) + the rail bed outside the road
                var steel = Lit(NoiseTexture(new Color(0.32f, 0.3f, 0.3f), 0.1f), 0.5f);
                var wood = Lit(NoiseTexture(new Color(0.38f, 0.26f, 0.16f), 0.15f), 0.05f);
                var bed = Lit(NoiseTexture(new Color(0.42f, 0.38f, 0.34f), 0.2f), 0.02f);
                Quaternion railRot = Quaternion.LookRotation(h.across, up[i]);
                foreach (float off in new[] { -0.75f, 0.75f })
                    Solid(PrimitiveType.Cube, h.transform, h.centre + Flat(fwd[i]).normalized * off + up[i] * 0.03f, railRot, new Vector3(0.14f, 0.05f, h.halfSpan * 2f), steel, false);
                for (float x = -W2; x <= W2; x += 1.3f)
                    Solid(PrimitiveType.Cube, h.transform, h.centre + h.across * x + up[i] * 0.015f, railRot, new Vector3(2.4f, 0.03f, 0.35f), wood, false);
                foreach (int side in new[] { -1, 1 })
                    Solid(PrimitiveType.Cube, h.transform, h.centre + h.across * side * (W2 + 2f + (h.halfSpan - W2) * 0.5f) - Vector3.up * 1.6f, railRot,
                          new Vector3(3.4f, 3.2f, h.halfSpan - W2 - 2f), bed, false);
                // barriers (booms) and blinking lamps at both edges
                var stripes = Lit(StripeTexture(new Color(0.9f, 0.1f, 0.12f), Color.white), 0.3f);
                var lampMat = Emissive(new Color(1f, 0.1f, 0.05f), 3f);
                foreach (int side in new[] { -1, 1 })
                {
                    int j = ((i - side * 5) % m + m) % m;
                    Vector3 postAt = At(j, side * (W2 + 0.6f), 0f);
                    Solid(PrimitiveType.Cylinder, h.transform, postAt + up[j] * 1.4f, Quaternion.identity, new Vector3(0.3f, 1.4f, 0.3f), stripes, false);
                    var boom = new GameObject(side > 0 ? "Boom_R" : "Boom_L").transform;
                    boom.SetParent(h.transform, false);
                    boom.SetPositionAndRotation(postAt + up[j] * 1.2f, Quaternion.LookRotation(Flat(fwd[j]), Vector3.up));
                    float armLen = roadHalfWidth * 0.95f;
                    Solid(PrimitiveType.Cube, boom, boom.position - rgt[j] * side * armLen * 0.5f, boom.rotation, new Vector3(armLen, 0.25f, 0.25f), stripes, false);
                    boom.localRotation = Quaternion.LookRotation(Flat(fwd[j]), Vector3.up) * Quaternion.Euler(0f, 0f, 80f * (side < 0 ? 1f : -1f));
                    h.warn.Add(boom);
                    foreach (string ab in new[] { "A", "B" })
                    {
                        var lamp = Solid(PrimitiveType.Sphere, h.transform, postAt + up[j] * 3.0f + Flat(fwd[j]).normalized * (ab == "A" ? -0.35f : 0.35f), Quaternion.identity, Vector3.one * 0.38f, lampMat, false);
                        lamp.name = "Lamp_" + side + ab;
                        h.warn.Add(lamp.transform);
                    }
                }
                break;
            }

            case HazardKind.Crusher:
            {
                h.period = 4.6f; h.liftHeight = 7.5f; h.phase = k * 1.1f;
                // two blocks, one per half of the road, slamming in turn: one lane is always open
                Vector2[] slots = { new Vector2(-6f, -roadHalfWidth * 0.5f), new Vector2(6f, roadHalfWidth * 0.5f) };
                foreach (var sl in slots)
                {
                    var head = new GameObject("Crusher"); head.layer = 7;
                    head.transform.SetParent(h.transform, false);
                    var model = HazardModel(Sig.crusher, head.transform);
                    if (model == null) { Destroy(head); continue; }
                    var b = LocalBoundsAfter(model);
                    if (b.size.x > b.size.z) { model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); b = LocalBoundsAfter(model); }
                    float sc = 4.6f / Mathf.Max(0.5f, Mathf.Max(b.size.x, b.size.z));
                    model.transform.localScale = Vector3.one * sc;
                    model.transform.localPosition = new Vector3(-b.center.x * sc, -b.min.y * sc, -b.center.z * sc);
                    h.partRadius = Mathf.Max(b.size.x, b.size.z) * sc * 0.5f;
                    var box = head.AddComponent<BoxCollider>();
                    box.size = new Vector3(b.size.x * sc, Mathf.Min(b.size.y * sc, 5f), b.size.z * sc); box.center = new Vector3(0f, box.size.y * 0.5f, 0f);
                    Kinematic(head);
                    h.parts.Add(head.transform); h.slots.Add(sl);
                    var shadow = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(shadow.GetComponent<Collider>());
                    shadow.name = "HazardShadow";
                    shadow.transform.SetParent(h.transform, false);
                    shadow.transform.rotation = Quaternion.LookRotation(-up[i], Flat(fwd[i])) ;
                    shadow.transform.localScale = Vector3.one * h.partRadius * 2.6f;
                    var sr = shadow.GetComponent<Renderer>(); sr.sharedMaterial = dark; sr.material.color = new Color(0f, 0f, 0f, 0.3f);
                    sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    h.warn.Add(shadow.transform);
                }
                var dust = VFXLib.System("CrushDust", h.transform, Vector3.zero, VFXLib.Alpha("smoke_07"), true, 200);
                foreach (var _ in h.parts) h.fx.Add(dust);
                break;
            }

            case HazardKind.Roller:
            {
                h.speed = Sig.rollSpeed; h.halfSpan = 44f;
                h.period = h.halfSpan * 2f / h.speed + 1.6f;
                h.phase = k * 1.7f;
                foreach (float off in new[] { -6f, 10f })
                {
                    var roller = new GameObject("Roller"); roller.layer = 7;
                    roller.transform.SetParent(h.transform, false);
                    var model = HazardModel(Sig.roller, roller.transform);
                    if (model == null) { Destroy(roller); continue; }
                    var b = LocalBoundsAfter(model);
                    if (b.size.x > b.size.z) { model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); b = LocalBoundsAfter(model); }
                    bool longX = b.size.x > b.size.z * 1.6f, longZ = b.size.z > b.size.x * 1.6f;
                    if (longX) { model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); b = LocalBoundsAfter(model); }
                    model.transform.localPosition = -b.center;
                    float r = Mathf.Min(b.size.y, longX || longZ ? Mathf.Min(b.size.x, b.size.z) : b.size.y) * 0.5f;
                    if (longX || longZ)
                    {
                        var cap = roller.AddComponent<CapsuleCollider>();
                        cap.direction = 2; cap.radius = r; cap.height = Mathf.Max(b.size.x, b.size.z);
                    }
                    else roller.AddComponent<SphereCollider>().radius = r;
                    h.partRadius = r;
                    Kinematic(roller);
                    h.parts.Add(roller.transform); h.slots.Add(new Vector2(off, 0f));
                }
                break;
            }

            case HazardKind.Bombard:
            {
                h.period = 2.7f; h.partRadius = 3.4f; h.phase = k * 0.9f;
                Vector3 outward = Flat(pos[i] - LapCentre()).normalized;
                h.sourceDir = Sig.bomb == "Hazard_Coconut" ? Vector3.up * 0.15f + outward * 0.15f : outward;
                var ringMat = new Material(VFXLib.Additive("circle_05"));
                ringMat.color = new Color(1f, 0.15f, 0.08f, 1f);
                for (int b = 0; b < 3; b++)
                {
                    var bombRoot = new GameObject("Bomb").transform;
                    bombRoot.SetParent(h.transform, false);
                    var model = HazardModel(Sig.bomb, bombRoot);
                    if (model == null) { var sp = Solid(PrimitiveType.Sphere, bombRoot, bombRoot.position, Quaternion.identity, Vector3.one * 1.3f, Lit(NoiseTexture(new Color(0.1f, 0.1f, 0.12f), 0.1f), 0.3f), false); }
                    else { var bb = LocalBounds(model); model.transform.localPosition = -bb.center; model.transform.localScale = Vector3.one * (Sig.bomb == "Hazard_LavaBomb" ? 1.3f : 1.2f); }
                    var ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(ring.GetComponent<Collider>());
                    ring.name = "HazardRing";
                    ring.transform.SetParent(h.transform, false);
                    ring.transform.rotation = Quaternion.LookRotation(-up[i], Flat(fwd[i]));
                    var rr = ring.GetComponent<Renderer>(); rr.sharedMaterial = ringMat;
                    rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    h.parts.Add(bombRoot); h.warn.Add(ring.transform);
                }
                if (Sig.bomb == "Hazard_Cannonball")
                {
                    // the fort's cannons beside the road, aimed at it
                    for (int c = -1; c <= 1; c++)
                    {
                        int j = ((i + c * 9) % m + m) % m;
                        Vector3 cp = At(j, (W2 + 12f) * (Vector3.Dot(outward, rgt[j]) > 0f ? 1f : -1f), 0f);
                        cp.y = TerrainY(cp) + 0.05f;
                        var cannon = HazardModel("Hazard_Cannon", h.transform);
                        if (cannon != null) cannon.transform.SetPositionAndRotation(cp, Quaternion.LookRotation(Flat(pos[j] - cp), Vector3.up));
                    }
                }
                var boom = VFXLib.System("BombBlast", h.transform, Vector3.zero, VFXLib.Additive("fire_01"), true, 300);
                foreach (var _ in h.parts) h.fx.Add(boom);
                break;
            }

            case HazardKind.Geyser:
            {
                h.period = 5.2f; h.partRadius = 2.4f; h.phase = k * 1.3f;
                Vector2[] slots = { new Vector2(-10f, -roadHalfWidth * 0.55f), new Vector2(2f, roadHalfWidth * 0.5f), new Vector2(14f, -roadHalfWidth * 0.1f) };
                var colMat = water != null ? new Material(water) : Lit(NoiseTexture(new Color(0.4f, 0.8f, 1f), 0.08f), 0.9f);
                foreach (var sl in slots)
                {
                    Vector3 vent = h.RoadAt(sl.x, sl.y);
                    var ventModel = HazardModel("Hazard_GeyserVent", h.transform);
                    if (ventModel != null) ventModel.transform.SetPositionAndRotation(vent + up[i] * 0.01f, Quaternion.LookRotation(Flat(fwd[i]), up[i]));
                    var column = new GameObject("Geyser").transform;
                    column.SetParent(h.transform, false);
                    column.position = vent;
                    var cyl = Solid(PrimitiveType.Cylinder, column, vent + Vector3.up, Quaternion.identity, Vector3.one, colMat, false);
                    cyl.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    column.gameObject.SetActive(false);
                    h.parts.Add(column); h.slots.Add(sl);
                    var ps = VFXLib.System("GeyserSpray", h.transform, vent, VFXLib.Alpha("smoke_07"), true, 220);
                    var main = ps.main; main.startLifetime = 1.4f; main.startSize = 1.1f; main.gravityModifier = 1f; main.startColor = new Color(0.85f, 0.97f, 1f, 0.8f);
                    var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 12f; sh.radius = 0.8f; sh.rotation = new Vector3(-90f, 0f, 0f);
                    var em = ps.emission; em.rateOverTime = 0f;
                    ps.Play();
                    h.fx.Add(ps);
                }
                break;
            }
        }
        h.InitColombia();
    }

    static Bounds LocalBoundsAfter(GameObject model)
    {
        // bounds in the PARENT's space (after the model's own local rotation)
        var parent = model.transform.parent;
        var b = new Bounds(); bool any = false;
        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
            var mb = mf.sharedMesh.bounds;
            var mtx = parent.worldToLocalMatrix * r.transform.localToWorldMatrix;
            for (int c = 0; c < 8; c++)
            {
                Vector3 p = mtx.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1)));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        return b;
    }

    /// Test flag -kwwarp giant | underwater | hazardN: lap distance just before that piece (-1 = none).
    public float WarpTo(string what)
    {
        int m = pos.Count;
        if (what == "fall") return fallIndex >= 0 ? dist[(fallIndex - 40 + m) % m] : -1f;
        if (what == "giant") { foreach (var j in jumps) if (j.giant) return dist[((j.climb - 10) % m + m) % m]; return -1f; }
        if (what == "underwater") return uwA >= 0 ? dist[((uwA - 25) % m + m) % m] : -1f;
        int n = what.Length > 6 && int.TryParse(what.Substring(6), out int k) ? k : 0;
        var hs = System.Array.FindAll(GetComponentsInChildren<TrackHazard>(), x => x.kind >= HazardKind.Crossing);
        if (n >= hs.Length) return -1f;
        Debug.Log($"[KW] warp to hazard {n}: {hs[n].kind} parts={hs[n].parts.Count} warn={hs[n].warn.Count}");
        return Mathf.Repeat(hs[n].along - 30f, length);
    }

    Vector3 LapCentre() { Vector3 c = Vector3.zero; foreach (var p in pos) c += p; return c / Mathf.Max(1, pos.Count); }
}
