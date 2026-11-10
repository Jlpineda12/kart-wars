using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// Small helper to build clean runtime UI (HUD, menus, results) without prefabs.
public static class UIFactory
{
    // Tokens from the Figma UI system (see KWTheme)
    public static readonly Color PanelColor  = new Color(0.071f, 0.090f, 0.161f, 0.88f);   // surface/glass
    public static readonly Color AccentColor = new Color(1f, 0.78f, 0.15f);                 // accent/gold
    public static readonly Color ButtonColor = new Color(0.071f, 0.090f, 0.161f, 0.92f);    // surface/glass
    public static readonly Color ButtonHover = new Color(1f, 0.78f, 0.15f, 1f);

    static Sprite rounded;

    /// 9-sliced rounded rectangle sprite generated once at runtime.
    public static Sprite Rounded
    {
        get
        {
            if (rounded != null) return rounded;
            const int size = 64, radius = 18;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                float dy = Mathf.Max(0, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255);
                px[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                                    SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            return rounded;
        }
    }

    public static Canvas CreateCanvas(string name, int sortingOrder)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        ConfigureScaler(go.AddComponent<CanvasScaler>());
        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    public static void ConfigureScaler(CanvasScaler scaler)
    {
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
    }

    public static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var existing = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
        if (existing != null) return;
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        var module = go.AddComponent<InputSystemUIInputModule>();
        if (module.actionsAsset == null) module.AssignDefaultActions();
    }

    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }

    public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static RectTransform Stretch(this RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
        return rt;
    }

    public static Image Panel(string name, Transform parent, Color color, bool roundedCorners = true)
    {
        var rt = Rect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        if (roundedCorners) { img.sprite = Rounded; img.type = Image.Type.Sliced; }
        img.raycastTarget = false;
        return img;
    }

    public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
                                       TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = true)
    {
        var rt = Rect(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (KWTheme.UI != null) t.font = KWTheme.UI;     // Oswald: F1 broadcast look
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    public static TextMeshProUGUI Outlined(this TextMeshProUGUI t, float width = 0.2f)
    {
        t.outlineWidth = width;
        t.outlineColor = new Color32(15, 15, 30, 255);
        return t;
    }

    public static Button Button(string name, Transform parent, string label, Action onClick, float fontSize = 34f)
    {
        var img = Panel(name, parent, ButtonColor);
        img.raycastTarget = true;
        var btn = img.gameObject.AddComponent<Button>();
        // Colours are driven by SelectPop (fill + gold rim + label), not the tint block
        var colors = btn.colors;
        colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
        colors.pressedColor = new Color(1f, 0.8f, 0.5f);
        colors.disabledColor = new Color(1f, 1f, 1f, 0.4f);
        colors.fadeDuration = 0.08f;
        btn.colors = colors;
        KWTheme.AddRim(img.transform, KWTheme.Rim);
        btn.targetGraphic = img;
        btn.onClick.AddListener(() => onClick?.Invoke());

        var txt = Text("Label", img.transform, label, fontSize, Color.white);
        txt.rectTransform.Stretch(8f);

        // Scale up a little when selected (gamepad / keyboard navigation)
        img.gameObject.AddComponent<SelectPop>();
        return btn;
    }

    public static TMP_InputField InputField(string name, Transform parent, string placeholder, string value)
    {
        var bg = Panel(name, parent, new Color(1f, 1f, 1f, 0.92f));
        bg.raycastTarget = true;
        var field = bg.gameObject.AddComponent<TMP_InputField>();

        var area = Rect("Text Area", bg.transform).Stretch(12f);
        area.gameObject.AddComponent<RectMask2D>();
        var ph = Text("Placeholder", area, placeholder, 30f, new Color(0.3f, 0.3f, 0.35f, 0.6f), TextAlignmentOptions.MidlineLeft, false);
        ph.rectTransform.Stretch();
        var txt = Text("Text", area, "", 30f, new Color(0.08f, 0.08f, 0.12f), TextAlignmentOptions.MidlineLeft, true);
        txt.rectTransform.Stretch();

        field.textViewport = area;
        field.textComponent = txt;
        field.placeholder = ph;
        field.text = value;
        field.targetGraphic = bg;
        return field;
    }

    public static void VerticalLayout(GameObject go, float spacing, RectOffset padding = null)
    {
        var v = go.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true; v.childControlHeight = true;   // respect LayoutElement heights
        v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        if (padding != null) v.padding = padding;
    }

    public static void HorizontalLayout(GameObject go, float spacing)
    {
        var h = go.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = true; h.childControlHeight = true;
        h.childForceExpandWidth = true; h.childForceExpandHeight = true;
    }

    public static LayoutElement Height(this Component c, float h)
    {
        var le = c.GetComponent<LayoutElement>();
        if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = h; le.minHeight = h;
        return le;
    }

    public static string Ordinal(int n)
    {
        if (n % 100 >= 11 && n % 100 <= 13) return "th";
        switch (n % 10) { case 1: return "st"; case 2: return "nd"; case 3: return "rd"; default: return "th"; }
    }

    public static Color PositionColor(int pos)
    {
        switch (pos)
        {
            case 1: return new Color(1f, 0.82f, 0.15f);
            case 2: return new Color(0.82f, 0.86f, 0.92f);
            case 3: return new Color(0.9f, 0.55f, 0.25f);
            default: return Color.white;
        }
    }

    public static string FormatTime(float t)
    {
        if (t <= 0f) return "--:--.--";
        int m = (int)(t / 60f);
        float s = t - m * 60f;
        return $"{m}:{s:00.00}";
    }
}

/// Focus juice for buttons (Figma "State=Selected"): grows a little, fill turns
/// surface/selected, the rim and an optional left bar turn gold, the label turns gold.
public class SelectPop : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler, ISubmitHandler, IPointerClickHandler
{
    public float scale = 1.04f;
    public bool tintLabel = true;
    public Color fill = new Color(0.071f, 0.090f, 0.161f, 0.92f);
    public Color fillOn = new Color(0.149f, 0.184f, 0.302f, 0.97f);
    public Color accent = new Color(1f, 0.78f, 0.15f);
    public Graphic bar;                 // optional left accent bar
    bool on, init;
    Image bg, rim;
    TextMeshProUGUI label;
    Color labelColor;

    void Init()
    {
        init = true;
        bg = GetComponent<Image>();
        var r = transform.Find("Rim"); rim = r != null ? r.GetComponent<Image>() : null;
        var l = transform.Find("Label"); label = l != null ? l.GetComponent<TextMeshProUGUI>() : null;
        if (label != null) labelColor = label.color;
    }

    bool Focused => on || (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject);

    void Update()
    {
        if (!init) Init();
        bool f = Focused;
        float k = Time.unscaledDeltaTime * 14f;
        transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * (f ? scale : 1f), k);
        var sel = GetComponent<Selectable>();
        bool enabled = sel == null || sel.interactable;
        if (bg != null) bg.color = Color.Lerp(bg.color, f && enabled ? fillOn : fill, k);
        if (rim != null) rim.color = Color.Lerp(rim.color, f && enabled ? accent : KWTheme.Rim, k);
        if (bar != null) bar.color = Color.Lerp(bar.color, new Color(accent.r, accent.g, accent.b, f ? 1f : 0f), k);
        if (label != null && tintLabel) label.color = Color.Lerp(label.color, f && enabled ? accent : labelColor, k);
    }

    public void OnSelect(BaseEventData e)
    {
        if (!(e is PointerEventData) && Time.unscaledTime > 0.5f) Sfx.Play("RouletteTick", 0.18f);
    }
    public void OnDeselect(BaseEventData e)      => on = false;
    public void OnPointerEnter(PointerEventData e) => on = true;
    public void OnPointerExit(PointerEventData e)  => on = false;
    public void OnSubmit(BaseEventData e) => Press();
    public void OnPointerClick(PointerEventData e) => Press();

    void Press()
    {
        transform.DOKill(true);
        transform.localScale = Vector3.one * scale;
        transform.DOPunchScale(new Vector3(-0.08f, 0.08f, 0f), 0.14f, 8, 0.8f).SetUpdate(true);
    }
}