using System.Collections.Generic;

/// Mario Kart style cup: 5 circuits DRAWN at random from the bank (the 10 Colombian maps, Nov 2026),
/// never the same one twice in a cup and a new draw every cup, points per finishing position,
/// overall standings. Works offline, split-screen and online (the host draws and sends every
/// race's circuit; every machine scores the same finish order).
public static class GrandPrix
{
    public static bool Active;
    public static int Race;                       // 0-based race number
    public const int CupSize = 5;
    public static int Races => UnityEngine.Mathf.Clamp(TrackSelector.GeneratedCount, 1, CupSize);

    // Cup order: positions in the bank (TrackSelector.Generated) for this cup
    static readonly List<int> order = new List<int>();
    static List<int> pending;
    static int lastFirst = -1;
    static readonly System.Random rng = new System.Random(System.Environment.TickCount);

    static List<int> Draw()
    {
        int n = TrackSelector.GeneratedCount;
        var bank = new List<int>();
        for (int i = 0; i < n; i++) bank.Add(i);
        for (int i = n - 1; i > 0; i--) { int j = rng.Next(i + 1); (bank[i], bank[j]) = (bank[j], bank[i]); }
        // a new cup never opens on the circuit the last one opened with
        if (n > 1 && bank[0] == lastFirst) { int j = 1 + rng.Next(n - 1); (bank[0], bank[j]) = (bank[j], bank[0]); }
        if (bank.Count > CupSize) bank.RemoveRange(CupSize, bank.Count - CupSize);
        return bank;
    }

    /// Draws the next cup now (the host needs its first circuit before the cup restarts) and
    /// returns that circuit; Begin() then uses this draw.
    public static int PrepareNextCup()
    {
        pending = Draw();
        return TrackSelector.IndexOfGenerated(pending.Count > 0 ? pending[0] : 0);
    }
    public static bool IsLastRace => Race >= Races - 1;

    // Points for 1st..8th
    public static readonly int[] Points = { 15, 12, 10, 8, 6, 5, 4, 3, 2, 1 };

    public static readonly Dictionary<string, int> Total = new Dictionary<string, int>();
    public static readonly Dictionary<string, int> LastRace = new Dictionary<string, int>();
    static bool scored;

    public static void Begin()
    {
        Active = true;
        Race = 0;
        order.Clear();
        order.AddRange(pending ?? Draw());
        pending = null;
        if (order.Count > 0) lastFirst = order[0];
        Constructors.ResetCup();
        scored = false;
        Total.Clear();
        LastRace.Clear();
    }

    public static void Stop() { Active = false; }

    public static int TrackForRace(int race) =>
        TrackSelector.IndexOfGenerated(order.Count > 0 ? order[UnityEngine.Mathf.Clamp(race, 0, order.Count - 1)] : race);

    public static void Score(IReadOnlyList<VehicleController> standings)
    {
        if (!Active || scored) return;
        scored = true;
        LastRace.Clear();
        for (int i = 0; i < standings.Count; i++)
        {
            var id = KartIdentity.For(standings[i]);
            int pts = i < Points.Length ? Points[i] : 0;
            LastRace[id.displayName] = pts;
            Total.TryGetValue(id.displayName, out int t);
            Total[id.displayName] = t + pts;
            // Relay: the team-mate on the pit wall shares the result
            var mate = RelayRace.Active ? RelayRace.MateOf(standings[i]) : null;
            if (mate != null)
            {
                string mn = KartIdentity.For(mate).displayName;
                LastRace[mn] = pts;
                Total.TryGetValue(mn, out int mt);
                Total[mn] = mt + pts;
            }
        }
        // Fastest lap of the race: +1 point (F1 style)
        var fl = RaceTiming.Instance != null ? RaceTiming.Instance.FastestKart : null;
        if (fl != null)
        {
            string n = KartIdentity.For(fl).displayName;
            LastRace.TryGetValue(n, out int lr); LastRace[n] = lr + 1;
            Total.TryGetValue(n, out int tt); Total[n] = tt + 1;
        }
    }

    public static void Next()
    {
        Race++;
        scored = false;
    }

    public static int PointsOf(string name) => Total.TryGetValue(name, out int p) ? p : 0;

    public static List<KeyValuePair<string, int>> Ranking()
    {
        var list = new List<KeyValuePair<string, int>>(Total);
        list.Sort((a, b) => b.Value.CompareTo(a.Value));
        return list;
    }
}
