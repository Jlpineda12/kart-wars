using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// Frame pacing probe (test flag `-kwperf <report> [seconds]`): once the race is on, records every
/// rendered frame (frame time, physics steps, where the local kart sits on screen, how far it moved)
/// and writes a report. Smooth = the kart stays put on screen and travels the same distance per
/// second every frame; "stepping" shows as screen jitter and a wobbly speed estimate.
[DefaultExecutionOrder(10000)]               // after KartCamera.LateUpdate
public class FramePacing : MonoBehaviour
{
    string file;
    float seconds;
    int fixedSteps;
    readonly List<float> dts = new List<float>();
    readonly List<int> steps = new List<int>();
    readonly List<Vector2> screen = new List<Vector2>();
    readonly List<float> speed = new List<float>();
    readonly List<float> cpu = new List<float>(), gpu = new List<float>();
    readonly List<long> alloc = new List<long>();
    int gcStart;
    long lastMono;
    readonly FrameTiming[] timing = new FrameTiming[1];
    Vector3 lastPos;
    bool started;
    float startTime;

    public static void Run(string report, float duration)
    {
        var go = new GameObject("FramePacing");
        DontDestroyOnLoad(go);
        var fp = go.AddComponent<FramePacing>();
        fp.file = report; fp.seconds = duration;
    }

    void FixedUpdate() => fixedSteps++;

    void LateUpdate()
    {
        var rm = RaceManager.Instance;
        if (rm == null || rm.state != RaceState.Racing) { fixedSteps = 0; return; }
        VehicleController kart = null;
        foreach (var k in VehicleController.All) if (k != null && KartIdentity.For(k).IsLocalHuman) { kart = k; break; }
        var cam = Camera.main;
        if (kart == null || cam == null) return;
        if (!started)
        {
            if (Time.time - rm.GoTime < 4f) { fixedSteps = 0; lastPos = kart.transform.position; return; }
            started = true; startTime = Time.time; lastPos = kart.transform.position; fixedSteps = 0;
            gcStart = System.GC.CollectionCount(0); lastMono = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            return;
        }
        float dt = Time.unscaledDeltaTime;
        dts.Add(dt);
        steps.Add(fixedSteps); fixedSteps = 0;
        Vector3 vp = cam.WorldToViewportPoint(kart.transform.position + Vector3.up * 0.5f);
        screen.Add(new Vector2(vp.x * Screen.width, vp.y * Screen.height));
        speed.Add((kart.transform.position - lastPos).magnitude / Mathf.Max(1e-4f, Time.deltaTime));
        lastPos = kart.transform.position;
        FrameTimingManager.CaptureFrameTimings();
        if (FrameTimingManager.GetLatestTimings(1, timing) > 0) { cpu.Add((float)timing[0].cpuMainThreadFrameTime); gpu.Add((float)timing[0].gpuFrameTime); }
        long mono = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
        alloc.Add(mono - lastMono); lastMono = mono;
        if (Time.time - startTime >= seconds) { Write(); enabled = false; }
    }

    void Write()
    {
        var sb = new StringBuilder();
        var sorted = new List<float>(dts); sorted.Sort();
        float Pct(float p) => sorted[Mathf.Clamp(Mathf.RoundToInt(p * (sorted.Count - 1)), 0, sorted.Count - 1)] * 1000f;
        float mean = 0f; foreach (var d in dts) mean += d; mean /= dts.Count;
        float med = Pct(0.5f) / 1000f;
        int hitches = 0; foreach (var d in dts) if (d > med * 1.6f) hitches++;
        sb.AppendLine($"frames {dts.Count}  fps {1f / mean:0.0}  ms p50 {Pct(0.5f):0.00}  p95 {Pct(0.95f):0.00}  p99 {Pct(0.99f):0.00}  max {Pct(1f):0.00}");
        sb.AppendLine($"hitches (>1.6x median) {hitches}  vSync {QualitySettings.vSyncCount}  target {Application.targetFrameRate}  refresh {Screen.currentResolution.refreshRateRatio.value:0.0}  screen {Screen.width}x{Screen.height}");
        var hist = new int[5]; foreach (var s in steps) hist[Mathf.Clamp(s, 0, 4)]++;
        sb.AppendLine($"physics steps per frame  0:{hist[0]}  1:{hist[1]}  2:{hist[2]}  3:{hist[3]}  4+:{hist[4]}");
        // Screen jitter: distance of each frame from the midpoint of its neighbours (pixels)
        float jit = 0f, jitMax = 0f; int n = 0;
        for (int i = 1; i < screen.Count - 1; i++)
        {
            float j = (screen[i] - (screen[i - 1] + screen[i + 1]) * 0.5f).magnitude;
            jit += j; jitMax = Mathf.Max(jitMax, j); n++;
        }
        sb.AppendLine($"kart screen jitter  mean {jit / Mathf.Max(1, n):0.00} px  max {jitMax:0.0} px");
        // Speed estimate wobble: frame-to-frame relative change
        float wob = 0f; int m = 0;
        for (int i = 1; i < speed.Count; i++) if (speed[i - 1] > 5f) { wob += Mathf.Abs(speed[i] - speed[i - 1]) / speed[i - 1]; m++; }
        sb.AppendLine($"travel per frame wobble  {100f * wob / Mathf.Max(1, m):0.0}%");
        if (cpu.Count > 0)
        {
            var c = new List<float>(cpu); c.Sort(); var g = new List<float>(gpu); g.Sort();
            float P(List<float> l, float q) => l[Mathf.Clamp(Mathf.RoundToInt(q * (l.Count - 1)), 0, l.Count - 1)];
            sb.AppendLine($"cpu main ms p50 {P(c, 0.5f):0.00} p90 {P(c, 0.9f):0.00} p99 {P(c, 0.99f):0.00}   gpu ms p50 {P(g, 0.5f):0.00} p90 {P(g, 0.9f):0.00} p99 {P(g, 0.99f):0.00}");
        }
        long allocated = 0; foreach (var a in alloc) if (a > 0) allocated += a;
        sb.AppendLine($"gc collections {System.GC.CollectionCount(0) - gcStart}  managed alloc {allocated / 1024f / Mathf.Max(1, dts.Count):0.0} KB/frame");
        System.IO.File.WriteAllText(file, sb.ToString());
        Debug.Log("[FramePacing]\n" + sb);
    }
}
