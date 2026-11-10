using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Runtime controller, KartRescue hole registrar, camera-weather tracker, and Mario Kart "Living Circuit"
/// animator for the 10 Colombian Regional Biome Scenes (`Assets/Scenes/Colombia_10_Mapas/Mapa_01..Mapa_10.unity`).
/// Zero edits to existing gameplay scripts: integrates natively with TrackSelector (Track 0 = scene circuit),
/// RaceManager, AIWaypointPath, CheckpointManager, ItemBoxSpawner, BoostPad, TrackHazard, KartRescue & AmbientFX.
/// </summary>
[DefaultExecutionOrder(-500)]
public class ColombiaBiomeSceneController : MonoBehaviour
{
    [Serializable]
    public struct HazardBinding
    {
        public TrackHazard hazard;
        public Transform movingPart;
        public Vector3 lateralAxis;
    }

    [Header("Biome Identity")]
    public int mapIndex = 1;
    public string mapId = "M01";
    public string mapTitle = "Guatapé & Piedra del Peñol";
    public TrackTheme ambientTheme = TrackTheme.Beach;

    [Header("Atmosphere & 4K Colombian Skybox")]
    public Material skyboxMaterial;
    public Vector3 sunEuler = new Vector3(26f, 215f, 0f);
    public Color sunColor = new Color(1.0f, 0.95f, 0.86f);
    public float sunIntensity = 1.32f;

    public Color fogColor = new Color(0.72f, 0.84f, 0.96f);
    public float fogStart = 135f;
    public float fogEnd = 920f;

    public Color ambientSky = new Color(0.64f, 0.76f, 0.96f);
    public Color ambientEquator = new Color(0.68f, 0.68f, 0.72f);
    public Color ambientGround = new Color(0.42f, 0.38f, 0.44f);

    [Header("Track Bounds, Chasm Jumps & Weather")]
    public float roadHalfWidth = 9.5f;
    public float driveHalfWidth = 28f;
    public float[] boostPadFractions = { 0.05f, 0.27f, 0.52f, 0.78f };
    public List<Vector2> jumpHoleRanges = new List<Vector2>();
    public List<HazardBinding> dynamicHazards = new List<HazardBinding>();
    public Transform cameraWeatherRig;

    int appliedTrack = -999;

    void Awake()
    {
        // Nov 2026: the 10 maps now live in the race scene as full Kart Wars circuits (menu, Grand Prix,
        // online, pits, saltarinas: ProceduralTrack.Biome.cs). Playing one of these old Mapa_XX scenes
        // opens the game on the new version of the same map instead.
        if (redirect && SceneManager.GetActiveScene().buildIndex != 0 && SceneUtilityHasMain())
        {
            KartGameModeManager.TrackIndex = mapIndex;
            var rm = FindAnyObjectByType<RaceManager>();
            if (rm != null) DestroyImmediate(rm.gameObject);          // no game bootstrap in this scene
            SceneManager.sceneLoaded += OnMainLoaded;
            SceneManager.LoadScene(0);
            enabled = false;
            return;
        }

        // Default directly to Track 0 (the pre-built full 3D Colombian Biome Circuit in this scene!)
        KartGameModeManager.TrackIndex = 0;

        // Wire runtime Rigidbody movers for Blender Mario Kart dynamic hazards (Thwomps, Sweepers, Minecarts)
        if (dynamicHazards != null)
        {
            for (int i = 0; i < dynamicHazards.Count; i++)
            {
                var hb = dynamicHazards[i];
                if (hb.hazard != null && hb.movingPart != null)
                    hb.hazard.SetMover(hb.movingPart, hb.lateralAxis.sqrMagnitude > 0.01f ? hb.lateralAxis.normalized : Vector3.right);
            }
        }

        ApplyBiomeAtmosphere();
    }

    [Tooltip("Play this old scene = open the race scene on the new version of the map")]
    public bool redirect = true;

    static bool SceneUtilityHasMain() => SceneManager.sceneCountInBuildSettings > 0;

    static void OnMainLoaded(Scene s, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= OnMainLoaded;
        if (KartGameModeManager.Instance == null && FindAnyObjectByType<RaceManager>() != null)
            new GameObject("KartGameModeManager").AddComponent<KartGameModeManager>();
    }

    void Start()
    {
        if (!enabled) return;
        ApplyBiomeAtmosphere();
        if (TrackSelector.Current == 0)
        {
            KartRescue.SetBounds(driveHalfWidth, false, Vector3.zero, Vector3.zero);
            KartRescue.Holes = (jumpHoleRanges != null && jumpHoleRanges.Count > 0) ? new List<Vector2>(jumpHoleRanges) : null;
            ItemBoxSpawner.BoostPadFractions = boostPadFractions;
            ItemBoxSpawner.Rebuild();
        }

        var amb = GetComponent<AmbientFX>();
        if (amb == null) amb = gameObject.AddComponent<AmbientFX>();
        amb.Configure(ambientTheme);

        // Increase camera far clip plane so the 360-degree Biome Mountain Cordillera Horizon is never clipped!
        foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Include))
        {
            if (cam.farClipPlane < 2400f)
                cam.farClipPlane = 2600f;
        }
    }

    void LateUpdate()
    {
        // Re-assert our 4K Colombian Skybox, atmospheric mountain fog & jump hole rescue ranges whenever Track 0 is active
        if (TrackSelector.Current == 0 && appliedTrack != 0)
        {
            appliedTrack = 0;
            ApplyBiomeAtmosphere();
            KartRescue.SetBounds(driveHalfWidth, false, Vector3.zero, Vector3.zero);
            KartRescue.Holes = (jumpHoleRanges != null && jumpHoleRanges.Count > 0) ? new List<Vector2>(jumpHoleRanges) : null;
        }
        else if (TrackSelector.Current != 0)
        {
            appliedTrack = TrackSelector.Current;
        }

        // Keep ambient weather particles (snowflakes, volcanic ash, embers, flower petals, mist) surrounding active camera!
        if (cameraWeatherRig != null)
        {
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 target = cam.transform.position + cam.transform.forward * 14f + Vector3.up * 8f;
                cameraWeatherRig.position = Vector3.Lerp(cameraWeatherRig.position, target, Mathf.Clamp01(Time.deltaTime * 6f));
            }
        }
    }

    public void ApplyBiomeAtmosphere()
    {
        var sun = RenderSettings.sun != null ? RenderSettings.sun : FindAnyObjectByType<Light>();
        if (sun != null && sun.type == LightType.Directional)
        {
            sun.transform.rotation = Quaternion.Euler(sunEuler);
            sun.color = sunColor;
            sun.intensity = sunIntensity;
        }

        if (skyboxMaterial != null)
            RenderSettings.skybox = skyboxMaterial;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogStartDistance = fogStart;
        RenderSettings.fogEndDistance = fogEnd;

        ProceduralTrack.SetAmbient(ambientSky, ambientEquator, ambientGround);
    }
}

/// <summary>
/// Lightweight procedural Mario Kart animation driver for sky balloons (bobbing + circular/elliptical spline),
/// drifting volumetric clouds, TV blimps, Toucan-Lakitu drones, spinning El Dorado coins, crystal item shrines,
/// bouncing inflatable mascots, pulsing Picó sound-systems, swinging tumbaga pendulums, and scrolling water/lava UVs.
/// </summary>
public class MarioKartAliveAnimator : MonoBehaviour
{
    public enum AnimKind
    {
        SkyBalloon,
        SkyBalloonSpline,
        DriftCloud,
        SkyBlimp,
        LakituDrone,
        SpinCoinOrBox,
        CheeringMascot,
        PicoBassPulse,
        PendulumSwing,
        ThwompBob,
        WaterOrLavaFlowUV
    }

    public AnimKind kind = AnimKind.SkyBalloon;
    public float speed = 1.0f;
    public float amplitude = 1.8f;
    public float phase = 0f;
    public float orbitRadius = 32f;
    public Vector2 uvScrollSpeed = new Vector2(0.0f, -0.18f);

    Vector3 startLocalPos;
    Quaternion startLocalRot;
    Vector3 startLocalScale;
    Material instancedFlowMat;

    void Start()
    {
        startLocalPos = transform.localPosition;
        startLocalRot = transform.localRotation;
        startLocalScale = transform.localScale;

        if (kind == AnimKind.WaterOrLavaFlowUV)
        {
            var r = GetComponentInChildren<Renderer>();
            if (r != null && r.sharedMaterial != null)
            {
                instancedFlowMat = new Material(r.sharedMaterial);
                r.sharedMaterial = instancedFlowMat;
            }
        }
    }

    void OnDestroy()
    {
        if (instancedFlowMat != null)
            Destroy(instancedFlowMat);
    }

    void Update()
    {
        float t = Time.time * speed + phase;
        switch (kind)
        {
            case AnimKind.SkyBalloon:
                transform.localPosition = startLocalPos + new Vector3(
                    Mathf.Sin(t * 0.35f) * (amplitude * 0.8f),
                    Mathf.Sin(t * 0.75f) * amplitude,
                    Mathf.Cos(t * 0.28f) * (amplitude * 0.8f));
                transform.localRotation = startLocalRot * Quaternion.Euler(
                    Mathf.Sin(t * 0.6f) * 2.5f,
                    Mathf.Sin(t * 0.22f) * 18f,
                    Mathf.Cos(t * 0.55f) * 2.5f);
                break;

            case AnimKind.SkyBalloonSpline:
                // Slow circular/elliptical sky spline + gentle Mathf.Sin vertical thermal bob!
                float bAng = t * 0.11f;
                Vector3 bOff = new Vector3(
                    Mathf.Cos(bAng) * orbitRadius,
                    Mathf.Sin(t * 0.85f) * amplitude,
                    Mathf.Sin(bAng) * (orbitRadius * 0.78f));
                transform.localPosition = startLocalPos + bOff;
                transform.localRotation = startLocalRot * Quaternion.Euler(
                    Mathf.Sin(t * 0.55f) * 3.0f,
                    (bAng * Mathf.Rad2Deg) * 0.35f,
                    Mathf.Cos(t * 0.50f) * 3.0f);
                break;

            case AnimKind.DriftCloud:
                // Low-lying volumetric cloud bank drifting lazily across mountains, passes & crater rims!
                float cAng = t * 0.06f;
                transform.localPosition = startLocalPos + new Vector3(
                    Mathf.Sin(cAng) * orbitRadius,
                    Mathf.Sin(t * 0.45f) * (amplitude * 0.45f),
                    Mathf.Cos(cAng * 0.8f) * (orbitRadius * 0.55f));
                float breathe = 1f + Mathf.Sin(t * 0.6f) * 0.035f;
                transform.localScale = new Vector3(startLocalScale.x * breathe, startLocalScale.y, startLocalScale.z * breathe);
                break;

            case AnimKind.SkyBlimp:
                float ang = t * 0.16f;
                Vector3 offset = new Vector3(Mathf.Cos(ang) * orbitRadius, Mathf.Sin(t * 0.6f) * 2.2f, Mathf.Sin(ang) * orbitRadius);
                Vector3 tangent = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                transform.localPosition = startLocalPos + offset;
                if (tangent.sqrMagnitude > 0.001f)
                    transform.localRotation = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, 0f, -8f);
                break;

            case AnimKind.LakituDrone:
                transform.localPosition = startLocalPos + new Vector3(
                    Mathf.Sin(t * 1.1f) * 0.75f,
                    Mathf.Sin(t * 2.1f) * amplitude,
                    Mathf.Cos(t * 0.85f) * 0.55f);
                transform.localRotation = startLocalRot * Quaternion.Euler(
                    Mathf.Sin(t * 1.8f) * 5f,
                    Mathf.Sin(t * 0.9f) * 16f,
                    Mathf.Cos(t * 1.5f) * 4f);
                break;

            case AnimKind.SpinCoinOrBox:
                transform.localPosition = startLocalPos + Vector3.up * (Mathf.Sin(t * 2.4f) * amplitude);
                transform.localRotation = startLocalRot * Quaternion.Euler(0f, (Time.time * 115f * speed + phase * 57f) % 360f, 0f);
                break;

            case AnimKind.CheeringMascot:
                float beat = Mathf.Abs(Mathf.Sin(t * 3.2f));
                float sway = Mathf.Sin(t * 1.6f) * 9f;
                transform.localScale = new Vector3(
                    startLocalScale.x * (1f - 0.05f * beat),
                    startLocalScale.y * (1f + 0.09f * beat),
                    startLocalScale.z * (1f - 0.05f * beat));
                transform.localRotation = startLocalRot * Quaternion.Euler(0f, 0f, sway);
                break;

            case AnimKind.PicoBassPulse:
                float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 6.5f)), 4f);
                transform.localScale = startLocalScale * (1f + 0.045f * pulse);
                break;

            case AnimKind.PendulumSwing:
                transform.localRotation = startLocalRot * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.85f) * 32f);
                break;

            case AnimKind.ThwompBob:
                float cyc = Mathf.Repeat(t * 0.45f, 1f);
                float h = cyc < 0.18f ? Mathf.Lerp(3.6f, 0f, cyc / 0.18f)
                        : cyc < 0.38f ? 0f
                        : Mathf.Lerp(0f, 3.6f, (cyc - 0.38f) / 0.62f);
                transform.localPosition = startLocalPos + Vector3.up * h;
                break;

            case AnimKind.WaterOrLavaFlowUV:
                if (instancedFlowMat != null)
                {
                    Vector2 off = uvScrollSpeed * Time.time;
                    if (instancedFlowMat.HasProperty("_BaseMap"))
                        instancedFlowMat.SetTextureOffset("_BaseMap", off);
                    else
                        instancedFlowMat.mainTextureOffset = off;
                }
                break;
        }
    }
}
