using UnityEditor;
using UnityEngine;

/// Builds Resources/Water/KW_Water, KW_Lava, KW_Terrain from the shaders in Assets/Shaders and the
/// Blender-baked masks (Blender/kw_water_textures.py + kw_water_pack.py). The materials are what
/// pulls the shaders into builds.
public static class WaterKit
{
    [MenuItem("Kart Wars/Water/Build materials")]
    public static void Build()
    {
        foreach (var n in new[] { "KW_WaterMasks", "KW_WaterNormal", "KW_LavaMasks" })
        {
            var ti = AssetImporter.GetAtPath("Assets/Resources/Water/" + n + ".png") as TextureImporter;
            if (ti == null) continue;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.maxTextureSize = 1024;
            ti.sRGBTexture = true;       // Blender wrote them with the sRGB curve
            ti.alphaSource = n == "KW_WaterMasks" ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = false;
            ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.anisoLevel = 4;
            ti.SaveAndReimport();
        }
        var masks = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Water/KW_WaterMasks.png");
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Water/KW_WaterNormal.png");
        var lava = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Water/KW_LavaMasks.png");
        Make("KW_Water", "KartWars/StylizedWater", m => { m.SetTexture("_MaskTex", masks); m.SetTexture("_NormalTex", normal); });
        Make("KW_Lava", "KartWars/StylizedLava", m => m.SetTexture("_MaskTex", lava));
        Make("KW_Terrain", "KartWars/BiomeTerrain", m => m.SetTexture("_MaskTex", masks));
        Make("KW_Caustics", "KartWars/WaterCaustics", m => m.SetTexture("_MaskTex", masks));
        Make("KW_Shaft", "KartWars/LightShaft", m => m.SetTexture("_MaskTex", masks));
        Make("KW_Waterfall", "KartWars/Waterfall", m => m.SetTexture("_MaskTex", masks));
        var panorama = Shader.Find("Skybox/Panoramic");
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Skies" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp;
            ti.maxTextureSize = 2048; ti.mipmapEnabled = false; ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
            string matPath = path.Replace(".png", ".mat");
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(panorama); AssetDatabase.CreateAsset(m, matPath); }
            m.shader = panorama;
            m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            m.SetFloat("_Exposure", 1f); m.SetFloat("_Rotation", 0f);
            EditorUtility.SetDirty(m);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[KW] water materials built");
    }

    static void Make(string name, string shader, System.Action<Material> set)
    {
        string path = "Assets/Resources/Water/" + name + ".mat";
        var sh = Shader.Find(shader);
        if (sh == null) { Debug.LogError("[KW] missing shader " + shader); return; }
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        set(m);
        EditorUtility.SetDirty(m);
    }

    /// Dev: a Mac build that runs after the current MCP call returns (a build inside the call drowns it in
    /// log lines and can time it out); writes the result to `marker`.
    public static void QueueMacBuild(string marker)
    {
        EditorApplication.delayCall += () =>
        {
            string res;
            try
            {
                var scenes = new System.Collections.Generic.List<string>();
                foreach (var s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);
                var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes.ToArray(), locationPathName = "Builds/KartWars-Mac/KartWars.app", target = BuildTarget.StandaloneOSX, options = BuildOptions.None });
                res = r.summary.result + " errors=" + r.summary.totalErrors + " t=" + r.summary.totalTime;
            }
            catch (System.Exception e) { res = "EX " + e; }
            System.IO.File.WriteAllText(marker, res);
        };
    }
}
