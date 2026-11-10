using UnityEngine;

/// Engine with pseudo gear shifts, tire screech while drifting/off-road,
/// and one-shots for hop, drift levels, boosts, bumps and landings.
/// Human karts play in 2D; CPU / remote karts are 3D so you hear them pass.
[RequireComponent(typeof(VehicleController))]
public class KartAudio : MonoBehaviour
{
    [Header("Clips")]
    public AudioClip engineLoop;
    public AudioClip skidLoop;
    public AudioClip boostClip;
    public AudioClip levelUpClip;
    public AudioClip hopClip;
    public AudioClip bumpClip;          // optional (falls back to hopClip pitched down)

    [Header("Motor")]
    public float minPitch = 0.7f;
    public float maxPitch = 2.0f;
    public float maxSpeedKmh = 80f;
    [Range(0f, 1f)] public float engineVolume = 0.5f;
    [Tooltip("Number of fake gears for the engine pitch")]
    public int gears = 4;

    [Header("Derrape")]
    [Range(0f, 1f)] public float skidVolume = 0.6f;

    AudioSource engineSource;
    AudioSource skidSource;
    AudioSource oneShotSource;
    VehicleController vehicle;
    KartIdentity identity;
    float mixTimer;
    float volumeScale = 1f;
    float boostSwell;

    void Awake()
    {
        vehicle  = GetComponent<VehicleController>();
        identity = KartIdentity.For(vehicle);

        engineSource = NewSource(engineLoop, true);
        engineSource.volume = 0f;
        if (engineLoop != null) engineSource.Play();

        skidSource = NewSource(skidLoop, true);
        skidSource.volume = 0f;
        if (skidLoop != null) skidSource.Play();

        oneShotSource = NewSource(null, false);
        RefreshMix();
    }

    AudioSource NewSource(AudioClip clip, bool loop)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = loop;
        s.playOnAwake = false;
        s.dopplerLevel = 0.3f;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = 4f;
        s.maxDistance = 60f;
        return s;
    }

    void OnEnable()
    {
        if (vehicle == null) return;
        vehicle.OnHop           += PlayHop;
        vehicle.OnDriftLevel    += PlayLevel;
        vehicle.OnBoostReleased += PlayBoostRelease;
        vehicle.OnBoost         += PlayBoost;
        vehicle.OnBump          += PlayBump;
        vehicle.OnLand          += PlayLand;
        vehicle.OnStartResult   += PlayStart;
    }

    void OnDisable()
    {
        if (vehicle == null) return;
        vehicle.OnHop           -= PlayHop;
        vehicle.OnDriftLevel    -= PlayLevel;
        vehicle.OnBoostReleased -= PlayBoostRelease;
        vehicle.OnBoost         -= PlayBoost;
        vehicle.OnBump          -= PlayBump;
        vehicle.OnLand          -= PlayLand;
        vehicle.OnStartResult   -= PlayStart;
    }

    /// Human local karts are 2D (centred), everything else is 3D positional.
    public void RefreshMix()
    {
        bool localHuman = identity != null && identity.IsLocalHuman;
        int localHumans = 0;
        foreach (var id in KartIdentity.All) if (id.IsLocalHuman) localHumans++;
        float blend = localHuman ? (localHumans > 1 ? 0.5f : 0f) : 1f;
        volumeScale = localHuman ? 1f / Mathf.Sqrt(Mathf.Max(1, localHumans)) : 1f;
        foreach (var s in new[] { engineSource, skidSource, oneShotSource })
            if (s != null) s.spatialBlend = blend;
    }

    void Update()
    {
        mixTimer -= Time.deltaTime;
        if (mixTimer <= 0f) { mixTimer = 1f; RefreshMix(); }

        UpdateEngine();
        UpdateSkid();
    }

    void UpdateEngine()
    {
        if (engineSource == null || engineLoop == null) return;

        float top = Mathf.Max(maxSpeedKmh, vehicle.topSpeedKmh);
        float speed01 = Mathf.Clamp01(vehicle.currentSpeedKmh / top);

        // Fake gearbox: pitch rises within each gear and drops a bit on "shift"
        int g = Mathf.Max(1, gears);
        float gearPos = speed01 * g;
        int gear = Mathf.Min(g - 1, Mathf.FloorToInt(gearPos));
        float inGear = gearPos - gear;
        float gearBase = Mathf.Lerp(minPitch, maxPitch * 0.85f, (float)gear / g);
        float targetPitch = gearBase + inGear * (maxPitch - minPitch) * 0.45f;
        if (vehicle.inputLocked && vehicle.throttleHeld) targetPitch = minPitch + 0.6f + Mathf.PerlinNoise(Time.time * 6f, 0f) * 0.25f; // revving at the start

        boostSwell = Mathf.MoveTowards(boostSwell, vehicle.isBoosting ? 0.25f : 0f, Time.deltaTime * 2f);
        engineSource.pitch = Mathf.Lerp(engineSource.pitch, targetPitch + boostSwell, Time.deltaTime * 8f);

        float targetVol = (vehicle.throttleHeld ? engineVolume : engineVolume * 0.6f) * volumeScale * GameAudio.Gain(GameAudio.Bus.Engines);
        engineSource.volume = Mathf.Lerp(engineSource.volume, targetVol, Time.deltaTime * 3f);
    }

    void UpdateSkid()
    {
        if (skidSource == null || skidLoop == null) return;
        bool skid = (vehicle.drifting && vehicle.isGrounded) || (vehicle.isOffroad && vehicle.currentSpeedKmh > 25f);
        float targetVol = skid ? skidVolume * volumeScale * GameAudio.Gain(GameAudio.Bus.Engines) * (vehicle.drifting ? 1f : 0.45f) : 0f;
        skidSource.volume = Mathf.Lerp(skidSource.volume, targetVol, Time.deltaTime * 10f);

        float levelPitch = vehicle.drifting ? vehicle.driftMode * 0.08f : -0.15f;
        skidSource.pitch = Mathf.Lerp(0.9f, 1.2f, Mathf.Clamp01(vehicle.currentSpeedKmh / maxSpeedKmh)) + levelPitch;
    }

    void PlayOneShot(AudioClip clip, float volume, float pitch = 1f)
    {
        if (clip == null || oneShotSource == null) return;
        oneShotSource.pitch = pitch;
        oneShotSource.PlayOneShot(clip, volume * volumeScale * GameAudio.Gain(GameAudio.Bus.Effects));
    }

    void PlayHop()                 => PlayOneShot(hopClip, 0.55f, Random.Range(0.95f, 1.08f));
    void PlayLevel(int level)      => PlayOneShot(levelUpClip, 0.75f, 1f + (level - 1) * 0.18f);
    void PlayBoostRelease(int lvl) { }  // the generic boost sound covers it
    void PlayBoost(float strength) => PlayOneShot(boostClip, 0.7f + strength * 0.3f, 0.9f + strength * 0.25f);
    void PlayLand(float impact)    => PlayOneShot(hopClip, 0.25f + impact * 0.4f, 0.6f);
    void PlayStart(int result)     => PlayOneShot(result > 0 ? boostClip : hopClip, 0.9f, result > 0 ? 1.15f : 0.5f);

    void PlayBump(float intensity)
    {
        if (intensity < 0.1f) return;
        if (bumpClip != null) PlayOneShot(bumpClip, 0.4f + intensity * 0.6f, Random.Range(0.9f, 1.1f));
        else PlayOneShot(hopClip, 0.3f + intensity * 0.5f, 0.45f);
    }
}
