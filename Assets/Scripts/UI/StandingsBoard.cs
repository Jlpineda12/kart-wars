using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// Broadcast-style post-race standings: one animated row card per driver.
///  1. Cascade: rows slide in from the right in the previous order.
///  2. Points: the +PTS pill pops and the total counts up point by point.
///  3. Re-order: rows glide to their new rank; climbers flash green, the leader pulses gold.
/// Used after every single race (race points) and Grand Prix race (cup totals).
public class StandingsBoard : MonoBehaviour
{
    public class Row
    {
        public string name;
        public Color nameColor = Color.white, stripe = new Color(1f, 1f, 1f, 0.15f);
        public string tag;            // "YOU", "P1"...
        public string info;           // time / race position (rich text)
        public string tyres;          // "S > M" (rich text)
        public bool fastestLap;
        public int earned, prevTotal, newTotal;
        public int prevRank, newRank; // 0-based
        public int delta;             // shown in the arrow badge (+ climbed)
        public bool deltaAfterMove;   // cup: the arrow appears once the rows re-ordered
        public bool wideInfo;         // constructors: two-line info over the tyres column
    }

    public const float RowH = 50f, Gap = 4f, Width = 1060f, Header = 30f;
    static readonly Color Gold = new Color(1f, 0.78f, 0.15f), Silver = new Color(0.8f, 0.84f, 0.9f), Bronze = new Color(0.86f, 0.52f, 0.25f), Slate = new Color(0.2f, 0.23f, 0.32f);
    static readonly Color Up = new Color(0.18f, 0.92f, 0.46f), Down = new Color(1f, 0.3f, 0.3f);

    class Card
    {
        public Row row;
        public RectTransform rt, pill, arrowRt;
        public Image bg, badge, border, arrow;
        public TextMeshProUGUI pos, total, deltaText, pillText;
        public CanvasGroup cg;
    }

    readonly List<Card> cards = new List<Card>();
    Sequence seq;
    static int tickFrame;

    public static float HeightFor(int rows) => Header + rows * (RowH + Gap);

    public static StandingsBoard Create(Transform parent)
    {
        var rt = UIFactory.Rect("Standings", parent);
        var board = rt.gameObject.AddComponent<StandingsBoard>();
        MenuUI.Fixed(rt, HeightFor(10));
        return board;
    }

    static float Y(int rank) => -Header - rank * (RowH + Gap);

    public void Show(List<Row> rows, string pointsTitle, string totalTitle, string nameTitle = "DRIVER", string infoTitle = "RACE")
    {
        Clear();
        MenuUI.Fixed(transform as RectTransform, HeightFor(rows.Count));
        // Column headers
        void H(string t, float x, float w, TextAlignmentOptions a)
        {
            var h = UIFactory.Text("H", transform, t, 17, new Color(1f, 1f, 1f, 0.5f), a);
            h.characterSpacing = 4f;
            h.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(x - Width * 0.5f, 0f), new Vector2(w, Header));
        }
        H("POS", 0f, 60f, TextAlignmentOptions.Center);
        H(nameTitle, 132f, 300f, TextAlignmentOptions.MidlineLeft);
        H(infoTitle, 450f, 300f, TextAlignmentOptions.MidlineLeft);
        H(pointsTitle, 770f, 120f, TextAlignmentOptions.Center);
        H(totalTitle, 920f, 130f, TextAlignmentOptions.MidlineRight);

        foreach (var r in rows) cards.Add(Build(r));
        Play();
    }

    void Clear()
    {
        if (seq != null) seq.Kill();
        foreach (var g in GetComponentsInChildren<UnityEngine.UI.Graphic>(true)) g.DOKill();
        foreach (var cg in GetComponentsInChildren<CanvasGroup>(true)) cg.DOKill();
        foreach (Transform c in transform) { c.DOKill(); Destroy(c.gameObject); }
        cards.Clear();
    }

    void OnDisable() { if (seq != null) seq.Kill(true); }

    Card Build(Row r)
    {
        var c = new Card { row = r };
        var bgImg = UIFactory.Panel("Row " + r.name, transform, new Color(0.04f, 0.055f, 0.1f, 0.86f));
        c.bg = bgImg;
        c.rt = bgImg.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, Y(r.prevRank)), new Vector2(Width, RowH));
        c.cg = bgImg.gameObject.AddComponent<CanvasGroup>();
        c.border = UIFactory.Panel("Border", bgImg.transform, new Color(Gold.r, Gold.g, Gold.b, 0f));
        c.border.rectTransform.Stretch(-3f);
        c.border.transform.SetAsFirstSibling();
        if (r.tag != null) { var hl = UIFactory.Panel("Mine", bgImg.transform, new Color(1f, 1f, 1f, 0.06f)); hl.rectTransform.Stretch(); }

        // Position badge
        c.badge = UIFactory.Panel("Badge", bgImg.transform, BadgeColor(r.prevRank));
        c.badge.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(56f, RowH - 8f));
        c.pos = UIFactory.Text("Pos", c.badge.transform, (r.prevRank + 1).ToString(), 28, BadgeText(r.prevRank));
        c.pos.fontStyle = FontStyles.Bold | FontStyles.Italic;
        c.pos.rectTransform.Stretch();

        // Delta arrow
        c.arrow = UIFactory.Panel("Arrow", bgImg.transform, Color.white, false);
        c.arrow.sprite = MenuUI.Triangle;
        c.arrowRt = c.arrow.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(76f, 0f), new Vector2(14f, 12f));
        c.deltaText = UIFactory.Text("Delta", bgImg.transform, "", 18, Color.white, TextAlignmentOptions.MidlineLeft);
        c.deltaText.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(86f, 0f), new Vector2(34f, RowH));
        SetDelta(c, r.deltaAfterMove ? 0 : r.delta);

        // Team / driver stripe + name
        var stripe = UIFactory.Panel("Stripe", bgImg.transform, r.stripe, false);
        stripe.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(122f, 0f), new Vector2(6f, RowH - 12f));
        var name = UIFactory.Text("Name", bgImg.transform, r.name.ToUpper(), 26, r.nameColor, TextAlignmentOptions.MidlineLeft);
        name.fontStyle = FontStyles.Bold | FontStyles.Italic;
        name.overflowMode = TextOverflowModes.Truncate;
        name.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(134f, 0f), new Vector2(r.tag != null ? 230f : 300f, RowH));
        if (r.tag != null)
        {
            var tagBg = UIFactory.Panel("Tag", bgImg.transform, Gold);
            tagBg.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(372f, 0f), new Vector2(58f, 24f));
            var tt = UIFactory.Text("T", tagBg.transform, r.tag, 15, new Color(0.08f, 0.08f, 0.12f));
            tt.rectTransform.Stretch();
        }

        // Race info + tyres + fastest lap
        var info = UIFactory.Text("Info", bgImg.transform, r.info, 22, new Color(1f, 1f, 1f, 0.92f), TextAlignmentOptions.MidlineLeft, false);
        info.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(450f, 0f), new Vector2(r.wideInfo ? 314f : 200f, RowH));
        if (r.wideInfo) { info.enableAutoSizing = true; info.fontSizeMin = 11; info.fontSizeMax = 18; info.lineSpacing = -14f; info.textWrappingMode = TextWrappingModes.NoWrap; }
        var tyres = UIFactory.Text("Tyres", bgImg.transform, r.tyres ?? "", 20, Color.white, TextAlignmentOptions.MidlineLeft);
        tyres.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(650f, 0f), new Vector2(110f, RowH));
        if (r.fastestLap)
        {
            var fl = UIFactory.Panel("FL", bgImg.transform, new Color(0.77f, 0.23f, 1f));
            fl.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(600f, 0f), new Vector2(46f, 24f));
            var ft = UIFactory.Text("T", fl.transform, "FL", 15, Color.white);
            ft.rectTransform.Stretch();
        }

        // Earned points pill
        var pillImg = UIFactory.Panel("Pill", bgImg.transform, r.earned > 0 ? new Color(0.18f, 0.92f, 0.46f, 0.95f) : new Color(1f, 1f, 1f, 0.12f));
        c.pill = pillImg.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(830f, 0f), new Vector2(104f, 32f));
        c.pillText = UIFactory.Text("T", pillImg.transform, r.earned > 0 ? $"+{r.earned} PTS" : "0 PTS", 18, r.earned > 0 ? new Color(0.03f, 0.12f, 0.06f) : new Color(1f, 1f, 1f, 0.6f));
        c.pillText.rectTransform.Stretch();
        c.pill.localScale = Vector3.zero;

        // Total
        c.total = UIFactory.Text("Total", bgImg.transform, r.prevTotal.ToString(), 32, Color.white, TextAlignmentOptions.MidlineRight);
        c.total.fontStyle = FontStyles.Bold;
        c.total.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(120f, RowH));

        c.rt.anchoredPosition = new Vector2(600f, Y(r.prevRank));
        c.cg.alpha = 0f;
        return c;
    }

    static Color BadgeColor(int rank) => rank == 0 ? Gold : rank == 1 ? Silver : rank == 2 ? Bronze : Slate;
    static Color BadgeText(int rank) => rank <= 2 ? new Color(0.08f, 0.08f, 0.12f) : Color.white;

    static void SetDelta(Card c, int d)
    {
        c.arrow.gameObject.SetActive(d != 0);
        c.arrow.color = d > 0 ? Up : Down;
        c.arrowRt.localRotation = Quaternion.Euler(0f, 0f, d > 0 ? 0f : 180f);
        c.deltaText.text = d == 0 ? "<color=#FFFFFF66>-</color>" : $"{Mathf.Abs(d)}";
        c.deltaText.color = d > 0 ? Up : d < 0 ? Down : Color.white;
        c.deltaText.rectTransform.anchoredPosition = new Vector2(d == 0 ? 70f : 86f, 0f);
    }

    void Play()
    {
        seq = DOTween.Sequence().SetUpdate(true);
        // 1. Cascade entrance
        for (int i = 0; i < cards.Count; i++)
        {
            var c = cards[i];
            float delay = c.row.prevRank * 0.055f;
            seq.Insert(delay, c.rt.DOAnchorPosX(0f, 0.32f).SetEase(Ease.OutBack));
            seq.Insert(delay, c.cg.DOFade(1f, 0.2f));
        }
        // 2. Points ticker
        foreach (var c in cards)
        {
            var card = c;
            seq.Insert(0.7f, card.pill.DOScale(1f, 0.18f).SetEase(Ease.OutBack));
            seq.Insert(0.9f, card.pill.DOPunchScale(Vector3.one * 0.35f, 0.28f, 6));
            if (card.row.newTotal != card.row.prevTotal)
            {
                int shown = card.row.prevTotal;
                seq.Insert(0.8f, DOTween.To(() => (float)card.row.prevTotal, v =>
                {
                    int n = Mathf.RoundToInt(v);
                    if (n == shown) return;
                    shown = n;
                    card.total.text = n.ToString();
                    if (tickFrame != Time.frameCount) { tickFrame = Time.frameCount; Sfx.Play("RouletteTick", 0.25f); }
                }, card.row.newTotal, 0.9f).SetEase(Ease.OutQuad));
            }
        }
        // 3. Re-order by the new totals
        bool moved = false;
        foreach (var c in cards) if (c.row.newRank != c.row.prevRank) moved = true;
        float t3 = 1.9f;
        foreach (var c in cards)
        {
            var card = c;
            if (moved && card.row.newRank != card.row.prevRank)
                seq.Insert(t3, card.rt.DOAnchorPosY(Y(card.row.newRank), 0.55f).SetEase(Ease.InOutCubic));
            seq.InsertCallback(t3 + 0.5f, () => Settle(card));
        }
    }

    void Settle(Card c)
    {
        var r = c.row;
        c.badge.color = BadgeColor(r.newRank);
        c.pos.text = (r.newRank + 1).ToString();
        c.pos.color = BadgeText(r.newRank);
        c.total.text = r.newTotal.ToString();
        if (r.deltaAfterMove) SetDelta(c, r.delta);
        if (r.delta > 0)
        {
            // Climbed: green flash + arrow punch
            c.bg.DOKill();
            c.bg.color = new Color(0.1f, 0.45f, 0.22f, 0.95f);
            c.bg.DOColor(new Color(0.04f, 0.055f, 0.1f, 0.86f), 0.6f).SetUpdate(true);
            c.arrowRt.DOPunchScale(Vector3.one * 0.6f, 0.3f, 6).SetUpdate(true);
            if (r.tag != null) Sfx.Play("Overtake", 0.4f);
        }
        if (r.newRank == 0)
        {
            c.border.color = new Color(Gold.r, Gold.g, Gold.b, 0.9f);
            c.border.DOFade(0.25f, 0.6f).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
            c.rt.DOPunchScale(new Vector3(0.03f, 0.08f, 0f), 0.35f, 6).SetUpdate(true);
        }
    }
}
