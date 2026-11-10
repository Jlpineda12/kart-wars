using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// Menu widgets on top of UIFactory (kept in their own file so UIFactory's styling can evolve freely).
public static class MenuUI
{
    /// Settings row (F1 / FIFA style): TITLE on the left, "<  value  >" on the right.
    /// A / click = next value; left / right (stick, D-pad, arrows, A/D) step both ways while selected.
    /// Returns the value label (set its text from your refresh code).
    public static TextMeshProUGUI OptionRow(string name, Transform parent, string title, Action<int> change, Func<string> describe = null, float height = 62f)
    {
        var btn = UIFactory.Button(name, parent, "", () => change?.Invoke(1), 26);
        Fixed(btn, height);
        var label = btn.transform.Find("Label").GetComponent<TextMeshProUGUI>();
        label.text = title;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.rectTransform.Stretch(0f);
        label.rectTransform.offsetMin = new Vector2(28f, 0f);
        label.rectTransform.offsetMax = new Vector2(-452f, 0f);          // never under the < arrow (it spans -442..-396)
        label.enableAutoSizing = true; label.fontSizeMin = 14; label.fontSizeMax = 24;
        label.color = new Color(1f, 1f, 1f, 0.82f);
        label.fontSize = 24;

        var value = UIFactory.Text("Value", btn.transform, "", 28, Color.white, TextAlignmentOptions.Center);
        value.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-60f, 0f), new Vector2(330f, height));
        value.enableAutoSizing = true; value.fontSizeMin = 16; value.fontSizeMax = 28;
        foreach (int dir in new[] { -1, 1 })
        {
            int d = dir;
            var arrow = UIFactory.Button(dir < 0 ? "Prev" : "Next", btn.transform, dir < 0 ? "<" : ">", () => change?.Invoke(d), 30);
            ((RectTransform)arrow.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(dir < 0 ? -396f : -10f, 0f), new Vector2(46f, height - 14f));
            var an = arrow.navigation; an.mode = Navigation.Mode.None; arrow.navigation = an;     // only the row is selectable
            arrow.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.14f);
            var bar = arrow.transform.Find("AccentBar");
            if (bar != null) bar.gameObject.SetActive(false);
        }
        var nav = btn.navigation; nav.mode = Navigation.Mode.Vertical; btn.navigation = nav;
        btn.GetComponent<SelectPop>().tintLabel = false;
        btn.GetComponent<SelectPop>().scale = 1.02f;
        value.font = KWTheme.UI;
        var input = btn.gameObject.AddComponent<OptionRowInput>();
        input.change = change; input.describe = describe; input.title = title;
        return value;
    }

    static Sprite triangle;
    /// Up-pointing triangle (the UI font has no arrow glyphs). Rotate 180° for down.
    public static Sprite Triangle
    {
        get
        {
            if (triangle != null) return triangle;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float half = (n - 1 - y) * 0.5f;            // width shrinks towards the top
                float d = Mathf.Min(x - (n * 0.5f - half - 0.5f), (n * 0.5f + half - 0.5f) - x);
                byte a = (byte)(Mathf.Clamp01(d + 0.5f) * Mathf.Clamp01(y + 0.5f) * 255);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px); tex.Apply();
            triangle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return triangle;
        }
    }

    /// Fixed-height layout row (never soaks up the panel's spare height).
    public static LayoutElement Fixed(Component c, float h)
    {
        var le = c.Height(h);
        le.flexibleHeight = 0f;
        return le;
    }

    /// Menu entrance: the box pops in and its rows fade in one after the other.
    public static void AnimateIn(Transform box)
    {
        if (box == null) return;
        box.DOKill();
        box.localScale = Vector3.one * 0.94f;
        box.DOScale(1f, 0.28f).SetEase(Ease.OutBack).SetUpdate(true);
        int i = 0;
        foreach (Transform child in box)
        {
            var cg = child.GetComponent<CanvasGroup>();
            if (cg == null) cg = child.gameObject.AddComponent<CanvasGroup>();
            cg.DOKill();
            cg.alpha = 0f;
            cg.DOFade(1f, 0.22f).SetDelay(0.035f * i++).SetUpdate(true);
        }
    }
}

/// Left / right on a selected option row (gamepad stick + D-pad, keyboard arrows / A-D).
public class OptionRowInput : MonoBehaviour, ISelectHandler
{
    public Action<int> change;
    public Func<string> describe;
    public string title;
    /// The selected row's description (menu info box).
    public static event Action<string> OnDescribe;
    /// The selected row's title (info card caption).
    public static event Action<string> OnFocusTitle;
    float prevX;

    public void OnSelect(BaseEventData e) { OnFocusTitle?.Invoke(title); if (describe != null) OnDescribe?.Invoke(describe()); }

    void Update()
    {
        if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject != gameObject) return;
        int d = 0;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
        {
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) d = -1;
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) d = 1;
        }
        foreach (var pad in UnityEngine.InputSystem.Gamepad.all)
        {
            if (pad.dpad.left.wasPressedThisFrame) d = -1;
            if (pad.dpad.right.wasPressedThisFrame) d = 1;
        }
        var g = UnityEngine.InputSystem.Gamepad.current;
        float x = g != null ? g.leftStick.ReadValue().x : 0f;
        if (x < -0.6f && prevX >= -0.6f) d = -1;
        if (x > 0.6f && prevX <= 0.6f) d = 1;
        prevX = x;
        if (d != 0)
        {
            change?.Invoke(d);
            Sfx.Play("RouletteTick", 0.35f);
            if (describe != null) OnDescribe?.Invoke(describe());
        }
    }
}
