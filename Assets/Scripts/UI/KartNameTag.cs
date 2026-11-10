using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using TMPro;

/// Floating name above a kart. Faces whichever camera is rendering (works with
/// several split-screen cameras) and is hidden on the camera's own kart.
public class KartNameTag : MonoBehaviour
{
    static readonly List<KartNameTag> tags = new List<KartNameTag>();
    static bool hooked;

    Transform follow;
    TextMeshPro text;
    VehicleController owner;
    public VehicleController Owner => owner;

    public static KartNameTag Attach(VehicleController kart, string label, Color color)
    {
        var existing = kart.GetComponentInChildren<KartNameTag>();
        if (existing != null) { existing.Set(label, color); return existing; }

        var go = new GameObject("NameTag");
        var tag = go.AddComponent<KartNameTag>();
        tag.owner = kart;
        tag.follow = kart.transform;
        tag.text = go.AddComponent<TextMeshPro>();
        tag.text.alignment = TextAlignmentOptions.Center;
        tag.text.fontSize = 4.5f;
        tag.text.fontStyle = FontStyles.Bold;
        tag.text.outlineWidth = 0.25f;
        tag.text.outlineColor = new Color32(10, 10, 20, 255);
        tag.text.textWrappingMode = TextWrappingModes.NoWrap;
        tag.text.rectTransform.sizeDelta = new Vector2(12f, 2f);
        tag.Set(label, color);
        return tag;
    }

    public void Set(string label, Color color)
    {
        if (text == null) return;
        text.text = label;
        text.color = color;
    }

    void OnEnable()
    {
        tags.Add(this);
        if (!hooked) { RenderPipelineManager.beginCameraRendering += OnBeginCamera; hooked = true; }
    }

    void OnDisable() => tags.Remove(this);

    void LateUpdate()
    {
        if (follow == null) { Destroy(gameObject); return; }
        transform.position = follow.position + Vector3.up * 2.3f;
    }

    static void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
    {
        var kc = cam.GetComponent<KartCamera>();
        Transform own = kc != null ? kc.target : null;
        Vector3 camPos = cam.transform.position;
        foreach (var t in tags)
        {
            if (t == null || t.text == null) continue;
            bool mine = own != null && t.follow == own;
            float dist = Vector3.Distance(camPos, t.transform.position);
            t.text.enabled = !mine && dist > 6f && dist < 90f && cam.cameraType == CameraType.Game && !RelayRace.Hidden(t.follow);
            if (!t.text.enabled) continue;
            t.transform.rotation = Quaternion.LookRotation(t.transform.position - camPos);
            float scale = Mathf.Clamp(dist / 18f, 0.6f, 2.2f);
            t.transform.localScale = Vector3.one * scale;
            var c = t.text.color; c.a = Mathf.Clamp01((90f - dist) / 20f) * Mathf.Clamp01((dist - 6f) / 6f); t.text.color = c;
        }
    }
}
