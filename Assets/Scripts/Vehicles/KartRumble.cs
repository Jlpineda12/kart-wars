using UnityEngine;
using UnityEngine.InputSystem;

/// Dual-motor haptics. Vibrates the exact gamepad the player is using
/// (assigned by KartInputHandler), so split-screen players only feel their own kart.
[RequireComponent(typeof(VehicleController))]
public class KartRumble : MonoBehaviour
{
    [Header("Intensidades (0-1)")]
    public float driftRumbleLow   = 0.12f;
    public float driftRumbleHigh  = 0.08f;
    public float boostRumble      = 0.8f;
    public float boostDuration    = 0.35f;
    public float offroadRumble    = 0.18f;

    [System.NonSerialized] public Gamepad targetPad;   // set by KartInputHandler

    VehicleController vehicle;
    float pulseLow, pulseHigh, pulseTimer, pulseDuration;
    Gamepad lastPad;

    void Awake() => vehicle = GetComponent<VehicleController>();

    void OnEnable()
    {
        vehicle.OnBoost       += s => Pulse(boostRumble * (0.6f + s * 0.4f), boostRumble, boostDuration);
        vehicle.OnBump        += i => { if (i > 0.1f) Pulse(0.3f + i * 0.7f, 0.2f + i * 0.5f, 0.12f + i * 0.15f); };
        vehicle.OnLand        += i => Pulse(0.25f + i * 0.5f, 0.1f, 0.12f);
        vehicle.OnSpinOut     += () => Pulse(0.9f, 0.5f, 0.6f);
        vehicle.OnHop         += () => Pulse(0.05f, 0.25f, 0.06f);
        vehicle.OnDriftLevel  += l => Pulse(0.1f, 0.35f + l * 0.15f, 0.08f);
        vehicle.OnStartResult += r => Pulse(r > 0 ? 0.8f : 0.4f, r > 0 ? 0.8f : 0.1f, 0.4f);
    }

    Gamepad Pad
    {
        get
        {
            var id = GetComponent<KartIdentity>();
            if (id != null && !id.IsLocalHuman) return null;   // never rumble for bots
            if (targetPad != null && targetPad.added) return targetPad;
            return null;
        }
    }

    public void Pulse(float low, float high, float duration)
    {
        if (duration <= 0f) return;
        if (pulseTimer > 0f && low + high < pulseLow + pulseHigh) return; // keep the stronger pulse
        pulseLow = low; pulseHigh = high;
        pulseDuration = pulseTimer = duration;
    }

    void Update()
    {
        var pad = Pad;
        if (pad != lastPad) { lastPad?.SetMotorSpeeds(0f, 0f); lastPad = pad; }
        if (pad == null) return;

        float low = 0f, high = 0f;

        if (pulseTimer > 0f)
        {
            pulseTimer -= Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(pulseTimer / pulseDuration);
            low = pulseLow * t; high = pulseHigh * t;
        }

        if (Time.timeScale > 0f)
        {
            if (vehicle.drifting && vehicle.isGrounded)
            {
                float lvl = vehicle.driftMode * 0.06f;
                low  = Mathf.Max(low,  driftRumbleLow + lvl);
                high = Mathf.Max(high, driftRumbleHigh + lvl);
            }
            if (vehicle.isOffroad && vehicle.currentSpeedKmh > 20f)
                low = Mathf.Max(low, offroadRumble * (0.6f + 0.4f * Mathf.PerlinNoise(Time.time * 20f, 0f)));
        }

        pad.SetMotorSpeeds(Mathf.Clamp01(low), Mathf.Clamp01(high));
    }

    // Stop vibrating when leaving Play mode or the controller keeps buzzing
    void OnDisable()
    {
        lastPad?.SetMotorSpeeds(0f, 0f);
        targetPad?.SetMotorSpeeds(0f, 0f);
    }
}
