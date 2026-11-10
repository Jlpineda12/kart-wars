using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// Imports the PEAK pilots in kart suits (Blender/peak_kart/peak_kart_build.py →
/// Assets/Resources/Pilots) and the garage "Taller Racing Colombia" (peak_kart/taller_export.py →
/// Assets/Resources/Garage). Blender's cel node materials don't survive FBX, so both exports write
/// a sidecar JSON (colour / texture / glow / ink per material) and this kit builds shared URP
/// materials from it and remaps the FBX. Pilots: Legacy animation, clips renamed to their action
/// (Idle, Drive, Wave, Cheer). Re-run after every export.
public static class PeakPilotKit
{
    const string PilotDir = "Assets/Resources/Pilots";
    const string GarageDir = "Assets/Resources/Garage";

    [MenuItem("Kart Wars/Pilots/Import PEAK pilots + garage")]
    public static void ImportMenu() => Debug.Log(Import());

    public static string Import()
    {
        AssetDatabase.Refresh();
        var sb = new System.Text.StringBuilder();
        sb.Append(ImportFolder(PilotDir, "pilot_materials.json", true));
        sb.Append(ImportFolder(GarageDir, "garage_materials.json", false));
        sb.Append(ImportItemBox());
        AssetDatabase.SaveAssets();
        return sb.ToString();
    }

    /// Cel-shaded item box (Blender/itembox/kw_itembox.py): unlit materials, the toon bands are baked
    /// into the textures; the glass is transparent and double-sided (ItemBoxRainbow tints it).
    [MenuItem("Kart Wars/Items/Import item box")]
    public static void ImportItemBoxMenu() => Debug.Log(ImportItemBox());

    public static string ImportItemBox()
    {
        const string dir = "Assets/Resources/Items";
        string path = dir + "/ItemBox.fbx";
        if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) return "[PeakPilotKit] no ItemBox.fbx\n";
        string matDir = dir + "/Materials";
        if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(dir, "Materials");
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        Material Mat(string name, string tex, bool glass, Color tint)
        {
            string mp = $"{matDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { m = new Material(unlit); AssetDatabase.CreateAsset(m, mp); }
            m.shader = unlit;
            var t = tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/Textures/{tex}.png") : null;
            m.SetTexture("_BaseMap", t);
            m.SetColor("_BaseColor", tint);
            if (glass)
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_Cull", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                m.SetOverrideTag("RenderType", "Transparent");
            }
            else
            {
                m.SetFloat("_Surface", 0f); m.SetFloat("_Cull", 2f); m.SetFloat("_ZWrite", 1f);
                m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = -1;
                m.SetOverrideTag("RenderType", "Opaque");
            }
            EditorUtility.SetDirty(m);
            return m;
        }
        var map = new Dictionary<string, Material>
        {
            ["M_ItemBox_Panel"] = Mat("M_ItemBox_Panel", "T_ItemBox_Panel", true, Color.white),
            ["M_ItemBox_Frame"] = Mat("M_ItemBox_Frame", "T_ItemBox_Frame", false, Color.white),
            ["M_ItemBox_Question"] = Mat("M_ItemBox_Question", "T_ItemBox_Question", false, Color.white),
            ["M_ItemBox_Ink"] = Mat("M_ItemBox_Ink", null, false, new Color(0.05f, 0.04f, 0.08f)),
        };
        mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
        mi.importCameras = false; mi.importLights = false; mi.isReadable = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        foreach (var kv in map) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
        mi.SaveAndReimport();
        return "[PeakPilotKit] item box: 4 materials\n";
    }

    class MatInfo { public Color color = Color.white; public string texture; public float glow; public bool ink; }

    static Dictionary<string, MatInfo> ReadJson(string path)
    {
        var map = new Dictionary<string, MatInfo>();
        if (!File.Exists(path)) return map;
        string txt = File.ReadAllText(path);
        foreach (Match m in Regex.Matches(txt, "\"([^\"]+)\"\\s*:\\s*\\{([^}]*)\\}"))
        {
            var info = new MatInfo();
            string body = m.Groups[2].Value;
            var c = Regex.Match(body, "\"color\"\\s*:\\s*\\[([^\\]]*)\\]");
            if (c.Success)
            {
                var p = c.Groups[1].Value.Split(',');
                float F(int i) => i < p.Length ? float.Parse(p[i].Trim(), CultureInfo.InvariantCulture) : 1f;
                // Blender node colours are linear
                info.color = new Color(F(0), F(1), F(2)).gamma;
            }
            var t = Regex.Match(body, "\"texture\"\\s*:\\s*\"([^\"]*)\"");
            if (t.Success) info.texture = t.Groups[1].Value;
            var g = Regex.Match(body, "\"glow\"\\s*:\\s*([0-9.]+)");
            if (g.Success) info.glow = float.Parse(g.Groups[1].Value, CultureInfo.InvariantCulture);
            info.ink = Regex.IsMatch(body, "\"ink\"\\s*:\\s*true");
            map[m.Groups[1].Value] = info;
        }
        return map;
    }

    static string ImportFolder(string dir, string json, bool pilots)
    {
        if (!AssetDatabase.IsValidFolder(dir)) return $"[PeakPilotKit] {dir} missing\n";
        string matDir = dir + "/Materials";
        if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(dir, "Materials");
        var infos = ReadJson(Path.Combine(Directory.GetCurrentDirectory(), dir, json));
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        var made = new Dictionary<string, Material>();
        foreach (var kv in infos) made[kv.Key] = Make(matDir, dir, kv.Key, kv.Value, lit, unlit);

        var report = new System.Text.StringBuilder();
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { dir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
            mi.importCameras = false; mi.importLights = false;
            mi.addCollider = false; mi.isReadable = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var kv in made) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            if (pilots)
            {
                mi.animationType = ModelImporterAnimationType.Legacy;
                mi.importAnimation = true;
                mi.importBlendShapes = false;
                mi.SaveAndReimport();
                // One clip per Blender action ("Rig_PEAK_01_Azulito|Drive" -> "Drive")
                var clips = new List<ModelImporterClipAnimation>();
                foreach (var take in mi.importedTakeInfos)
                {
                    string n = take.name.Contains("|") ? take.name.Substring(take.name.LastIndexOf('|') + 1) : take.name;
                    bool loop = n != "Wave";
                    clips.Add(new ModelImporterClipAnimation
                    {
                        name = n, takeName = take.name,
                        firstFrame = take.startTime * take.sampleRate, lastFrame = take.stopTime * take.sampleRate,
                        loopTime = loop, wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever,
                    });
                }
                mi.clipAnimations = clips.ToArray();
                report.Append($"{Path.GetFileNameWithoutExtension(path)}: {clips.Count} clips\n");
            }
            else
            {
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                report.Append($"{Path.GetFileNameWithoutExtension(path)}\n");
            }
            mi.SaveAndReimport();
        }
        return $"[PeakPilotKit] {dir}: {made.Count} materials\n" + report;
    }

    static Material Make(string matDir, string dir, string key, MatInfo info, Shader lit, Shader unlit)
    {
        string path = $"{matDir}/{key.Replace("/", "_").Replace(":", "_")}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = info.ink ? unlit : lit;
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        if (info.ink)
        {
            m.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.08f));
            EditorUtility.SetDirty(m);
            return m;
        }
        Texture2D tex = null;
        if (!string.IsNullOrEmpty(info.texture))
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/Textures/{info.texture}.png");
        // Textured materials: Blender multiplies nothing on top of the image
        m.SetColor("_BaseColor", tex != null ? Color.white : info.color);
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Metallic", 0f);
        string k = key.ToLowerInvariant();
        bool shiny = k.Contains("glass") || k.Contains("steel") || k.Contains("gold") || k.Contains("trophy") || k.Contains("chrome");
        m.SetFloat("_Smoothness", shiny ? 0.55f : 0.12f);
        m.SetFloat("_EnvironmentReflections", shiny ? 1f : 0f);
        if (shiny) m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); else m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        if (info.glow > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", (tex != null ? Color.white : info.color) * Mathf.Clamp(info.glow * 0.6f, 0.6f, 2.5f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
        }
        EditorUtility.SetDirty(m);
        return m;
    }
}
