using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// The HUD item slot shows the item as a 3D cel-shaded model turning inside the box (Oct 30):
/// a tiny camera far below the world renders Resources/Items/<model> into a RenderTexture shown by
/// a RawImage. One per HUD (split-screen safe). During the roulette the models flick past.
public class ItemPreview3D : MonoBehaviour
{
    static int instances;
    RawImage image;
    RenderTexture rt;
    Camera cam;
    Transform pivot;
    readonly Dictionary<ItemType, GameObject> models = new Dictionary<ItemType, GameObject>();
    ItemType shown = ItemType.None;
    float pop;

    static string ModelOf(ItemType t) => t switch
    {
        ItemType.Mushroom => "Turbo",
        ItemType.TripleMushroom => "TurboTriple",
        ItemType.Banana => "Banana",
        ItemType.GreenShell => "Shell_Green",
        ItemType.RedShell => "Shell_Red",
        ItemType.Bomb => "Bomb",
        ItemType.Shield => "Shield",
        ItemType.Star => "Star",
        ItemType.EmpDrone => "EmpDrone",
        ItemType.Bullet => "Bullet",
        ItemType.Lightning => "Lightning",
        ItemType.Oil => "OilCan",
        _ => null
    };

    public static ItemPreview3D Create(RectTransform slot)
    {
        var go = new GameObject("ItemPreview3D");
        var p = go.AddComponent<ItemPreview3D>();
        int idx = instances++;
        go.transform.position = new Vector3(5000f + idx * 40f, -2000f, 0f);

        p.rt = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32) { name = "ItemPreviewRT", antiAliasing = 4 };
        var camGo = new GameObject("Cam");
        camGo.transform.SetParent(go.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 1.35f, -4.4f);
        camGo.transform.LookAt(go.transform.position + new Vector3(0f, 0.75f, 0f));
        p.cam = camGo.AddComponent<Camera>();
        p.cam.clearFlags = CameraClearFlags.SolidColor;
        p.cam.backgroundColor = p.Background;        // bright backdrop, see BackgroundFor
        p.cam.fieldOfView = 26f;
        p.cam.nearClipPlane = 0.5f; p.cam.farClipPlane = 14f;
        p.cam.allowHDR = false; p.cam.allowMSAA = true;
        p.cam.targetTexture = p.rt;
        var data = p.cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.renderShadows = false;
        // Its own light: key from the top-left, a rim from behind
        var key = new GameObject("Key").AddComponent<Light>();
        key.transform.SetParent(go.transform, false);
        key.transform.localPosition = new Vector3(-2f, 2.8f, -2.5f);
        key.type = LightType.Point; key.range = 8f; key.intensity = 4f; key.color = new Color(1f, 0.96f, 0.9f);
        var rim = new GameObject("Rim").AddComponent<Light>();
        rim.transform.SetParent(go.transform, false);
        rim.transform.localPosition = new Vector3(2f, 1.5f, 2f);
        rim.type = LightType.Point; rim.range = 6f; rim.intensity = 2f; rim.color = new Color(0.6f, 0.8f, 1f);

        p.pivot = new GameObject("Pivot").transform;
        p.pivot.SetParent(go.transform, false);
        p.pivot.localPosition = new Vector3(0f, 0.75f, 0f);

        p.image = new GameObject("Item3D").AddComponent<RawImage>();
        p.image.transform.SetParent(slot, false);
        p.image.rectTransform.anchorMin = new Vector2(0f, 0f); p.image.rectTransform.anchorMax = new Vector2(1f, 1f);
        p.image.rectTransform.offsetMin = new Vector2(7f, 7f); p.image.rectTransform.offsetMax = new Vector2(-7f, -7f);
        p.image.texture = p.rt;
        p.image.raycastTarget = false;
        p.image.enabled = false;
        return p;
    }

    GameObject Model(ItemType t)
    {
        if (models.TryGetValue(t, out var m)) return m;
        string name = ModelOf(t);
        var prefab = name != null ? Resources.Load<GameObject>("Items/" + name) : null;
        if (prefab == null) { models[t] = null; return null; }
        var holder = new GameObject(name);
        holder.transform.SetParent(pivot, false);
        var inst = Instantiate(prefab, holder.transform, false);
        // centre it on the pivot and fit it in a 1.25 m box
        var b = new Bounds(); bool first = true;
        foreach (var r in inst.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        float s = first ? 1f : 1.1f / Mathf.Max(0.01f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)));
        inst.transform.localScale *= s;
        // re-measure after scaling and centre exactly
        first = true;
        foreach (var r in inst.GetComponentsInChildren<Renderer>()) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        if (!first) inst.transform.position += pivot.position - b.center;
        holder.SetActive(false);
        models[t] = holder;
        return holder;
    }

    /// Bright backdrop that pops against the item (colour theory): the light pastel COMPLEMENT of the
    /// item's colour — warm items (turbo, banana, star, bomb) sit on sky blue, blue ones on warm cream.
    public static Color BackgroundFor(Color item)
    {
        Color.RGBToHSV(item, out float h, out float s, out float v);
        if (s < 0.2f) return new Color(0.55f, 0.82f, 1f);           // neutral item: light sky blue
        return Color.HSVToRGB(Mathf.Repeat(h + 0.5f, 1f), 0.42f, 1f);
    }

    public Color Background { get; private set; } = new Color(0.55f, 0.82f, 1f);

    /// Call every frame from the HUD with what the slot shows.
    public void Show(ItemType t, bool rolling, bool visible, Color itemColor)
    {
        if (image == null) return;
        Color target = rolling ? Color.HSVToRGB(Mathf.Repeat(Time.time * 1.5f, 1f), 0.35f, 1f) : BackgroundFor(itemColor);
        Background = Color.Lerp(Background, target, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
        if (cam != null) cam.backgroundColor = Background;
        bool on = visible && t != ItemType.None && ModelOf(t) != null;
        image.enabled = on;
        cam.enabled = on;
        if (!on) { if (shown != ItemType.None && models.TryGetValue(shown, out var old) && old != null) old.SetActive(false); shown = ItemType.None; return; }
        if (t != shown)
        {
            if (shown != ItemType.None && models.TryGetValue(shown, out var prev) && prev != null) prev.SetActive(false);
            var m = Model(t);
            if (m != null) m.SetActive(true);
            shown = t;
            pop = rolling ? 0.6f : 1f;
        }
        pop = Mathf.MoveTowards(pop, 0f, Time.deltaTime * 4f);
        float spin = rolling ? 0f : 70f;
        pivot.Rotate(0f, spin * Time.deltaTime, 0f, Space.World);
        if (rolling) pivot.localRotation = Quaternion.Euler(0f, 200f, 0f);
        float s = 1f + pop * 0.35f + (rolling ? 0f : Mathf.Sin(Time.time * 3f) * 0.03f);
        pivot.localScale = Vector3.one * s;
        pivot.localPosition = new Vector3(0f, 0.75f + (rolling ? 0f : Mathf.Sin(Time.time * 2.2f) * 0.05f), 0f);
    }

    void OnDestroy()
    {
        if (rt != null) { rt.Release(); Destroy(rt); }
        if (image != null) Destroy(image.gameObject);
    }
}
