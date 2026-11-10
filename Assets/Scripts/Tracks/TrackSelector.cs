using System.Collections.Generic;
using UnityEngine;

/// Switches the active circuit inside the race scene:
///   0 = the original Oval GP (scene geometry)
///   1.. = ProceduralTrack objects in the scene (built on first use)
/// Swaps the waypoint path, checkpoints, lighting mood, item boxes and boost pads.
public static class TrackSelector
{
    public static int Current { get; private set; }
    /// Half width of the active circuit's road (AI racing lines).
    public static float RoadHalfWidth { get; private set; } = 8f;

    static bool captured;
    static AIWaypointPath ovalPath;
    static CheckpointManager ovalCheckpoints;
    static readonly List<GameObject> ovalRoots = new List<GameObject>();
    static Quaternion sunRot; static Color sunColor; static float sunIntensity;
    static bool fog; static Color fogColor; static FogMode fogMode; static float fogStart, fogEnd;
    static float ambientIntensity = 1f;
    static UnityEngine.Rendering.AmbientMode ambientMode;
    static Color ambSky, ambEquator, ambGround;
    public static Material OriginalSkybox { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { captured = false; Current = 0; ovalRoots.Clear(); }

    /// Test flag -kwwip: also list circuits that are out of the rotation (work in progress, e.g. Guatapé).
    public static bool IncludeWip;

    public static List<ProceduralTrack> Generated()
    {
        var list = new List<ProceduralTrack>(Object.FindObjectsByType<ProceduralTrack>(FindObjectsInactive.Include));
        if (!IncludeWip) list.RemoveAll(t => !t.inRotation);
        list.Sort((a, b) => a.cupOrder != b.cupOrder ? a.cupOrder.CompareTo(b.cupOrder) : string.CompareOrdinal(a.trackName, b.trackName));
        return list;
    }

    public static int Count => 1 + Generated().Count;

    public static string NameOf(int index)
    {
        if (index <= 0) return "Oval GP";
        var g = Generated();
        return index - 1 < g.Count ? g[index - 1].trackName : "Oval GP";
    }

    static void Capture()
    {
        if (captured) return;
        captured = true;
        foreach (var p in Object.FindObjectsByType<AIWaypointPath>(FindObjectsInactive.Include))
            if (p.GetComponentInParent<ProceduralTrack>(true) == null) { ovalPath = p; break; }
        foreach (var c in Object.FindObjectsByType<CheckpointManager>(FindObjectsInactive.Include))
            if (c.GetComponentInParent<ProceduralTrack>(true) == null) { ovalCheckpoints = c; break; }
        foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name.StartsWith("oval_")) ovalRoots.Add(go);

        var sun = RenderSettings.sun != null ? RenderSettings.sun : Object.FindAnyObjectByType<Light>();
        if (sun != null) { sunRot = sun.transform.rotation; sunColor = sun.color; sunIntensity = sun.intensity; }
        fog = RenderSettings.fog; fogColor = RenderSettings.fogColor; fogMode = RenderSettings.fogMode;
        fogStart = RenderSettings.fogStartDistance; fogEnd = RenderSettings.fogEndDistance;
        OriginalSkybox = RenderSettings.skybox;
        ambientIntensity = RenderSettings.ambientIntensity;
        ambientMode = RenderSettings.ambientMode;
        ambSky = RenderSettings.ambientSkyColor; ambEquator = RenderSettings.ambientEquatorColor; ambGround = RenderSettings.ambientGroundColor;
    }

    /// Index of a generated track by cup position (0-based) → selector index.
    public static int IndexOfGenerated(int cupPosition) => 1 + Mathf.Clamp(cupPosition, 0, Mathf.Max(0, Generated().Count - 1));
    public static int GeneratedCount => Generated().Count;

    /// Menu browsing: remembers the circuit without building it (a Colombian world is heavy).
    public static int Previewed { get; private set; } = -1;
    public static void Preview(int index) => Previewed = index;
    public static ProceduralTrack Track(int index)
    {
        var g = Generated();
        return index > 0 && index - 1 < g.Count ? g[index - 1] : null;
    }
    /// The circuit is built and active (a race can start on it without Apply).
    public static bool IsReady(int index) { var t = Track(index); return Current == index && (t == null || t.IsBuilt); }

    public static ProceduralTrack Active => Current > 0 && Current - 1 < Generated().Count ? Generated()[Current - 1] : null;

    public static void Apply(int index)
    {
        Capture();
        var generated = Generated();
        index = Mathf.Clamp(index, 0, generated.Count);
        Current = index;

        ProceduralTrack active = index > 0 ? generated[index - 1] : null;
        RoadHalfWidth = active != null ? active.roadHalfWidth : 8f;
        foreach (var t in generated)
            if (t != active && t.IsBuilt) { if (t.Biome) t.Unbuild(); else t.gameObject.SetActive(false); }

        bool oval = active == null;
        foreach (var go in ovalRoots) if (go != null) go.SetActive(oval);
        if (ovalPath != null) ovalPath.gameObject.SetActive(oval);
        if (ovalCheckpoints != null) ovalCheckpoints.gameObject.SetActive(oval);

        if (oval)
        {
            AIWaypointPath.Instance = ovalPath;
            CheckpointManager.Instance = ovalCheckpoints;
            RestoreMood();
            ItemBoxSpawner.BoostPadFractions = new[] { 0.04f, 0.5f };
            PitLane.Current = null;                      // the original oval has no pit lane
            KartRescue.SetBounds(26f, false, Vector3.zero, Vector3.zero);
            KartRescue.Holes = null;
        }
        else
        {
            active.Build();
            if (active.Biome) active.Prewarm();       // upload the kit textures now, not on the first look
            AIWaypointPath.Instance = active.Path;
            CheckpointManager.Instance = active.Checkpoints;
            active.ApplyMood();
            ItemBoxSpawner.BoostPadFractions = active.boostPadFractions;
            PitLane.Current = active.Pit;
            KartRescue.SetBounds(active.DriveHalfWidth, active.HasShortcut, active.ShortcutStart, active.ShortcutEnd);
            KartRescue.Holes = active.HoleRanges;
        }
        VehicleController.TyreWearEnabled = PitLane.Current != null;

        RaceManager.Instance?.OnTrackChanged();
    }

    static void RestoreMood()
    {
        var sun = RenderSettings.sun != null ? RenderSettings.sun : Object.FindAnyObjectByType<Light>();
        if (sun != null) { sun.transform.rotation = sunRot; sun.color = sunColor; sun.intensity = sunIntensity; }
        RenderSettings.fog = fog; RenderSettings.fogColor = fogColor; RenderSettings.fogMode = fogMode;
        RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd;
        if (OriginalSkybox != null) RenderSettings.skybox = OriginalSkybox;
        RenderSettings.ambientIntensity = ambientIntensity;
        // Oval: same build-safe gradient ambient (the skybox ambient probe is black in builds)
        DynamicGI.UpdateEnvironment();
        ProceduralTrack.SetAmbient(new Color(0.62f, 0.68f, 0.78f), new Color(0.55f, 0.55f, 0.52f), new Color(0.28f, 0.27f, 0.24f));
    }
}
