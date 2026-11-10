using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// Test flag -kwtrackaudit <report>: builds every circuit of the rotation and checks what breaks the flow
/// (Nov 2026):
///  • STEPS  — 5 lanes sampled every metre: a height jump between two samples (not on a ramp / crest /
///             jump gap) = the little hops and speed cuts
///  • HOLES  — no ground under the road outside the planned jump gaps
///  • GHOSTS — props you can see inside the drivable corridor but drive through (no collider)
///  • BLOCKS — solid props / colliders standing on the road
/// plus the circuit's features (shortcut, saltarinas, jump, pit lane, lap length). Writes a text report.
public class TrackAudit : MonoBehaviour
{
    string path;
    readonly StringBuilder report = new StringBuilder();

    public static void Run(string reportPath)
    {
        var go = new GameObject("TrackAudit");
        go.AddComponent<TrackAudit>().path = reportPath;
    }

    IEnumerator Start()
    {
        yield return new WaitForSeconds(1f);
        int total = 0;
        for (int k = 1; k <= TrackSelector.GeneratedCount; k++)
        {
            TrackSelector.Apply(k);
            yield return null; yield return new WaitForFixedUpdate(); yield return null;
            Physics.SyncTransforms();
            total += Audit(TrackSelector.Active);
        }
        report.Insert(0, $"TRACK AUDIT  {System.DateTime.Now}  issues={total}\n\n");
        System.IO.File.WriteAllText(path, report.ToString());
        Debug.Log("[KW] track audit written: " + path);
        Application.Quit();
    }

    int Audit(ProceduralTrack t)
    {
        var p = t.Path;
        float L = p.TotalLength, half = t.roadHalfWidth;
        int issues = 0;
        report.AppendLine($"== {t.trackName} ({t.biome})  lap {L:F0} m  shortcut={t.HasShortcut} ({t.ShortcutReport})  saltarinas={t.HasBounceRoute} ({t.BounceReport})  jumps={t.HoleRanges.Count}  pit={(t.Pit != null)}");
        var hz = new StringBuilder("  HAZARDS:");
        foreach (var h in t.GetComponentsInChildren<TrackHazard>()) if (h.kind >= HazardKind.Crossing) hz.Append($" {h.kind}@{h.along:F0}m({h.parts.Count})");
        report.AppendLine(hz.ToString() + $"   UNDERWATER: {t.UnderwaterReport}");
        int mask = ~(1 << 6);
        bool InHole(float d) { foreach (var h in t.HoleRanges) if (d > h.x - 6f && d < h.y + 6f) return true; return false; }
        bool Special(string n) => n.StartsWith("JumpRamp") || n.StartsWith("Crest") || n.StartsWith("Water") || n.StartsWith("Saltarina") || n.Contains("BoostPad");

        // STEPS / HOLES / BLOCKS: the real surface frame of the circuit, every 1 m (sample + midpoint),
        // road lanes compared with the ideal surface height, the whole drivable width checked for blocks
        var steps = new List<string>(); var holes = new List<string>(); var blocks = new List<string>();
        int m = t.SampleCount;
        float wEdge = t.VergeEdge - 0.6f;
        foreach (float lat in new[] { -wEdge, -half * 0.85f, -half * 0.4f, 0f, half * 0.4f, half * 0.85f, wEdge })
        {
            bool road = Mathf.Abs(lat) <= half;
            for (int i = 0; i < m; i++)
                for (int hstep = 0; hstep < 2; hstep++)
                {
                    float d = t.SampleDistance(i);
                    Vector3 ideal = hstep == 0 ? t.SurfacePoint(i, lat) : Vector3.Lerp(t.SurfacePoint(i, lat), t.SurfacePoint(i + 1, lat), 0.5f);
                    if (!Physics.Raycast(ideal + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 14f, mask, QueryTriggerInteraction.Ignore))
                    {
                        if (!InHole(d)) holes.Add($"{d:F0}m lat {lat:+0.0;-0.0}");
                        continue;
                    }
                    string n = hit.collider.name;
                    bool hazard = hit.collider.GetComponentInParent<TrackHazard>() != null;
                    // a ray that starts inside a collider (tunnel, building) misses it: check the kart's volume too
                    foreach (var c in Physics.OverlapSphere(ideal + Vector3.up * 1.1f, 0.9f, mask, QueryTriggerInteraction.Ignore))
                        if (!c.name.StartsWith("Wall") && c.GetComponentInParent<TrackHazard>() == null && !Special(c.name) && c.gameObject.layer == 7)
                        { blocks.Add($"{d:F0}m lat {lat:+0.0;-0.0}: inside {Path(c.transform)}"); break; }
                    if (!hazard && !Special(n) && hit.point.y > ideal.y + 0.45f)
                        blocks.Add($"{d:F0}m lat {lat:+0.0;-0.0}: +{hit.point.y - ideal.y:F1} m {Path(hit.collider.transform)}");
                    else if (road && !InHole(d) && !Special(n) && !hazard && Mathf.Abs(hit.point.y - ideal.y) > 0.12f)
                        steps.Add($"{d:F0}m lat {lat:+0.0;-0.0}: {hit.point.y - ideal.y:+0.00;-0.00} m on {n}");
                }
        }
        Dump("STEPS", steps, ref issues);
        Dump("HOLES", holes, ref issues);
        Dump("BLOCKS", blocks, ref issues);

        // GHOSTS: visible props inside the corridor with no collider
        var ghosts = new List<string>();
        float corridor = half + t.kerbWidth + 0.5f;
        foreach (var r in t.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            string n = Path(r.transform);
            if (Overhead(n)) continue;
            Bounds b = r.bounds;
            if (b.size.y < 0.4f || b.size.magnitude < 1.2f) continue;          // flat decals, small bits
            float d = p.Project(b.center, ref hint, out Vector3 closest, out _);
            Vector3 off = b.center - closest; off.y = 0f;
            if (off.magnitude > corridor || b.min.y > closest.y + 3.2f || b.max.y < closest.y + 0.3f) continue;
            if (r.GetComponentInParent<Collider>() != null || r.GetComponentInChildren<Collider>() != null || n.Contains("prop_cone")) continue;
            ghosts.Add($"{d:F0}m off {off.magnitude:F1}m: {n}");
        }
        Dump("GHOSTS", ghosts, ref issues);
        report.AppendLine();
        return issues;
    }
    int hint = -1;

    static bool Overhead(string n) =>
        n.Contains("_P02_") || n.Contains("_P03_") || n.Contains("_P54_") || n.Contains("_P65_") || n.Contains("_P71_") || n.Contains("_P77_") || n.Contains("_P79_")
        || n.Contains("Gate ") || n.Contains("ItemBox") || n.Contains("Saltarina") || n.Contains("BoostPad") || n.Contains("Hazard") || n.Contains("Trail obstacles")
        || n.Contains("StartLine") || n.Contains("Road_") || n.Contains("Kerbs") || n.Contains("GRASS") || n.Contains("Trail_") || n.Contains("JumpRamp") || n.Contains("Parts ")
        || n.Contains("overheadLights") || n.Contains("PitLane") || n.Contains("MUD_") || n.Contains("DIRT_") || n.Contains("Water") || n.Contains("Crest") || n.Contains("FX_");

    void Dump(string what, List<string> items, ref int issues)
    {
        if (items.Count == 0) { report.AppendLine($"  {what}: ok"); return; }
        issues += items.Count;
        report.AppendLine($"  {what}: {items.Count}");
        for (int i = 0; i < items.Count && i < 25; i++) report.AppendLine("    " + items[i]);
        if (items.Count > 25) report.AppendLine($"    ... {items.Count - 25} more");
    }

    static string Path(Transform t)
    {
        string s = t.name;
        for (int k = 0; k < 3 && t.parent != null; k++) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }
}
