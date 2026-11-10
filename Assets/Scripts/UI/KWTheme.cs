using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

/// Kart Wars UI system ("Hyper-Arcade meets F1 Broadcast"), mirrored from the Figma file
/// "Kart Wars — UI System" (00 Foundations): colour tokens, the three typefaces and the
/// shared widgets (prompt glyphs, glass cards, mode cards, stat bars, tyre rings, chips).
public static class KWTheme
{
    // ── Colour tokens (Figma variables) ──
    public static readonly Color BgBase       = Hex("0B0E1A");
    public static readonly Color Glass        = Hex("121729", 0.9f);
    public static readonly Color Raised       = Hex("1B2238", 0.95f);
    public static readonly Color Selected     = Hex("262F4D", 0.96f);
    public static readonly Color Rim          = Hex("2A3556");
    public static readonly Color Gold         = Hex("FFC726");
    public static readonly Color GoldDeep     = Hex("FF8A00");
    public static readonly Color Cyan         = Hex("29C5FF");
    public static readonly Color Orange       = Hex("FF7A1A");
    public static readonly Color Purple       = Hex("D938FF");
    public static readonly Color Soft         = Hex("FF2E38");
    public static readonly Color Medium       = Hex("FFD11A");
    public static readonly Color Hard         = Hex("F2F5FA");
    public static readonly Color Up           = Hex("00E676");
    public static readonly Color Down         = Hex("FF4D4D");
    public static readonly Color Amber        = Hex("FFAB00");
    public static readonly Color FastPurple   = Hex("C53BFF");
    public static readonly Color Text         = Color.white;
    public static readonly Color TextDim      = Hex("A7AEC6");
    public static readonly Color OnAccent     = Hex("10131F");
    public static readonly Color PadA = Hex("3DDC84"), PadB = Hex("FF4D4D"), PadX = Hex("3FA9FF"), PadY = Hex("FFC726");

    public static Color Hex(string h, float a = 1f)
    {
        ColorUtility.TryParseHtmlString("#" + h, out var c);
        c.a = a;
        return c;
    }
    public static string HexOf(Color c) => ColorUtility.ToHtmlStringRGB(c);

    // ── Typefaces (TMP Examples, dynamic atlases: they ship in builds) ──
    static TMP_FontAsset display, ui, body;
    static bool fontsLoaded;
    /// Anton — logo and screen titles.
    public static TMP_FontAsset Display { get { LoadFonts(); return display; } }
    /// Oswald Bold — buttons, labels, numbers (F1 broadcast look).
    public static TMP_FontAsset UI { get { LoadFonts(); return ui; } }
    /// Roboto Bold — descriptions.
    public static TMP_FontAsset Body { get { LoadFonts(); return body; } }

    static void LoadFonts()
    {
        if (fontsLoaded) return;
        fontsLoaded = true;
        display = Resources.Load<TMP_FontAsset>("Fonts & Materials/Anton SDF");
        ui      = Resources.Load<TMP_FontAsset>("Fonts & Materials/Oswald Bold SDF");
        body    = Resources.Load<TMP_FontAsset>("Fonts & Materials/Roboto-Bold SDF");
        var fallback = TMP_Settings.defaultFontAsset;
        foreach (var f in new[] { display, ui, body })
        {
            if (f == null || fallback == null || f == fallback) continue;
            if (f.fallbackFontAssetTable == null) f.fallbackFontAssetTable = new List<TMP_FontAsset>();
            if (!f.fallbackFontAssetTable.Contains(fallback)) f.fallbackFontAssetTable.Add(fallback);
        }
    }

    public static TextMeshProUGUI Title(string name, Transform parent, string text, float size, Color color)
    {
        var t = UIFactory.Text(name, parent, text, size, color);
        if (Display != null) { t.font = Display; t.fontStyle = FontStyles.Normal; }
        return t;
    }

    public static TextMeshProUGUI Caps(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
    {
        var t = UIFactory.Text(name, parent, text, size, color, align, false);
        t.characterSpacing = 8f;
        return t;
    }

    public static TextMeshProUGUI BodyText(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
    {
        var t = UIFactory.Text(name, parent, text, size, color, align, false);
        if (Body != null) t.font = Body;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    // ── Procedural sprites ──
    static Sprite rim, circle, ring, scrim;

    /// 2 px rounded outline (9-sliced), drawn over a panel as its border.
    public static Sprite RimSprite => rim != null ? rim : (rim = RoundedSprite(64, 14, 2.2f));
    public static Sprite Circle => circle != null ? circle : (circle = RoundedSprite(64, 32, 0f, false));
    public static Sprite Ring => ring != null ? ring : (ring = RoundedSprite(64, 32, 6f, false));

    static Sprite RoundedSprite(int size, int radius, float outline, bool sliced = true)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Max(0, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
            float dy = Mathf.Max(0, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float inside = Mathf.Clamp01(radius - d + 0.5f);
            // distance to the outer edge (for outlines)
            float edge = Mathf.Min(Mathf.Min(x + 0.5f, size - x - 0.5f), Mathf.Min(y + 0.5f, size - y - 0.5f));
            if (dx > 0 && dy > 0) edge = radius - d;
            else if (dx > 0) edge = Mathf.Min(edge, radius - dx);
            else if (dy > 0) edge = Mathf.Min(edge, radius - dy);
            float a = outline > 0f ? inside * Mathf.Clamp01(outline - edge + 0.5f) : inside;
            px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        tex.SetPixels32(px); tex.Apply();
        return sliced
            ? Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius))
            : Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    /// Horizontal fade (left opaque → right clear): legibility scrim over the 3D menu scene.
    public static Sprite ScrimSprite
    {
        get
        {
            if (scrim != null) return scrim;
            const int w = 256;
            var tex = new Texture2D(w, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int x = 0; x < w; x++)
            {
                float t = x / (w - 1f);
                float a = t < 0.6f ? Mathf.Lerp(0.95f, 0.72f, t / 0.6f) : Mathf.Lerp(0.72f, 0f, (t - 0.6f) / 0.4f);
                tex.SetPixel(x, 0, new Color(BgBase.r, BgBase.g, BgBase.b, a));
            }
            tex.Apply();
            return scrim = Sprite.Create(tex, new Rect(0, 0, w, 1), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    // ── Widgets ──
    /// Glass card: rounded panel + 1 px rim. Returns the panel.
    public static Image Card(string name, Transform parent, Color? fill = null, Color? rimColor = null)
    {
        var p = UIFactory.Panel(name, parent, fill ?? Glass);
        AddRim(p.transform, rimColor ?? Rim);
        return p;
    }

    public static Image AddRim(Transform parent, Color color)
    {
        var r = UIFactory.Panel("Rim", parent, color, false);
        r.sprite = RimSprite; r.type = Image.Type.Sliced;
        r.rectTransform.Stretch(0f);
        r.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        return r;
    }

    // ── Controller glyphs (Xbox / PlayStation / Switch / keyboard) ──
    public enum Pad { Xbox, PlayStation, Switch, Keyboard }
    public enum Act { Accept, Back, Garage, Settings, PrevTab, NextTab, Rotate, Rev, Adjust, Defaults, Controls }

    public static Pad Family
    {
        get
        {
            var g = Gamepad.current;
            if (g == null) return Pad.Keyboard;
            string n = (g.GetType().Name + " " + g.description.product).ToLowerInvariant();
            if (n.Contains("dualshock") || n.Contains("dualsense") || n.Contains("playstation") || n.Contains("wireless controller")) return Pad.PlayStation;
            if (n.Contains("switch") || n.Contains("nintendo") || n.Contains("pro controller")) return Pad.Switch;
            return Pad.Xbox;
        }
    }
    /// Last device the player touched (keyboard / mouse wins until a pad is used).
    public static Pad Active { get; private set; } = Pad.Keyboard;
    public static event Action OnDeviceChanged;

    public static void TrackDevice()
    {
        Pad now = Active;
        var g = Gamepad.current;
        if (g != null && g.wasUpdatedThisFrame && (g.leftStick.ReadValue().sqrMagnitude > 0.2f || AnyPadButton(g))) now = Family;
        var kb = Keyboard.current;
        if (kb != null && kb.anyKey.wasPressedThisFrame) now = Pad.Keyboard;
        var m = Mouse.current;
        if (m != null && (m.leftButton.wasPressedThisFrame || m.delta.ReadValue().sqrMagnitude > 25f)) now = Pad.Keyboard;
        if (Active == Pad.Keyboard && now == Pad.Keyboard && g != null && Time.frameCount < 5) now = Family;
        if (now != Active) { Active = now; OnDeviceChanged?.Invoke(); }
    }

    static bool AnyPadButton(Gamepad g)
    {
        foreach (var c in g.allControls)
            if (c is UnityEngine.InputSystem.Controls.ButtonControl b && b.wasPressedThisFrame) return true;
        return false;
    }

    /// (glyph text, disc colour, text colour, wide) for an action on the active device.
    public static (string glyph, Color disc, Color ink, bool wide) Glyph(Act a, Pad? pad = null)
    {
        Pad p = pad ?? Active;
        Color dark = Raised;
        switch (p)
        {
            case Pad.Keyboard:
                switch (a)
                {
                    case Act.Accept:   return ("ENTER", dark, Text, true);
                    case Act.Back:     return ("ESC", dark, Text, true);
                    case Act.Garage:   return ("G", dark, Text, false);
                    case Act.Settings: return ("TAB", dark, Text, true);
                    case Act.PrevTab:  return ("Q", dark, Text, false);
                    case Act.NextTab:  return ("E", dark, Text, false);
                    case Act.Rotate:   return ("MOUSE", dark, Text, true);
                    case Act.Rev:      return ("SPACE", dark, Text, true);
                    case Act.Adjust:   return ("< >", dark, Text, true);
                    case Act.Defaults: return ("R", dark, Text, false);
                    case Act.Controls: return ("C", dark, Text, false);
                }
                break;
            case Pad.PlayStation:
                switch (a)
                {
                    case Act.Accept:   return ("X", PadX, OnAccent, false);
                    case Act.Back:     return ("O", PadB, OnAccent, false);
                    case Act.Garage:   return ("TRI", PadA, OnAccent, true);
                    case Act.Settings: return ("SQR", Hex("FF5FB0"), OnAccent, true);
                    case Act.PrevTab:  return ("L1", dark, Text, true);
                    case Act.NextTab:  return ("R1", dark, Text, true);
                    case Act.Rotate:   return ("R3", dark, Text, true);
                    case Act.Rev:      return ("R2", dark, Text, true);
                    case Act.Adjust:   return ("L3", dark, Text, true);
                    case Act.Defaults: return ("TRI", PadA, OnAccent, true);
                    case Act.Controls: return ("OPT", dark, Text, true);
                }
                break;
            case Pad.Switch:
                switch (a)
                {
                    case Act.Accept:   return ("A", dark, Text, false);
                    case Act.Back:     return ("B", dark, Text, false);
                    case Act.Garage:   return ("X", dark, Text, false);
                    case Act.Settings: return ("Y", dark, Text, false);
                    case Act.PrevTab:  return ("L", dark, Text, false);
                    case Act.NextTab:  return ("R", dark, Text, false);
                    case Act.Rotate:   return ("RS", dark, Text, true);
                    case Act.Rev:      return ("ZR", dark, Text, true);
                    case Act.Adjust:   return ("LS", dark, Text, true);
                    case Act.Defaults: return ("X", dark, Text, false);
                    case Act.Controls: return ("+", dark, Text, false);
                }
                break;
        }
        switch (a)
        {
            case Act.Accept:   return ("A", PadA, OnAccent, false);
            case Act.Back:     return ("B", PadB, OnAccent, false);
            case Act.Garage:   return ("Y", PadY, OnAccent, false);
            case Act.Settings: return ("X", PadX, OnAccent, false);
            case Act.PrevTab:  return ("LB", dark, Text, true);
            case Act.NextTab:  return ("RB", dark, Text, true);
            case Act.Rotate:   return ("RS", dark, Text, true);
            case Act.Rev:      return ("RT", dark, Text, true);
            case Act.Adjust:   return ("LS", dark, Text, true);
            case Act.Defaults: return ("Y", PadY, OnAccent, false);
            case Act.Controls: return ("VIEW", dark, Text, true);
        }
        return ("?", dark, Text, false);
    }

    /// Glyph disc + action label (Figma "KeyPrompt"). Refreshes itself when the device changes.
    public static RectTransform Prompt(Transform parent, Act act, string label, float height = 36f)
    {
        var root = UIFactory.Rect("Prompt " + label, parent);
        var h = root.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 10; h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
        root.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        var disc = UIFactory.Panel("Glyph", root, PadA);
        var le = disc.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = height;
        var g = UIFactory.Text("G", disc.transform, "A", height * 0.56f, OnAccent);
        g.rectTransform.Stretch(2f);
        var l = Caps("Label", root, label, height * 0.5f, Text);
        var p = root.gameObject.AddComponent<PromptGlyph>();
        p.act = act; p.disc = disc; p.glyph = g; p.layout = le; p.height = height;
        p.Refresh();
        return root;
    }

    /// Bottom prompt bar (full width) with the given prompts on the left and an optional note on the right.
    public static RectTransform PromptBar(Transform parent, string note, params (Act act, string label)[] prompts)
    {
        var bar = UIFactory.Panel("PromptBar", parent, new Color(BgBase.r, BgBase.g, BgBase.b, 0.86f), false);
        var rt = bar.rectTransform;
        rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(0f, 64f); rt.anchoredPosition = Vector2.zero;
        var row = UIFactory.Rect("Row", bar.transform);
        row.anchorMin = Vector2.zero; row.anchorMax = Vector2.one; row.offsetMin = new Vector2(96f, 0f); row.offsetMax = new Vector2(-96f, 0f);
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 36; h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
        foreach (var p in prompts) Prompt(row, p.act, p.label);
        if (!string.IsNullOrEmpty(note))
        {
            var t = Caps("Note", bar.transform, note, 17, TextDim, TextAlignmentOptions.MidlineRight);
            t.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-96f, 0f), new Vector2(700f, 64f));
        }
        return rt;
    }

    /// Tyre compound ring (S / M / H).
    public static Image TyreRing(Transform parent, TyreCompound c, float size)
    {
        var bg = UIFactory.Panel("TyreRing", parent, BgBase, false);
        bg.sprite = Circle;
        var r = UIFactory.Panel("Ring", bg.transform, TyreColor(c), false);
        r.sprite = Ring; r.rectTransform.Stretch(0f);
        var l = UIFactory.Text("Letter", bg.transform, Tyres.Get(c).letter.ToString(), size * 0.52f, Text);
        l.rectTransform.Stretch(0f);
        var le = bg.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = le.preferredHeight = le.minWidth = le.minHeight = size;
        return bg;
    }

    public static Color TyreColor(TyreCompound c) => c == TyreCompound.Soft ? Soft : c == TyreCompound.Medium ? Medium : Hard;
}

/// Keeps a prompt glyph in sync with the device the player is using.
public class PromptGlyph : MonoBehaviour
{
    public KWTheme.Act act;
    public Image disc;
    public TextMeshProUGUI glyph;
    public LayoutElement layout;
    public float height = 36f;

    void OnEnable() { KWTheme.OnDeviceChanged += Refresh; Refresh(); }
    void OnDisable() => KWTheme.OnDeviceChanged -= Refresh;

    public void Refresh()
    {
        if (disc == null) return;
        var g = KWTheme.Glyph(act);
        disc.color = g.disc;
        glyph.text = g.glyph;
        glyph.color = g.ink;
        float w = g.wide ? Mathf.Max(height * 1.35f, 14f + g.glyph.Length * height * 0.36f) : height;
        layout.preferredWidth = layout.minWidth = w;
        glyph.fontSize = g.wide ? height * 0.42f : height * 0.56f;
    }
}

/// Feeds KWTheme.TrackDevice once per frame (auto-created with the menu).
public class KWDeviceWatcher : MonoBehaviour
{
    void Update() => KWTheme.TrackDevice();
}
