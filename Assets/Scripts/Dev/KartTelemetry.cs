using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// Development tool: drives a kart through a scripted manoeuvre (straight, drift
/// neutral / inward / outward, release, normal full-lock turn), records telemetry
/// to CSV and grabs screenshots at key moments. Used to tune the drift feel.
///   KartTelemetry.Run(vehicle, "/abs/output/dir");
[DefaultExecutionOrder(-200)]
public class KartTelemetry : MonoBehaviour
{
    public struct Step { public float until; public bool throttle, drift, press; public float steer; public string label; }

    VehicleController v;
    string outDir;
    float t;
    int step;
    List<Step> steps;
    readonly StringBuilder csv = new StringBuilder();
    readonly HashSet<string> shotsTaken = new HashSet<string>();
    float[] shotTimes;
    float lastYaw, lastVelYaw;
    public bool Done { get; private set; }
    public string Summary { get; private set; } = "";

    public static KartTelemetry Run(VehicleController vehicle, string outputDir, Vector3? startPosition = null, float[] screenshotTimes = null)
    {
        var tel = vehicle.gameObject.AddComponent<KartTelemetry>();
        tel.v = vehicle;
        tel.outDir = outputDir;
        tel.shotTimes = screenshotTimes ?? new[] { 4.8f, 5.12f, 5.5f, 6.6f, 8.4f, 10.4f, 11.45f, 11.9f, 14.8f };
        Directory.CreateDirectory(outputDir);

        var input = vehicle.GetComponent<KartInputHandler>(); if (input != null) input.enabled = false;
        var ai = vehicle.GetComponent<KartAIInput>(); if (ai != null) ai.enabled = false;
        vehicle.inputLocked = false;
        vehicle.offroadSpeedFactor = 1f;
        if (startPosition.HasValue) vehicle.PlaceAt(startPosition.Value, Quaternion.identity);

        tel.steps = new List<Step>
        {
            new Step { until = 5.0f,  throttle = true, label = "straight" },
            new Step { until = 5.05f, throttle = true, drift = true, press = true, steer = 1f, label = "hop" },
            new Step { until = 5.4f,  throttle = true, drift = true, steer = 1f, label = "entry" },
            new Step { until = 7.4f,  throttle = true, drift = true, steer = 0f, label = "drift_neutral" },
            new Step { until = 9.4f,  throttle = true, drift = true, steer = 1f, label = "drift_inward" },
            new Step { until = 11.4f, throttle = true, drift = true, steer = -1f, label = "drift_outward" },
            new Step { until = 13.0f, throttle = true, label = "release" },
            new Step { until = 16.0f, throttle = true, steer = 1f, label = "normal_full_lock" },
            new Step { until = 17.0f, throttle = true, label = "end" },
        };
        tel.csv.AppendLine("t,phase,kmh,headingYaw,velYaw,slipDeg,visualYawOffset,yawRateDegS,radiusM,drifting,driftMode,grounded,boost");
        return tel;
    }

    void Update()
    {
        if (Done || v == null) return;
        t += Time.deltaTime;
        while (step < steps.Count - 1 && t > steps[step].until) step++;
        var s = steps[step];
        if (t > steps[steps.Count - 1].until) { Finish(); return; }

        v.throttleHeld = s.throttle;
        v.brakeHeld = false;
        v.steerInput = s.steer;
        v.driftHeld = s.drift;
        if (s.press) v.driftPressed = true;

        foreach (float st in shotTimes)
        {
            string key = st.ToString("F2", CultureInfo.InvariantCulture);
            if (t >= st && !shotsTaken.Contains(key))
            {
                shotsTaken.Add(key);
                ScreenCapture.CaptureScreenshot(Path.Combine(outDir, $"shot_{key}_{s.label}.png"));
            }
        }
    }

    void FixedUpdate()
    {
        if (Done || v == null || steps == null) return;
        float heading = v.transform.eulerAngles.y;
        Vector3 vel = v.sphere.linearVelocity; vel.y = 0f;
        float velYaw = vel.magnitude > 0.5f ? Quaternion.LookRotation(vel).eulerAngles.y : heading;
        float slip = Mathf.DeltaAngle(velYaw, heading);
        float visual = v.kartModel != null ? Mathf.DeltaAngle(velYaw, v.kartModel.eulerAngles.y) : 0f;
        float yawRate = Mathf.DeltaAngle(lastVelYaw, velYaw) / Time.fixedDeltaTime;
        float radius = Mathf.Abs(yawRate) > 0.5f ? vel.magnitude / (Mathf.Abs(yawRate) * Mathf.Deg2Rad) : 999f;
        lastYaw = heading; lastVelYaw = velYaw;
        csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "{0:F2},{1},{2:F1},{3:F1},{4:F1},{5:F1},{6:F1},{7:F1},{8:F1},{9},{10},{11},{12}",
            t, steps[step].label, v.currentSpeedKmh, heading, velYaw, slip, visual, yawRate, Mathf.Min(radius, 999f),
            v.drifting ? 1 : 0, v.driftMode, v.isGrounded ? 1 : 0, v.isBoosting ? 1 : 0));
    }

    void Finish()
    {
        Done = true;
        File.WriteAllText(Path.Combine(outDir, "telemetry.csv"), csv.ToString());
        v.throttleHeld = v.driftHeld = false; v.steerInput = 0f;
        var input = v.GetComponent<KartInputHandler>(); if (input != null) input.enabled = true;
        Summary = "written " + Path.Combine(outDir, "telemetry.csv");
        Destroy(this);
    }
}
