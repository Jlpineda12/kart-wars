using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// CONSTRUCTORS: the "LEAD DRIVER DRAW" roulette before the race. One card per team; a gold
/// frame jumps between the two drivers, slows down and stops on the LEAD (decided beforehand by
/// Teams.Finalize, so every online machine shows the same result). Then qualifying / countdown.
public class LeadDraw : MonoBehaviour
{
    static LeadDraw current;
    public static bool Running => current != null;

    class Slot { public RectTransform rt; public Image bg; public TextMeshProUGUI role; public VehicleController kart; }
    class Card
    {
        public int team; public RectTransform rt; public Image frame; public List<Slot> slots = new List<Slot>();
        public int lead, idx; public float next, interval, stopAt; public bool locked, local;
    }

    readonly List<Card> cards = new List<Card>();
    System.Action done;
    CanvasGroup group;

    public static void Cancel() { if (current != null) { Destroy(current.gameObject); current = null; } }

    public static void Show(List<VehicleController> karts, System.Action onDone)
    {
        Cancel();
        var go = new GameObject("Lead Draw");
        current = go.AddComponent<LeadDraw>();
        current.done = onDone;
        current.Build(karts);
    }

    void Build(List<VehicleController> karts)
    {
        var canvas = UIFactory.CreateCanvas("LeadDraw Canvas", 90);
        canvas.transform.SetParent(transform, false);
        group = canvas.gameObject.AddComponent<CanvasGroup>();
        var root = canvas.transform;

        var scrim = UIFactory.Panel("Scrim", root, new Color(KWTheme.BgBase.r, KWTheme.BgBase.g, KWTheme.BgBase.b, 0.9f), false);
        scrim.rectTransform.Stretch();

        var cap = KWTheme.Caps("Caption", root, "CONSTRUCTORS", 22, KWTheme.Gold, TextAlignmentOptions.Center);
        cap.characterSpacing = 40f;
        cap.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 34f));
        var title = KWTheme.Title("Title", root, "LEAD DRIVER DRAW", 96, Color.white);
        title.enableVertexGradient = true;
        title.colorGradient = new VertexGradient(Color.white, Color.white, new Color(0.8f, 0.84f, 0.95f), new Color(0.8f, 0.84f, 0.95f));
        title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(1600f, 120f));
        var sub = KWTheme.Caps("Sub", root, "LEAD: NO ITEMS, FASTER FLOW     WINGMAN: ITEMS, SHIELD AND BODYGUARD FOR THE LEAD", 19, KWTheme.TextDim, TextAlignmentOptions.Center);
        sub.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -226f), new Vector2(1600f, 30f));

        // Teams in grid order (the local player's team stops last)
        var byTeam = new Dictionary<int, List<VehicleController>>();
        var order = new List<int>();
        foreach (var k in karts)
        {
            if (k == null) continue;
            var id = KartIdentity.For(k);
            if (id.team < 0) continue;
            if (!byTeam.TryGetValue(id.team, out var l)) { byTeam[id.team] = l = new List<VehicleController>(); order.Add(id.team); }
            l.Add(k);
        }
        order.Sort((a, b) => Local(byTeam[a]).CompareTo(Local(byTeam[b])));

        int n = order.Count;
        float cardW = n <= 3 ? 420f : n == 4 ? 380f : 330f, gap = 22f;
        float totalW = n * cardW + (n - 1) * gap;
        float t0 = 1.5f;
        for (int c = 0; c < n; c++)
        {
            var members = byTeam[order[c]];
            var card = BuildCard(root, order[c], members, new Vector2(-totalW * 0.5f + cardW * 0.5f + c * (cardW + gap), -40f), cardW);
            card.stopAt = t0 + 0.5f * c;
            card.interval = 0.06f;
            card.next = 0.2f;
            cards.Add(card);
            // entrance
            card.rt.localScale = Vector3.one * 0.85f;
            var cg = card.rt.gameObject.AddComponent<CanvasGroup>(); cg.alpha = 0f;
            cg.DOFade(1f, 0.25f).SetDelay(0.06f * c).SetUpdate(true);
            card.rt.DOScale(card.local ? 1.06f : 1f, 0.35f).SetDelay(0.06f * c).SetEase(Ease.OutBack).SetUpdate(true);
        }

        KWTheme.PromptBar(root, "THE TEAM IS CLASSIFIED ON ITS SECOND CAR: FINISH TOGETHER AND KEEP THE LEAD AHEAD");
        group.alpha = 0f;
        group.DOFade(1f, 0.25f).SetUpdate(true);
        StartCoroutine(Run());
    }

    static int Local(List<VehicleController> members)
    {
        foreach (var k in members) if (KartIdentity.For(k).IsLocalHuman) return 2;
        foreach (var k in members) if (KartIdentity.For(k).isHuman) return 1;
        return 0;
    }

    Card BuildCard(Transform root, int team, List<VehicleController> members, Vector2 pos, float w)
    {
        Color tc = Teams.ColorOf(team);
        var card = new Card { team = team };
        var img = KWTheme.Card("Team " + Teams.CodeOf(team), root, KWTheme.Glass);
        card.rt = img.rectTransform;
        card.rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(w, 430f));

        var band = UIFactory.Panel("Band", img.transform, tc, false);
        band.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(w, 10f));
        var code = KWTheme.Title("Code", img.transform, Teams.CodeOf(team), 30, tc);
        code.alignment = TextAlignmentOptions.TopLeft;
        code.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(120f, 40f));
        var name = UIFactory.Text("Name", img.transform, Teams.NameOf(team), 30, Color.white, TextAlignmentOptions.TopLeft);
        name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -62f), new Vector2(w - 48f, 40f));
        name.enableAutoSizing = true; name.fontSizeMin = 18; name.fontSizeMax = 30;

        foreach (var k in members) if (KartIdentity.For(k).IsLocalHuman) card.local = true;
        if (card.local)
        {
            var tag = UIFactory.Panel("YourTeam", img.transform, KWTheme.Gold, false);
            tag.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -22f), new Vector2(124f, 30f));
            var tt = KWTheme.Caps("T", tag.transform, "YOUR TEAM", 15, KWTheme.OnAccent, TextAlignmentOptions.Center); tt.rectTransform.Stretch(0f);
        }

        for (int i = 0; i < members.Count && i < 2; i++)
        {
            var k = members[i];
            var id = KartIdentity.For(k);
            var s = new Slot { kart = k };
            s.bg = UIFactory.Panel("Driver" + i, img.transform, KWTheme.Raised);
            s.rt = s.bg.rectTransform;
            s.rt.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -122f - i * 148f), new Vector2(w - 40f, 134f));
            var av = UIFactory.Panel("Avatar", s.rt, id.isHuman ? id.color : new Color(0.45f, 0.48f, 0.58f), false); av.sprite = KWTheme.Circle;
            av.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 8f), new Vector2(64f, 64f));
            string dn = id.displayName.ToUpper();
            var ini = UIFactory.Text("Init", av.transform, dn.Length > 0 ? dn.Substring(0, 1) : "?", 30, KWTheme.OnAccent); ini.rectTransform.Stretch(0f);
            var nm = UIFactory.Text("Name", s.rt, dn, 30, Color.white, TextAlignmentOptions.BottomLeft);
            nm.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(96f, 12f), new Vector2(w - 210f, 40f));
            nm.enableAutoSizing = true; nm.fontSizeMin = 16; nm.fontSizeMax = 30;
            string who = id.IsLocalHuman ? (id.localPlayerIndex > 0 || PlayersLocal() > 1 ? $"P{id.localPlayerIndex + 1}" : "YOU") : id.isHuman ? "PLAYER" : "CPU";
            var wt = KWTheme.Caps("Who", s.rt, who, 15, id.IsLocalHuman ? KWTheme.Gold : KWTheme.TextDim, TextAlignmentOptions.TopLeft);
            wt.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(96f, 8f), new Vector2(200f, 22f));
            s.role = KWTheme.Caps("Role", s.rt, "", 18, KWTheme.OnAccent, TextAlignmentOptions.Center);
            s.role.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(w - 80f, 30f));
            card.slots.Add(s);
            if (!id.wingman) card.lead = i;
        }

        card.frame = UIFactory.Panel("Frame", img.transform, KWTheme.Gold, false);
        card.frame.sprite = KWTheme.RimSprite; card.frame.type = Image.Type.Sliced;
        card.frame.raycastTarget = false;
        card.frame.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), card.slots.Count > 0 ? card.slots[0].rt.anchoredPosition : Vector2.zero, new Vector2(w - 32f, 142f));
        card.idx = 0;
        if (card.slots.Count < 2) { card.locked = true; Lock(card, false); }
        return card;
    }

    static int PlayersLocal() { int n = 0; foreach (var id in KartIdentity.All) if (id != null && id.IsLocalHuman) n++; return n; }

    IEnumerator Run()
    {
        float t = 0f;
        while (true)
        {
            t += Time.unscaledDeltaTime;
            bool tick = false, allLocked = true;
            foreach (var c in cards)
            {
                if (c.locked) continue;
                allLocked = false;
                if (t < c.next) continue;
                if (t >= c.stopAt && c.idx == c.lead) { c.locked = true; Lock(c, true); continue; }
                c.idx = 1 - c.idx;
                c.frame.rectTransform.anchoredPosition = c.slots[c.idx].rt.anchoredPosition;
                c.frame.rectTransform.DOKill(); c.frame.rectTransform.localScale = Vector3.one * 1.04f;
                c.frame.rectTransform.DOScale(1f, 0.1f).SetUpdate(true);
                // slows down towards the stop
                float left = Mathf.Max(0f, c.stopAt - t);
                c.interval = Mathf.Lerp(0.36f, 0.06f, Mathf.Clamp01(left / 1.2f));
                c.next = t + c.interval;
                tick = true;
            }
            if (tick) Sfx.Play("RouletteTick", 0.5f);
            if (allLocked) break;
            yield return null;
        }
        yield return new WaitForSecondsRealtime(1.6f);
        group.DOFade(0f, 0.35f).SetUpdate(true);
        yield return new WaitForSecondsRealtime(0.36f);
        var cb = done;
        current = null;
        Destroy(gameObject);
        cb?.Invoke();
    }

    void Lock(Card c, bool fx)
    {
        Color tc = Teams.ColorOf(c.team);
        for (int i = 0; i < c.slots.Count; i++)
        {
            var s = c.slots[i];
            bool lead = i == c.lead || c.slots.Count == 1;
            s.role.text = lead ? "LEAD DRIVER" : "WINGMAN";
            var pill = UIFactory.Panel("RolePill", s.rt, lead ? KWTheme.Gold : KWTheme.Cyan, false);
            pill.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(lead ? 34f : 34f, 34f));
            pill.sprite = KWTheme.Circle;
            var pl = UIFactory.Text("L", pill.transform, lead ? "L" : "W", 22, KWTheme.OnAccent); pl.rectTransform.Stretch(0f);
            s.role.transform.SetAsLastSibling();
            var bar = UIFactory.Panel("RoleBar", s.rt, lead ? KWTheme.Gold : new Color(KWTheme.Cyan.r, KWTheme.Cyan.g, KWTheme.Cyan.b, 0.85f), false);
            bar.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(s.rt.sizeDelta.x - 40f, 30f));
            bar.transform.SetSiblingIndex(s.role.transform.GetSiblingIndex());
            s.bg.color = lead ? Color.Lerp(KWTheme.Raised, KWTheme.Gold, 0.18f) : KWTheme.Raised;
        }
        if (c.slots.Count > 0) c.frame.rectTransform.anchoredPosition = c.slots[Mathf.Clamp(c.lead, 0, c.slots.Count - 1)].rt.anchoredPosition;
        if (!fx) return;
        c.frame.color = Color.white;
        c.frame.DOColor(KWTheme.Gold, 0.4f).SetUpdate(true);
        c.rt.DOPunchScale(Vector3.one * 0.07f, 0.35f, 6, 0.6f).SetUpdate(true);
        Sfx.Play(c.local ? "ItemGet" : "Overtake", c.local ? 0.9f : 0.5f);
    }
}
