using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

/// F1 start gantry: 5 pods with two lamps each light up red one after the other
/// during 3-2-1 (two pods per beat, the last on "1"), all flash green on GO, then
/// the gantry retracts upwards.
public class StartLightsUI : MonoBehaviour
{
    const int Pods = 5;
    Image[,] lamps;
    Image[] glows;
    RectTransform board;
    static readonly Color Off   = new Color(0.1f, 0.1f, 0.13f);
    static readonly Color Red   = new Color(1f, 0.16f, 0.1f);
    static readonly Color Green = new Color(0.25f, 1f, 0.35f);
    const float Hidden = 260f, Shown = -36f;

    public static StartLightsUI Create(RaceManager rm)
    {
        var canvas = UIFactory.CreateCanvas("StartLights Canvas", 40);
        var ui = canvas.gameObject.AddComponent<StartLightsUI>();
        // Gantry beam
        var beam = UIFactory.Panel("Board", canvas.transform, new Color(0.03f, 0.035f, 0.06f, 0.94f));
        ui.board = beam.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, Hidden), new Vector2(640f, 230f));
        var rim = UIFactory.Panel("Rim", beam.transform, new Color(0.16f, 0.21f, 0.34f, 1f), false);
        rim.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(640f, 4f));
        ui.lamps = new Image[Pods, 2];
        ui.glows = new Image[Pods];
        for (int i = 0; i < Pods; i++)
        {
            float x = (i - (Pods - 1) * 0.5f) * 116f;
            var pod = UIFactory.Panel("Pod" + i, beam.transform, new Color(0.07f, 0.075f, 0.1f, 1f));
            pod.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(96f, 200f));
            var glow = UIFactory.Panel("Glow", pod.transform, new Color(1f, 0.2f, 0.1f, 0f));
            glow.rectTransform.Stretch(-10f);
            glow.transform.SetAsFirstSibling();
            ui.glows[i] = glow;
            for (int j = 0; j < 2; j++)
            {
                var ring = UIFactory.Panel("Ring" + j, pod.transform, new Color(0.2f, 0.21f, 0.27f));
                ring.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, j == 0 ? 46f : -46f), new Vector2(80f, 80f));
                var lamp = UIFactory.Panel("Lamp", ring.transform, Off);
                lamp.rectTransform.Stretch(7f);
                ui.lamps[i, j] = lamp;
            }
        }
        rm.OnCountdown += ui.Tick;
        return ui;
    }

    void Light(int pod, Color c, float pop = 1.22f)
    {
        if (pod < 0 || pod >= Pods) return;
        for (int j = 0; j < 2; j++)
        {
            var l = lamps[pod, j];
            l.color = c;
            l.transform.DOKill(); l.transform.localScale = Vector3.one * pop;
            l.transform.DOScale(1f, 0.25f).SetEase(Ease.OutQuad);
        }
        var g = glows[pod];
        g.DOKill();
        g.color = new Color(c.r, c.g, c.b, 0.5f);
        g.DOFade(0.22f, 0.35f);
        Sfx.Play("RouletteTick", 0.5f);
    }

    void Tick(int n)
    {
        if (n == 3)
        {
            board.DOKill();
            board.anchoredPosition = new Vector2(0f, Hidden);
            board.DOAnchorPosY(Shown, 0.35f).SetEase(Ease.OutBack);
            for (int i = 0; i < Pods; i++) { lamps[i, 0].color = lamps[i, 1].color = Off; glows[i].color = new Color(1f, 0.2f, 0.1f, 0f); }
            Light(0, Red);
            DOVirtual.DelayedCall(0.5f, () => Light(1, Red));
        }
        else if (n == 2) { Light(2, Red); DOVirtual.DelayedCall(0.5f, () => Light(3, Red)); }
        else if (n == 1) Light(4, Red);
        else if (n == 0)
        {
            for (int i = 0; i < Pods; i++) Light(i, Green, 1.32f);
            board.DOAnchorPosY(Hidden, 0.45f).SetEase(Ease.InBack).SetDelay(0.9f);
        }
    }

    /// Slides the gantry away (race stopped mid-countdown).
    public void Retract()
    {
        if (board == null) return;
        board.DOKill();
        board.anchoredPosition = new Vector2(0f, Hidden);
    }

    void OnDestroy()
    {
        if (RaceManager.Instance != null) RaceManager.Instance.OnCountdown -= Tick;
    }
}
