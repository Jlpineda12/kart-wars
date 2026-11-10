using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// Imports Resources/Fauna (Blender/kw_fauna.py): GT_* materials of the Guatapé kit, Legacy animation
/// with the clips renamed after the Blender actions. Reefs are static.
public static class FaunaKit
{
    const string Dir = "Assets/Resources/Fauna";

    [MenuItem("Kart Wars/Fauna/Import Blender fauna + reefs")]
    public static string Import()
    {
        var mats = new Dictionary<string, Material>();
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Resources/Guatape/Materials" }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m != null) mats[m.name] = m;
        }
        var report = new System.Text.StringBuilder();
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Dir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
            bool rigged = System.IO.Path.GetFileName(path).StartsWith("Fauna_");
            mi.importCameras = false; mi.importLights = false; mi.addCollider = false; mi.isReadable = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var kv in mats) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            mi.animationType = rigged ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
            mi.importAnimation = rigged;
            mi.SaveAndReimport();
            if (rigged)
            {
                var clips = new List<ModelImporterClipAnimation>();
                foreach (var take in mi.importedTakeInfos)
                {
                    string n = take.name.Contains("|") ? take.name.Substring(take.name.LastIndexOf('|') + 1) : take.name;
                    clips.Add(new ModelImporterClipAnimation
                    {
                        name = n, takeName = take.name, loopTime = true, wrapMode = WrapMode.Loop,
                        firstFrame = take.startTime * take.sampleRate, lastFrame = take.stopTime * take.sampleRate,
                    });
                }
                mi.clipAnimations = clips.ToArray();
                mi.SaveAndReimport();
                report.Append(System.IO.Path.GetFileNameWithoutExtension(path)).Append(": ").Append(clips.Count).Append(" clips ");
                foreach (var c in clips) report.Append(c.name).Append(' ');
                report.Append('\n');
            }
        }
        return report.ToString();
    }
}
