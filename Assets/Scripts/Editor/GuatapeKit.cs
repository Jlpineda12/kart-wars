using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// Imports the Blender-generated Guatapé kit (Blender/kw_guatape.py → Assets/Resources/Guatape/*.fbx):
/// one URP Lit material per palette colour (brush texture × colour, matte), an unlit dark outline
/// material for the inverted hulls, and FBX importers remapped to those materials.
public static class GuatapeKit
{
    const string Dir = "Assets/Resources/Guatape";
    const string MatDir = Dir + "/Materials";

    [MenuItem("Kart Wars/Guatape/Import Blender kit (scenery + items)")]
    public static void ImportMenu() => Debug.Log(Import());

    public static string Import()
    {
        AssetDatabase.Refresh();
        // Brush texture: tiling, sRGB, small
        var texPath = Dir + "/KW_Brush.png";
        if (AssetImporter.GetAtPath(texPath) is TextureImporter ti)
        {
            ti.wrapMode = TextureWrapMode.Repeat; ti.maxTextureSize = 512; ti.sRGBTexture = true; ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SaveAndReimport();
        }
        var brush = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

        // Materials from palette.json
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Dir, "Materials");
        var palette = ReadPalette(Path.Combine(Application.dataPath, "Resources/Guatape/palette.json"));
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        var mats = new Dictionary<string, Material>();
        foreach (var kv in palette)
        {
            string path = $"{MatDir}/{kv.Key}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool outline = kv.Key == "GT_Outline";
            if (m == null) { m = new Material(outline ? unlit : lit); AssetDatabase.CreateAsset(m, path); }
            m.shader = outline ? unlit : lit;
            m.SetColor("_BaseColor", kv.Value);
            if (!outline)
            {
                m.SetTexture("_BaseMap", brush);
                m.SetFloat("_Smoothness", 0.06f);
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_EnvironmentReflections", 0f);
                m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
            EditorUtility.SetDirty(m);
            mats[kv.Key] = m;
        }
        AssetDatabase.SaveAssets();

        // FBX importers
        var report = new System.Text.StringBuilder();
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Dir, "Assets/Resources/Items" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
            mi.importCameras = false; mi.importLights = false; mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.addCollider = false; mi.isReadable = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var kv in mats)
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
            report.Append($"{Path.GetFileNameWithoutExtension(path)} size {b.size.x:0.0}x{b.size.y:0.0}x{b.size.z:0.0} min.y {b.min.y:0.0}\n");
        }
        return "[Guatape] kit imported\n" + report;
    }

    static Bounds TransformBounds(Transform t, Bounds lb)
    {
        var c = t.localToWorldMatrix.MultiplyPoint3x4(lb.center);
        var e = lb.extents;
        var ax = t.localToWorldMatrix.MultiplyVector(new Vector3(e.x, 0, 0));
        var ay = t.localToWorldMatrix.MultiplyVector(new Vector3(0, e.y, 0));
        var az = t.localToWorldMatrix.MultiplyVector(new Vector3(0, 0, e.z));
        var ext = new Vector3(Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x), Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y), Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
        return new Bounds(c, ext * 2f);
    }

    /// palette.json = { "GT_Rock": [r, g, b], ... } (sRGB)
    static Dictionary<string, Color> ReadPalette(string file)
    {
        var d = new Dictionary<string, Color>();
        if (!File.Exists(file)) return d;
        string key = null; var nums = new List<float>();
        foreach (var raw in File.ReadAllLines(file))
        {
            string line = raw.Trim().TrimEnd(',');
            if (line.StartsWith("\""))
            {
                int q = line.IndexOf('"', 1);
                key = line.Substring(1, q - 1); nums.Clear();
                continue;
            }
            if (key != null && float.TryParse(line, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
            {
                nums.Add(v);
                if (nums.Count == 3) { d[key] = new Color(nums[0], nums[1], nums[2]); key = null; }
            }
        }
        return d;
    }
}
