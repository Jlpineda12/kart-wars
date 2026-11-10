using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// Winners cinematic (Oct 2026, v2 Oct 30), shown before the results board.
///  • The PODIUM is the user's Blender model (Resources/Podium_Cinematics/Podium_Cinematic_Stage: gold /
///    silver / bronze steps, Colombian tricolour arch, confetti cannons; steps from its Socket_Winner_*).
///  • The DRIVERS (their PEAK pilots) stand on the steps; a MEDAL (Medal_01_Gold / 02_Silver / 03_Bronze)
///    drops onto each one, 3rd → 2nd → 1st, and they cheer.
///  • Last race of a GRAND PRIX: the order is the championship (points), and the champion lifts the
///    3D COPA COLOMBIA (Resources/Items/Trophy_Championship, Blender/kw_trophy_and_crew_props.py).
///  • CONSTRUCTORS: both drivers of each team share a step.
/// ~8 s (10 s for the championship), A / Cross / Enter / Space skips. The real karts are hidden meanwhile.
public class WinnerCinematic : MonoBehaviour
{
    public const float Duration = 8f, ChampionDuration = 10.5f;
    public static bool Playing => current != null;
    static WinnerCinematic current;

    class Entry
    {
        public string title, sub; public Color color;
        public readonly List<VehicleController> karts = new List<VehicleController>();
        public readonly List<PeakPilot> pilots = new List<PeakPilot>();
    }

    readonly List<Renderer> hiddenR = new List<Renderer>();
    readonly List<Canvas> hiddenC = new List<Canvas>();
    readonly List<Camera> hiddenCam = new List<Camera>();
    readonly List<GameObject> hiddenGo = new List<GameObject>();
    Action done;
    bool skip;
    Transform trophy, trophyHead;
    float trophyScale;

    public static void Play(RaceManager rm, Action onDone)
    {
        if (current != null || rm == null) { onDone?.Invoke(); return; }
        bool champion = GrandPrix.Active && GrandPrix.IsLastRace;
        var entries = BuildEntries(rm, champion);
        if (entries.Count == 0 || AIWaypointPath.Get() == null) { onDone?.Invoke(); return; }
        current = new GameObject("WinnerCinematic").AddComponent<WinnerCinematic>();
        current.done = onDone;
        current.StartCoroutine(current.Run(rm, entries, champion));
    }

    static List<Entry> BuildEntries(RaceManager rm, bool champion)
    {
        var list = new List<Entry>();
        if (Teams.HasRoles)
        {
            var results = Constructors.Results(rm);
            if (champion)
            {
                Constructors.ScoreCup(results);                  // once per race (also called by the results board)
                var cup = new List<KeyValuePair<int, int>>(Constructors.Cup);
                cup.Sort((a, b) => b.Value.CompareTo(a.Value));
                foreach (var kv in cup)
                {
                    if (list.Count == 3) break;
                    var e = new Entry { title = Teams.NameOf(kv.Key), color = Teams.ColorOf(kv.Key), sub = kv.Value + " PTS" };
                    foreach (var r in results) if (r.team == kv.Key) { if (r.lead != null) e.karts.Add(r.lead); if (r.wing != null) e.karts.Add(r.wing); }
                    list.Add(e);
                }
                return list;
            }
            foreach (var r in results)
            {
                if (list.Count == 3) break;
                var e = new Entry { title = Teams.NameOf(r.team), color = Teams.ColorOf(r.team) };
                if (r.lead != null) e.karts.Add(r.lead);
                if (r.wing != null) e.karts.Add(r.wing);
                e.sub = string.Join("  +  ", e.karts.ConvertAll(k => KartIdentity.For(k).displayName.ToUpper()));
                list.Add(e);
            }
            return list;
        }
        if (champion)
        {
            GrandPrix.Score(rm.Standings);                       // idempotent: the GP board scores it too
            foreach (var kv in GrandPrix.Ranking())
            {
                if (list.Count == 3) break;
                VehicleController kart = null;
                foreach (var id in KartIdentity.All) if (id != null && id.displayName == kv.Key) { kart = id.Vehicle; break; }
                var e = new Entry { title = kv.Key.ToUpper(), color = kart != null ? KartIdentity.For(kart).color : Color.white, sub = kv.Value + " PTS" };
                if (kart != null) e.karts.Add(kart);
                list.Add(e);
            }
            return list;
        }
        foreach (var k in rm.Standings)
        {
            if (list.Count == 3) break;
            if (k == null || RelayRace.IsBenched(k)) continue;
            var id = KartIdentity.For(k);
            var lt = rm.GetLap(k);
            var e = new Entry { title = id.displayName.ToUpper(), color = id.color,
                                sub = lt != null && lt.finished ? UIFactory.FormatTime(lt.finishTime) : "" };
            e.karts.Add(k);
            list.Add(e);
        }
        return list;
    }

    IEnumerator Run(RaceManager rm, List<Entry> entries, bool champion)
    {
        var path = AIWaypointPath.Get();
        float d = rm.FinishLineDistance + 14f;
        Vector3 centre = path.GetPointAtDistance(d);
        Vector3 fwd = path.GetTangentAtDistance(d); fwd.y = 0f; fwd.Normalize();
        if (Physics.Raycast(centre + Vector3.up * 8f, Vector3.down, out RaycastHit g, 30f, ~(1 << 6), QueryTriggerInteraction.Ignore)) centre = g.point;
        // The podium faces back down the straight (the camera stands there = stage +Z)
        Quaternion face = Quaternion.LookRotation(-fwd);
        var stage = new GameObject("Podium").transform;
        stage.SetParent(transform, false);
        stage.SetPositionAndRotation(centre, face);

        bool pairs = Teams.HasRoles;
        float duration = champion ? ChampionDuration : Duration;
        Color[] medalCol = { new Color(1f, 0.78f, 0.2f), new Color(0.8f, 0.84f, 0.9f), new Color(0.85f, 0.5f, 0.25f) };

        // ── Podium: the Blender stage (fallback: three blocks) ──
        Vector3[] steps = BuildStage(stage, pairs ? 1.3f : 1.1f, medalCol);
        float pilotH = pairs ? 1.7f : 2f;

        // ── Drivers on the steps ──
        for (int i = 0; i < entries.Count && i < 3; i++)
        {
            var e = entries[i];
            for (int k = 0; k < e.karts.Count; k++)
            {
                float off = e.karts.Count > 1 ? (k == 0 ? -0.62f : 0.62f) * (pairs ? 1.3f : 1.1f) : 0f;
                var p = Pilot(e.karts[k], stage, steps[i] + Vector3.right * off, pilotH);
                if (p != null) e.pilots.Add(p);
            }
        }
        HideWorld();

        // Camera
        var camGo = new GameObject("PodiumCam");
        camGo.transform.SetParent(transform, false);
        var cam = camGo.AddComponent<Camera>();
        cam.depth = 90; cam.fieldOfView = 40f; cam.nearClipPlane = 0.2f; cam.farClipPlane = 1500f;
        camGo.AddComponent<AudioListener>().enabled = FindAnyObjectByType<AudioListener>() == null;

        // Overlay
        var canvas = UIFactory.CreateCanvas("PodiumUI", 70);
        canvas.transform.SetParent(transform, false);
        string head = champion ? (pairs ? "CONSTRUCTORS CHAMPIONS" : "CHAMPION") : pairs ? "CONSTRUCTORS WINNERS" : "WINNER";
        var title = UIFactory.Text("Title", canvas.transform, head, 96, KWTheme.Gold);
        if (KWTheme.Display != null) title.font = KWTheme.Display;      // font first: the outline instances the font material
        title.Outlined(0.25f);
        title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1600f, 130f));
        var winner = UIFactory.Text("Name", canvas.transform, entries[0].title, 64, entries[0].color).Outlined(0.25f);
        winner.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -165f), new Vector2(1600f, 80f));
        if (champion)
        {
            var cupName = KWTheme.Caps("Cup", canvas.transform, "COPA COLOMBIA  -  GRAND PRIX", 26, Color.white, TextAlignmentOptions.Center);
            cupName.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -232f), new Vector2(1600f, 36f));
        }
        var plates = new List<RectTransform>();
        for (int i = 0; i < entries.Count; i++)
        {
            var plate = UIFactory.Panel("Plate" + i, canvas.transform, new Color(0.04f, 0.05f, 0.1f, 0.82f));
            float x = i == 0 ? 0f : i == 1 ? -560f : 560f;
            plate.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 60f), new Vector2(520f, 120f));
            var stripe = UIFactory.Panel("Stripe", plate.transform, entries[i].color, false);
            stripe.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(12f, 120f));
            var pos = UIFactory.Text("Pos", plate.transform, (i + 1) + (i == 0 ? "ST" : i == 1 ? "ND" : "RD"), 52, medalCol[i]);
            pos.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(110f, 100f));
            var nm = UIFactory.Text("Name", plate.transform, entries[i].title, 36, Color.white, TextAlignmentOptions.Left);
            nm.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(140f, 18f), new Vector2(370f, 50f));
            nm.enableAutoSizing = true; nm.fontSizeMin = 18f; nm.fontSizeMax = 36f;
            var sb = UIFactory.Text("Sub", plate.transform, entries[i].sub, 22, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.Left, false);
            sb.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(140f, -26f), new Vector2(370f, 34f));
            sb.enableAutoSizing = true; sb.fontSizeMin = 14f; sb.fontSizeMax = 22f;
            plate.rectTransform.localScale = Vector3.zero;
            plates.Add(plate.rectTransform);
        }
        var hint = UIFactory.Text("Skip", canvas.transform, "A / ENTER  -  SKIP", 20, new Color(1f, 1f, 1f, 0.5f));
        hint.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 16f), new Vector2(360f, 30f));
        title.transform.localScale = Vector3.one * 2.2f; title.alpha = 0f;
        winner.alpha = 0f;

        Sfx.Play("Finish", 0.9f);
        float t = 0f, confetti = 0f;
        float[] medalAt = { 3.1f, 2.4f, 1.7f };                   // 3rd, 2nd, then the winner
        var medalDone = new bool[3];
        float trophyAt = 5.2f; bool trophyShown = false;
        Vector3 lookAt = stage.TransformPoint(steps[0] + Vector3.up * pilotH * 0.62f);
        while (t < duration && !skip)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (duration - 1.5f)));
            // Sweep: high and wide on the right → low and close in front of the winner (closer for the trophy)
            float yaw = Mathf.Lerp(46f, -10f, u);
            float far = pairs ? 28f : 22f, near = champion ? (pairs ? 8.5f : 6.5f) : (pairs ? 10.5f : 8.5f);
            float dist = Mathf.Lerp(far, near, u);
            float height = Mathf.Lerp(9f, 2.6f, u);
            Vector3 camPos = stage.position + Quaternion.Euler(0f, stage.eulerAngles.y + 180f + yaw, 0f) * Vector3.forward * -dist + Vector3.up * height;
            camGo.transform.position = camPos;
            camGo.transform.rotation = Quaternion.LookRotation(lookAt + Vector3.up * Mathf.Lerp(-0.6f, champion && t > trophyAt ? 0.5f : 0f, u) - camPos);

            if (t > 0.35f && title.alpha <= 0f) { title.alpha = 1f; title.transform.DOScale(1f, 0.45f).SetEase(Ease.OutBack).SetUpdate(true); }
            if (t > 0.9f && winner.alpha <= 0f) { winner.DOFade(1f, 0.4f).SetUpdate(true); }
            // Plates and medals: 3rd, 2nd, then the winner
            for (int i = entries.Count - 1; i >= 0; i--)
                if (t > medalAt[i] && !medalDone[i])
                {
                    medalDone[i] = true;
                    plates[i].DOScale(1f, 0.35f).SetEase(Ease.OutBack).SetUpdate(true);
                    Sfx.Play("RouletteTick", 1f);
                    foreach (var p in entries[i].pilots) DropMedal(p, i);
                    if (i == 0) Sfx.Play("BoostPad", 0.8f);
                }
            if (champion && !trophyShown && t > trophyAt && entries[0].pilots.Count > 0)
            {
                trophyShown = true;
                ShowTrophy(entries[0].pilots[0]);
                Sfx.Play("Finish", 0.7f);
                KartVFX.WorldBurst(lookAt + Vector3.up * 1.2f, 140, true, 11f);
            }
            confetti -= Time.unscaledDeltaTime;
            if (confetti <= 0f && t > 0.6f)
            {
                confetti = 0.5f;
                // from the two confetti cannons at the sides of the podium, plus some over the winner
                float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                KartVFX.WorldBurst(stage.TransformPoint(new Vector3(side * 4.2f, 2.2f, 1.2f)), 60, true, 9f);
                KartVFX.WorldBurst(lookAt + new Vector3(UnityEngine.Random.Range(-3f, 3f), UnityEngine.Random.Range(2f, 4f), 0f), 40, true, 8f);
            }
            if (t > 1.2f && SkipPressed()) skip = true;
            yield return null;
        }

        RestoreWorld();
        current = null;
        var cb = done;
        Destroy(gameObject);
        cb?.Invoke();
    }

    /// Instantiates the podium model on the stage and returns the three step tops (stage space,
    /// 1st / 2nd / 3rd). The model is re-centred on its own bounds (the Blender export keeps an offset).
    Vector3[] BuildStage(Transform stage, float scale, Color[] medalCol)
    {
        var prefab = Resources.Load<GameObject>("Podium_Cinematics/Podium_Cinematic_Stage");
        var steps = new Vector3[3];
        if (prefab != null)
        {
            var holder = new GameObject("Stage").transform;
            holder.SetParent(stage, false);
            holder.localScale = Vector3.one * scale;
            var inst = Instantiate(prefab, holder, false);
            foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var b = Bounds(inst);
            Vector3 shift = stage.position - new Vector3(b.center.x, b.min.y, b.center.z);
            inst.transform.position += shift;
            string[] sockets = { "Socket_Winner_1st", "Socket_Winner_2nd", "Socket_Winner_3rd" };
            bool ok = true;
            for (int i = 0; i < 3; i++)
            {
                var s = Find(inst.transform, sockets[i]);
                if (s == null) { ok = false; break; }
                steps[i] = stage.InverseTransformPoint(s.position);
            }
            // The empties ignore the baked axis change of the FBX export: the step height comes out in z
            // (Blender Z) and y is ~0. Take whichever axis carries it; the steps sit on the centre line.
            if (ok) for (int i = 0; i < 3; i++) steps[i] = new Vector3(steps[i].x, Mathf.Max(steps[i].y, Mathf.Abs(steps[i].z)), 0f);
            if (ok)
            {
                // Seen from its front the 2nd step is on the left. The camera stands at stage +Z looking
                // along -Z (its left = stage +X): if 2nd ended up on -X the front faces away → turn it round.
                if (steps[1].x < steps[2].x)
                {
                    holder.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    for (int i = 0; i < 3; i++) steps[i] = new Vector3(-steps[i].x, steps[i].y, -steps[i].z);
                }
                return steps;
            }
            Destroy(holder.gameObject);
        }
        // Fallback: three coloured blocks
        float[] heights = { 1.6f, 1.05f, 0.7f };
        float w = 3.4f * scale;
        float[] xs = { 0f, w, -w };
        for (int i = 0; i < 3; i++)
        {
            Block(stage, new Vector3(xs[i], heights[i] * 0.5f, 0f), new Vector3(w - 0.15f, heights[i], 3.4f), medalCol[i]);
            steps[i] = new Vector3(xs[i], heights[i], 0f);
        }
        return steps;
    }

    static Bounds Bounds(GameObject go)
    {
        var b = new Bounds(go.transform.position, Vector3.zero); bool first = true;
        foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        return b;
    }

    static Transform Find(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name || t.name.EndsWith(name)) return t;
        return null;
    }

    /// The kart's PEAK pilot, standing on the step (stage space position), facing the camera.
    static PeakPilot Pilot(VehicleController k, Transform stage, Vector3 localPos, float height)
    {
        int index = 0;
        if (k != null)
        {
            var seated = k.GetComponentInChildren<PeakPilot>(true);
            if (seated != null && seated.index >= 0) index = seated.index;
        }
        var p = PeakPilot.Spawn(index, stage, "Idle");
        if (p == null) return null;
        p.transform.localPosition = localPos;
        p.transform.localRotation = Quaternion.identity;       // stage +Z = towards the camera
        var b = Bounds(p.gameObject);
        float h = Mathf.Max(0.1f, b.size.y);
        p.transform.localScale = Vector3.one * (height / h);
        foreach (var r in p.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return p;
    }

    /// The medal falls from above onto the driver's chest and stays there (parented to the chest bone).
    void DropMedal(PeakPilot p, int place)
    {
        if (p == null) return;
        string[] names = { "Medal_01_Gold", "Medal_02_Silver", "Medal_03_Bronze" };
        var prefab = Resources.Load<GameObject>("Podium_Cinematics/" + names[place]);
        Transform neck = Find(p.transform, "Neck"), chest = Find(p.transform, "Chest"), root = Find(p.transform, "Root");
        if (prefab == null || neck == null || chest == null || root == null) { p.Play(place == 0 ? "Cheer" : "Wave", 0.2f); return; }
        float unit = Mathf.Max(0.05f, (neck.position.y - root.position.y) / 0.51f);       // rig metre → world
        var medal = new GameObject("Medal").transform;
        var inst = Instantiate(prefab, medal, false);
        var b = Bounds(inst);
        // pivot = top of the ribbon (the collar)
        inst.transform.position += medal.position - new Vector3(b.center.x, b.max.y, b.center.z);
        float s = 0.34f * unit / Mathf.Max(0.01f, b.size.y);
        medal.localScale = Vector3.one * s;
        Vector3 fwd = p.transform.forward;
        Vector3 target = neck.position + fwd * 0.15f * unit + Vector3.up * 0.02f * unit;
        medal.rotation = p.transform.rotation;
        medal.position = target + Vector3.up * 2.5f * unit;
        medal.SetParent(transform, true);
        medal.DOMove(target, 0.45f).SetEase(Ease.OutBounce).SetUpdate(true).OnComplete(() =>
        {
            if (chest == null) return;
            medal.SetParent(chest, true);
            KartVFX.WorldBurst(target, 24, true, 4f);
            p.Play("Cheer", 0.2f);
        });
        medal.DOLocalRotate(new Vector3(0f, 360f, 0f), 0.45f, RotateMode.LocalAxisAdd).SetUpdate(true);
    }

    /// GP champion: the Copa Colombia appears with a flash and is lifted above the head.
    void ShowTrophy(PeakPilot p)
    {
        var prefab = Resources.Load<GameObject>("Items/Trophy_Championship");
        if (prefab == null || p == null) return;
        Transform neck = Find(p.transform, "Neck"), root = Find(p.transform, "Root");
        trophyHead = Find(p.transform, "Head");
        float unit = neck != null && root != null ? Mathf.Max(0.05f, (neck.position.y - root.position.y) / 0.51f) : 1f;
        trophy = Instantiate(prefab, transform).transform;
        trophy.rotation = p.transform.rotation;
        var b = Bounds(trophy.gameObject);
        trophyScale = 0.62f * unit / Mathf.Max(0.01f, b.size.y);
        trophy.localScale = Vector3.zero;
        trophy.DOScale(trophyScale, 0.5f).SetEase(Ease.OutBack).SetUpdate(true);
        p.Play("Cheer", 0.15f);
        trophyUnit = unit; trophyOwner = p.transform;
    }

    float trophyUnit; Transform trophyOwner;

    void LateUpdate()
    {
        if (trophy == null || trophyOwner == null) return;
        // raised above the head (the big PEAK head sits between the hands of the Cheer pose)
        Vector3 top = trophyHead != null ? trophyHead.position + Vector3.up * 0.46f * trophyUnit : trophyOwner.position + Vector3.up * 1.05f * trophyUnit;
        trophy.position = top + Vector3.up * (0.04f + 0.03f * Mathf.Sin(Time.unscaledTime * 5f)) * trophyUnit;
        trophy.rotation = trophyOwner.rotation * Quaternion.Euler(0f, Mathf.Sin(Time.unscaledTime * 1.6f) * 12f, 0f);
    }

    static bool SkipPressed()
    {
        var kb = Keyboard.current;
        if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) return true;
        foreach (var pad in Gamepad.all) if (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame) return true;
        return false;
    }

    static Transform Block(Transform parent, Vector3 localPos, Vector3 size, Color c)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Metallic", 0.7f); m.SetFloat("_Smoothness", 0.7f);
        m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 0.25f);
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go.transform;
    }

    void HideWorld()
    {
        foreach (var v in VehicleController.All)
        {
            if (v == null) continue;
            var root = v.transform.parent != null ? v.transform.parent : v.transform;
            foreach (var r in root.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hiddenR.Add(r); }
        }
        foreach (var radio in FindObjectsByType<TeamRadio>())
            foreach (var c in radio.GetComponentsInChildren<Canvas>()) if (c.enabled) { c.enabled = false; hiddenC.Add(c); }
        foreach (var tag in FindObjectsByType<KartNameTag>()) if (tag.gameObject.activeSelf) { tag.gameObject.SetActive(false); hiddenGo.Add(tag.gameObject); }
        foreach (var hud in FindObjectsByType<RaceHUD>())
            foreach (var c in hud.GetComponentsInChildren<Canvas>()) if (c.enabled) { c.enabled = false; hiddenC.Add(c); }
        foreach (var c in Camera.allCameras) if (c.GetComponent<KartCamera>() != null && c.enabled) { c.enabled = false; hiddenCam.Add(c); }
    }

    void RestoreWorld()
    {
        foreach (var r in hiddenR) if (r != null) r.enabled = true;
        foreach (var g in hiddenGo) if (g != null) g.SetActive(true);
        foreach (var c in hiddenC) if (c != null) c.enabled = true;
        foreach (var c in hiddenCam) if (c != null) c.enabled = true;
        hiddenR.Clear(); hiddenGo.Clear(); hiddenC.Clear(); hiddenCam.Clear();
    }

    void OnDestroy()
    {
        if (current == this) { RestoreWorld(); current = null; }
    }

    /// Back to the menu in the middle of it: stop without the results.
    public static void Cancel()
    {
        if (current == null) return;
        current.done = null;
        Destroy(current.gameObject);
    }
}
