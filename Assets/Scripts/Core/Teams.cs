using System.Collections.Generic;
using UnityEngine;

/// Game modes (menu GAME MODE, sent to clients in the lobby and the start message):
///  • Off (NORMAL)  – everyone for himself.
///  • Constructors  – F1 "escuderías" of two: every player PICKS his constructor
///                    (two friends on the same one = team-mates), the LEAD driver of each
///                    team is DRAWN at random (roulette before the race). The lead races
///                    without items, the wingman protects him; the team only scores well if
///                    both cars finish together (see Constructors).
/// RedBlue / Relay / *Rivals are old formats: kept in the enum so saved prefs and old
/// messages stay readable, but the menu only offers NORMAL and CONSTRUCTORS.
public enum TeamMode : byte { Off, RedBlue, Constructors, ConstructorsRivals, Relay, RelayRivals }

public static class Teams
{
    public static TeamMode Mode = TeamMode.Off;

    public static bool On => Mode != TeamMode.Off;
    public static bool Pairs => Mode != TeamMode.Off && Mode != TeamMode.RedBlue;          // teams of two
    public static bool IsRelay => Mode == TeamMode.Relay || Mode == TeamMode.RelayRivals;
    /// Constructors: one LEAD driver (no items) and one WINGMAN (items, protects the lead) per team.
    public static bool HasRoles => Mode == TeamMode.Constructors || Mode == TeamMode.ConstructorsRivals;

    /// Only two modes remain: anything that isn't NORMAL becomes CONSTRUCTORS.
    public static TeamMode Sanitize(int v) => v == 0 ? TeamMode.Off : TeamMode.Constructors;

    // Fictional constructors (livery colour, name, 3-letter code for the timing tower)
    public static readonly string[] Names = { "ROSSO VELOCE", "AZURE GP", "VERDE MOTORS", "SOLAR RACING", "VIOLA CORSE", "ARANCIA TEAM", "CYAN WAVE", "NOVA WHITE", "ROSA FLASH", "LIME SPEED" };
    public static readonly string[] Codes = { "ROS", "AZU", "VER", "SOL", "VIO", "ARA", "CYA", "NOV", "RSA", "LIM" };
    public static readonly Color[] Colors =
    {
        new Color(0.92f, 0.12f, 0.14f), new Color(0.15f, 0.45f, 1f), new Color(0.1f, 0.75f, 0.35f), new Color(1f, 0.82f, 0.1f),
        new Color(0.62f, 0.3f, 1f),     new Color(1f, 0.5f, 0.08f),  new Color(0.1f, 0.85f, 0.9f),  new Color(0.92f, 0.92f, 0.95f),
        new Color(1f, 0.4f, 0.7f),      new Color(0.6f, 1f, 0.2f),
    };
    public static int Count => Names.Length;

    public static string NameOf(int team) => team < 0 ? "" : Mode == TeamMode.RedBlue ? KartIdentity.TeamNames[team % 2] : Names[team % Names.Length];
    public static string CodeOf(int team) => team < 0 ? "" : Mode == TeamMode.RedBlue ? (team % 2 == 0 ? "RED" : "BLU") : Codes[team % Codes.Length];
    public static Color ColorOf(int team) => team < 0 ? Color.white : Mode == TeamMode.RedBlue ? KartIdentity.TeamColors[team % 2] : Colors[team % Colors.Length];
    public static string Hex(int team) => ColorUtility.ToHtmlStringRGB(ColorOf(team));

    /// Teams of two need an even grid: one extra CPU when the count is odd.
    public static int GridSize(int total)
    {
        if (!Pairs) return total;
        total = Mathf.Max(2, total);
        return total % 2 == 1 && total < KartGameModeManager.MaxRacers ? total + 1 : total;
    }

    /// Grid size for a set of human team wishes: every constructor a human picked needs a full pair.
    public static int GridSize(int total, IList<int> humanWishes)
    {
        total = GridSize(total);
        if (!Pairs || humanWishes == null) return total;
        var res = ResolveHumans(humanWishes, KartGameModeManager.MaxRacers / 2);
        var distinct = new HashSet<int>(res);
        return Mathf.Clamp(Mathf.Max(total, distinct.Count * 2), 2, KartGameModeManager.MaxRacers);
    }

    /// Humans keep the constructor they picked while it has room (2 seats). A full one sends the
    /// next human to the following constructor. Never more than `maxTeams` different constructors.
    public static int[] ResolveHumans(IList<int> wishes, int maxTeams)
    {
        var count = new int[Count];
        var used = new List<int>();
        var res = new int[wishes.Count];
        for (int i = 0; i < wishes.Count; i++)
        {
            int t = ((wishes[i] % Count) + Count) % Count;
            for (int k = 0; k < Count; k++)
            {
                int c = (t + k) % Count;
                bool newTeam = !used.Contains(c);
                if (count[c] >= 2 || (newTeam && used.Count >= maxTeams)) continue;
                t = c; break;
            }
            if (count[t] >= 2 || (!used.Contains(t) && used.Count >= maxTeams))
            {   // every allowed constructor is full or the cap is reached: join one with a free seat
                foreach (int u in used) if (count[u] < 2) { t = u; break; }
            }
            if (!used.Contains(t)) used.Add(t);
            count[t]++;
            res[i] = t;
        }
        return res;
    }

    /// Fills RosterEntry.team (humans: their pick, CPUs: completing pairs) and draws the
    /// LEAD driver of every team (RosterEntry.wingman = false for the lead). Host / offline only:
    /// online the result travels in the start message so every machine shows the same draw.
    public static void Finalize(List<RosterEntry> roster, int seed)
    {
        if (!Pairs)
        {
            for (int i = 0; i < roster.Count; i++) { var e = roster[i]; e.team = -1; e.wingman = false; roster[i] = e; }
            return;
        }
        int n = roster.Count;
        int teamsAllowed = Mathf.Max(1, n / 2);
        var humanSlots = new List<int>(); var wishes = new List<int>();
        for (int i = 0; i < n; i++) if (roster[i].isHuman) { humanSlots.Add(i); wishes.Add(roster[i].team); }
        int[] res = ResolveHumans(wishes, teamsAllowed);

        var count = new int[Count];
        var team = new int[n];
        for (int i = 0; i < n; i++) team[i] = -1;
        for (int h = 0; h < humanSlots.Count; h++) { team[humanSlots[h]] = res[h]; count[res[h]]++; }

        // CPUs: first a mate for every lonely human, then fresh constructors two by two.
        // The fresh ones are shuffled every race (they used to be ROSSO, AZURE, VERDE... every time).
        var rng = new System.Random(seed);
        var order = new List<int>();
        for (int c = 0; c < Count; c++) order.Insert(rng.Next(order.Count + 1), c);
        for (int i = 0; i < n; i++)
        {
            if (roster[i].isHuman) continue;
            int t = -1;
            foreach (int c in order) if (t < 0 && count[c] == 1) t = c;
            if (t < 0) foreach (int c in order) if (t < 0 && count[c] == 0) t = c;
            if (t < 0) t = order[0];
            team[i] = t; count[t]++;
        }

        // The draw: one lead per team, at random
        var members = new Dictionary<int, List<int>>();
        for (int i = 0; i < n; i++)
        {
            if (!members.TryGetValue(team[i], out var l)) members[team[i]] = l = new List<int>();
            l.Add(i);
        }
        var wing = new bool[n];
        foreach (var kv in members)
        {
            int lead = kv.Value[rng.Next(kv.Value.Count)];
            foreach (int i in kv.Value) wing[i] = i != lead;
        }
        for (int i = 0; i < n; i++) { var e = roster[i]; e.team = (sbyte)team[i]; e.wingman = wing[i]; roster[i] = e; }
    }

    /// Menu value text.
    public static string Label() => Mode == TeamMode.Off ? "NORMAL" : "CONSTRUCTORS";

    /// One line explaining the mode (menu info line).
    public static string Explain()
    {
        if (Mode == TeamMode.Off) return "NORMAL: everyone for himself. Items for all, points for the driver.";
        return "CONSTRUCTORS: pick your team in the GARAGE (two friends on the same team = team-mates). " +
               "The LEAD driver is DRAWN before the race: he races without items, the WINGMAN protects him. " +
               "The team is classified when its SECOND car finishes: finish together and keep the lead ahead.";
    }
}
