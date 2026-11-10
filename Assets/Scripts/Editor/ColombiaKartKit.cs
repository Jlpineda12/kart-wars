using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// Imports the Blender garage karts (Blender/Karts_Colombia_Modular_Garage.blend → flattened FBX in
/// Assets/Resources/Vehicles/Colombia): one shared URP material per Blender material (matte paint,
/// shiny metal, glowing lamps / plasma), an unlit dark ink material for the inverted-hull outlines,
/// and the FBX importers remapped to them. Re-run after every export from Blender.
public static class ColombiaKartKit
{
    const string Dir = "Assets/Resources/Vehicles/Colombia";
    const string MatDir = Dir + "/Materials";

    [MenuItem("Kart Wars/Karts/Import Blender garage karts")]
    public static void ImportMenu() => Debug.Log(Import());

    public static string Import()
    {
        AssetDatabase.Refresh();
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Dir, "Materials");
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        var report = new System.Text.StringBuilder();
        var made = new Dictionary<string, Material>();

        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Dir, "Assets/Resources/Podium_Cinematics" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;

            // Embedded materials carry the Blender base colours: copy them into shared assets
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (!(obj is Material src)) continue;
                string key = src.name;
                if (made.ContainsKey(key)) continue;
                Color c = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : src.color;
                made[key] = Make(key, c, lit, unlit);
            }
            // Materials already remapped in an earlier run
            var existing = mi.GetExternalObjectMap();
            foreach (var kv in existing)
                if (kv.Key.type == typeof(Material) && kv.Value is Material em && !made.ContainsKey(kv.Key.name))
                    made[kv.Key.name] = Make(kv.Key.name, em.GetColor("_BaseColor"), lit, unlit);

            mi.importCameras = false; mi.importLights = false; mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.addCollider = false; mi.isReadable = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var kv in made)
                mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            mi.SaveAndReimport();

            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var b = new Bounds(); bool first = true;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var wb = TransformBounds(r.transform, mf.sharedMesh.bounds);
                if (first) { b = wb; first = false; } else b.Encapsulate(wb);
            }
            report.Append($"{Path.GetFileNameWithoutExtension(path)} size {b.size.x:0.00}x{b.size.y:0.00}x{b.size.z:0.00} min.y {b.min.y:0.00}\n");
        }
        AssetDatabase.SaveAssets();
        return $"[ColombiaKarts] {made.Count} materials\n" + report;
    }

    static Material Make(string key, Color c, Shader lit, Shader unlit)
    {
        string safe = key.Replace("/", "_").Replace(":", "_");
        string path = $"{MatDir}/{safe}.mat";
        bool outline = key.Contains("Outline");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(outline ? unlit : lit); AssetDatabase.CreateAsset(m, path); }
        m.shader = outline ? unlit : lit;
        if (outline)
        {
            m.SetColor("_BaseColor", new Color(0.05f, 0.06f, 0.09f));
            EditorUtility.SetDirty(m);
            return m;
        }
        c.a = 1f;
        m.SetColor("_BaseColor", c);
        string k = key.ToLowerInvariant();
        bool metal = k.Contains("metal") || k.Contains("chrome") || k.Contains("gold") || k.Contains("brass");
        bool glow = k.Contains("plasma") || k.Contains("lamp") || k.Contains("neon") || k.Contains("glow") || k.Contains("light");
        m.SetFloat("_Metallic", metal ? 0.55f : 0f);
        m.SetFloat("_Smoothness", metal ? 0.62f : k.Contains("rubber") || k.Contains("tire") ? 0.05f : 0.22f);
        m.SetFloat("_EnvironmentReflections", metal ? 1f : 0f);
        if (metal) m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); else m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        if (glow)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 1.6f);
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

    static Bounds TransformBounds(Transform t, Bounds lb)
    {
        var m = t.localToWorldMatrix;
        var b = new Bounds(m.MultiplyPoint3x4(lb.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
            b.Encapsulate(m.MultiplyPoint3x4(lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
        return b;
    }
}
