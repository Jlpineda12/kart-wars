#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Master Unity 6 URP Importer & 10-Scene Mario Kart Adventure Colombian Circuit Builder
/// (Part 2: Dense Micro-Zone Clustering, Mountain Canyon Passes, Viaduct Supports, River Crossings & Particle Systems).
/// </summary>
public static partial class Colombia10MapsSceneBuilder
{
    // ════════════════════════════════════════════════════════════════════════════
    //  URP PARTICLE TEXTURES & MATERIALS (ZERO PINK SHADERS IN SCENE OR PLAY MODE!)
    // ════════════════════════════════════════════════════════════════════════════
    static void EnsureParticleMaterials(Dictionary<string, Material> mats)
    {
        string puffTexPath = $"{MatDir}/FX_SoftPuff_Tex.png";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(puffTexPath) == null)
        {
            const int sz = 64;
            var t = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - 31.5f) / 31.5f, dy = (y - 31.5f) / 31.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 1.85f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            t.Apply();
            File.WriteAllBytes(Path.GetFullPath(puffTexPath), t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(puffTexPath);
            if (AssetImporter.GetAtPath(puffTexPath) is TextureImporter ti)
            {
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }
        }

        var puffTex = AssetDatabase.LoadAssetAtPath<Texture2D>(puffTexPath);
        Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (pShader == null) pShader = Shader.Find("Particles/Standard Unlit");
        if (pShader == null) pShader = Shader.Find("Universal Render Pipeline/Unlit");

        mats["FX_Mat_SteamSmoke"] = CreateOrUpdateParticleMat("FX_Mat_SteamSmoke", pShader, puffTex, new Color(1f, 1f, 1f, 0.72f), additive: false);
        mats["FX_Mat_WeatherFlake"] = CreateOrUpdateParticleMat("FX_Mat_WeatherFlake", pShader, puffTex, new Color(1f, 1f, 1f, 0.92f), additive: false);
        mats["FX_Mat_EmberGlow"] = CreateOrUpdateParticleMat("FX_Mat_EmberGlow", pShader, puffTex, new Color(1f, 0.85f, 0.55f, 0.95f), additive: true);
    }

    static Material CreateOrUpdateParticleMat(string name, Shader sh, Texture2D tex, Color col, bool additive)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        if (m.HasProperty("_Color")) m.SetColor("_Color", col);
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f); // Transparent
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetInt("_ZWrite", 0);
        m.renderQueue = (int)RenderQueue.Transparent;
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        EditorUtility.SetDirty(m);
        return m;
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  POPULATE ALL 80 BIOME PROPS, MICRO-ZONES, VIADUCTS, RIVERS, JUMPS & PARTICLES!
    // ════════════════════════════════════════════════════════════════════════════
    static void PopulateDenseMarioKartAdventureWorld(
        BiomeMapDef d,
        Transform circuitRoot,
        ColombiaBiomeSceneController ctrl,
        Dictionary<string, Material> mats,
        List<Vector3> pos,
        List<Vector3> fwd,
        List<Vector3> rgt,
        List<Vector3> up,
        List<float> dist,
        float lapLength,
        Vector3 centroid,
        Vector3 craterCenter,
        ChasmJumpInfo jumpInfo,
        float baseValleyY,
        float roadHalf,
        float wallOuter)
    {
        const float kerbW = 1.35f;
        int m = pos.Count;
        var rng = new System.Random(d.index * 1319 + 77);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        var mtnRoot  = MakeGroup(circuitRoot, "02_Mountains_Canyons_Viaducts_And_Berms_P51_P55_P69_P73");
        var mkRoot   = MakeGroup(circuitRoot, "03_MarioKart_Stadium_Balloons_Clouds_And_Coins_P56_P68_P74_P78");
        var townRoot = MakeGroup(circuitRoot, "04_Clustered_Villages_Basecamps_And_Arches_P01_P11_P75");
        var natRoot  = MakeGroup(circuitRoot, "05_Dense_Forest_Groves_And_3D_Grass_P12_P25");
        var rivRoot  = MakeGroup(circuitRoot, "06_Rushing_Rivers_Geothermal_Clusters_And_Wildlife_P26_P40_P76_P80");
        var hazRoot  = MakeGroup(circuitRoot, "07_Chasm_Jumps_Trick_Ramps_And_Dynamic_Hazards_P41_P50_P63_P79");
        var fxRoot   = MakeGroup(circuitRoot, "08_Unity_ParticleSystems_Weather_Smoke_Steam_And_Embers");

        var kit = LoadIndexedKitPrefabs($"{KitsRoot}/{d.folder}", $"{d.id}_P", 80);
        var roadKit = LoadIndexedKitPrefabs($"{KitsRoot}/00_Carreteras_Biomas", "Road_", 24);
        var grassKit = LoadIndexedKitPrefabs($"{KitsRoot}/00_Cesped_Procedural", "Grass_", 16);

        mats.TryGetValue("FX_Mat_SteamSmoke", out Material smokeMat);
        mats.TryGetValue("FX_Mat_WeatherFlake", out Material flakeMat);
        mats.TryGetValue("FX_Mat_EmberGlow", out Material emberMat);

        float TerrainH(float wx, float wz) =>
            EvaluateSculptedTerrainHeight(wx, wz, d, pos, centroid, craterCenter, jumpInfo, wallOuter, baseValleyY, out _, out _);

        bool InJumpZone(int idx, int pad = 10)
        {
            if (!jumpInfo.valid) return false;
            int k = (idx % m + m) % m;
            return k >= jumpInfo.rampStart - pad && k <= jumpInfo.gapEnd + pad;
        }

        bool FarFromRoad(Vector3 p, float minClear, int skipCenter = -1, int skipHalfSpan = 0)
        {
            float sq = minClear * minClear;
            for (int i = 0; i < m; i += 2)
            {
                if (skipCenter >= 0)
                {
                    int di = Mathf.Abs(i - skipCenter);
                    if (Mathf.Min(di, m - di) <= skipHalfSpan) continue;
                }
                float dx = pos[i].x - p.x, dz = pos[i].z - p.z;
                if (dx * dx + dz * dz < sq) return false;
            }
            return true;
        }

        GameObject Spawn(GameObject prefab, Transform parent, Vector3 p, Quaternion rot, Vector3 scale, bool stripColliders = true)
        {
            if (prefab == null) return null;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.SetPositionAndRotation(p, rot);
            inst.transform.localScale = scale;
            UpgradeInstanceMaterials(inst, mats);
            if (stripColliders)
            {
                foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);
            }
            return inst;
        }

        GameObject SpawnU(GameObject prefab, Transform parent, Vector3 p, Quaternion rot, float scale = 1f, bool stripColliders = true) =>
            Spawn(prefab, parent, p, rot, Vector3.one * scale, stripColliders);

        // Locate Summit / Mountain Tunnel (~39% lap) so nothing collides with tunnel portals
        int tunnelIdx = FindStraightestSample(fwd, Mathf.RoundToInt(m * 0.40f), Mathf.RoundToInt(m * 0.06f));
        bool InTunnelZone(int idx, int pad = 14)
        {
            int di = Mathf.Abs(((idx % m) + m) % m - tunnelIdx);
            return Mathf.Min(di, m - di) <= pad;
        }

        // ════════════════════════════════════════════════════════════════════════
        //  1. COLOSSAL CENTRAL INFIELD CRATER / CALDERA / LAGOON (`P73` + `P01` + 45m ERUPTION/MIST PLUME!)
        // ════════════════════════════════════════════════════════════════════════
        float craterBaseY = TerrainH(craterCenter.x, craterCenter.z) - 1.2f;
        Vector3 craterPos = new Vector3(craterCenter.x, craterBaseY, craterCenter.z);
        var craterGo = SpawnU(kit[73], mtnRoot, craterPos, Quaternion.Euler(0f, R(0f, 360f), 0f), 1.48f);
        if (craterGo != null)
        {
            foreach (var mf in craterGo.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.gameObject.name.IndexOf("FX_Crater", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var anim = mf.gameObject.AddComponent<MarioKartAliveAnimator>();
                    anim.kind = MarioKartAliveAnimator.AnimKind.WaterOrLavaFlowUV;
                    anim.uvScrollSpeed = new Vector2(0.03f, -0.05f);
                }
            }
        }

        // Hero Regional Monument (`P01` — Smoking Nevado Volcano, Piedra del Peñol, Tepuy, Las Lajas, etc.) rising inside the caldera!
        Vector3 heroPos = new Vector3(craterCenter.x, craterBaseY + 0.8f, craterCenter.z);
        SpawnU(kit[1], townRoot, heroPos, Quaternion.LookRotation(Flat(pos[0] - heroPos), Vector3.up), 1.75f);

        // Ring of Scenic Spires (`P55`) & Geothermal/Waterfall Clusters (`P76`) around the Central Crater Rim!
        for (int k = 0; k < 6; k++)
        {
            float ang = (k / 6f) * Mathf.PI * 2f + 0.35f;
            Vector3 rp = craterPos + new Vector3(Mathf.Cos(ang) * 44f, 0f, Mathf.Sin(ang) * 44f);
            rp.y = TerrainH(rp.x, rp.z) - 0.6f;
            if (FarFromRoad(rp, wallOuter + 10f))
            {
                SpawnU(kit[k % 2 == 0 ? 55 : 76], mtnRoot, rp, Quaternion.LookRotation(Flat(craterPos - rp), Vector3.up), R(1.15f, 1.45f));
                CreateSteamOrSmokePlume(fxRoot, $"FX_CraterRim_Plume_{k}", rp + Vector3.up * 3.5f, smokeMat, d, scale: 1.25f);
            }
        }

        // Giant 45m Billowing Central Crater Smoke / Mist Column + Glowing Volcanic Embers!
        CreateCraterHeroPlume(fxRoot, craterPos + Vector3.up * (d.index == 4 ? 22f : 10f), smokeMat, emberMat, d);

        // ════════════════════════════════════════════════════════════════════════
        //  2. CLOSE DOUBLE-LAYERED 360° MOUNTAIN CORRIDOR (195m..340m, NOT 720m!)
        //     + MASSIVE FLANK MOUNTAINS RIGHT UNDER/BESIDE THE +32m MOUNTAIN CLIMB!
        // ════════════════════════════════════════════════════════════════════════
        const int innerPeaks = 14;
        for (int k = 0; k < innerPeaks; k++)
        {
            float ang = (k / (float)innerPeaks) * Mathf.PI * 2f + R(-0.06f, 0.06f);
            Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            Vector3 ip = new Vector3(centroid.x, 0f, centroid.z) + dir * R(205f, 265f);
            int guard = 0;
            while (!FarFromRoad(ip, 52f) && guard++ < 5) ip += dir * 36f;
            ip.y = TerrainH(ip.x, ip.z) - 2.5f;
            SpawnU(kit[51], mtnRoot, ip, Quaternion.LookRotation(-dir, Vector3.up), R(1.65f, 2.35f));

            float angOut = ang + Mathf.PI / innerPeaks;
            Vector3 dirOut = new Vector3(Mathf.Cos(angOut), 0f, Mathf.Sin(angOut));
            Vector3 op = new Vector3(centroid.x, 0f, centroid.z) + dirOut * R(300f, 385f);
            while (!FarFromRoad(op, 65f) && guard++ < 10) op += dirOut * 40f;
            op.y = TerrainH(op.x, op.z) - 3.5f;
            SpawnU(kit[52], mtnRoot, op, Quaternion.LookRotation(-dirOut, Vector3.up), R(2.1f, 2.85f));
        }

        // Press 4 Colossal Hero Mountains (`P51`) right alongside the Mountain Climb & Summit Pass (`22%..48%` lap)!
        float[] climbMountainFracs = { 0.23f, 0.31f, 0.38f, 0.47f };
        for (int cm = 0; cm < climbMountainFracs.Length; cm++)
        {
            int ci = Mathf.RoundToInt(climbMountainFracs[cm] * m) % m;
            float side = (cm % 2 == 0) ? 1f : -1f;
            Vector3 mp = pos[ci] + rgt[ci] * (side * (wallOuter + 38f));
            mp.y = TerrainH(mp.x, mp.z) - 2.0f;
            if (FarFromRoad(mp, wallOuter + 24f))
                SpawnU(kit[51], mtnRoot, mp, Quaternion.LookRotation(-rgt[ci] * side, Vector3.up), R(1.45f, 1.90f));
        }

        // ════════════════════════════════════════════════════════════════════════
        //  3. ZERO FLOATING ROADS/BARRIERS: AUTOMATIC `P70` VIADUCT SUPPORTS UNDER ALL
        //     ELEVATED SECTIONS + CONTINUOUS `P69` TOPOGRAPHIC BERMS ALONG GROUNDED BORDERS!
        // ════════════════════════════════════════════════════════════════════════
        for (int i = 0; i < m; i += 6) // Every 15m around the entire lap!
        {
            if (InJumpZone(i, 5)) continue;
            float groundUnder = TerrainH(pos[i].x, pos[i].z);
            float clearHeight = pos[i].y - groundUnder;

            if (clearHeight > 2.3f)
            {
                // Plant Heavy Structural Viaduct Support Piers (`P70`: 18.0m native height) right under the road & guardrails!
                float neededH = clearHeight + 2.8f; // Sink footings 2.8m into the mountain slope below!
                float yScale = Mathf.Clamp(neededH / 18.0f, 0.28f, 2.6f);
                Vector3 supportBase = pos[i] - Vector3.up * (18.0f * yScale + 0.18f);
                Quaternion supportRot = Quaternion.LookRotation(Flat(fwd[i]), Vector3.up);
                Spawn(kit[70], mtnRoot, supportBase, supportRot, new Vector3(1.02f, yScale, 1.0f));
            }

            // Along grounded or mildly banked stretches (`clearHeight < 6.0f`, outside Start/Finish Stadium), hug outer barriers with `P69` Topographic Berms!
            if (clearHeight < 6.0f && !InTunnelZone(i, 14) && i > 21 && i < m - 21)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    if ((i / 6 + (side > 0 ? 1 : 0)) % 2 != 0) continue;
                    Vector3 bp = pos[i] + rgt[i] * (side * (wallOuter + 3.8f));
                    float bGround = TerrainH(bp.x, bp.z);
                    bp.y = Mathf.Min(pos[i].y - 0.35f, bGround + 0.15f);
                    if (FarFromRoad(bp, wallOuter + 1.4f, i, 6))
                    {
                        // In Blender P69 faces `-X` toward road when aligned along `Y` (`+Z` Unity forward):
                        Quaternion alignWall = Quaternion.LookRotation(Flat(fwd[i]), Vector3.up);
                        if (side < 0) alignWall *= Quaternion.Euler(0f, 180f, 0f);
                        SpawnU(kit[69], mtnRoot, bp, alignWall, R(0.95f, 1.22f));
                    }
                }
            }
        }

        // ════════════════════════════════════════════════════════════════════════
        //  4. MOUNTAIN CLIMB, SPLIT-MOUNTAIN CANYON GORGE ("PASA ENTRE MONTAÑAS" — `P72` & `P53`),
        //     COLOSSAL NATURAL STONE/GLACIER ARCH (`P71`) & 4-SEGMENT SUMMIT TUNNEL (`P54`)!
        // ════════════════════════════════════════════════════════════════════════
        // 4-Segment Summit Mountain Tunnel (`P54`) at ~40% lap!
        for (int tSeg = -2; tSeg <= 1; tSeg++)
        {
            int ti = (tunnelIdx + tSeg * 6 + m) % m;
            SpawnU(kit[54], mtnRoot, pos[ti] + Vector3.down * 0.25f, Quaternion.LookRotation(Flat(fwd[ti]), Vector3.up), 1.08f);
        }

        // Colossal Natural Stone / Glacier Ice / Tepuy Bridge Arch (`P71`) spanning the high mountain climb (~29% lap)!
        int natArchIdx = FindStraightestSample(fwd, Mathf.RoundToInt(m * 0.29f), 14);
        SpawnU(kit[71], mtnRoot, pos[natArchIdx] + Vector3.down * 0.45f, Quaternion.LookRotation(Flat(fwd[natArchIdx]), Vector3.up), 1.06f);

        // Narrow Split-Mountain Canyon Pass (`P72` 30m tall walls on BOTH sides of the climb & descent curves: 23%..36% & 46%..55%)!
        for (int i = Mathf.RoundToInt(m * 0.22f); i < Mathf.RoundToInt(m * 0.56f); i += 10)
        {
            if (InTunnelZone(i, 15) || Mathf.Abs(i - natArchIdx) < 7 || InJumpZone(i, 10)) continue;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 wp = pos[i] + rgt[i] * (side * (wallOuter + 7.6f));
                wp.y = pos[i].y - 1.6f;
                if (!FarFromRoad(wp, wallOuter + 4.2f, i, 7)) continue;
                Quaternion alignCanyon = Quaternion.LookRotation(Flat(fwd[i]), Vector3.up);
                if (side < 0) alignCanyon *= Quaternion.Euler(0f, 180f, 0f);
                GameObject cliffPrefab = ((i / 10 + (side > 0 ? 0 : 1)) % 3 == 0) ? kit[53] : kit[72];
                if (cliffPrefab == kit[53])
                    alignCanyon = Quaternion.LookRotation(-rgt[i] * side, Vector3.up);
                SpawnU(cliffPrefab, mtnRoot, wp, alignCanyon, R(1.02f, 1.22f));
            }
        }

        // Also wrap sharp outer valley/coaster corners (`58%..89%`) with towering `P72` / `P53` cliff walls so turns feel framed!
        for (int i = Mathf.RoundToInt(m * 0.58f); i < Mathf.RoundToInt(m * 0.89f); i += 9)
        {
            if (InJumpZone(i, 10)) continue;
            float turn = Vector3.SignedAngle(Flat(fwd[(i - 6 + m) % m]), Flat(fwd[(i + 6) % m]), Vector3.up);
            if (Mathf.Abs(turn) < 15f) continue;
            float outSide = -Mathf.Sign(turn);
            Vector3 cp = pos[i] + rgt[i] * (outSide * (wallOuter + 8.0f));
            cp.y = pos[i].y - 1.4f;
            if (FarFromRoad(cp, wallOuter + 4.5f, i, 7))
            {
                Quaternion align = Quaternion.LookRotation(Flat(fwd[i]), Vector3.up);
                if (outSide < 0) align *= Quaternion.Euler(0f, 180f, 0f);
                SpawnU(kit[72], mtnRoot, cp, align, 1.08f);
            }
        }

        // ════════════════════════════════════════════════════════════════════════
        //  5. REAL BROKEN-BRIDGE CHASM JUMP (`P79`) + ACROBATIC SKY-RING TRICK RAMPS (`P63` -> `JumpRamp_SkyTrick`)!
        // ════════════════════════════════════════════════════════════════════════
        if (jumpInfo.valid)
        {
            // Broken-Bridge Launch Towers (`P79`) on both the takeoff lip and landing lip!
            int takeOffIdx = (jumpInfo.gapStart - 1 + m) % m;
            int landIdx = (jumpInfo.gapEnd + 1) % m;
            SpawnU(kit[79], hazRoot, pos[takeOffIdx] + Vector3.down * 0.35f, Quaternion.LookRotation(Flat(fwd[takeOffIdx]), Vector3.up), 1.04f);
            SpawnU(kit[79], hazRoot, pos[landIdx] + Vector3.down * 0.35f, Quaternion.LookRotation(-Flat(fwd[landIdx]), Vector3.up), 0.96f);

            // Rushing River / Bubbling Lava Fissure (`P80` / `P39`) + Waterfalls/Geysers down in the chasm gorge below the jump!
            Vector3 gorgeFloor = new Vector3(jumpInfo.chasmCenter.x, baseValleyY - 5.9f, jumpInfo.chasmCenter.z);
            for (int s = -2; s <= 2; s++)
            {
                if (s == 0) continue;
                Vector3 wfPos = gorgeFloor + jumpInfo.chasmRight * (s * 16f);
                SpawnU(kit[d.surroundingWaterIsLava || d.index == 4 ? 40 : 35], rivRoot, wfPos, Quaternion.LookRotation(-jumpInfo.chasmForward, Vector3.up), 1.85f);
                CreateSteamOrSmokePlume(fxRoot, $"FX_ChasmJump_Mist_{s}", wfPos + Vector3.up * 2.0f, smokeMat, d, scale: 1.35f);
            }
        }

        // Two Acrobatic Trick Ramps + Glowing Sky Boost Rings (`P63` with `JumpRamp_SkyTrick` collider -> real Mario Kart mid-air tricks!)
        float[] trickFracs = { 0.18f, 0.49f };
        foreach (float tf in trickFracs)
        {
            int ri = FindStraightestSample(fwd, Mathf.RoundToInt(tf * m), 14);
            if (InTunnelZone(ri, 18) || InJumpZone(ri, 16)) continue;
            var rampGo = SpawnU(kit[63], hazRoot, pos[ri] - up[ri] * 0.08f, Quaternion.LookRotation(fwd[ri], up[ri]), 0.92f, stripColliders: true);
            if (rampGo != null)
            {
                foreach (var mf in rampGo.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.gameObject.name.IndexOf("Road_", StringComparison.OrdinalIgnoreCase) >= 0 && mf.sharedMesh != null)
                    {
                        mf.gameObject.name = "JumpRamp_SkyTrick";
                        mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    }
                }
                BoostPad.Create(hazRoot, pos[ri] + up[ri] * 0.42f, fwd[ri], up[ri], 6.4f, 5.0f);
            }
        }

        // Side Fire-Ring Turbo Jump Ramp (`P46` -> `JumpRamp_FireRing` + `P37` Ring of Fire) at ~60% lap!
        int fireRampIdx = FindStraightestSample(fwd, Mathf.RoundToInt(0.60f * m), 12);
        if (!InTunnelZone(fireRampIdx, 18) && !InJumpZone(fireRampIdx, 14))
        {
            var jr = SpawnU(kit[46], hazRoot, pos[fireRampIdx] + rgt[fireRampIdx] * -3.2f, Quaternion.LookRotation(fwd[fireRampIdx], up[fireRampIdx]), 1.05f, stripColliders: true);
            if (jr != null)
            {
                jr.name = "JumpRamp_FireRing";
                foreach (var mf in jr.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null) { mf.gameObject.name = "JumpRamp_FireRing"; mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; }
                BoostPad.Create(hazRoot, pos[fireRampIdx] + rgt[fireRampIdx] * -3.2f + up[fireRampIdx] * 0.25f, fwd[fireRampIdx], up[fireRampIdx], 4.4f, 4.5f);
                SpawnU(kit[37], hazRoot, pos[(fireRampIdx + 4) % m] + rgt[fireRampIdx] * -3.2f + up[fireRampIdx] * 0.9f, Quaternion.LookRotation(fwd[fireRampIdx], up[fireRampIdx]), 1.3f);
            }
        }

        // ════════════════════════════════════════════════════════════════════════
        //  6. TWO RUSHING CROSS-TRACK RIVER CROSSINGS ("ATRAVIESA RÍOS" — `P80_Cruce_Rio_Caudaloso_32m`)
        //     + DENSE GEOTHERMAL FUMAROLE / WATERFALL GROTTO ZONE (`P76` + 15m STEAM PLUMES)!
        // ════════════════════════════════════════════════════════════════════════
        float[] riverFracs = { 0.78f, 0.86f };
        for (int rf = 0; rf < riverFracs.Length; rf++)
        {
            int fi = FindStraightestSample(fwd, Mathf.RoundToInt(riverFracs[rf] * m), 10);
            if (InJumpZone(fi, 12)) continue;
            var riverGo = SpawnU(kit[80], rivRoot, pos[fi] + up[fi] * 0.01f, Quaternion.LookRotation(fwd[fi], up[fi]), 1.06f, stripColliders: true);
            if (riverGo != null)
            {
                foreach (var mf in riverGo.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.gameObject.name.IndexOf("Road_RiverBed", StringComparison.OrdinalIgnoreCase) >= 0 && mf.sharedMesh != null)
                    {
                        mf.gameObject.name = "Road_RiverBed";
                        mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    }
                    else if (mf.gameObject.name.IndexOf("FX_Water", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var anim = mf.gameObject.AddComponent<MarioKartAliveAnimator>();
                        anim.kind = MarioKartAliveAnimator.AnimKind.WaterOrLavaFlowUV;
                        anim.uvScrollSpeed = new Vector2(0.28f, -0.06f);
                    }
                }
            }
            // Waterfall Splash Mist Particle Systems on both banks of the river crossing!
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 sp = pos[fi] + rgt[fi] * (side * (roadHalf + 4.5f)) + Vector3.up * 1.2f;
                CreateSteamOrSmokePlume(fxRoot, $"FX_RiverCrossing_Spray_{rf}_{side}", sp, smokeMat, d, scale: 0.95f);
            }
        }

        // Dense Geothermal Fumarole / Waterfall Grotto Micro-Zone (`74%..90%` lap — 6 grouped `P76` clusters + 15m steam columns!)
        for (int g = 0; g < 6; g++)
        {
            float gf = 0.75f + g * 0.026f;
            int gi = Mathf.RoundToInt(gf * m) % m;
            if (InJumpZone(gi, 10)) continue;
            float side = (g % 2 == 0) ? 1f : -1f;
            Vector3 gp = pos[gi] + rgt[gi] * (side * (wallOuter + 6.2f));
            gp.y = pos[gi].y - 0.5f;
            if (FarFromRoad(gp, wallOuter + 3.2f, gi, 6))
            {
                Quaternion align = Quaternion.LookRotation(Flat(fwd[gi]), Vector3.up);
                if (side < 0) align *= Quaternion.Euler(0f, 180f, 0f);
                SpawnU(kit[76], rivRoot, gp, align, R(1.08f, 1.28f));
                CreateSteamOrSmokePlume(fxRoot, $"FX_Geothermal_Steam_{g}", gp + Vector3.up * 3.8f, smokeMat, d, scale: 1.45f);
            }
        }

        // ════════════════════════════════════════════════════════════════════════
        //  7. MICRO-ZONE CLUSTERING:
        //     A) START/FINISH STADIUM ARENA (`P02`, `P77`, 8x `P56` GRANDSTANDS, 8x `P74` CONTINUOUS SPONSOR WALLS,
        //        `P64` PICÓS, `P66` JUMBOTRONS, `P67` GIANT MASCOTS, `P68` LAKITU DRONES!)
        //     B) DENSE CLUSTERED VILLAGE / MOUNTAIN BASECAMP (`10%..23%` LAP — 6x `P75` + COURTYARDS + CHIMNEY SMOKE!)
        // ════════════════════════════════════════════════════════════════════════
        SpawnU(kit[2], townRoot, pos[0], Quaternion.LookRotation(Flat(fwd[0]), Vector3.up), 1.08f);
        int gantryStartIdx = (10) % m;
        SpawnU(kit[77], mkRoot, pos[gantryStartIdx], Quaternion.LookRotation(Flat(fwd[gantryStartIdx]), Vector3.up), 1.04f);

        int summitGantryIdx = (tunnelIdx - 16 + m) % m;
        SpawnU(kit[77], mkRoot, pos[summitGantryIdx], Quaternion.LookRotation(Flat(fwd[summitGantryIdx]), Vector3.up), 1.04f);

        int midArchIdx = Mathf.RoundToInt(m * 0.57f) % m;
        if (!InJumpZone(midArchIdx, 10))
            SpawnU(kit[3], townRoot, pos[midArchIdx], Quaternion.LookRotation(Flat(fwd[midArchIdx]), Vector3.up), 1.08f);

        float[] buntingFracs = { 0.13f, 0.25f, 0.52f, 0.74f, 0.90f };
        foreach (float bf in buntingFracs)
        {
            int bi = Mathf.RoundToInt(bf * m) % m;
            if (!InTunnelZone(bi, 14) && !InJumpZone(bi, 10))
                SpawnU(kit[65], mkRoot, pos[bi], Quaternion.LookRotation(Flat(fwd[bi]), Vector3.up), 1.05f);
        }

        // Continuous Sponsor Walls + Floodlights (`P74`) & Shoulder-to-Shoulder Fan Grandstands (`P56`) in Start/Finish Stadium!
        int[] stadiumOffsets = { -18, -11, -4, 4, 11, 18 };
        for (int s = 0; s < stadiumOffsets.Length; s++)
        {
            int si = (stadiumOffsets[s] + m) % m;
            for (int side = -1; side <= 1; side += 2)
            {
                // Front row right behind the guardrail: Continuous Sponsor Wall + Tire Stacks + Floodlights (`P74`)
                Vector3 sp = pos[si] + rgt[si] * (side * (wallOuter + 1.4f));
                sp.y = pos[si].y - 0.15f;
                Quaternion alignWall = Quaternion.LookRotation(Flat(fwd[si]), Vector3.up);
                if (side < 0) alignWall *= Quaternion.Euler(0f, 180f, 0f);
                SpawnU(kit[74], mkRoot, sp, alignWall, 1.0f);

                // Second elevated stadium tier right behind the sponsor boards: Packed Cheering Grandstands (`P56`) & Picó Party Tents (`P64`)!
                Vector3 gp = pos[si] + rgt[si] * (side * (wallOuter + 6.8f));
                gp.y = pos[si].y + 0.35f;
                if (!FarFromRoad(gp, wallOuter + 3.2f, si, 8)) continue;
                Quaternion faceRoad = Quaternion.LookRotation(-rgt[si] * side, Vector3.up);
                if (s == 0 || s == 5)
                {
                    var pico = SpawnU(kit[64], mkRoot, gp, faceRoad, 1.15f);
                    AttachAnim(pico, MarioKartAliveAnimator.AnimKind.PicoBassPulse, 1.0f, 1.0f, s * 1.1f);
                }
                else
                {
                    SpawnU(kit[56], mkRoot, gp, faceRoad, 1.12f);
                }
            }
        }

        // Start-Grid Lakitu Semaphore Drones (`P68`), Giant Cheering Mascots (`P67`) & Live Jumbotrons (`P66`)
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 dp = pos[2] + rgt[2] * (side * (roadHalf + 3.0f)) + Vector3.up * 2.2f;
            var drone = SpawnU(kit[68], mkRoot, dp, Quaternion.LookRotation(-Flat(fwd[2]), Vector3.up), 1.12f);
            AttachAnim(drone, MarioKartAliveAnimator.AnimKind.LakituDrone, 1.0f, 0.55f, side * 1.2f);

            int mi = (7 + m) % m;
            Vector3 mp = pos[mi] + rgt[mi] * (side * (wallOuter + 5.2f));
            mp.y = pos[mi].y;
            var masc = SpawnU(kit[67], mkRoot, mp, Quaternion.LookRotation(-rgt[mi] * side, Vector3.up), 1.22f);
            AttachAnim(masc, MarioKartAliveAnimator.AnimKind.CheeringMascot, 1.08f, 1.0f, side * 0.8f);

            int ji = (15 + m) % m;
            Vector3 jp = pos[ji] + rgt[ji] * (side * (wallOuter + 5.8f));
            jp.y = pos[ji].y;
            SpawnU(kit[66], mkRoot, jp, Quaternion.LookRotation(-rgt[ji] * side, Vector3.up), 1.2f);
        }

        // Dense Clustered Colombian Village / Basecamp Zone (`9%..22%` lap — 6x `P75` 24m Village Clusters + Courtyard Props + Chimney Smoke!)
        for (int v = 0; v < 6; v++)
        {
            int vi = Mathf.RoundToInt((0.09f + v * 0.024f) * m) % m;
            int side = (v % 2 == 0) ? 1 : -1;
            Vector3 vp = pos[vi] + rgt[vi] * (side * (wallOuter + 8.0f));
            vp.y = pos[vi].y - 0.35f;
            if (FarFromRoad(vp, wallOuter + 4.2f, vi, 8))
            {
                Quaternion alignVillage = Quaternion.LookRotation(Flat(fwd[vi]), Vector3.up);
                if (side < 0) alignVillage *= Quaternion.Euler(0f, 180f, 0f);
                SpawnU(kit[75], townRoot, vp, alignVillage, R(1.05f, 1.18f));

                // Cozy Chimney Smoke curling up from the village cluster roofs!
                CreateChimneySmoke(fxRoot, $"FX_Village_Chimney_{v}", vp + Vector3.up * 8.6f, smokeMat);

                // Opposite side of road: tight courtyard pair of regional buildings (`P04..P11`) + vehicle (`P47`) + fence (`P50`) + lantern (`P49`)!
                int opp = -side;
                Vector3 op1 = pos[vi] + rgt[vi] * (opp * (wallOuter + 13.5f));
                op1.y = pos[vi].y - 0.3f;
                if (FarFromRoad(op1, wallOuter + 8.5f, vi, 7))
                {
                    Quaternion faceTrack = Quaternion.LookRotation(-rgt[vi] * opp, Vector3.up);
                    SpawnU(kit[4 + (v * 2) % 8], townRoot, op1, faceTrack, R(1.18f, 1.35f));
                    SpawnU(kit[4 + (v * 2 + 1) % 8], townRoot, op1 + Flat(fwd[vi]) * 7.2f, faceTrack * Quaternion.Euler(0f, -12f, 0f), R(1.15f, 1.32f));
                    SpawnU(kit[47], townRoot, pos[vi] + rgt[vi] * (opp * (wallOuter + 5.2f)) + Flat(fwd[vi]) * 3.2f, faceTrack * Quaternion.Euler(0f, 78f, 0f), 1.15f);
                    SpawnU(kit[50], townRoot, pos[vi] + rgt[vi] * (opp * (wallOuter + 1.5f)), faceTrack, 1.1f);
                    SpawnU(kit[49], townRoot, pos[vi] + rgt[vi] * (opp * (wallOuter + 1.7f)) + Flat(fwd[vi]) * 2.5f, faceTrack, 1.15f);
                }
            }
        }

        // (Modular road surface visuals are baked directly into the continuous spline road & P70/P71/P79/P80 bridges!)

        // ════════════════════════════════════════════════════════════════════════
        //  8. SHARP-CORNER `>>>` NEON CHEVRONS (`P59`), APEX GOLD COINS (`P61`),
        //     CRYSTAL ITEM SHRINES (`P60`), WARP PIPES (`P62`) & DYNAMIC `TrackHazard`s (`P41..P45`)!
        // ════════════════════════════════════════════════════════════════════════
        int lastCornerSample = -40;
        int cornerIdxCounter = 0;
        for (int i = 18; i < m - 18; i += 6)
        {
            if (InTunnelZone(i, 16) || InJumpZone(i, 12)) continue;
            Vector3 fA = Flat(fwd[(i - 6 + m) % m]);
            Vector3 fB = Flat(fwd[(i + 6) % m]);
            float turnAng = Vector3.SignedAngle(fA, fB, Vector3.up);
            if (Mathf.Abs(turnAng) < 15f || (i - lastCornerSample) < 20) continue;

            lastCornerSample = i;
            cornerIdxCounter++;
            float outsideSide = -Mathf.Sign(turnAng);
            float insideSide = Mathf.Sign(turnAng);

            // Continuous Sponsor Wall (`P74`) + Glowing `>>>` Neon Chevron Sign (`P59`) hugging the outer turn!
            Vector3 signPos = pos[i] + rgt[i] * (outsideSide * (wallOuter + 2.2f));
            signPos.y = pos[i].y - 0.15f;
            if (FarFromRoad(signPos, wallOuter + 1.0f, i, 6))
            {
                var signGo = SpawnU(kit[59], mkRoot, signPos, Quaternion.LookRotation(Flat(fwd[i]), Vector3.up), 1.15f);
                if (signGo != null && turnAng < 0f)
                    signGo.transform.localScale = new Vector3(-1.15f, 1.15f, 1.15f);
            }

            // Curved Arc of 5 Gleaming Golden El Dorado Coins (`P61`) on the inside racing apex!
            for (int c = -2; c <= 2; c++)
            {
                int ci = (i + c * 2 + m) % m;
                if (InJumpZone(ci, 4)) continue;
                Vector3 coinPos = pos[ci] + rgt[ci] * (insideSide * (roadHalf * 0.56f)) + up[ci] * 0.16f;
                var coinGo = SpawnU(kit[61], mkRoot, coinPos, Quaternion.LookRotation(Flat(fwd[ci]), Vector3.up), 1.0f);
                AttachAnim(coinGo, MarioKartAliveAnimator.AnimKind.SpinCoinOrBox, 1.0f, 0.22f, c * 0.5f + cornerIdxCounter);
            }

            // Corner Mega-Props behind outer wall: Jumbotron (`P66`), Mascot (`P67`), Grandstand (`P56`), Warp Pipe (`P62`), Picó (`P64`)
            int oi = (i + 4) % m;
            Vector3 outerPropPos = pos[oi] + rgt[oi] * (outsideSide * (wallOuter + 6.5f));
            outerPropPos.y = pos[oi].y - 0.2f;
            if (FarFromRoad(outerPropPos, wallOuter + 3.2f, oi, 6))
            {
                Quaternion faceTrack = Quaternion.LookRotation(-rgt[oi] * outsideSide, Vector3.up);
                int pick = cornerIdxCounter % 5;
                if (pick == 0) SpawnU(kit[66], mkRoot, outerPropPos, faceTrack, 1.2f);
                else if (pick == 1)
                {
                    var masc = SpawnU(kit[67], mkRoot, outerPropPos, faceTrack, 1.22f);
                    AttachAnim(masc, MarioKartAliveAnimator.AnimKind.CheeringMascot, 1.1f, 1.0f, cornerIdxCounter);
                }
                else if (pick == 2) SpawnU(kit[56], mkRoot, outerPropPos, faceTrack, 1.08f);
                else if (pick == 3) SpawnU(kit[62], mkRoot, outerPropPos, faceTrack, 1.2f);
                else
                {
                    var pico = SpawnU(kit[64], mkRoot, outerPropPos, faceTrack, 1.15f);
                    AttachAnim(pico, MarioKartAliveAnimator.AnimKind.PicoBassPulse, 1.0f, 1.0f, cornerIdxCounter);
                }
            }
        }

        // Crystal Item Shrines (`P60`) & Corner Marshal Drones (`P68`)
        float[] crystalFracs = { 0.15f, 0.34f, 0.56f, 0.83f };
        for (int k = 0; k < crystalFracs.Length; k++)
        {
            int ci = Mathf.RoundToInt(crystalFracs[k] * m) % m;
            if (InJumpZone(ci, 8)) continue;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 sp = pos[ci] + rgt[ci] * (side * (roadHalf + 2.3f));
                var cr = SpawnU(kit[60], mkRoot, sp, Quaternion.LookRotation(Flat(fwd[ci]), Vector3.up), 1.08f);
                AttachAnim(cr, MarioKartAliveAnimator.AnimKind.SpinCoinOrBox, 0.85f, 0.28f, k + side);
            }
        }

        // 3 Deterministic `TrackHazard` Mario Kart Dynamic Obstacles (`P41` Thwomp, `P43` Sweeper, `P45` Minecart/Boulder)
        float[] hazFracs = { 0.16f, 0.48f, 0.81f };
        int[] hazSlots = { 41, 43, 45 };
        for (int h = 0; h < hazFracs.Length; h++)
        {
            int hi = Mathf.RoundToInt(hazFracs[h] * m) % m;
            if (InTunnelZone(hi, 16) || InJumpZone(hi, 14)) hi = (hi + 22) % m;
            bool isSweeper = (hazSlots[h] == 43);

            var hHolder = new GameObject($"MK_TrackHazard_{h + 1}_{d.id}");
            hHolder.layer = 7;
            hHolder.transform.SetParent(hazRoot, false);
            hHolder.transform.SetPositionAndRotation(pos[hi], Quaternion.LookRotation(Flat(fwd[hi]), Vector3.up));

            var th = hHolder.AddComponent<TrackHazard>();
            th.kind = isSweeper ? HazardKind.Sweeper : HazardKind.Gate;
            th.along = dist[hi];
            th.roadHalfWidth = roadHalf;
            th.amplitude = 5.2f;
            th.period = 3.8f + h * 0.5f;
            th.spinSpeed = 58f;
            th.gateHalfWidth = 2.2f;
            th.sweeperSide = (h % 2 == 0) ? 1 : -1;
            th.phase = h * 1.3f;

            Vector3 spawnPos = isSweeper ? (pos[hi] + rgt[hi] * (th.sweeperSide * 3.8f)) : pos[hi];
            var moverGo = SpawnU(kit[hazSlots[h]], hHolder.transform, spawnPos, Quaternion.LookRotation(Flat(fwd[hi]), Vector3.up), 1.08f, stripColliders: true);
            if (moverGo != null)
            {
                SetLayerRecursive(moverGo, 7);
                var bc = moverGo.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 1.4f, 0f);
                bc.size = isSweeper ? new Vector3(5.6f, 2.5f, 1.2f) : new Vector3(2.8f, 2.8f, 2.4f);
                ctrl.dynamicHazards.Add(new ColombiaBiomeSceneController.HazardBinding
                {
                    hazard = th,
                    movingPart = moverGo.transform,
                    lateralAxis = rgt[hi]
                });
            }
        }

        // Swinging Tumbaga Pendulums (`P42`) & Flamethrower / Lava Braziers (`P38`, `P39`, `P40`, `P44`)
        float[] vergeElemFracs = { 0.20f, 0.33f, 0.51f, 0.63f, 0.77f, 0.91f };
        int[] vergeElemSlots = { 42, 38, 39, 40, 44, 38 };
        for (int e = 0; e < vergeElemFracs.Length; e++)
        {
            int ei = Mathf.RoundToInt(vergeElemFracs[e] * m) % m;
            if (InJumpZone(ei, 8)) continue;
            float side = (e % 2 == 0) ? 1f : -1f;
            Vector3 ep = pos[ei] + rgt[ei] * (side * (wallOuter + 2.8f));
            ep.y = pos[ei].y - 0.15f;
            if (!FarFromRoad(ep, wallOuter + 1.2f, ei, 5)) continue;
            var elGo = SpawnU(kit[vergeElemSlots[e]], hazRoot, ep, Quaternion.LookRotation(-rgt[ei] * side, Vector3.up), 1.2f);
            if (vergeElemSlots[e] == 42)
                AttachAnim(elGo, MarioKartAliveAnimator.AnimKind.PendulumSwing, 1.0f, 1.0f, e);
        }

        // ════════════════════════════════════════════════════════════════════════
        //  9. DENSE CLUSTERED FOREST GROVES (`P12..P18` AT 1.4x..2.3x SCALE!),
        //     360+ 3D PROCEDURAL GRASS TUFTS & COLOMBIAN WILDLIFE HERDS (`P26..P32`)!
        // ════════════════════════════════════════════════════════════════════════
        // Plant 18 Dense Multi-Tree Groves (5..7 towering trees clustered together instead of lonely saplings!)
        for (int g = 0; g < 18; g++)
        {
            int gi = ((g * m) / 18 + 9) % m;
            if (InTunnelZone(gi, 15) || InJumpZone(gi, 10)) continue;
            float side = (g % 2 == 0) ? 1f : -1f;
            Vector3 groveCenter = pos[gi] + rgt[gi] * (side * R(wallOuter + 9f, wallOuter + 24f));
            int treeCount = 5 + (g % 3);
            for (int t = 0; t < treeCount; t++)
            {
                Vector3 tp = groveCenter + new Vector3(R(-8.5f, 8.5f), 0f, R(-8.5f, 8.5f));
                tp.y = TerrainH(tp.x, tp.z) - 0.25f;
                if (FarFromRoad(tp, wallOuter + 3.2f))
                    SpawnU(kit[12 + rng.Next(7)], natRoot, tp, Quaternion.Euler(0f, R(0f, 360f), 0f), R(1.45f, 2.35f));
            }
        }

        // Continuous Lush 3D Grass & Wildflower Carpets along verges & berms + Wildlife Groups!
        for (int i = 0; i < m; i += 3)
        {
            if (InTunnelZone(i, 13) || InJumpZone(i, 5)) continue;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 gp = pos[i] + rgt[i] * (side * R(roadHalf + kerbW + 0.9f, wallOuter - 0.5f));
                gp.y = pos[i].y - 0.04f;
                GameObject gPrefab = (rng.NextDouble() < 0.58) ? kit[19 + rng.Next(7)] : grassKit[1 + rng.Next(16)];
                SpawnU(gPrefab, natRoot, gp, Quaternion.Euler(0f, R(0f, 360f), 0f), R(0.95f, 1.45f));
            }

            // Grouped Wildlife (`P26..P32`: pairs/trios grazing or cheering beside the track!)
            if (i % 24 == 0)
            {
                float side = (rng.NextDouble() < 0.5) ? 1f : -1f;
                int aSlot = 26 + rng.Next(7);
                for (int pair = 0; pair < 2; pair++)
                {
                    Vector3 ap = pos[i] + rgt[i] * (side * R(wallOuter + 2.4f, wallOuter + 6.5f)) + Flat(fwd[i]) * (pair * 2.6f);
                    ap.y = Mathf.Max(pos[i].y - 0.25f, TerrainH(ap.x, ap.z));
                    if (FarFromRoad(ap, wallOuter + 1.4f, i, 5))
                        SpawnU(kit[aSlot], rivRoot, ap, Quaternion.LookRotation(-rgt[i] * side, Vector3.up), R(1.15f, 1.45f));
                }
            }
        }

        // ════════════════════════════════════════════════════════════════════════
        //  10. MOVING SKY BALLOONS ON CIRCULAR SPLINES (`P57`), LOW VOLUMETRIC CLOUDS (`P78`),
        //      ORBITING TV BLIMPS (`P58`) & CAMERA-FOLLOWING WEATHER PARTICLE SYSTEM!
        // ════════════════════════════════════════════════════════════════════════
        for (int b = 0; b < 14; b++)
        {
            int bi = ((b * m) / 14 + 7) % m;
            float side = (b % 2 == 0) ? 1f : -1f;
            Vector3 bp = pos[bi] + rgt[bi] * (side * R(wallOuter + 14f, wallOuter + 55f)) + Vector3.up * R(16f, 38f);
            var bal = SpawnU(kit[57], mkRoot, bp, Quaternion.Euler(0f, R(0f, 360f), 0f), R(1.25f, 1.75f));
            var anim = AttachAnim(bal, MarioKartAliveAnimator.AnimKind.SkyBalloonSpline, R(0.75f, 1.15f), R(1.8f, 3.2f), b * 0.85f);
            if (anim != null) anim.orbitRadius = R(18f, 36f);
        }

        // 16 Stylized Low-Poly Volumetric Cloud / Fog Banks (`P78`) floating near the Mountain Summit, Natural Arch & Central Crater!
        for (int c = 0; c < 16; c++)
        {
            Vector3 cp;
            if (c < 10)
            {
                // Mountain Climb, Summit Pass & Viaduct Clouds hugging near road elevation for true aerial depth!
                int ci = Mathf.RoundToInt(((0.22f + c * 0.042f) % 1f) * m) % m;
                float side = (c % 2 == 0) ? 1f : -1f;
                cp = pos[ci] + rgt[ci] * (side * R(wallOuter + 16f, wallOuter + 44f)) + Vector3.up * R(6f, 18f);
            }
            else
            {
                // Low Crater / Valley Mist Banks hovering over the sunken caldera!
                float ang = (c - 10) * (Mathf.PI * 2f / 6f);
                cp = craterPos + new Vector3(Mathf.Cos(ang) * 32f, R(9f, 18f), Mathf.Sin(ang) * 32f);
            }
            var cld = SpawnU(kit[78], mkRoot, cp, Quaternion.Euler(0f, R(0f, 360f), 0f), R(0.95f, 1.55f));
            var cAnim = AttachAnim(cld, MarioKartAliveAnimator.AnimKind.DriftCloud, R(0.7f, 1.1f), R(1.2f, 2.2f), c * 1.1f);
            if (cAnim != null) cAnim.orbitRadius = R(14f, 28f);
        }

        for (int z = 0; z < 4; z++)
        {
            float ang = z * (Mathf.PI * 0.5f);
            Vector3 zp = new Vector3(centroid.x + Mathf.Cos(ang) * 95f, baseValleyY + 46f + z * 7f, centroid.z + Mathf.Sin(ang) * 95f);
            var blimp = SpawnU(kit[58], mkRoot, zp, Quaternion.identity, 1.55f);
            var anim = AttachAnim(blimp, MarioKartAliveAnimator.AnimKind.SkyBlimp, 0.85f + z * 0.12f, 2.0f, z * 1.6f);
            if (anim != null) anim.orbitRadius = 52f + z * 16f;
        }

        // Camera-Following Ambient Weather Particle Rig (Snow + Volcanic Ash/Embers in M04, Petals/Confetti/Mist/Sparkles across M01..M10!)
        ctrl.cameraWeatherRig = CreateBiomeCameraWeatherRig(fxRoot, pos[4 % m] + Vector3.up * 9f, flakeMat, emberMat, d);
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  UNITY 6 URP PARTICLE SYSTEM BUILDERS (WEATHER, CRATER ERUPTION, FUMAROLES & CHIMNEYS)
    // ════════════════════════════════════════════════════════════════════════════
    static Transform CreateBiomeCameraWeatherRig(Transform parent, Vector3 initialPos, Material flakeMat, Material emberMat, BiomeMapDef d)
    {
        var rig = new GameObject($"FX_CameraWeatherRig_{d.id}");
        rig.transform.SetParent(parent, false);
        rig.transform.position = initialPos;

        // Primary Falling / Floating Weather Layer (Snowflakes in M04; Blossoms/Confetti in M01,M05,M10; Mist/Fireflies in M02,M07; Sand/Stars in M03,M06; Neon/Emeralds in M08,M09)
        var primaryGo = new GameObject("PS_Ambient_Primary");
        primaryGo.transform.SetParent(rig.transform, false);
        var ps = primaryGo.AddComponent<ParticleSystem>();
        var psr = primaryGo.GetComponent<ParticleSystemRenderer>();
        if (flakeMat != null) psr.sharedMaterial = flakeMat;

        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 450;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);

        Color cA, cB;
        float grav;
        if (d.index == 4)
        {
            // Falling Andean Snowflakes + Floating Pale Volcanic Ash!
            cA = new Color(0.96f, 0.98f, 1.0f, 0.88f);
            cB = new Color(0.72f, 0.70f, 0.74f, 0.72f);
            grav = 0.22f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.44f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
        }
        else if (d.index == 1 || d.index == 5 || d.index == 10)
        {
            // Floating Golden/Pink Guayacán Petals & Carnival Confetti!
            cA = new Color(1.0f, 0.86f, 0.22f, 0.85f);
            cB = new Color(1.0f, 0.42f, 0.74f, 0.85f);
            grav = 0.12f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.36f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
        }
        else if (d.index == 8 || d.index == 9)
        {
            // Floating Neon / Muzo Emerald Crystal Dust Motes!
            cA = d.index == 9 ? new Color(0.20f, 1.0f, 0.68f, 0.85f) : new Color(0.22f, 0.92f, 1.0f, 0.82f);
            cB = new Color(0.85f, 0.42f, 1.0f, 0.80f);
            grav = -0.03f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.34f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
        }
        else
        {
            // Tropical Waterfall Mist / Golden Coastal Breeze Motes!
            cA = new Color(1.0f, 0.96f, 0.84f, 0.65f);
            cB = new Color(0.75f, 0.98f, 0.86f, 0.65f);
            grav = 0.04f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.40f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        }
        main.gravityModifier = grav;
        main.startColor = new ParticleSystem.MinMaxGradient(cA, cB);

        var em = ps.emission;
        em.rateOverTime = 58f;

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(72f, 26f, 72f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.85f;
        noise.frequency = 0.35f;

        // Secondary Glowing Volcanic Embers / Fireflies Layer for M04, M06, M07, M08, M09!
        if (d.index == 4 || d.index == 6 || d.index == 7 || d.index == 8 || d.index == 9)
        {
            var subGo = new GameObject("PS_Ambient_GlowingEmbersOrFireflies");
            subGo.transform.SetParent(rig.transform, false);
            var ps2 = subGo.AddComponent<ParticleSystem>();
            var psr2 = subGo.GetComponent<ParticleSystemRenderer>();
            if (emberMat != null) psr2.sharedMaterial = emberMat;

            var m2 = ps2.main;
            m2.loop = true; m2.prewarm = true; m2.playOnAwake = true;
            m2.simulationSpace = ParticleSystemSimulationSpace.World;
            m2.maxParticles = 180;
            m2.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 5.8f);
            m2.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.32f);
            m2.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
            m2.gravityModifier = -0.08f; // Gently rising glowing embers / fireflies!
            Color g1 = (d.index == 4 || d.index == 6) ? new Color(1.0f, 0.48f, 0.10f, 0.95f)
                     : (d.index == 9) ? new Color(0.18f, 1.0f, 0.62f, 0.95f)
                     : new Color(0.95f, 1.0f, 0.35f, 0.90f);
            m2.startColor = new ParticleSystem.MinMaxGradient(g1, Color.white);

            var e2 = ps2.emission; e2.rateOverTime = 24f;
            var s2 = ps2.shape; s2.shapeType = ParticleSystemShapeType.Box; s2.scale = new Vector3(68f, 22f, 68f);
            var n2 = ps2.noise; n2.enabled = true; n2.strength = 1.1f; n2.frequency = 0.45f;
        }

        return rig.transform;
    }

    static void CreateCraterHeroPlume(Transform parent, Vector3 pos, Material smokeMat, Material emberMat, BiomeMapDef d)
    {
        var go = new GameObject($"FX_CentralCrater_GiantPlume_{d.id}");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        var ps = go.AddComponent<ParticleSystem>();
        var psr = go.GetComponent<ParticleSystemRenderer>();
        if (smokeMat != null) psr.sharedMaterial = smokeMat;

        var main = ps.main;
        main.loop = true; main.prewarm = true; main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6.5f, 10.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4.2f, 7.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(7.5f, 15.5f);
        main.maxParticles = 160;
        Color plumeCol = (d.index == 4) ? new Color(0.62f, 0.58f, 0.64f, 0.52f)
                       : (d.index == 9) ? new Color(0.45f, 0.95f, 0.75f, 0.38f)
                       : new Color(0.94f, 0.97f, 1.0f, 0.42f);
        main.startColor = plumeCol;

        var em = ps.emission; em.rateOverTime = 14f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 16f; sh.radius = 6.5f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey( Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.65f, 0.2f), new GradientAlphaKey(0.35f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 2.15f));

        if (d.index == 4 || d.index == 6)
        {
            var eGo = new GameObject("PS_Crater_LavaSparks");
            eGo.transform.SetParent(go.transform, false);
            eGo.transform.localRotation = Quaternion.identity;
            var eps = eGo.AddComponent<ParticleSystem>();
            var epsr = eGo.GetComponent<ParticleSystemRenderer>();
            if (emberMat != null) epsr.sharedMaterial = emberMat;
            var emn = eps.main;
            emn.loop = true; emn.prewarm = true; emn.playOnAwake = true;
            emn.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.0f);
            emn.startSpeed = new ParticleSystem.MinMaxCurve(6f, 13f);
            emn.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
            emn.gravityModifier = 0.18f;
            emn.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.52f, 0.08f, 1f), new Color(1f, 0.92f, 0.35f, 1f));
            var eem = eps.emission; eem.rateOverTime = 22f;
            var esh = eps.shape; esh.shapeType = ParticleSystemShapeType.Cone; esh.angle = 24f; esh.radius = 5.5f;
        }
    }

    static void CreateSteamOrSmokePlume(Transform parent, string name, Vector3 pos, Material smokeMat, BiomeMapDef d, float scale = 1f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        var ps = go.AddComponent<ParticleSystem>();
        var psr = go.GetComponent<ParticleSystemRenderer>();
        if (smokeMat != null) psr.sharedMaterial = smokeMat;

        var main = ps.main;
        main.loop = true; main.prewarm = true; main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 5.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f * scale, 4.4f * scale);
        main.startSize = new ParticleSystem.MinMaxCurve(2.2f * scale, 4.6f * scale);
        main.maxParticles = 65;
        main.startColor = (d.index == 4)
            ? new Color(0.84f, 0.84f, 0.88f, 0.50f)
            : new Color(0.95f, 0.98f, 1.0f, 0.44f);

        var em = ps.emission; em.rateOverTime = 10f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 13f; sh.radius = 1.4f * scale;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.6f, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.9f));
    }

    static void CreateChimneySmoke(Transform parent, string name, Vector3 pos, Material smokeMat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        var ps = go.AddComponent<ParticleSystem>();
        var psr = go.GetComponent<ParticleSystemRenderer>();
        if (smokeMat != null) psr.sharedMaterial = smokeMat;

        var main = ps.main;
        main.loop = true; main.prewarm = true; main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.0f, 4.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.85f, 1.75f);
        main.maxParticles = 40;
        main.startColor = new Color(0.90f, 0.88f, 0.86f, 0.48f);

        var em = ps.emission; em.rateOverTime = 7f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 9f; sh.radius = 0.35f;

        var noise = ps.noise; noise.enabled = true; noise.strength = 0.45f; noise.frequency = 0.4f;
        var sol = ps.sizeOverLifetime; sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
    }
}
#endif
