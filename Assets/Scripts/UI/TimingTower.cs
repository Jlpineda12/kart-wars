using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// TV-style timing tower (F1 / Gran Turismo): one row per kart that slides to its
/// new place on an overtake, team/driver colour stripe, tyre compound, interval to
/// the kart ahead (or gap to the leader, alternating), PIT / FIN / lapped tags,
/// fastest-lap badge and a flash on every position change. Your row is highlighted.
/// Under it: the last-lap card (delta to your best) and, in team formats, the live
/// constructors' order.
public class TimingTower : MonoBehaviour
{
    const float Width = 420f, HeaderH = 56f, RowH = 30f, RowGap = 2f;
    const int MaxRows = 10;

    class Row
    {
        public VehicleController kart;
        public RectTransform rt;
        public Image bg, posBox, stripe, tyreRing, flash, gapBox, flBadge;
        public TextMeshProUGUI pos, name, team, tyre, gap;
        public float y;
        public int lastPos;
        public float flashT;
        public bool seen;
    }

    RectTransform root, rowsRoot, lapCard, teamsCard;
    TextMeshProUGUI lapText, modeText, lapCardText, teamsText;
    Image headerAccent;
    readonly List<Row> rows = new List<Row>();
    readonly Dictionary<VehicleController, Row> byKart = new Dictionary<VehicleController, Row>();
    float lapCardTimer, refresh;
    static Sprite ring;

    public static TimingTower Create(RectTransform parent)
    {
        var go = UIFactory.Rect("TimingTower", parent);
        go.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, 120f), new Vector2(Width, HeaderH + MaxRows * (RowH + RowGap)));
        var t = go.gameObject.AddComponent<TimingTower>();
        t.Build(go);
        return t;
    }

    void Build(RectTransform r)
    {
        root = r;
        // Header: LAP x / y + INTERVAL / LEADER
        var header = UIFactory.Panel("Header", root, new Color(0.04f, 0.045f, 0.07f, 0.94f), false);
        header.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(Width, HeaderH));
        headerAccent = UIFactory.Panel("Accent", header.transform, new Color(0.9f, 0.1f, 0.12f), false);
        headerAccent.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(Width, 4f));
        lapText = UIFactory.Text("Lap", header.transform, "LAP 1/20", 30, Color.white, TextAlignmentOptions.MidlineLeft);
        lapText.fontStyle = FontStyles.Bold | FontStyles.Italic;
        lapText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16f, -2f), new Vector2(240f, 44f));
        modeText = UIFactory.Text("Mode", header.transform, "INTERVAL", 16, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.MidlineRight);
        modeText.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14f, -2f), new Vector2(160f, 30f));

        rowsRoot = UIFactory.Rect("Rows", root);
        rowsRoot.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0f, -HeaderH - RowGap), new Vector2(Width, MaxRows * (RowH + RowGap)));

        // Last-lap card (GT style)
        var card = UIFactory.Panel("LapCard", root, new Color(0.04f, 0.045f, 0.07f, 0.92f), false);
        lapCard = card.rectTransform;
        lapCard.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0f, -8f), new Vector2(Width, 40f));
        lapCardText = UIFactory.Text("Text", card.transform, "", 22, Color.white, TextAlignmentOptions.MidlineLeft);
        lapCardText.rectTransform.Stretch(12f);
        lapCard.gameObject.SetActive(false);

        // Constructors (team formats)
        var tc = UIFactory.Panel("Teams", root, new Color(0.04f, 0.045f, 0.07f, 0.85f), false);
        teamsCard = tc.rectTransform;
        teamsCard.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0f, -54f), new Vector2(Width, 34f));
        teamsText = UIFactory.Text("Text", tc.transform, "", 17, Color.white, TextAlignmentOptions.MidlineLeft, false);
        teamsText.rectTransform.Stretch(10f);
        teamsCard.gameObject.SetActive(false);
    }

    Row NewRow()
    {
        var row = new Row();
        row.rt = UIFactory.Rect("Row", rowsRoot);
        row.rt.Place(new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(Width, RowH));
        row.bg = UIFactory.Panel("Bg", row.rt, new Color(0.06f, 0.07f, 0.1f, 0.86f), false);
        row.bg.rectTransform.Stretch();
        row.flash = UIFactory.Panel("Flash", row.rt, new Color(0, 0, 0, 0), false);
        row.flash.rectTransform.Stretch();

        row.posBox = UIFactory.Panel("PosBox", row.rt, new Color(0.13f, 0.14f, 0.2f, 1f), false);
        row.posBox.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(40f, RowH));
        row.pos = UIFactory.Text("Pos", row.posBox.transform, "1", 22, Color.white);
        row.pos.rectTransform.Stretch();

        row.stripe = UIFactory.Panel("Stripe", row.rt, Color.white, false);
        row.stripe.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(44f, 0f), new Vector2(6f, RowH - 8f));

        row.name = UIFactory.Text("Name", row.rt, "", 21, Color.white, TextAlignmentOptions.MidlineLeft);
        row.name.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(58f, 0f), new Vector2(170f, RowH + 20f));   // Oswald has tall line metrics: Truncate needs vertical room
        row.name.overflowMode = TextOverflowModes.Truncate;
        row.team = UIFactory.Text("Team", row.rt, "", 14, new Color(1f, 1f, 1f, 0.55f), TextAlignmentOptions.MidlineLeft);
        row.team.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(222f, 0f), new Vector2(40f, RowH));

        row.flBadge = UIFactory.Panel("FL", row.rt, new Color(0.62f, 0.28f, 0.95f), false);
        row.flBadge.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(258f, 0f), new Vector2(8f, RowH - 12f));

        row.tyreRing = UIFactory.Panel("Tyre", row.rt, Color.white, false);
        row.tyreRing.sprite = Ring; row.tyreRing.type = Image.Type.Simple;
        row.tyreRing.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(272f, 0f), new Vector2(26f, 26f));
        row.tyre = UIFactory.Text("Letter", row.tyreRing.transform, "M", 14, Color.white);
        row.tyre.rectTransform.Stretch();

        row.gapBox = UIFactory.Panel("GapBox", row.rt, new Color(1f, 0.82f, 0.15f), false);
        row.gapBox.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8f, 0f), new Vector2(64f, RowH - 10f));
        row.gap = UIFactory.Text("Gap", row.rt, "", 19, Color.white, TextAlignmentOptions.MidlineRight);
        row.gap.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-12f, 0f), new Vector2(110f, RowH));
        rows.Add(row);
        return row;
    }

    static Sprite Ring => ring != null ? ring : (ring = MakeCircle(true));

    static Sprite MakeCircle(bool hollow)
    {
        const int s = 64;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[s * s];
        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s / 2f, s / 2f));
            float outer = Mathf.Clamp01(s / 2f - d), inner = hollow ? Mathf.Clamp01(d - (s / 2f - 9f)) : 1f;
            px[y * s + x] = new Color32(255, 255, 255, (byte)(255 * outer * inner));
        }
        tex.SetPixels32(px); tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
    }

    public void SetVisible(bool on) { if (root != null && root.gameObject.activeSelf != on) root.gameObject.SetActive(on); }

    /// The player's lap just ended: GT-style card with the delta to their best.
    public void ShowLap(int lap, float time, float previousBest)
    {
        if (time <= 1f) return;
        string delta = "";
        bool pb = previousBest <= 0f || time < previousBest;
        if (previousBest > 0f)
        {
            float d = time - previousBest;
            delta = $"<color=#{(d < 0f ? "9AFF7A" : "FF7A6A")}>{(d < 0f ? "-" : "+")}{Mathf.Abs(d):0.000}</color>";
        }
        string col = pb ? "C38CFF" : "FFFFFF";
        lapCardText.text = $"<size=75%><color=#FFFFFFAA>LAP {lap}</color></size>   <color=#{col}>{UIFactory.FormatTime(time)}</color>   {delta}{(pb && previousBest > 0f ? "  <size=70%><color=#C38CFF>PERSONAL BEST</color></size>" : "")}";
        lapCard.gameObject.SetActive(true);
        lapCardTimer = 6f;
    }

    // ── Update (called by RaceHUD every frame) ─────────────────
    public void Tick(RaceManager rm, VehicleController me)
    {
        if (rm == null || root == null) return;
        var list = rm.Standings;
        var timing = RaceTiming.Instance;
        bool pits = PitLane.Current != null;

        int lapNow = 1;
        if (list.Count > 0) { var lt0 = rm.GetLap(list[0]); if (lt0 != null) lapNow = Mathf.Clamp(lt0.currentLap + 1, 1, rm.totalLaps); }
        lapText.text = $"LAP {lapNow}<size=70%><color=#FFFFFF99>/{rm.totalLaps}</color></size>";
        bool leaderMode = Mathf.Repeat(Time.time, 16f) > 11f;          // INTERVAL most of the time, LEADER every 16 s
        modeText.text = leaderMode ? "GAP TO LEADER" : "INTERVAL";

        refresh -= Time.deltaTime;
        bool update = refresh <= 0f;
        if (update) refresh = 0.2f;

        foreach (var r in rows) r.seen = false;
        int shown = Mathf.Min(list.Count, MaxRows);
        for (int i = 0; i < shown; i++)
        {
            var k = list[i];
            if (k == null) continue;
            if (!byKart.TryGetValue(k, out var row))
            {
                row = null;
                foreach (var r in rows) if (r.kart == null) { row = r; break; }
                if (row == null) row = NewRow();
                row.kart = k; row.lastPos = i + 1; row.y = -(i * (RowH + RowGap)) - 6f;
                byKart[k] = row;
            }
            row.seen = true;
            int p = i + 1;
            if (p != row.lastPos)
            {
                row.flashT = 1f;
                row.flash.color = p < row.lastPos ? new Color(0.25f, 1f, 0.4f, 0.55f) : new Color(1f, 0.3f, 0.25f, 0.45f);
                row.lastPos = p;
            }
            float targetY = -(i * (RowH + RowGap));
            row.y = Mathf.Lerp(row.y, targetY, Time.deltaTime * 9f);
            row.rt.anchoredPosition = new Vector2(0f, row.y);
            if (row.flashT > 0f)
            {
                row.flashT -= Time.deltaTime * 1.2f;
                var c = row.flash.color; c.a = Mathf.Max(0f, row.flashT) * 0.55f; row.flash.color = c;
            }
            if (update) Fill(row, rm, k, p, i > 0 ? list[i - 1] : null, list[0], me, timing, pits, leaderMode);
        }
        foreach (var r in rows)
        {
            if (r.seen) { if (!r.rt.gameObject.activeSelf) r.rt.gameObject.SetActive(true); continue; }
            if (r.kart != null) byKart.Remove(r.kart);
            r.kart = null;
            r.rt.gameObject.SetActive(false);
        }

        // Cards under the tower
        float below = 8f + shown * (RowH + RowGap) - RowGap;
        if (lapCard.gameObject.activeSelf)
        {
            lapCardTimer -= Time.deltaTime;
            lapCard.anchoredPosition = new Vector2(0f, -HeaderH - RowGap - below);
            if (lapCardTimer <= 0f) lapCard.gameObject.SetActive(false);
        }
        bool teams = Teams.Pairs;
        teamsCard.gameObject.SetActive(teams);
        if (teams)
        {
            teamsCard.anchoredPosition = new Vector2(0f, -HeaderH - RowGap - below - (lapCard.gameObject.activeSelf ? 46f : 0f));
            if (update) teamsText.text = ConstructorsLine(rm);
        }
        headerAccent.color = me != null && KartIdentity.For(me).team >= 0 && Teams.Pairs ? Teams.ColorOf(KartIdentity.For(me).team) : new Color(0.9f, 0.1f, 0.12f);
    }

    void Fill(Row row, RaceManager rm, VehicleController k, int p, VehicleController ahead, VehicleController leader,
              VehicleController me, RaceTiming timing, bool pits, bool leaderMode)
    {
        var id = KartIdentity.For(k);
        bool mine = k == me || (me != null && RelayRace.OnTrack(me) == k);
        Color driver = id.team >= 0 ? Teams.ColorOf(id.team) : id.isHuman ? id.color : new Color(0.75f, 0.76f, 0.82f);

        row.bg.color = mine ? new Color(0.96f, 0.96f, 0.98f, 0.96f) : new Color(0.06f, 0.07f, 0.1f, 0.86f);
        Color text = mine ? new Color(0.06f, 0.07f, 0.1f) : Color.white;
        row.posBox.color = p == 1 ? new Color(1f, 0.8f, 0.18f) : mine ? driver : new Color(0.13f, 0.14f, 0.2f, 1f);
        row.pos.color = p == 1 || mine ? new Color(0.06f, 0.07f, 0.1f) : Color.white;
        row.pos.text = p.ToString();
        row.stripe.color = driver;

        string nm = id.displayName.ToUpperInvariant();
        if (id.isHuman && !mine) nm = $"<color=#{ColorUtility.ToHtmlStringRGB(Color.Lerp(id.color, Color.white, 0.35f))}>{nm}</color>";
        if (id.IsLead) nm += " <size=65%><color=#FFC726>L</color></size>";
        else if (id.IsWingman) nm += " <size=65%><color=#29C5FF>W</color></size>";
        row.name.text = nm;
        row.name.color = text;
        row.name.fontStyle = id.isHuman ? FontStyles.Bold | FontStyles.Italic : FontStyles.Bold;
        row.team.text = Teams.Pairs ? Teams.CodeOf(id.team) : "";
        row.team.color = mine ? new Color(0.1f, 0.1f, 0.15f, 0.6f) : new Color(1f, 1f, 1f, 0.55f);

        row.tyreRing.gameObject.SetActive(pits);
        if (pits)
        {
            var spec = Tyres.Get(k.tyreCompound);
            row.tyreRing.color = spec.color;
            row.tyre.text = spec.letter.ToString();
            row.tyre.color = mine ? new Color(0.06f, 0.07f, 0.1f) : Color.white;
        }
        row.flBadge.gameObject.SetActive(timing != null && timing.FastestKart == k);

        // Gap column
        var pit = k.GetComponent<PitStop>();
        bool inPit = (pit != null && pit.InPitLane) || k.remoteInPit;
        var lt = rm.GetLap(k);
        string gap; Color gapCol = text; bool box = false; Color boxCol = Color.clear;
        if (inPit) { gap = "PIT"; box = true; boxCol = new Color(1f, 0.82f, 0.15f); gapCol = new Color(0.06f, 0.07f, 0.1f); }
        else if (lt != null && lt.finished) { gap = "FINISH"; box = true; boxCol = new Color(0.95f, 0.95f, 0.95f); gapCol = new Color(0.06f, 0.07f, 0.1f); }
        else if (p == 1) gap = "LEADER";
        else
        {
            gap = "";
            if (timing != null)
            {
                var refKart = leaderMode ? leader : ahead;
                int down = timing.LapsDown(k, leader);
                float g = timing.GapTo(k, refKart);
                if (down > 0 && leaderMode) gap = $"+{down} LAP{(down > 1 ? "S" : "")}";
                else if (!float.IsNaN(g))
                {
                    gap = "+" + Mathf.Max(0f, g).ToString(g < 10f ? "0.000" : "0.0");
                    if (!leaderMode && g < 1f) gapCol = mine ? new Color(0.05f, 0.45f, 0.15f) : new Color(0.45f, 1f, 0.5f);   // battle: under a second
                }
            }
        }
        row.gap.text = gap;
        row.gap.color = gapCol;
        row.gap.fontSize = gap.Length > 7 ? 16 : 19;
        row.gapBox.gameObject.SetActive(box);
        if (box) row.gapBox.color = boxCol;
    }

    /// Live constructors' order from the current race positions (points if it ended now).
    string ConstructorsLine(RaceManager rm)
    {
        var pts = new Dictionary<int, int>();
        var list = rm.Standings;
        for (int i = 0; i < list.Count; i++)
        {
            int t = KartIdentity.For(list[i]).team;
            if (t < 0) continue;
            int add = i < GrandPrix.Points.Length ? GrandPrix.Points[i] : 0;
            if (RelayRace.Active) add *= 2;                     // both relay drivers score the team's result
            pts.TryGetValue(t, out int v); pts[t] = v + add;
        }
        var order = new List<KeyValuePair<int, int>>(pts);
        order.Sort((a, b) => b.Value.CompareTo(a.Value));
        var sb = new System.Text.StringBuilder("<color=#FFFFFF88>TEAMS</color> ");
        for (int i = 0; i < order.Count && i < 4; i++)
            sb.Append($" <color=#{Teams.Hex(order[i].Key)}><b>{Teams.CodeOf(order[i].Key)}</b></color> {order[i].Value}");
        return sb.ToString();
    }
}
