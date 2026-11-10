#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Master Unity 6 URP Importer & 10-Scene Mario Kart Adventure Colombian Circuit Builder (Part 1: Pipeline, Splines, 3D Topography & Gap Jumps).
///   - Imports & remaps all 840 FBX models (`10 x 80 = 800` Biome + Mountain + Mario Kart + Adventure props, `24` Roads, `16` 3D Grass).
///   - Sculpts a real 41,000-triangle 3D Topographic Heightfield Terrain per biome (deep central crater/caldera/lagoon, river gorge,
///     trackside snow/rock/dune berms, mountain massif under the summit climb, and outer foothills).
///   - Builds real Mario Kart Mountain Climbs (+32m), Rollercoaster Jump Crests (`Crest_*`), Broken-Bridge Chasm Gap Jumps (`JumpRamp_*` + `KartRescue.Holes`),
///     and saves 10 playable `.unity` scenes in `Assets/Scenes/Colombia_10_Mapas/`.
/// </summary>
[InitializeOnLoad]
public static partial class Colombia10MapsSceneBuilder
{
    const string KitsRoot = "Assets/Resources/Kits_10_Mapas";
    const string TexDir = KitsRoot + "/Textures_2K";
    const string SkyDir = KitsRoot + "/Skies";
    const string MatDir = KitsRoot + "/Materials_URP";
    const string SkyMatDir = MatDir + "/Skyboxes";
    const string ScenesDir = "Assets/Scenes/Colombia_10_Mapas";
    const string MeshesDir = ScenesDir + "/GeneratedMeshes";
    const string BaseTemplateScene = "Assets/CartoonTracksPack1/Track1/Demo Scenes/complete_track_demo.unity";

    static readonly string TriggerPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/build_10_colombia_maps.trigger"));
    static readonly string ReportPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/build_10_colombia_maps_report.json"));

    static Colombia10MapsSceneBuilder()
    {
        EditorApplication.delayCall += CheckAutoTrigger;
    }

    static void CheckAutoTrigger()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            if (File.Exists(TriggerPath))
                EditorApplication.delayCall += CheckAutoTrigger;
            return;
        }
        if (!File.Exists(TriggerPath)) return;

        try { File.Delete(TriggerPath); } catch { return; }
        Debug.Log("[Colombia10Maps] Auto-trigger detected! Running 840-FBX URP Import + 10 Mario Kart Adventure Colombian Scenes...");
        RunFullPipeline();
    }

    [MenuItem("Kart Wars/Colombia 10 Mapas/1. Importar Materiales URP, Texturas 2K, Skyboxes y 840 FBX")]
    public static void MenuImportAssets()
    {
        AssetDatabase.Refresh();
        var mats = BuildSharedUrpMaterialsAndSkyboxes(out var skyMats);
        int fbxCount = ConfigureAndRemapAllFbxModels(mats);
        Debug.Log($"[Colombia10Maps] Imported {mats.Count} URP materials, {skyMats.Count} 4K skyboxes, and configured {fbxCount} FBX models.");
    }

    [MenuItem("Kart Wars/Colombia 10 Mapas/2. Generar las 10 Escenas Jugables Mario Kart (Mapa_01..Mapa_10)")]
    public static void MenuBuild10Scenes()
    {
        var mats = BuildSharedUrpMaterialsAndSkyboxes(out var skyMats);
        BuildAll10PlayableScenes(mats, skyMats);
    }

    [MenuItem("Kart Wars/Colombia 10 Mapas/3. Pipeline Completo (Importar 840 FBX + Construir 10 Mapas)")]
    public static void RunFullPipeline()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            AssetDatabase.Refresh();
            EnsureFolder(MatDir);
            EnsureFolder(SkyMatDir);
            EnsureFolder(ScenesDir);
            EnsureFolder(MeshesDir);

            Configure2KTexturesAndSkyboxes();
            var mats = BuildSharedUrpMaterialsAndSkyboxes(out var skyMats);
            int fbxCount = ConfigureAndRemapAllFbxModels(mats);
            var scenePaths = BuildAll10PlayableScenes(mats, skyMats);
            RegisterScenesInBuildSettings(scenePaths);

            sw.Stop();
            string json = "{\n"
                + $"  \"status\": \"ok\",\n"
                + $"  \"elapsed_sec\": {sw.Elapsed.TotalSeconds.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)},\n"
                + $"  \"urp_materials\": {mats.Count},\n"
                + $"  \"skyboxes\": {skyMats.Count},\n"
                + $"  \"fbx_configured\": {fbxCount},\n"
                + $"  \"scenes_built\": {scenePaths.Count},\n"
                + $"  \"scenes\": [\n    \"{string.Join("\",\n    \"", scenePaths)}\"\n  ]\n"
                + "}";
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, json);
            Debug.Log($"[Colombia10Maps] SUCCESS in {sw.Elapsed.TotalSeconds:F1}s! Built {scenePaths.Count} Mario Kart Adventure scenes, {fbxCount} FBXs, {mats.Count} URP materials.");
        }
        catch (Exception ex)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, $"{{\"status\":\"error\",\"message\":\"{ex.Message.Replace("\"", "'")}\"}}");
            Debug.LogError("[Colombia10Maps] Pipeline failed: " + ex);
        }
    }

    public static void BuildAll10MapsBatch() => RunFullPipeline();

    // ════════════════════════════════════════════════════════════════════════════
    //  BIOME DEFINITIONS — COMPACT WINDING MARIO KART LOOPS WITH +30m MOUNTAIN CLIMBS!
    // ════════════════════════════════════════════════════════════════════════════
    internal struct BiomeMapDef
    {
        public int index;
        public string id;
        public string folder;
        public string sceneName;
        public string title;
        public string skyName;
        public string roadColliderName;
        public string roadTexPrefix;
        public string groundTexPrefix;
        public int roadKitBaseIdx;
        public TrackTheme ambientTheme;
        public bool hasSurroundingWater;
        public bool surroundingWaterIsLava;
        public Color kerbA, kerbB, wallA, wallB, vergeTint, groundTint;
        public Vector3 sunEuler;
        public Color sunColor;
        public float sunIntensity;
        public Color fogColor;
        public Color ambSky, ambEq, ambGnd;
        public Vector3[] controlPoints;
    }

    internal struct ChasmJumpInfo
    {
        public bool valid;
        public int rampStart;
        public int gapStart;
        public int gapEnd;
        public Vector3 chasmCenter;
        public Vector3 chasmForward;
        public Vector3 chasmRight;
    }

    static BiomeMapDef[] Get10BiomeDefs()
    {
        // Compact, dense Mario Kart circuit proportions (~1,320m..1,460m lap) with S-bends around a
        // dramatic central crater/lagoon AND a real +26m..+34m Mountain Summit Climb & Canyon Pass!
        return new[]
        {
            new BiomeMapDef {
                index = 1, id = "M01", folder = "M01_Guatape_Penol", sceneName = "Mapa_01_Guatape_Penol",
                title = "Guatapé & Piedra del Peñol", skyName = "Sky_02_Mediodia_Tropical_Colombia",
                roadColliderName = "Road_CEMENTO", roadTexPrefix = "road_asfalto_colombia_2k", groundTexPrefix = "tropical_grass_2k",
                roadKitBaseIdx = 1, ambientTheme = TrackTheme.Beach, hasSurroundingWater = true,
                kerbA = new Color(1.0f, 0.82f, 0.10f), kerbB = new Color(0.12f, 0.36f, 0.88f),
                wallA = new Color(0.90f, 0.22f, 0.24f), wallB = new Color(0.97f, 0.95f, 0.90f),
                vergeTint = new Color(0.75f, 0.96f, 0.72f), groundTint = new Color(0.80f, 0.96f, 0.76f),
                sunEuler = new Vector3(34f, 215f, 0f), sunColor = new Color(1.0f, 0.96f, 0.88f), sunIntensity = 1.35f,
                fogColor = new Color(0.68f, 0.85f, 0.98f),
                ambSky = new Color(0.62f, 0.76f, 0.96f), ambEq = new Color(0.70f, 0.70f, 0.74f), ambGnd = new Color(0.42f, 0.44f, 0.38f),
                controlPoints = ScaleAdventureLoop(1.16f, 1.0f, new[] {
                    new Vector3(0, 0, -58), new Vector3(0, 0, 62), new Vector3(34, 8, 138), new Vector3(105, 22, 178),
                    new Vector3(178, 30, 152), new Vector3(212, 24, 82), new Vector3(172, 13, 18), new Vector3(132, 6, -32),
                    new Vector3(178, 3, -98), new Vector3(148, 2, -166), new Vector3(76, 1, -175), new Vector3(16, 0, -124)
                })
            },
            new BiomeMapDef {
                index = 2, id = "M02", folder = "M02_CanoCristales_Acuatico", sceneName = "Mapa_02_CanoCristales_Acuatico",
                title = "Caño Cristales & Ciénaga Acuática", skyName = "Sky_01_Amanecer_Andino_Dorado",
                roadColliderName = "Road_TIERRA", roadTexPrefix = "cano_cristales_bed_2k", groundTexPrefix = "tropical_grass_2k",
                roadKitBaseIdx = 4, ambientTheme = TrackTheme.Jungle, hasSurroundingWater = true,
                kerbA = new Color(0.95f, 0.22f, 0.52f), kerbB = new Color(0.98f, 0.84f, 0.24f),
                wallA = new Color(0.20f, 0.78f, 0.76f), wallB = new Color(0.98f, 0.94f, 0.88f),
                vergeTint = new Color(0.78f, 0.95f, 0.74f), groundTint = new Color(0.78f, 0.94f, 0.72f),
                sunEuler = new Vector3(24f, 195f, 0f), sunColor = new Color(1.0f, 0.90f, 0.74f), sunIntensity = 1.30f,
                fogColor = new Color(0.86f, 0.84f, 0.88f),
                ambSky = new Color(0.68f, 0.76f, 0.88f), ambEq = new Color(0.74f, 0.66f, 0.68f), ambGnd = new Color(0.38f, 0.42f, 0.32f),
                controlPoints = ScaleAdventureLoop(1.15f, 1.0f, new[] {
                    new Vector3(0, 0, -56), new Vector3(0, 0, 66), new Vector3(-38, 9, 145), new Vector3(12, 23, 196),
                    new Vector3(95, 29, 184), new Vector3(162, 20, 128), new Vector3(128, 10, 52), new Vector3(172, 4, -14),
                    new Vector3(196, 2, -92), new Vector3(138, 1, -162), new Vector3(62, 0, -166), new Vector3(12, 0, -116)
                })
            },
            new BiomeMapDef {
                index = 3, id = "M03", folder = "M03_Cartagena_Murallas_Caribe", sceneName = "Mapa_03_Cartagena_Murallas_Caribe",
                title = "Cartagena Amurallada & Islas del Rosario", skyName = "Sky_03_Atardecer_Llanero_Caribe",
                roadColliderName = "Road_ADOQUIN", roadTexPrefix = "cobblestone_2k", groundTexPrefix = "road_arena_2k",
                roadKitBaseIdx = 13, ambientTheme = TrackTheme.Beach, hasSurroundingWater = true,
                kerbA = new Color(0.98f, 0.76f, 0.22f), kerbB = new Color(0.96f, 0.94f, 0.88f),
                wallA = new Color(0.86f, 0.73f, 0.52f), wallB = new Color(0.96f, 0.46f, 0.24f),
                vergeTint = new Color(0.98f, 0.90f, 0.72f), groundTint = new Color(0.96f, 0.88f, 0.70f),
                sunEuler = new Vector3(19f, 245f, 0f), sunColor = new Color(1.0f, 0.78f, 0.56f), sunIntensity = 1.32f,
                fogColor = new Color(0.96f, 0.76f, 0.60f),
                ambSky = new Color(0.76f, 0.68f, 0.84f), ambEq = new Color(0.84f, 0.68f, 0.56f), ambGnd = new Color(0.52f, 0.44f, 0.36f),
                controlPoints = ScaleAdventureLoop(1.16f, 0.92f, new[] {
                    new Vector3(0, 0, -60), new Vector3(0, 0, 64), new Vector3(42, 9, 138), new Vector3(124, 24, 158),
                    new Vector3(196, 26, 118), new Vector3(208, 16, 40), new Vector3(156, 7, -28), new Vector3(188, 3, -104),
                    new Vector3(144, 2, -172), new Vector3(66, 1, -174), new Vector3(14, 0, -122)
                })
            },
            new BiomeMapDef {
                index = 4, id = "M04", folder = "M04_Volcan_Nevado_Ruiz_Lava", sceneName = "Mapa_04_Volcan_Nevado_Ruiz_Lava",
                title = "Volcán Nevado del Ruiz & Termales de Lava", skyName = "Sky_06_Tormenta_Volcanica_Magma",
                roadColliderName = "Road_NIEVE", roadTexPrefix = "road_nieve_hielo_2k", groundTexPrefix = "road_basalto_2k",
                roadKitBaseIdx = 10, ambientTheme = TrackTheme.Snow, hasSurroundingWater = true, surroundingWaterIsLava = true,
                kerbA = new Color(0.38f, 0.84f, 1.0f), kerbB = new Color(1.0f, 0.44f, 0.08f),
                wallA = new Color(0.24f, 0.23f, 0.28f), wallB = new Color(0.88f, 0.94f, 1.0f),
                vergeTint = new Color(0.90f, 0.95f, 1.0f), groundTint = new Color(0.70f, 0.72f, 0.78f),
                sunEuler = new Vector3(24f, 165f, 0f), sunColor = new Color(1.0f, 0.78f, 0.60f), sunIntensity = 1.28f,
                fogColor = new Color(0.46f, 0.36f, 0.44f),
                ambSky = new Color(0.58f, 0.64f, 0.80f), ambEq = new Color(0.68f, 0.52f, 0.48f), ambGnd = new Color(0.42f, 0.26f, 0.22f),
                controlPoints = ScaleAdventureLoop(1.15f, 1.08f, new[] {
                    new Vector3(0, 0, -58), new Vector3(0, 1, 66), new Vector3(44, 11, 146), new Vector3(122, 25, 178),
                    new Vector3(192, 32, 128), new Vector3(172, 22, 54), new Vector3(122, 12, 6), new Vector3(166, 5, -56),
                    new Vector3(182, 3, -132), new Vector3(112, 2, -178), new Vector3(36, 0, -142)
                })
            },
            new BiomeMapDef {
                index = 5, id = "M05", folder = "M05_EjeCafetero_Cocora", sceneName = "Mapa_05_EjeCafetero_Cocora",
                title = "Valle de Cocora, Salento & Hacienda Cafetera", skyName = "Sky_01_Amanecer_Andino_Dorado",
                roadColliderName = "Road_TIERRA", roadTexPrefix = "road_tierra_2k", groundTexPrefix = "tropical_grass_2k",
                roadKitBaseIdx = 4, ambientTheme = TrackTheme.Jungle, hasSurroundingWater = false,
                kerbA = new Color(0.18f, 0.68f, 0.28f), kerbB = new Color(0.92f, 0.22f, 0.20f),
                wallA = new Color(0.42f, 0.72f, 0.26f), wallB = new Color(0.97f, 0.92f, 0.82f),
                vergeTint = new Color(0.68f, 0.94f, 0.62f), groundTint = new Color(0.74f, 0.94f, 0.66f),
                sunEuler = new Vector3(26f, 205f, 0f), sunColor = new Color(1.0f, 0.93f, 0.78f), sunIntensity = 1.34f,
                fogColor = new Color(0.84f, 0.90f, 0.84f),
                ambSky = new Color(0.64f, 0.80f, 0.78f), ambEq = new Color(0.72f, 0.74f, 0.64f), ambGnd = new Color(0.34f, 0.44f, 0.28f),
                controlPoints = ScaleAdventureLoop(1.15f, 1.05f, new[] {
                    new Vector3(0, 0, -58), new Vector3(0, 1, 66), new Vector3(38, 10, 146), new Vector3(114, 24, 182),
                    new Vector3(184, 31, 144), new Vector3(204, 20, 68), new Vector3(154, 10, 2), new Vector3(188, 4, -76),
                    new Vector3(152, 2, -154), new Vector3(78, 1, -174), new Vector3(18, 0, -126)
                })
            },
            new BiomeMapDef {
                index = 6, id = "M06", folder = "M06_Desierto_Tatacoa_SanAgustin", sceneName = "Mapa_06_Desierto_Tatacoa_SanAgustin",
                title = "Desierto de la Tatacoa, Villa de Leyva & San Agustín", skyName = "Sky_04_Crepusculo_Magico_Tatacoa",
                roadColliderName = "Road_ARENA", roadTexPrefix = "road_arena_2k", groundTexPrefix = "road_tierra_2k",
                roadKitBaseIdx = 7, ambientTheme = TrackTheme.Canyon, hasSurroundingWater = false,
                kerbA = new Color(0.92f, 0.42f, 0.16f), kerbB = new Color(0.96f, 0.88f, 0.72f),
                wallA = new Color(0.80f, 0.30f, 0.15f), wallB = new Color(0.72f, 0.70f, 0.66f),
                vergeTint = new Color(0.92f, 0.64f, 0.44f), groundTint = new Color(0.86f, 0.54f, 0.36f),
                sunEuler = new Vector3(18f, 250f, 0f), sunColor = new Color(1.0f, 0.74f, 0.52f), sunIntensity = 1.25f,
                fogColor = new Color(0.72f, 0.54f, 0.64f),
                ambSky = new Color(0.58f, 0.52f, 0.76f), ambEq = new Color(0.76f, 0.56f, 0.46f), ambGnd = new Color(0.42f, 0.28f, 0.22f),
                controlPoints = ScaleAdventureLoop(1.15f, 1.0f, new[] {
                    new Vector3(0, 0, -56), new Vector3(0, 0, 68), new Vector3(52, 10, 142), new Vector3(136, 24, 166),
                    new Vector3(198, 28, 108), new Vector3(168, 17, 40), new Vector3(122, 8, -8), new Vector3(178, 3, -72),
                    new Vector3(162, 2, -152), new Vector3(86, 1, -170), new Vector3(18, 0, -120)
                })
            },
            new BiomeMapDef {
                index = 7, id = "M07", folder = "M07_Selva_Amazonas_Chiribiquete", sceneName = "Mapa_07_Selva_Amazonas_Chiribiquete",
                title = "Selva Amazónica, Leticia & Chiribiquete", skyName = "Sky_01_Amanecer_Andino_Dorado",
                roadColliderName = "Road_MADERA", roadTexPrefix = "wood_planks_2k", groundTexPrefix = "tropical_grass_2k",
                roadKitBaseIdx = 16, ambientTheme = TrackTheme.Jungle, hasSurroundingWater = true,
                kerbA = new Color(0.16f, 0.92f, 0.74f), kerbB = new Color(0.96f, 0.78f, 0.18f),
                wallA = new Color(0.46f, 0.30f, 0.16f), wallB = new Color(0.28f, 0.74f, 0.30f),
                vergeTint = new Color(0.56f, 0.88f, 0.54f), groundTint = new Color(0.58f, 0.88f, 0.54f),
                sunEuler = new Vector3(28f, 185f, 0f), sunColor = new Color(1.0f, 0.94f, 0.80f), sunIntensity = 1.28f,
                fogColor = new Color(0.72f, 0.86f, 0.76f),
                ambSky = new Color(0.54f, 0.74f, 0.62f), ambEq = new Color(0.58f, 0.68f, 0.52f), ambGnd = new Color(0.26f, 0.36f, 0.22f),
                controlPoints = ScaleAdventureLoop(1.16f, 1.0f, new[] {
                    new Vector3(0, 0, -58), new Vector3(0, 0, 64), new Vector3(-34, 9, 144), new Vector3(24, 24, 194),
                    new Vector3(114, 30, 180), new Vector3(182, 19, 120), new Vector3(156, 9, 44), new Vector3(194, 4, -34),
                    new Vector3(168, 2, -126), new Vector3(96, 1, -170), new Vector3(22, 0, -124)
                })
            },
            new BiomeMapDef {
                index = 8, id = "M08", folder = "M08_Medellin_Comuna13_Urbano", sceneName = "Mapa_08_Medellin_Comuna13_Urbano",
                title = "Medellín Comuna 13, Metrocable & Feria de las Flores", skyName = "Sky_05_Noche_Estrellada_Neon",
                roadColliderName = "Road_CEMENTO", roadTexPrefix = "road_asfalto_colombia_2k", groundTexPrefix = "cobblestone_2k",
                roadKitBaseIdx = 1, ambientTheme = TrackTheme.NeonCity, hasSurroundingWater = false,
                kerbA = new Color(0.12f, 0.92f, 1.0f), kerbB = new Color(1.0f, 0.24f, 0.78f),
                wallA = new Color(0.98f, 0.52f, 0.14f), wallB = new Color(0.14f, 0.86f, 0.96f),
                vergeTint = new Color(0.52f, 0.62f, 0.68f), groundTint = new Color(0.46f, 0.52f, 0.60f),
                sunEuler = new Vector3(26f, 220f, 0f), sunColor = new Color(0.84f, 0.90f, 1.0f), sunIntensity = 1.12f,
                fogColor = new Color(0.18f, 0.16f, 0.32f),
                ambSky = new Color(0.40f, 0.38f, 0.64f), ambEq = new Color(0.48f, 0.40f, 0.56f), ambGnd = new Color(0.26f, 0.22f, 0.32f),
                controlPoints = ScaleAdventureLoop(1.15f, 1.06f, new[] {
                    new Vector3(0, 0, -58), new Vector3(0, 1, 68), new Vector3(48, 11, 146), new Vector3(128, 26, 168),
                    new Vector3(192, 32, 116), new Vector3(158, 21, 52), new Vector3(114, 11, 4), new Vector3(172, 4, -54),
                    new Vector3(186, 2, -132), new Vector3(114, 1, -174), new Vector3(30, 0, -132)
                })
            },
            new BiomeMapDef {
                index = 9, id = "M09", folder = "M09_Zipaquira_LasLajas_Subterraneo", sceneName = "Mapa_09_Zipaquira_LasLajas_Subterraneo",
                title = "Catedral de Sal de Zipaquirá, Muzo & Las Lajas", skyName = "Sky_05_Noche_Estrellada_Neon",
                roadColliderName = "Road_HALITA", roadTexPrefix = "road_halita_sal_2k", groundTexPrefix = "granite_penol_2k",
                roadKitBaseIdx = 22, ambientTheme = TrackTheme.NeonCity, hasSurroundingWater = false,
                kerbA = new Color(0.16f, 0.96f, 0.64f), kerbB = new Color(0.58f, 0.30f, 0.96f),
                wallA = new Color(0.42f, 0.22f, 0.74f), wallB = new Color(0.92f, 0.92f, 0.96f),
                vergeTint = new Color(0.58f, 0.50f, 0.74f), groundTint = new Color(0.52f, 0.48f, 0.64f),
                sunEuler = new Vector3(26f, 200f, 0f), sunColor = new Color(0.86f, 0.94f, 1.0f), sunIntensity = 1.15f,
                fogColor = new Color(0.22f, 0.16f, 0.38f),
                ambSky = new Color(0.44f, 0.38f, 0.70f), ambEq = new Color(0.40f, 0.54f, 0.60f), ambGnd = new Color(0.24f, 0.20f, 0.34f),
                controlPoints = ScaleAdventureLoop(1.15f, 1.04f, new[] {
                    new Vector3(0, 0, -58), new Vector3(0, 0, 68), new Vector3(42, 10, 148), new Vector3(122, 25, 178),
                    new Vector3(196, 30, 134), new Vector3(204, 18, 52), new Vector3(150, 9, -12), new Vector3(180, 4, -88),
                    new Vector3(144, 2, -162), new Vector3(70, 1, -170), new Vector3(14, 0, -122)
                })
            },
            new BiomeMapDef {
                index = 10, id = "M10", folder = "M10_Llanos_Carnaval_CaboVela", sceneName = "Mapa_10_Llanos_Carnaval_CaboVela",
                title = "Llanos Orientales, Cabo de la Vela & Carnaval", skyName = "Sky_03_Atardecer_Llanero_Caribe",
                roadColliderName = "Road_ARENA", roadTexPrefix = "road_arena_2k", groundTexPrefix = "road_arena_2k",
                roadKitBaseIdx = 7, ambientTheme = TrackTheme.Beach, hasSurroundingWater = true,
                kerbA = new Color(0.98f, 0.22f, 0.68f), kerbB = new Color(1.0f, 0.84f, 0.12f),
                wallA = new Color(0.98f, 0.48f, 0.16f), wallB = new Color(0.16f, 0.86f, 0.88f),
                vergeTint = new Color(0.98f, 0.86f, 0.60f), groundTint = new Color(0.95f, 0.82f, 0.56f),
                sunEuler = new Vector3(19f, 240f, 0f), sunColor = new Color(1.0f, 0.80f, 0.56f), sunIntensity = 1.34f,
                fogColor = new Color(0.96f, 0.74f, 0.56f),
                ambSky = new Color(0.78f, 0.68f, 0.82f), ambEq = new Color(0.86f, 0.70f, 0.54f), ambGnd = new Color(0.54f, 0.42f, 0.30f),
                controlPoints = ScaleAdventureLoop(1.16f, 0.96f, new[] {
                    new Vector3(0, 0, -58), new Vector3(0, 0, 68), new Vector3(46, 9, 148), new Vector3(132, 23, 174),
                    new Vector3(204, 27, 126), new Vector3(212, 16, 44), new Vector3(162, 8, -22), new Vector3(192, 3, -98),
                    new Vector3(148, 2, -166), new Vector3(70, 1, -170), new Vector3(14, 0, -120)
                })
            },
        };
    }

    static Vector3[] ScaleAdventureLoop(float xzScale, float yScale, Vector3[] pts)
    {
        var res = new Vector3[pts.Length];
        for (int i = 0; i < pts.Length; i++)
            res[i] = new Vector3(pts[i].x * xzScale, pts[i].y * yScale, pts[i].z * xzScale);
        return res;
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  STEP 1: 2K TEXTURE IMPORTERS, 4K SKYBOX MATERIALS & SHARED URP MATERIALS
    // ════════════════════════════════════════════════════════════════════════════
    static void Configure2KTexturesAndSkyboxes()
    {
        AssetDatabase.StartAssetEditing();
        try
        {
            if (AssetDatabase.IsValidFolder(TexDir))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                    bool isNormal = p.EndsWith("_normal.png", StringComparison.OrdinalIgnoreCase);
                    bool isRough = p.EndsWith("_rough.png", StringComparison.OrdinalIgnoreCase);
                    var targetType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    bool wantSrgb = !isNormal && !isRough;
                    if (ti.textureType != targetType || ti.sRGBTexture != wantSrgb || ti.maxTextureSize < 2048 || ti.wrapMode != TextureWrapMode.Repeat)
                    {
                        ti.textureType = targetType;
                        ti.sRGBTexture = wantSrgb;
                        ti.wrapMode = TextureWrapMode.Repeat;
                        ti.filterMode = FilterMode.Trilinear;
                        ti.anisoLevel = 8;
                        ti.maxTextureSize = 2048;
                        ti.SaveAndReimport();
                    }
                }
            }

            if (AssetDatabase.IsValidFolder(SkyDir))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SkyDir }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                    if (ti.maxTextureSize < 4096 || ti.wrapModeV != TextureWrapMode.Clamp || !ti.sRGBTexture)
                    {
                        ti.textureType = TextureImporterType.Default;
                        ti.sRGBTexture = true;
                        ti.wrapModeU = TextureWrapMode.Repeat;
                        ti.wrapModeV = TextureWrapMode.Clamp;
                        ti.filterMode = FilterMode.Trilinear;
                        ti.mipmapEnabled = false;
                        ti.maxTextureSize = 4096;
                        ti.SaveAndReimport();
                    }
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
    }

    static readonly Dictionary<string, string> MaterialTo2KPrefix = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "M_Cel_Granite_Penol", "granite_penol_2k" },
        { "M_Cel_Grass_LushEmerald", "tropical_grass_2k" },
        { "M_Cel_Terracotta_Roof", "clay_roof_2k" },
        { "M_Cel_Stucco_WarmWhite", "stucco_wall_2k" },
        { "M_Cel_Riverbed_CanoCristales", "cano_cristales_bed_2k" },
        { "M_Cel_Water_ShallowCrystal", "water_stylized_2k" },
        { "M_Cel_Water_DeepOcean", "water_stylized_2k" },
        { "M_Cel_Lava_VolcanicMagma", "lava_volcanic_2k" },
        { "M_Cel_Fire_ToonFlame", "fire_toon_2k" },
        { "M_Road_Cemento_2K", "road_asfalto_colombia_2k" },
        { "M_Road_Tierra_2K", "road_tierra_2k" },
        { "M_Road_Arena_2K", "road_arena_2k" },
        { "M_Road_Nieve_2K", "road_nieve_hielo_2k" },
        { "M_Road_Adoquin_2K", "cobblestone_2k" },
        { "M_Road_Madera_2K", "wood_planks_2k" },
        { "M_Road_Basalto_2K", "road_basalto_2k" },
        { "M_Road_Halita_2K", "road_halita_sal_2k" },
    };

    static Dictionary<string, Material> BuildSharedUrpMaterialsAndSkyboxes(out Dictionary<string, Material> skyMats)
    {
        EnsureFolder(MatDir);
        EnsureFolder(SkyMatDir);
        skyMats = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        var skyShader = Shader.Find("Skybox/Panoramic");
        if (skyShader != null && AssetDatabase.IsValidFolder(SkyDir))
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SkyDir }))
            {
                string texPath = AssetDatabase.GUIDToAssetPath(guid);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                if (tex == null) continue;
                string key = Path.GetFileNameWithoutExtension(texPath);
                string matPath = $"{SkyMatDir}/{key}.mat";
                var sm = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (sm == null) { sm = new Material(skyShader); AssetDatabase.CreateAsset(sm, matPath); }
                sm.shader = skyShader;
                sm.SetTexture("_MainTex", tex);
                if (sm.HasProperty("_Mapping")) sm.SetFloat("_Mapping", 1f);
                if (sm.HasProperty("_ImageType")) sm.SetFloat("_ImageType", 0f);
                if (sm.HasProperty("_Exposure")) sm.SetFloat("_Exposure", 1.05f);
                EditorUtility.SetDirty(sm);
                skyMats[key] = sm;
            }
        }

        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        var mats = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        mats["M_Kart_Toon_Outline"] = CreateOrUpdateUrpMaterial("M_Kart_Toon_Outline", new Color(0.045f, 0.05f, 0.08f, 1f), lit, unlit);

        string[] roadTexKeys = {
            "road_asfalto_colombia_2k", "road_tierra_2k", "road_arena_2k", "road_nieve_hielo_2k",
            "cobblestone_2k", "wood_planks_2k", "road_basalto_2k", "road_halita_sal_2k",
            "tropical_grass_2k", "granite_penol_2k", "cano_cristales_bed_2k", "water_stylized_2k", "lava_volcanic_2k"
        };
        foreach (string rk in roadTexKeys)
        {
            string mName = "M_Track2K_" + rk;
            mats[mName] = CreateOrUpdateUrpMaterial(mName, Color.white, lit, unlit, rk);
        }

        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { KitsRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (!(obj is Material src)) continue;
                string key = src.name;
                if (string.IsNullOrEmpty(key) || mats.ContainsKey(key)) continue;
                Color c = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : (src.HasProperty("_Color") ? src.color : Color.white);
                MaterialTo2KPrefix.TryGetValue(key, out string texPrefix);
                mats[key] = CreateOrUpdateUrpMaterial(key, c, lit, unlit, texPrefix);
            }
        }

        EnsureParticleMaterials(mats);
        AssetDatabase.SaveAssets();
        return mats;
    }

    static Material CreateOrUpdateUrpMaterial(string key, Color c, Shader lit, Shader unlit, string forcedTexPrefix = null)
    {
        string safe = key.Replace("/", "_").Replace(":", "_").Replace(" ", "_");
        string path = $"{MatDir}/{safe}.mat";
        bool isOutline = key.IndexOf("Outline", StringComparison.OrdinalIgnoreCase) >= 0;

        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(isOutline ? unlit : lit); AssetDatabase.CreateAsset(m, path); }
        m.shader = isOutline ? unlit : lit;

        if (isOutline)
        {
            m.SetColor("_BaseColor", new Color(0.045f, 0.05f, 0.08f, 1f));
            EditorUtility.SetDirty(m);
            return m;
        }

        string k = key.ToLowerInvariant();
        string texPrefix = forcedTexPrefix;
        if (string.IsNullOrEmpty(texPrefix))
            MaterialTo2KPrefix.TryGetValue(key, out texPrefix);

        Texture2D alb = null, nrm = null, emt = null;
        if (!string.IsNullOrEmpty(texPrefix))
        {
            alb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{texPrefix}_albedo.png");
            nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{texPrefix}_normal.png");
            emt = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{texPrefix}_emit.png");
        }

        bool isShallowWater = k.Contains("water_shallow") || k.Contains("glass");
        bool isWater = isShallowWater || k.Contains("water");
        bool isMetal = k.Contains("chrome") || k.Contains("gold") || k.Contains("brass") || k.Contains("copper");
        bool isGlow = emt != null || k.Contains("glow") || k.Contains("neon") || k.Contains("fire")
                    || k.Contains("lava") || k.Contains("plasma") || k.Contains("headlight")
                    || k.Contains("taillight") || k.Contains("amber") || k.Contains("bio_") || k.Contains("foam");

        Color baseCol = alb != null ? Color.white : new Color(c.r, c.g, c.b, 1f);
        if (isShallowWater) baseCol.a = 0.78f;
        m.SetColor("_BaseColor", baseCol);
        m.SetTexture("_BaseMap", alb);

        if (nrm != null)
        {
            m.SetTexture("_BumpMap", nrm);
            m.SetFloat("_BumpScale", 0.85f);
            m.EnableKeyword("_NORMALMAP");
        }

        float smooth = isWater ? 0.86f : (isMetal ? 0.60f : (k.Contains("nieve") || k.Contains("ice") || k.Contains("halita") ? 0.48f : 0.08f));
        m.SetFloat("_Metallic", isMetal ? 0.55f : 0f);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_EnvironmentReflections", (isMetal || isWater) ? 1f : 0f);
        if (isMetal || isWater) m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        else m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");

        if (isShallowWater)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.renderQueue = (int)RenderQueue.Transparent;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        else
        {
            m.SetFloat("_Surface", 0f);
            m.renderQueue = -1;
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }

        if (isGlow)
        {
            m.EnableKeyword("_EMISSION");
            if (emt != null)
            {
                m.SetTexture("_EmissionMap", emt);
                m.SetColor("_EmissionColor", Color.white * 1.85f);
            }
            else
            {
                m.SetTexture("_EmissionMap", null);
                Color ec = new Color(Mathf.Max(0.15f, c.r), Mathf.Max(0.15f, c.g), Mathf.Max(0.15f, c.b), 1f);
                m.SetColor("_EmissionColor", ec * 1.65f);
            }
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
        }

        EditorUtility.SetDirty(m);
        return m;
    }

    static int ConfigureAndRemapAllFbxModels(Dictionary<string, Material> mats)
    {
        int count = 0;
        var guids = AssetDatabase.FindAssets("t:Model", new[] { KitsRoot });
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
                count++;

                bool dirty = false;
                if (mi.importCameras || mi.importLights || mi.importAnimation)
                {
                    mi.importCameras = false;
                    mi.importLights = false;
                    mi.importAnimation = false;
                    mi.animationType = ModelImporterAnimationType.None;
                    dirty = true;
                }

                var extMap = mi.GetExternalObjectMap();
                foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (!(obj is Material src)) continue;
                    if (!mats.TryGetValue(src.name, out var targetMat) || targetMat == null) continue;
                    var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), src.name);
                    if (!extMap.TryGetValue(id, out var cur) || cur != targetMat)
                    {
                        mi.AddRemap(id, targetMat);
                        dirty = true;
                    }
                }
                if (dirty) mi.SaveAndReimport();
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        return count;
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  STEP 2: BUILD & SAVE ALL 10 MARIO KART ADVENTURE BIOME SCENES
    // ════════════════════════════════════════════════════════════════════════════
    static List<string> BuildAll10PlayableScenes(Dictionary<string, Material> mats, Dictionary<string, Material> skyMats)
    {
        EnsureFolder(ScenesDir);
        EnsureFolder(MeshesDir);
        var defs = Get10BiomeDefs();
        var builtScenes = new List<string>();

        for (int i = 0; i < defs.Length; i++)
        {
            var d = defs[i];
            string outScenePath = $"{ScenesDir}/{d.sceneName}.unity";
            BuildSingleBiomeScene(d, outScenePath, mats, skyMats);
            builtScenes.Add(outScenePath);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return builtScenes;
    }

    static void BuildSingleBiomeScene(BiomeMapDef d, string outScenePath, Dictionary<string, Material> mats, Dictionary<string, Material> skyMats)
    {
        Scene scene = EditorSceneManager.OpenScene(BaseTemplateScene, OpenSceneMode.Single);

        var toDelete = new List<GameObject>();
        foreach (var rootGo in scene.GetRootGameObjects())
        {
            string n = rootGo.name;
            if (n.StartsWith("oval_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Track_", StringComparison.OrdinalIgnoreCase)
                || rootGo.GetComponent<ProceduralTrack>() != null
                || rootGo.GetComponent<AIWaypointPath>() != null
                || rootGo.GetComponent<CheckpointManager>() != null
                || rootGo.GetComponent<ColombiaBiomeSceneController>() != null)
            {
                toDelete.Add(rootGo);
            }
        }
        foreach (var go in toDelete)
            UnityEngine.Object.DestroyImmediate(go);

        skyMats.TryGetValue(d.skyName, out Material skyMat);
        if (skyMat != null) RenderSettings.skybox = skyMat;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = d.fogColor;
        RenderSettings.fogStartDistance = 135f;
        RenderSettings.fogEndDistance = 920f;
        ProceduralTrack.SetAmbient(d.ambSky, d.ambEq, d.ambGnd);

        var sun = RenderSettings.sun != null ? RenderSettings.sun : UnityEngine.Object.FindAnyObjectByType<Light>();
        if (sun != null && sun.type == LightType.Directional)
        {
            sun.transform.rotation = Quaternion.Euler(d.sunEuler);
            sun.color = d.sunColor;
            sun.intensity = d.sunIntensity;
        }
        foreach (var cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            cam.farClipPlane = 2600f;

        string meshAssetPath = $"{MeshesDir}/{d.id}_TrackMeshes.asset";
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(meshAssetPath) != null)
            AssetDatabase.DeleteAsset(meshAssetPath);

        const float roadHalf = 9.5f;
        const float kerbW = 1.35f;
        const float vergeW = 3.8f;
        const float wallH = 1.2f;
        const float wallT = 0.75f;
        const float sampleStep = 2.5f;
        const float baseValleyY = -1.2f;
        float W2 = roadHalf + kerbW + vergeW;

        SampleClosedSpline(d.controlPoints, sampleStep, 10.5f, out var pos, out var fwd, out var rgt, out var up, out var dist, out float lapLength);
        int m = pos.Count;

        // Apply Mario Kart Rollercoaster Jump Crests on the Mountain Descent + Plan Real Broken-Bridge Chasm Gap Jump!
        ApplyMountainDescentCrestsAndChasmJump(pos, ref fwd, ref rgt, ref up, sampleStep, out var crestSpan, out var jumpInfo);

        Vector3 centroid = Vector3.zero;
        for (int i = 0; i < m; i++) centroid += pos[i];
        centroid /= m;
        centroid.y = baseValleyY;

        var circuitRoot = new GameObject($"oval_Circuito_{d.id}_{d.folder}");
        var ctrl = circuitRoot.AddComponent<ColombiaBiomeSceneController>();
        ctrl.mapIndex = d.index;
        ctrl.mapId = d.id;
        ctrl.mapTitle = d.title;
        ctrl.ambientTheme = d.ambientTheme;
        ctrl.skyboxMaterial = skyMat;
        ctrl.sunEuler = d.sunEuler;
        ctrl.sunColor = d.sunColor;
        ctrl.sunIntensity = d.sunIntensity;
        ctrl.fogColor = d.fogColor;
        ctrl.fogStart = 135f;
        ctrl.fogEnd = 920f;
        ctrl.ambientSky = d.ambSky;
        ctrl.ambientEquator = d.ambEq;
        ctrl.ambientGround = d.ambGnd;
        ctrl.roadHalfWidth = roadHalf;
        ctrl.driveHalfWidth = W2 + wallT + 6f;

        if (jumpInfo.valid)
        {
            float holeA = dist[(jumpInfo.rampStart % m + m) % m];
            float holeB = dist[((jumpInfo.gapEnd + 3) % m + m) % m];
            ctrl.jumpHoleRanges.Add(new Vector2(holeA, holeB));
        }

        var geoRoot = new GameObject("01_Track_Surfaces_3D_Topography_And_Jumps").transform;
        geoRoot.SetParent(circuitRoot.transform, false);

        Material roadMat = GetOrCreateTrackSurfaceMat($"{d.id}_Road2K", d.roadTexPrefix, Color.white, d.index == 4 || d.index == 9 ? 0.42f : 0.14f, new Vector2(1f, 1f));
        Material kerbMat = GetOrCreateStripedMat($"{d.id}_Kerb", d.kerbA, d.kerbB);
        Material wallMat = GetOrCreateStripedMat($"{d.id}_Wall", d.wallA, d.wallB);
        Material vergeMat = GetOrCreateTrackSurfaceMat($"{d.id}_Verge2K", d.groundTexPrefix, d.vergeTint, 0.06f, new Vector2(1f, 1f));
        Material groundMat = GetOrCreateTrackSurfaceMat($"{d.id}_Ground2K", d.groundTexPrefix, d.groundTint, 0.06f, new Vector2(58f, 58f));

        Func<int, bool> isGapHole = idx =>
        {
            if (!jumpInfo.valid) return false;
            int k = (idx % m + m) % m;
            return k >= jumpInfo.gapStart && k < jumpInfo.gapEnd;
        };

        // Build Road, Kerbs, Verges, Walls & Grounded Under-Deck Skirts (skipping the physical Chasm Jump Gap!)
        Mesh roadMesh = BuildStripMesh($"{d.id}_RoadMesh", pos, rgt, up, dist, lapLength, -roadHalf, 0f, roadHalf, 0f, 14f, baseValleyY, isGapHole);
        AssetDatabase.CreateAsset(roadMesh, meshAssetPath);

        def_SaveSubMesh(meshAssetPath, BuildStripMesh($"{d.id}_KerbL", pos, rgt, up, dist, lapLength, -roadHalf - kerbW, 0.04f, -roadHalf, 0.02f, 3.2f, baseValleyY, isGapHole), out Mesh kerbL);
        def_SaveSubMesh(meshAssetPath, BuildStripMesh($"{d.id}_KerbR", pos, rgt, up, dist, lapLength, roadHalf, 0.02f, roadHalf + kerbW, 0.04f, 3.2f, baseValleyY, isGapHole), out Mesh kerbR);
        def_SaveSubMesh(meshAssetPath, BuildStripMesh($"{d.id}_VergeL", pos, rgt, up, dist, lapLength, -W2, -0.06f, -roadHalf - kerbW, 0.03f, 8f, baseValleyY, isGapHole), out Mesh vergeL);
        def_SaveSubMesh(meshAssetPath, BuildStripMesh($"{d.id}_VergeR", pos, rgt, up, dist, lapLength, roadHalf + kerbW, 0.03f, W2, -0.06f, 8f, baseValleyY, isGapHole), out Mesh vergeR);
        def_SaveSubMesh(meshAssetPath, BuildStripMesh($"{d.id}_WallL_In", pos, rgt, up, dist, lapLength, -W2, wallH, -W2, -0.06f, 6f, baseValleyY, isGapHole), out Mesh wallLIn);
        def_SaveSubMesh(meshAssetPath, BuildStripMesh($"{d.id}_WallL_Top", pos, rgt, up, dist, lapLength, -W2 - wallT, wallH, -W2, wallH, 6f, baseValleyY, isGapHole), out Mesh wallLTop);
        def_SaveSubMesh(meshAssetPath, BuildStripMesh($"{d.id}_WallR_In", pos, rgt, up, dist, lapLength, W2, -0.06f, W2, wallH, 6f, baseValleyY, isGapHole), out Mesh wallRIn);
        def_SaveSubMesh(meshAssetPath, BuildStripMesh($"{d.id}_WallR_Top", pos, rgt, up, dist, lapLength, W2, wallH, W2 + wallT, wallH, 6f, baseValleyY, isGapHole), out Mesh wallRTop);

        // Solid road-deck underside & outer girder fascia (`pos.y - 1.35f`..`wallH`) so elevated viaducts look like solid bridges supported by P70 piers!
        def_SaveSubMesh(meshAssetPath, BuildStripMesh($"{d.id}_DeckSideL", pos, rgt, up, dist, lapLength, -W2 - wallT, -1.45f, -W2 - wallT, wallH, 6f, baseValleyY, isGapHole), out Mesh deckSideL);
        def_SaveSubMesh(meshAssetPath, BuildStripMesh($"{d.id}_DeckSideR", pos, rgt, up, dist, lapLength, W2 + wallT, wallH, W2 + wallT, -1.45f, 6f, baseValleyY, isGapHole), out Mesh deckSideR);
        def_SaveSubMesh(meshAssetPath, BuildStripMesh($"{d.id}_DeckBottom", pos, rgt, up, dist, lapLength, W2 + wallT, -1.45f, -W2 - wallT, -1.45f, 12f, baseValleyY, isGapHole), out Mesh deckBot);

        CreateMeshPart(geoRoot, d.roadColliderName, roadMesh, roadMat, 0, true);
        CreateMeshPart(geoRoot, "Kerbs_L", kerbL, kerbMat, 0, true);
        CreateMeshPart(geoRoot, "Kerbs_R", kerbR, kerbMat, 0, true);
        CreateMeshPart(geoRoot, "GRASS_verge_L", vergeL, vergeMat, 0, true);
        CreateMeshPart(geoRoot, "GRASS_verge_R", vergeR, vergeMat, 0, true);

        CreateMeshPart(geoRoot, "Wall_L_Inner", wallLIn, wallMat, 7, true);
        CreateMeshPart(geoRoot, "Wall_L_Top", wallLTop, wallMat, 7, true);
        CreateMeshPart(geoRoot, "Wall_R_Inner", wallRIn, wallMat, 7, true);
        CreateMeshPart(geoRoot, "Wall_R_Top", wallRTop, wallMat, 7, true);
        CreateMeshPart(geoRoot, "BridgeFascia_L", deckSideL, wallMat, 7, false);
        CreateMeshPart(geoRoot, "BridgeFascia_R", deckSideR, wallMat, 7, false);
        CreateMeshPart(geoRoot, "BridgeUnderside", deckBot, vergeMat, 0, false);

        // Rollercoaster Crest Collider Overlay (`Crest_MountainDescent`) -> unlocks VehicleController mid-air flip tricks on hill crests!
        if (crestSpan.x >= 0 && crestSpan.y > crestSpan.x)
        {
            Func<int, bool> notCrest = idx => { int k = (idx % m + m) % m; return k < crestSpan.x || k > crestSpan.y || isGapHole(k); };
            def_SaveSubMesh(meshAssetPath, BuildStripMesh($"{d.id}_CrestOverlay", pos, rgt, up, dist, lapLength, -roadHalf, 0.025f, roadHalf, 0.025f, 14f, baseValleyY, notCrest), out Mesh crestMesh);
            var crestGo = CreateMeshPart(geoRoot, "Crest_MountainDescent", crestMesh, roadMat, 0, true);
            crestGo.GetComponent<MeshRenderer>().enabled = false;
        }

        // Real Broken-Bridge Chasm Launch Ramp (`JumpRamp_BrokenBridge`) -> unlocks VehicleController jump launch & mid-air tricks!
        if (jumpInfo.valid)
        {
            def_SaveSubMesh(meshAssetPath, BuildJumpRampWedgeMesh($"{d.id}_ChasmJumpRamp", pos, rgt, up, jumpInfo.rampStart, jumpInfo.gapStart - jumpInfo.rampStart, roadHalf + kerbW, 2.35f), out Mesh jRampMesh);
            CreateMeshPart(geoRoot, "JumpRamp_BrokenBridge", jRampMesh, kerbMat, 0, true);
            for (int bp = 0; bp < 2; bp++)
            {
                int bi = (jumpInfo.rampStart - 3 - bp * 7 + m) % m;
                BoostPad.Create(geoRoot, pos[bi] + up[bi] * 0.05f, fwd[bi], up[bi], roadHalf * 1.55f, 4.5f);
            }
        }

        // ── TRUE 3D SCULPTED TOPOGRAPHIC TERRAIN MESH (144x144 = 41,472 TRIS: CENTRAL CRATER, RIVER GORGE, TRACKSIDE BERMS & FOOTHILLS!) ──
        Vector3 craterCenter = FindBestInfieldCenter(pos, centroid, W2 + wallT);
        def_SaveSubMesh(meshAssetPath, BuildSculptedBiomeTerrainMesh($"{d.id}_SculptedTerrain3D", d, pos, centroid, craterCenter, jumpInfo, W2 + wallT, baseValleyY), out Mesh sculptedTerrain);
        CreateMeshPart(geoRoot, "GRASS_ground", sculptedTerrain, groundMat, 0, true);

        // Sunken Crater / Lagoon / Chasm Rescue Water or Bubbling Lava Plane (`Water_Deep_Ocean`) at y = baseValleyY - 6.8f!
        def_SaveSubMesh(meshAssetPath, BuildGroundPlaneMesh($"{d.id}_CraterAndGorgeLiquid", 1450f), out Mesh liquidMesh);
        string liqKey = (d.surroundingWaterIsLava || d.index == 4 || d.index == 6)
            ? "M_Track2K_lava_volcanic_2k"
            : "M_Track2K_water_stylized_2k";
        mats.TryGetValue(liqKey, out Material liqMat);
        if (liqMat == null) liqMat = vergeMat;
        var oceanGo = CreateMeshPart(geoRoot, "Water_Deep_Ocean", liquidMesh, liqMat, 0, true);
        oceanGo.transform.position = new Vector3(centroid.x, baseValleyY - 6.2f, centroid.z);
        var oceanAnim = oceanGo.AddComponent<MarioKartAliveAnimator>();
        oceanAnim.kind = MarioKartAliveAnimator.AnimKind.WaterOrLavaFlowUV;
        oceanAnim.uvScrollSpeed = new Vector2(0.022f, -0.035f);

        // Start/Finish Checkered Line
        def_SaveSubMesh(meshAssetPath, BuildStartFinishMesh($"{d.id}_StartLine", roadHalf), out Mesh startMesh);
        var startStrip = CreateMeshPart(geoRoot, "Start_Finish_Checkers", startMesh, GetOrCreateCheckerMat(), 0, false);
        startStrip.transform.SetPositionAndRotation(pos[0] + up[0] * 0.035f, Quaternion.LookRotation(fwd[0], up[0]));

        // Root AIWaypoints & CheckPoints
        var wpRoot = new GameObject("AIWaypoints");
        var aiPath = wpRoot.AddComponent<AIWaypointPath>();
        int wpStride = Mathf.Max(3, m / 96);
        int wpIdx = 0;
        for (int i = 0; i < m; i += wpStride)
        {
            var wp = new GameObject($"WP_ ({wpIdx++})");
            wp.transform.SetParent(wpRoot.transform, false);
            wp.transform.position = pos[i] + Vector3.up * 0.45f;
        }
        aiPath.Build();

        var cpRoot = new GameObject("CheckPoints");
        cpRoot.AddComponent<CheckpointManager>();
        const int cpCount = 16;
        for (int c = 0; c < cpCount; c++)
        {
            float frac = (c == cpCount - 1) ? 0f : (c + 1) / (float)cpCount;
            int idx = Mathf.RoundToInt(frac * m) % m;
            if (isGapHole(idx)) idx = (jumpInfo.gapEnd + 4) % m;
            var cpGo = new GameObject($"CP_{c + 1:00}");
            cpGo.transform.SetParent(cpRoot.transform, false);
            cpGo.transform.SetPositionAndRotation(pos[idx] + Vector3.up * 3.8f, Quaternion.LookRotation(Flat(fwd[idx]), Vector3.up));
            var bc = cpGo.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3((roadHalf + kerbW + vergeW) * 2.3f, 16f, 3.8f);
            cpGo.AddComponent<Checkpoint>();
        }

        // Line up Player & Bots on the Starting Grid + Frame Main Camera for dramatic Mario Kart vista!
        int kSlot = 0;
        foreach (var vc in UnityEngine.Object.FindObjectsByType<VehicleController>(FindObjectsInactive.Include))
        {
            Transform kRoot = vc.transform.parent != null ? vc.transform.parent : vc.transform;
            int row = kSlot / 2, col = kSlot % 2;
            int gi = Mathf.RoundToInt((14f - row * 4.5f) / sampleStep + m) % m;
            Vector3 gp = pos[gi] + rgt[gi] * (col == 0 ? -2.4f : 2.4f) + Vector3.up * 0.6f;
            kRoot.SetPositionAndRotation(gp, Quaternion.LookRotation(Flat(fwd[gi]), Vector3.up));
            kSlot++;
        }

        // Populate all 80 Biome Props (`P01..P80`), Dense Clusters, Viaduct Supports, Canyon Passes, River Crossings & Particle Systems!
        PopulateDenseMarioKartAdventureWorld(
            d, circuitRoot.transform, ctrl, mats,
            pos, fwd, rgt, up, dist, lapLength,
            centroid, craterCenter, jumpInfo, baseValleyY, roadHalf, W2 + wallT);

        // Frame Main Camera at iconic Mario Kart starting-grid hero angle (looking through Start Arch & Light Gantry toward Village, Crater & Mountain Climb!)
        var mainCam = Camera.main;
        if (mainCam != null)
        {
            Vector3 camP = pos[0] - Flat(fwd[0]) * 18.5f + rgt[0] * -3.0f + Vector3.up * 5.1f;
            Vector3 lookP = pos[14 % m] + Vector3.up * 4.5f;
            mainCam.transform.SetPositionAndRotation(camP, Quaternion.LookRotation(lookP - camP, Vector3.up));
            mainCam.farClipPlane = 2600f;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, outScenePath);
        Debug.Log($"[Colombia10Maps] Saved dense Mario Kart Adventure scene -> {outScenePath} (lap={lapLength:0}m, jumpGap={jumpInfo.valid})");
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  MOUNTAIN DESCENT ROLLERCOASTER CRESTS + BROKEN-BRIDGE CHASM GAP JUMP
    // ════════════════════════════════════════════════════════════════════════════
    static void ApplyMountainDescentCrestsAndChasmJump(
        List<Vector3> pos,
        ref List<Vector3> fwd,
        ref List<Vector3> rgt,
        ref List<Vector3> up,
        float sampleStep,
        out Vector2Int crestSpan,
        out ChasmJumpInfo jumpInfo)
    {
        int m = pos.Count;
        crestSpan = new Vector2Int(-1, -1);
        jumpInfo = default;

        // 1. Rollercoaster Jump Crests on the Mountain Descent (~50%..60% lap)
        int crestCenter = FindStraightestSample(fwd, Mathf.RoundToInt(m * 0.54f), Mathf.RoundToInt(m * 0.06f));
        int crestLen = Mathf.Clamp(Mathf.RoundToInt(92f / sampleStep), 24, 42);
        int c0 = (crestCenter - crestLen / 2 + m) % m;
        if (c0 + crestLen < m - 25)
        {
            for (int k = 0; k < crestLen; k++)
            {
                float s = k / (float)(crestLen - 1);
                float env = Mathf.Sin(Mathf.PI * s);
                float wave = Mathf.Pow(Mathf.Sin(Mathf.PI * s * 3f), 2f);
                pos[c0 + k] += Vector3.up * (2.35f * wave * env);
            }
            crestSpan = new Vector2Int(c0, c0 + crestLen - 1);
        }

        // 2. Real Broken-Bridge Chasm Gap Jump (~66%..73% lap, straight segment!)
        int jCenter = FindStraightestSample(fwd, Mathf.RoundToInt(m * 0.68f), Mathf.RoundToInt(m * 0.07f));
        const int rampSteps = 4; // 10.0m launch ramp
        const int gapSteps = 4;  // 10.0m open river/lava chasm gap!
        if (jCenter > crestSpan.y + 14 && jCenter < m - 30)
        {
            int rStart = jCenter - 4;
            int gStart = rStart + rampSteps;
            int gEnd = gStart + gapSteps;
            // Slightly elevate the launch plateau (+2.2m) and drop the landing deck (-1.2m relative) for effortless hang-time!
            for (int k = -10; k < rampSteps + gapSteps + 12; k++)
            {
                int idx = rStart + k;
                if (idx <= 8 || idx >= m - 8) continue;
                float lift = 0f;
                if (k < 0) lift = 2.2f * Mathf.SmoothStep(0f, 1f, (k + 10) / 10f);
                else if (k < rampSteps + gapSteps) lift = 2.2f;
                else lift = 1.0f * (1f - Mathf.SmoothStep(0f, 1f, (k - rampSteps - gapSteps) / 12f));
                pos[idx] += Vector3.up * lift;
            }

            int midGap = (gStart + gEnd) / 2;
            jumpInfo = new ChasmJumpInfo
            {
                valid = true,
                rampStart = rStart,
                gapStart = gStart,
                gapEnd = gEnd,
                chasmCenter = pos[midGap],
                chasmForward = Flat(fwd[midGap]),
                chasmRight = Flat(rgt[midGap])
            };
        }

        // Recompute smooth tangents & banking after crest/jump height shaping
        RecomputeFrames(pos, sampleStep, 10.5f, out fwd, out rgt, out up);
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  TRUE 3D SCULPTED TOPOGRAPHIC HEIGHTFIELD TERRAIN MESH (41,472 TRIANGLES!)
    // ════════════════════════════════════════════════════════════════════════════
    static Vector3 FindBestInfieldCenter(List<Vector3> pos, Vector3 centroid, float wallOuter)
    {
        Vector3 best = centroid;
        float bestClear = 0f;
        int m = pos.Count;
        for (float ox = -140f; ox <= 140f; ox += 14f)
        {
            for (float oz = -140f; oz <= 140f; oz += 14f)
            {
                Vector2 cand = new Vector2(centroid.x + ox, centroid.z + oz);
                float minD = float.MaxValue;
                for (int i = 0; i < m; i += 3)
                    minD = Mathf.Min(minD, Vector2.Distance(cand, new Vector2(pos[i].x, pos[i].z)));
                // Prefer points INSIDE the loop (bounded distance from centroid)
                float centerBias = Vector2.Distance(cand, new Vector2(centroid.x, centroid.z)) * 0.22f;
                float score = minD - centerBias;
                if (minD > wallOuter + 28f && score > bestClear)
                {
                    bestClear = score;
                    best = new Vector3(cand.x, centroid.y, cand.y);
                }
            }
        }
        return best;
    }

    internal static float EvaluateSculptedTerrainHeight(
        float wx, float wz,
        BiomeMapDef d,
        List<Vector3> pos,
        Vector3 centroid,
        Vector3 craterCenter,
        ChasmJumpInfo jump,
        float wallOuter,
        float baseValleyY,
        out float nearestRoadDist,
        out float nearestRoadY)
    {
        nearestRoadDist = float.MaxValue;
        nearestRoadY = 0f;
        int m = pos.Count;
        for (int i = 0; i < m; i += 2)
        {
            float dx = pos[i].x - wx, dz = pos[i].z - wz;
            float dSq = dx * dx + dz * dz;
            if (dSq < nearestRoadDist)
            {
                nearestRoadDist = dSq;
                nearestRoadY = pos[i].y;
            }
        }
        nearestRoadDist = Mathf.Sqrt(nearestRoadDist);

        float seedOff = d.index * 37.3f;
        float n1 = Mathf.PerlinNoise((wx + 900f) * 0.011f + seedOff, (wz + 900f) * 0.011f + seedOff) - 0.5f;
        float n2 = Mathf.PerlinNoise((wx + 400f) * 0.032f - seedOff, (wz + 400f) * 0.032f + seedOff) - 0.5f;
        float h = baseValleyY + n1 * 7.5f + n2 * 2.6f;

        // 1. Outer 360-degree Foothills & Mountain Slopes rising seamlessly outside radius 165m..440m!
        float distFromCentroid = Vector2.Distance(new Vector2(wx, wz), new Vector2(centroid.x, centroid.z));
        if (distFromCentroid > 165f)
        {
            float tOut = Mathf.Clamp01((distFromCentroid - 165f) / 270f);
            float ridge = 0.65f + 0.35f * Mathf.Sin(Mathf.Atan2(wz - centroid.z, wx - centroid.x) * 7f + seedOff);
            h += (tOut * tOut) * 54f * ridge;
        }

        // 2. Deep Central Crater / Caldera / Lagoon Depression (`-11.5m` deep) + Raised Center Island Pedestal!
        float distCrater = Vector2.Distance(new Vector2(wx, wz), new Vector2(craterCenter.x, craterCenter.z));
        if (distCrater < 82f)
        {
            float tc = 1f - (distCrater / 82f);
            h -= Mathf.SmoothStep(0f, 1f, tc) * 11.2f;
            // Central volcanic cone / island pedestal (`r < 22m`) rising back up slightly for P73 & P01!
            if (distCrater < 24f)
                h += Mathf.SmoothStep(0f, 1f, 1f - distCrater / 24f) * 5.4f;
        }

        static float Smooth01(float edge0, float edge1, float x) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, x));

        // 3. Carved River / Lava Chasm Gorge Trench cutting perpendicular across the Broken-Bridge Jump (`-8.8m` deep)!
        if (jump.valid)
        {
            Vector2 rel = new Vector2(wx - jump.chasmCenter.x, wz - jump.chasmCenter.z);
            Vector2 jf = new Vector2(jump.chasmForward.x, jump.chasmForward.z).normalized;
            Vector2 jr = new Vector2(jump.chasmRight.x, jump.chasmRight.z).normalized;
            float alongJump = Mathf.Abs(Vector2.Dot(rel, jf));
            float acrossJump = Mathf.Abs(Vector2.Dot(rel, jr));
            if (alongJump < 22f && acrossJump < 95f)
            {
                float gorgeMask = (1f - Smooth01(7f, 22f, alongJump)) * (1f - Smooth01(55f, 95f, acrossJump));
                h = Mathf.Lerp(h, baseValleyY - 8.8f, gorgeMask);
            }
        }

        // 4. Track Corridor Integration:
        //    - On grounded/low stretches (`nearestRoadY < 8.5m`), sculpt a clean trackside terrace (`+1.5..+11.5m`) for
        //      grandstands, villages & P69 snow/rock berms, backed by a `+3.2..+5.8m` outer topographic ridge (`+11.5..+36m`)!
        //    - On high Mountain Climbs & Viaducts (`nearestRoadY >= 8.5m`), keep a mountain slope `6..16m` below the deck so P70 Viaduct Piers stand tall & proud!
        float gorgeClear = 1f;
        if (jump.valid)
        {
            float dj = Vector2.Distance(new Vector2(wx, wz), new Vector2(jump.chasmCenter.x, jump.chasmCenter.z));
            gorgeClear = Smooth01(14f, 28f, dj);
        }

        if (gorgeClear > 0.05f)
        {
            float targetUnderRoad = (nearestRoadY < 8.5f)
                ? (nearestRoadY - 0.42f)
                : (nearestRoadY * 0.50f - 2.6f); // Mountain flank rising halfway under the elevated mountain highway!

            if (nearestRoadDist < wallOuter + 11.5f)
            {
                // Clean roadbed & trackside terrace (never pokes above road or buries grandstands/villages!)
                h = Mathf.Min(nearestRoadY - 0.35f, Mathf.Lerp(h, targetUnderRoad, gorgeClear * 0.94f));
            }
            else if (nearestRoadDist < wallOuter + 36f)
            {
                // Sculpted Outer Berm / Channel Mound (`+3.2m..+5.8m` natural ridge framing the corridor!)
                float bermT = (nearestRoadDist - (wallOuter + 11.5f)) / 24.5f;
                float bermArch = Mathf.Sin(Mathf.PI * Mathf.Clamp01(bermT));
                float groundedFactor = Mathf.Clamp01(1f - (nearestRoadY - 4f) / 12f);
                float bermHeight = (3.2f + 2.6f * Mathf.Abs(n2)) * bermArch * groundedFactor * gorgeClear;
                float blendBase = Mathf.Lerp(targetUnderRoad, h, Smooth01(0f, 1f, bermT));
                h = blendBase + bermHeight;
            }
        }

        return h;
    }

    static Mesh BuildSculptedBiomeTerrainMesh(
        string meshName,
        BiomeMapDef d,
        List<Vector3> pos,
        Vector3 centroid,
        Vector3 craterCenter,
        ChasmJumpInfo jump,
        float wallOuter,
        float baseValleyY)
    {
        const int res = 144;
        const float halfExt = 520f;
        int vSide = res + 1;
        var verts = new Vector3[vSide * vSide];
        var uvs = new Vector2[vSide * vSide];
        var tris = new int[res * res * 6];

        for (int z = 0; z < vSide; z++)
        {
            float fz = z / (float)res;
            float wz = centroid.z + Mathf.Lerp(-halfExt, halfExt, fz);
            for (int x = 0; x < vSide; x++)
            {
                float fx = x / (float)res;
                float wx = centroid.x + Mathf.Lerp(-halfExt, halfExt, fx);
                float wy = EvaluateSculptedTerrainHeight(wx, wz, d, pos, centroid, craterCenter, jump, wallOuter, baseValleyY, out _, out _);
                int vi = z * vSide + x;
                verts[vi] = new Vector3(wx, wy, wz);
                uvs[vi] = new Vector2(fx, fz);
            }
        }

        int ti = 0;
        for (int z = 0; z < res; z++)
        {
            for (int x = 0; x < res; x++)
            {
                int a = z * vSide + x;
                int b = a + 1;
                int c = a + vSide;
                int dIdx = c + 1;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = c; tris[ti++] = dIdx; tris[ti++] = b;
            }
        }

        var mesh = new Mesh { name = meshName, indexFormat = IndexFormat.UInt32 };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        SafeRecalcNormals(mesh);
        mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh BuildJumpRampWedgeMesh(string name, List<Vector3> pos, List<Vector3> rgt, List<Vector3> up, int rampStart, int steps, float halfW, float rampTop)
    {
        int m = pos.Count;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int s = 0; s <= steps; s++)
        {
            float hgt = rampTop * Mathf.Pow(s / (float)steps, 1.25f);
            int i = (rampStart + s + m) % m;
            verts.Add(pos[i] - rgt[i] * halfW + up[i] * hgt);
            verts.Add(pos[i] + rgt[i] * halfW + up[i] * hgt);
            verts.Add(pos[i] - rgt[i] * halfW);
            verts.Add(pos[i] + rgt[i] * halfW);
            uvs.Add(new Vector2(0f, s)); uvs.Add(new Vector2(1f, s));
            uvs.Add(new Vector2(0f, s)); uvs.Add(new Vector2(1f, s));
            if (s == steps) break;
            int b = s * 4, nx = b + 4;
            tris.AddRange(new[] { b, nx, nx + 1, b, nx + 1, b + 1, b + 2, nx + 2, nx, b + 2, nx, b, b + 1, nx + 1, nx + 3, b + 1, nx + 3, b + 3 });
        }
        int e = steps * 4;
        tris.AddRange(new[] { e + 2, e + 1, e, e + 2, e + 3, e + 1 });
        var mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        SafeRecalcNormals(mesh);
        mesh.RecalculateBounds();
        return mesh;
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  SPLINE, STRIP MESH & MATERIAL HELPERS
    // ════════════════════════════════════════════════════════════════════════════
    static void SampleClosedSpline(
        Vector3[] controlPoints,
        float sampleStep,
        float maxBank,
        out List<Vector3> pos,
        out List<Vector3> fwd,
        out List<Vector3> rgt,
        out List<Vector3> up,
        out List<float> dist,
        out float totalLength)
    {
        pos = new List<Vector3>();
        dist = new List<float>();

        var dense = new List<Vector3>();
        int n = controlPoints.Length;
        for (int i = 0; i < n; i++)
        {
            Vector3 p0 = controlPoints[(i - 1 + n) % n];
            Vector3 p1 = controlPoints[i];
            Vector3 p2 = controlPoints[(i + 1) % n];
            Vector3 p3 = controlPoints[(i + 2) % n];
            for (int s = 0; s < 60; s++)
                dense.Add(CatmullRom(p0, p1, p2, p3, s / 60f));
        }

        var cum = new float[dense.Count + 1];
        for (int i = 0; i < dense.Count; i++)
            cum[i + 1] = cum[i] + Vector3.Distance(dense[i], dense[(i + 1) % dense.Count]);
        totalLength = cum[dense.Count];

        int samples = Mathf.Max(64, Mathf.RoundToInt(totalLength / sampleStep));
        int j = 0;
        for (int s = 0; s < samples; s++)
        {
            float d = s * totalLength / samples;
            while (j < dense.Count - 1 && cum[j + 1] < d) j++;
            float segLen = cum[j + 1] - cum[j];
            float a = segLen > 0.0001f ? (d - cum[j]) / segLen : 0f;
            pos.Add(Vector3.Lerp(dense[j], dense[(j + 1) % dense.Count], a));
            dist.Add(d);
        }

        RecomputeFrames(pos, sampleStep, maxBank, out fwd, out rgt, out up);
    }

    static void RecomputeFrames(List<Vector3> pos, float sampleStep, float maxBank, out List<Vector3> fwd, out List<Vector3> rgt, out List<Vector3> up)
    {
        int m = pos.Count;
        fwd = new List<Vector3>(m);
        rgt = new List<Vector3>(m);
        up = new List<Vector3>(m);
        for (int i = 0; i < m; i++)
            fwd.Add((pos[(i + 1) % m] - pos[(i - 1 + m) % m]).normalized);

        var bank = new float[m];
        for (int i = 0; i < m; i++)
        {
            Vector3 a = Flat(fwd[(i - 5 + m) % m]);
            Vector3 b = Flat(fwd[(i + 5) % m]);
            float turn = Vector3.SignedAngle(a, b, Vector3.up) / (10f * sampleStep);
            bank[i] = -Mathf.Clamp(turn * 16f, -maxBank, maxBank);
        }
        for (int i = 0; i < m; i++)
        {
            float acc = 0f;
            for (int o = -6; o <= 6; o++) acc += bank[(i + o + m) % m];
            Vector3 u = Quaternion.AngleAxis(acc / 13f, fwd[i]) * Vector3.up;
            u = Vector3.ProjectOnPlane(u, fwd[i]).normalized;
            up.Add(u);
            rgt.Add(Vector3.Cross(u, fwd[i]).normalized);
        }
    }

    static int FindStraightestSample(List<Vector3> fwd, int center, int searchRadius)
    {
        int m = fwd.Count;
        int best = (center % m + m) % m;
        float bestAng = float.MaxValue;
        for (int o = -searchRadius; o <= searchRadius; o++)
        {
            int idx = (center + o + m) % m;
            float ang = Vector3.Angle(Flat(fwd[(idx - 8 + m) % m]), Flat(fwd[(idx + 8) % m]));
            if (ang < bestAng) { bestAng = ang; best = idx; }
        }
        return best;
    }

    static Mesh BuildStripMesh(
        string meshName, List<Vector3> pos, List<Vector3> rgt, List<Vector3> up, List<float> dist,
        float length, float offA, float hA, float offB, float hB, float vScale, float groundY,
        Func<int, bool> skipSample = null)
    {
        int m = pos.Count;
        var verts = new List<Vector3>(m * 2 + 2);
        var uvs = new List<Vector2>(m * 2 + 2);
        var tris = new List<int>(m * 6);

        Vector3 SampleAt(int idx, float off, float h)
        {
            int k = (idx % m + m) % m;
            if (float.IsNegativeInfinity(h))
            {
                Vector3 p = pos[k] + rgt[k] * off;
                p.y = groundY;
                return p;
            }
            return pos[k] + rgt[k] * off + up[k] * h;
        }

        for (int i = 0; i <= m; i++)
        {
            float v = (i < m ? dist[i] : length) / vScale;
            verts.Add(SampleAt(i, offA, hA));
            verts.Add(SampleAt(i, offB, hB));
            uvs.Add(new Vector2(0f, v));
            uvs.Add(new Vector2(1f, v));
            if (i == m) break;
            if (skipSample != null && skipSample(i)) continue;
            int a = i * 2, b = a + 1, a1 = a + 2, b1 = a + 3;
            tris.Add(a); tris.Add(a1); tris.Add(b1);
            tris.Add(a); tris.Add(b1); tris.Add(b);
        }

        var mesh = new Mesh { name = meshName, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        SafeRecalcNormals(mesh);
        mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh BuildGroundPlaneMesh(string name, float halfExtent)
    {
        var mesh = new Mesh { name = name };
        mesh.vertices = new[]
        {
            new Vector3(-halfExtent, 0f, -halfExtent),
            new Vector3( halfExtent, 0f, -halfExtent),
            new Vector3(-halfExtent, 0f,  halfExtent),
            new Vector3( halfExtent, 0f,  halfExtent),
        };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh BuildStartFinishMesh(string name, float halfWidth)
    {
        var mesh = new Mesh { name = name };
        mesh.vertices = new[]
        {
            new Vector3(-halfWidth, 0f, -1.6f),
            new Vector3( halfWidth, 0f, -1.6f),
            new Vector3(-halfWidth, 0f,  1.6f),
            new Vector3( halfWidth, 0f,  1.6f),
        };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(8f, 0f), new Vector2(0f, 1.5f), new Vector2(8f, 1.5f) };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        mesh.RecalculateBounds();
        return mesh;
    }

    static void def_SaveSubMesh(string assetPath, Mesh subMesh, out Mesh saved)
    {
        AssetDatabase.AddObjectToAsset(subMesh, assetPath);
        saved = subMesh;
    }

    static GameObject CreateMeshPart(Transform parent, string name, Mesh mesh, Material mat, int layer, bool addCollider)
    {
        var go = new GameObject(name);
        go.layer = layer;
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (addCollider && mesh != null && mesh.triangles.Length > 0)
        {
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
        }
        return go;
    }

    static Material GetOrCreateTrackSurfaceMat(string matName, string texPrefix, Color tint, float smoothness, Vector2 tiling)
    {
        string path = $"{MatDir}/{matName}.mat";
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
        m.shader = lit;

        var alb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{texPrefix}_albedo.png");
        var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{texPrefix}_normal.png");
        var emt = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{texPrefix}_emit.png");

        m.SetColor("_BaseColor", tint);
        m.SetTexture("_BaseMap", alb);
        m.SetTextureScale("_BaseMap", tiling);
        if (nrm != null)
        {
            m.SetTexture("_BumpMap", nrm);
            m.SetTextureScale("_BumpMap", tiling);
            m.SetFloat("_BumpScale", 0.9f);
            m.EnableKeyword("_NORMALMAP");
        }
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_EnvironmentReflections", 0f);
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");

        if (emt != null)
        {
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", emt);
            m.SetTextureScale("_EmissionMap", tiling);
            m.SetColor("_EmissionColor", Color.white * 1.4f);
        }
        else m.DisableKeyword("_EMISSION");

        EditorUtility.SetDirty(m);
        return m;
    }

    static Material GetOrCreateStripedMat(string matName, Color a, Color b)
    {
        string texPath = $"{MatDir}/{matName}_Tex.png";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null)
        {
            var t = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                    t.SetPixel(x, y, y < 16 ? a : b);
            t.Apply();
            File.WriteAllBytes(Path.GetFullPath(texPath), t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(texPath);
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        string matPath = $"{MatDir}/{matName}.mat";
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, matPath); }
        m.shader = lit;
        m.SetColor("_BaseColor", Color.white);
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Smoothness", 0.14f);
        m.SetFloat("_EnvironmentReflections", 0f);
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material GetOrCreateCheckerMat()
    {
        string texPath = $"{MatDir}/StartChecker_Tex.png";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null)
        {
            var t = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                    t.SetPixel(x, y, (((x / 8) + (y / 8)) % 2 == 0) ? Color.white : new Color(0.08f, 0.08f, 0.10f, 1f));
            t.Apply();
            File.WriteAllBytes(Path.GetFullPath(texPath), t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(texPath);
            if (AssetImporter.GetAtPath(texPath) is TextureImporter ti)
            {
                ti.filterMode = FilterMode.Point;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.SaveAndReimport();
            }
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        string matPath = $"{MatDir}/StartChecker.mat";
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, matPath); }
        m.shader = lit;
        m.SetColor("_BaseColor", Color.white);
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Smoothness", 0.15f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject[] LoadIndexedKitPrefabs(string folderPath, string prefix, int maxSlot)
    {
        var arr = new GameObject[maxSlot + 1];
        if (!AssetDatabase.IsValidFolder(folderPath)) return arr;
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folderPath }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            string fn = Path.GetFileNameWithoutExtension(p);
            if (!fn.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            string rem = fn.Substring(prefix.Length);
            if (rem.Length >= 2 && int.TryParse(rem.Substring(0, 2), out int slot) && slot >= 1 && slot <= maxSlot)
                arr[slot] = AssetDatabase.LoadAssetAtPath<GameObject>(p);
        }
        return arr;
    }

    static void UpgradeInstanceMaterials(GameObject inst, Dictionary<string, Material> mats)
    {
        foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
        {
            var cur = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < cur.Length; i++)
            {
                if (cur[i] == null) continue;
                string key = cur[i].name.Replace(" (Instance)", "");
                if (mats.TryGetValue(key, out Material upg) && upg != null && cur[i] != upg)
                {
                    cur[i] = upg;
                    changed = true;
                }
            }
            if (changed) r.sharedMaterials = cur;
        }
    }

    static MarioKartAliveAnimator AttachAnim(GameObject go, MarioKartAliveAnimator.AnimKind kind, float speed, float amp, float phase)
    {
        if (go == null) return null;
        var a = go.AddComponent<MarioKartAliveAnimator>();
        a.kind = kind;
        a.speed = speed;
        a.amplitude = amp;
        a.phase = phase;
        return a;
    }

    static Transform MakeGroup(Transform parent, string name)
    {
        var g = new GameObject(name).transform;
        g.SetParent(parent, false);
        return g;
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform c in go.transform)
            SetLayerRecursive(c.gameObject, layer);
    }

    static void SafeRecalcNormals(Mesh mesh)
    {
        mesh.RecalculateNormals();
        var n = mesh.normals;
        bool fix = false;
        for (int i = 0; i < n.Length; i++)
            if (n[i].sqrMagnitude < 0.01f) { n[i] = Vector3.up; fix = true; }
        if (fix) mesh.normals = n;
        mesh.RecalculateTangents();
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    static void EnsureFolder(string assetFolderPath)
    {
        string[] parts = assetFolderPath.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }

    static void RegisterScenesInBuildSettings(List<string> scenePaths)
    {
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (string sp in scenePaths)
        {
            bool exists = false;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i].path, sp, StringComparison.OrdinalIgnoreCase)) { list[i].enabled = true; exists = true; break; }
            if (!exists)
                list.Add(new EditorBuildSettingsScene(sp, true));
        }
        EditorBuildSettings.scenes = list.ToArray();
    }
}
#endif
