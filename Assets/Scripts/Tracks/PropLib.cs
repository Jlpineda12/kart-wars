using System.Collections.Generic;
using UnityEngine;

/// Spawns the CC0 Kenney props (Resources/Props/Racing, Resources/Props/Nature)
/// with their pivot fixed: the model's bottom-centre lands on the given point,
/// scaled to a target size. Returns null when a model is missing, so callers
/// can keep their primitive fallback.
public static class PropLib
{
    static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();

    public static GameObject Load(string path)
    {
        // The Blender garage kit lives under Vehicles/Colombia/Props, item / hazard models under Items, the Kenney packs under Props
        if (!cache.TryGetValue(path, out var go)) { go = Resources.Load<GameObject>(path.StartsWith("Vehicles/") || path.StartsWith("Kits_10_Mapas/") || path.StartsWith("Items/") ? path : "Props/" + path); cache[path] = go; }
        return go;
    }

    public static bool Has(string path) => Load(path) != null;

    /// Uniform scale so the largest horizontal side (width) or the height matches `size`.
    public static GameObject Spawn(string path, Transform parent, Vector3 position, Quaternion rotation, float size, bool byHeight = false, Color? tint = null)
    {
        return Place(path, parent, position, rotation, b =>
        {
            float s = byHeight ? size / Mathf.Max(0.01f, b.size.y) : size / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
            return Vector3.one * s;
        }, tint);
    }

    /// Per-axis scale so the model fills a box (x = width, y = height, z = depth).
    public static GameObject SpawnBox(string path, Transform parent, Vector3 position, Quaternion rotation, Vector3 box, Color? tint = null)
    {
        return Place(path, parent, position, rotation, b => new Vector3(box.x / Mathf.Max(0.01f, b.size.x), box.y / Mathf.Max(0.01f, b.size.y), box.z / Mathf.Max(0.01f, b.size.z)), tint);
    }

    static GameObject Place(string path, Transform parent, Vector3 position, Quaternion rotation, System.Func<Bounds, Vector3> scaleFor, Color? tint)
    {
        var prefab = Load(path);
        if (prefab == null) return null;
        var wrapper = new GameObject(prefab.name);
        var inst = Object.Instantiate(prefab, wrapper.transform, false);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;

        var renderers = inst.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) { wrapper.transform.SetParent(parent, false); return wrapper; }
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);

        Vector3 s = scaleFor(b);
        inst.transform.localScale = Vector3.Scale(inst.transform.localScale, s);
        Vector3 bottom = new Vector3(b.center.x, b.min.y, b.center.z);
        inst.transform.localPosition = -Vector3.Scale(bottom, s);

        if (tint.HasValue)
        {
            var block = new MaterialPropertyBlock();
            foreach (var r in renderers)
            {
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", tint.Value);
                r.SetPropertyBlock(block);
            }
        }

        wrapper.transform.SetParent(parent, true);
        wrapper.transform.SetPositionAndRotation(position, rotation);
        return wrapper;
    }

    /// Hides a primitive's look but keeps its collider (props replace the visuals).
    public static void HideRenderer(GameObject go)
    {
        var r = go != null ? go.GetComponent<Renderer>() : null;
        if (r != null) r.enabled = false;
    }
}
