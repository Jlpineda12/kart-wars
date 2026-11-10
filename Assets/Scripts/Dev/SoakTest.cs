using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// Development tool: plays a whole Grand Prix with every kart on autopilot and
/// writes a report (race times, respawns per kart, items used, hits, errors).
///   SoakTest.Run("/abs/report.txt", laps: 1);
public class SoakTest : MonoBehaviour
{
    string path;
    readonly StringBuilder report = new StringBuilder();
    readonly Dictionary<string, int> respawns = new Dictionary<string, int>();
    readonly List<string> errors = new List<string>();
    int itemsUsed, hits, lastRace = -1;
    float raceStart, stateTimer;
    bool done;

    public static int TrackOverride = -1;   // -1 = whole Grand Prix, else a single track

    public static SoakTest Run(string reportPath, int laps = 1)
    {
        var go = new GameObject("SoakTest");
        var t = go.AddComponent<SoakTest>();
        t.path = reportPath;
        KartGameModeManager.AutopilotHumans = true;
        KartGameModeManager.Laps = laps;
        KartGameModeManager.TrackIndex = TrackOverride;
        Application.logMessageReceived += t.OnLog;
        Weapons.OnProjectileHit += _ => t.hits++;
        BananaPeel.OnBananaHit += _ => t.hits++;
        // SOLO RACE opens the race setup card, RACE! starts it
        foreach (var name in new[] { "Solo", "Race" })
            foreach (var b in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include))
                if (b.name == name) { b.onClick.Invoke(); break; }
        return t;
    }

    void OnLog(string msg, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception)
            if (errors.Count < 20) errors.Add(msg.Split('\n')[0]);
    }

    void Update()
    {
        if (done) return;
        var rm = RaceManager.Instance;
        if (rm == null) return;

        if (GrandPrix.Race != lastRace && rm.state == RaceState.Countdown)
        {
            lastRace = GrandPrix.Race;
            raceStart = Time.time;
            respawns.Clear();
            foreach (var v in VehicleController.All)
            {
                string n = KartIdentity.For(v).displayName;
                respawns[n] = 0;
                v.OnRespawn += () => respawns[n] = respawns.TryGetValue(n, out int c) ? c + 1 : 1;
            }
        }

        // Count item uses by watching held items disappear
        foreach (var h in FindObjectsByType<KartItemHolder>())
        {
            var key = h;
            if (prevItems.TryGetValue(key, out var prev) && prev != ItemType.None && h.currentItem == ItemType.None && !h.isRolling) itemsUsed++;
            prevItems[key] = h.currentItem;
        }

        if (rm.state == RaceState.Finished)
        {
            stateTimer += Time.deltaTime;
            if (stateTimer < 1f) return;
            stateTimer = 0f;
            WriteRace(rm);
            if (GrandPrix.IsLastRace || !GrandPrix.Active) { Finish(); return; }
            foreach (var b in FindObjectsByType<UnityEngine.UI.Button>())
                if (b.name == "Next") { b.onClick.Invoke(); break; }
        }
        else if (rm.state == RaceState.Racing && Time.time - raceStart > Mathf.Max(240f, rm.totalLaps * Mathf.Max(100f, (AIWaypointPath.Get() != null ? AIWaypointPath.Get().TotalLength : 1500f) / 12f) + 60f)) { report.AppendLine($"Race {GrandPrix.Race + 1}: TIMEOUT"); Finish(); }
    }

    readonly Dictionary<KartItemHolder, ItemType> prevItems = new Dictionary<KartItemHolder, ItemType>();

    void WriteRace(RaceManager rm)
    {
        report.AppendLine($"Race {GrandPrix.Race + 1}: {TrackSelector.NameOf(TrackSelector.Current)}  ({Time.time - raceStart:F0}s)");
        foreach (var k in rm.Standings)
        {
            var id = KartIdentity.For(k); var lt = rm.GetLap(k);
            respawns.TryGetValue(id.displayName, out int r);
            var pit = k.GetComponent<PitStop>();
            var st = RaceTiming.Instance != null ? RaceTiming.Instance.Of(k) : null;
            report.AppendLine($"   {id.displayName,-8} {(lt.finished ? lt.finishTime.ToString("F1") + "s" : "DNF"),-8} respawns={r} best={lt.bestLapTime:F1} tyres={k.startTyre}->{k.tyreCompound} wear={k.tireWear:F2} stops={(pit != null ? pit.StopsMade : 0)} punct={k.punctures} crashes={k.crashesHazard}h/{k.crashesWall}w overtakes={(st != null ? st.overtakes : 0)}");
        }
        if (KartRescue.Log.Count > 0) { report.AppendLine("   rescues: " + string.Join(" | ", KartRescue.Log)); KartRescue.Log.Clear(); }
        report.AppendLine($"   vsc={SafetyCar.Deployments}");
        report.AppendLine($"   items used so far={itemsUsed} hits so far={hits} fastest={(RaceTiming.Instance != null && RaceTiming.Instance.FastestKart != null ? KartIdentity.For(RaceTiming.Instance.FastestKart).displayName : "-")}");
    }

    void Finish()
    {
        done = true;
        report.AppendLine("GP: " + string.Join(", ", GrandPrix.Ranking().ConvertAll(kv => kv.Key + "=" + kv.Value)));
        report.AppendLine("Errors: " + (errors.Count == 0 ? "none" : string.Join(" | ", errors)));
        File.WriteAllText(path, report.ToString());
        Application.logMessageReceived -= OnLog;
        KartGameModeManager.AutopilotHumans = false;
    }
}
