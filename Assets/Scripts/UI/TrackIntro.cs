using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// Mario Kart style course intro before every race (Nov 2026): ~7 s of three camera shots over the
/// circuit — high orbit of the whole world, low flyby along the lap, sweep down onto the grid — with
/// letterbox bars and the circuit card (name, the four acts, length / laps). Offline A / Enter skips;
/// online it always runs the full length so every machine reaches qualifying / the countdown together.
public class TrackIntro : MonoBehaviour
{
    public static bool Enabled = true;
    const float ShotLen = 2.4f;
    static TrackIntro current;
    static bool justPlayed;
    public static bool Running => current != null;

    /// RaceManager.RestartRace asks first: true = the intro starts now and calls `then` when it ends.
    public static bool Play(System.Action then)
    {
        if (justPlayed) { justPlayed = false; return false; }
        var track = TrackSelector.Active;
        var path = AIWaypointPath.Get();
        if (!Enabled || track == null || path == null || path.TotalLength < 100f || KartGameModeManager.AutopilotHumans) return false;
        Cancel();
        var go = new GameObject("TrackIntro");
        current = go.AddComponent<TrackIntro>();
        current.StartCoroutine(current.Run(track, path, then));
        return true;
    }

    public static void Cancel()
    {
        if (current != null) { current.RestoreWorld(); Destroy(current.gameObject); current = null; }
        justPlayed = false;
    }

    readonly List<Behaviour> hidden = new List<Behaviour>();
    readonly List<GameObject> hiddenGo = new List<GameObject>();
    Camera cam;
    Image fade;

    IEnumerator Run(ProceduralTrack track, AIWaypointPath path, System.Action then)
    {
        HideHud();
        var camGo = new GameObject("IntroCam");
        camGo.transform.SetParent(transform, false);
        cam = camGo.AddComponent<Camera>();
        cam.depth = 95; cam.fieldOfView = 55f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 2600f;
        if (FindAnyObjectByType<AudioListener>() == null) camGo.AddComponent<AudioListener>();
        BuildCard(track, path);

        float L = path.TotalLength;
        Vector3 centre = Vector3.zero; float radius = 0f;
        for (int i = 0; i < 40; i++) centre += path.GetPointAtDistance(L * i / 40f);
        centre /= 40f;
        for (int i = 0; i < 40; i++) radius = Mathf.Max(radius, Vector3.Distance(Flat(path.GetPointAtDistance(L * i / 40f)), Flat(centre)));
        bool online = Online;

        // three shots, each faded in / out
        System.Action<float>[] shots =
        {
            t => {      // 1. high orbit of the whole circuit
                float a = Mathf.Lerp(-0.5f, 0.35f, t) + 2.2f;
                Vector3 p = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius * 1.15f) + Vector3.up * (radius * 0.55f + 40f);
                cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(centre - p + Vector3.down * 10f));
            },
            t => {      // 2. low flyby along the lap (the climb of act 2)
                float d = L * Mathf.Lerp(0.28f, 0.36f, t);
                Vector3 p = path.GetPointAtDistance(d), tg = path.GetTangentAtDistance(d);
                Vector3 side = Vector3.Cross(Vector3.up, tg).normalized;
                Vector3 c = p + side * 9f + Vector3.up * 5.5f;
                cam.transform.SetPositionAndRotation(c, Quaternion.LookRotation(path.GetPointAtDistance(d + 35f) + Vector3.up * 2f - c));
            },
            t => {      // 3. sweep down behind the grid onto the start line
                Vector3 s = path.GetPointAtDistance(0f), tg = path.GetTangentAtDistance(0f);
                float e = Mathf.SmoothStep(0f, 1f, t);
                Vector3 c = s - tg * Mathf.Lerp(95f, 30f, e) + Vector3.up * Mathf.Lerp(26f, 6f, e);
                cam.transform.SetPositionAndRotation(c, Quaternion.LookRotation(s + tg * 25f + Vector3.up * 1.5f - c));
            },
        };
        // Half a second in black first: the last textures finish uploading behind it
        shots[0](0f);
        fade.color = Color.black;
        int slice = QualitySettings.asyncUploadTimeSlice;
        QualitySettings.asyncUploadTimeSlice = 30;
        for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime) yield return null;
        QualitySettings.asyncUploadTimeSlice = slice;
        float skipAfter = 0.6f, clock = 0f;
        for (int s = 0; s < shots.Length; s++)
        {
            for (float t = 0f; t < ShotLen; t += Time.unscaledDeltaTime)
            {
                shots[s](t / ShotLen);
                float edge = Mathf.Min(t, ShotLen - t);
                fade.color = new Color(0f, 0f, 0f, 1f - Mathf.Clamp01(edge / 0.35f));
                clock += Time.unscaledDeltaTime;
                if (!online && clock > skipAfter && SkipPressed()) { s = shots.Length; break; }
                yield return null;
            }
        }
        RestoreWorld();
        current = null;
        Destroy(gameObject);
        justPlayed = true;
        then?.Invoke();
    }

    static bool Online => KartNetSession.Instance != null && KartNetSession.Instance.IsActive;

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    static bool SkipPressed()
    {
        foreach (var v in VehicleController.All)
        {
            if (v == null) continue;
            var input = v.GetComponent<KartInputHandler>();
            if (input != null && input.enabled && input.MenuConfirm) return true;
        }
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) return true;
        foreach (var pad in UnityEngine.InputSystem.Gamepad.all) if (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame) return true;
        return false;
    }

    void BuildCard(ProceduralTrack track, AIWaypointPath path)
    {
        var canvas = UIFactory.CreateCanvas("TrackIntroUI", 75);
        canvas.transform.SetParent(transform, false);
        // letterbox
        foreach (int top in new[] { 0, 1 })
        {
            var bar = UIFactory.Panel(top == 1 ? "BarTop" : "BarBottom", canvas.transform, Color.black, false);
            bar.rectTransform.Place(new Vector2(0.5f, top), new Vector2(0.5f, top), Vector2.zero, new Vector2(4000f, 96f));
            bar.rectTransform.anchorMin = new Vector2(0f, top); bar.rectTransform.anchorMax = new Vector2(1f, top);
            bar.rectTransform.sizeDelta = new Vector2(0f, 96f);
        }
        // circuit card, bottom left
        var card = UIFactory.Panel("Card", canvas.transform, new Color(0.04f, 0.05f, 0.1f, 0.84f));
        card.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(60f, 130f), new Vector2(860f, 210f));
        card.rectTransform.pivot = new Vector2(0f, 0f);
        Color[] flag = { new Color(1f, 0.82f, 0.1f), new Color(0.1f, 0.3f, 0.75f), new Color(0.85f, 0.12f, 0.18f) };
        for (int k = 0; k < 3; k++)
        {
            var f = UIFactory.Panel("Flag" + k, card.transform, flag[k], false);
            f.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -k * (k == 0 ? 0f : 1f) * 14f - (k == 2 ? 14f : 0f)), new Vector2(860f, k == 0 ? 14f : 7f));
            f.rectTransform.pivot = new Vector2(0f, 1f);
        }
        string caption = GrandPrix.Active ? $"GRAND PRIX  -  CARRERA {GrandPrix.Race + 1} / {GrandPrix.Races}" : "CARRERA";
        var cap = KWTheme.Caps("Caption", card.transform, caption, 22, KWTheme.Gold, TextAlignmentOptions.Left);
        cap.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -44f), new Vector2(800f, 30f));
        cap.rectTransform.pivot = new Vector2(0f, 0.5f);
        var name = UIFactory.Text("Name", card.transform, track.trackName.ToUpper(), 76, Color.white, TextAlignmentOptions.Left);
        if (KWTheme.Display != null) name.font = KWTheme.Display;      // font first: the outline instances the font material
        name.Outlined(0.2f);
        name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -100f), new Vector2(820f, 90f));
        name.rectTransform.pivot = new Vector2(0f, 0.5f);
        string acts = track.ActNames != null ? string.Join("  >  ", track.ActNames) : "";
        var sub = KWTheme.Caps("Acts", card.transform, acts, 17, new Color(1f, 1f, 1f, 0.82f), TextAlignmentOptions.Left);
        sub.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -152f), new Vector2(820f, 26f));
        sub.rectTransform.pivot = new Vector2(0f, 0.5f);
        var info = KWTheme.Caps("Info", card.transform, $"{path.TotalLength / 1000f:0.0} KM   -   {RaceManager.Instance?.totalLaps ?? KartGameModeManager.Laps} VUELTAS", 20, KWTheme.Gold, TextAlignmentOptions.Left);
        info.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -186f), new Vector2(820f, 28f));
        info.rectTransform.pivot = new Vector2(0f, 0.5f);
        card.rectTransform.anchoredPosition = new Vector2(-900f, 130f);
        card.rectTransform.DOAnchorPosX(60f, 0.55f).SetEase(Ease.OutBack).SetDelay(0.35f).SetUpdate(true);
        if (!Online)
        {
            var rt = KWTheme.Prompt(canvas.transform, KWTheme.Act.Accept, "SALTAR");
            if (rt != null)
            {
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-50f, 120f);
            }
        }
        fade = UIFactory.Panel("Fade", canvas.transform, Color.black, false);
        fade.rectTransform.anchorMin = Vector2.zero; fade.rectTransform.anchorMax = Vector2.one; fade.rectTransform.sizeDelta = Vector2.zero;
        fade.raycastTarget = false;
    }

    void HideHud()
    {
        foreach (var hud in FindObjectsByType<RaceHUD>())
            foreach (var c in hud.GetComponentsInChildren<Canvas>()) if (c.enabled) { c.enabled = false; hidden.Add(c); }
        foreach (var radio in FindObjectsByType<TeamRadio>())
            foreach (var c in radio.GetComponentsInChildren<Canvas>()) if (c.enabled) { c.enabled = false; hidden.Add(c); }
        foreach (var tag in FindObjectsByType<KartNameTag>()) if (tag.gameObject.activeSelf) { tag.gameObject.SetActive(false); hiddenGo.Add(tag.gameObject); }
        foreach (var c in Camera.allCameras) if (c.GetComponent<KartCamera>() != null && c.enabled) { c.enabled = false; hidden.Add(c); }
    }

    void RestoreWorld()
    {
        foreach (var b in hidden) if (b != null) b.enabled = true;
        foreach (var g in hiddenGo) if (g != null) g.SetActive(true);
        hidden.Clear(); hiddenGo.Clear();
        foreach (var kc in FindObjectsByType<KartCamera>()) kc.Snap();      // straight behind the kart, no swoop from the old spot
    }

    void OnDestroy()
    {
        // the SKIP prompt pulses with a looping tween: kill it with the intro (DOTween logged a null target)
        foreach (var t in GetComponentsInChildren<Transform>(true)) t.DOKill();
        if (current == this) { RestoreWorld(); current = null; }
    }
}
