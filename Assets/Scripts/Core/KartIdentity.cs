using System.Collections.Generic;
using UnityEngine;

/// Who drives a kart: name, colour, human/CPU, local split-screen index and
/// online slot. Added automatically to every VehicleController.
[DisallowMultipleComponent]
public class KartIdentity : MonoBehaviour
{
    public string displayName = "CPU";
    public Color  color = Color.white;
    public bool   isHuman;
    public bool   isLocal = true;          // false = remote online kart (driven by network snapshots)
    public int    localPlayerIndex = -1;   // 0..3 for split-screen players
    public int    netSlot = -1;            // online roster slot
    public int    team = -1;               // team mode: 0 = red, 1 = blue, -1 = no teams
    [System.NonSerialized] public bool wingman;   // constructors: the team's item carrier (the other one is the LEAD)
    /// Online: this kart's driver lost the connection (slot kept for a rejoin; never blocks the finish).
    [System.NonSerialized] public bool disconnected;
    /// Constructors roles: the lead races without items, the wingman protects him.
    public bool IsLead => Teams.HasRoles && team >= 0 && !wingman;
    public bool IsWingman => Teams.HasRoles && team >= 0 && wingman;

    public static readonly Color[] TeamColors = { new Color(1f, 0.28f, 0.25f), new Color(0.25f, 0.6f, 1f) };
    public static readonly string[] TeamNames = { "TEAM RED", "TEAM BLUE" };

    /// Team mates (never true when teams are off). Used for no friendly fire.
    public static bool SameTeam(VehicleController a, VehicleController b)
    {
        if (a == null || b == null || a == b) return false;
        int ta = For(a).team, tb = For(b).team;
        return ta >= 0 && ta == tb;
    }

    public static readonly List<KartIdentity> All = new List<KartIdentity>();

    VehicleController vehicle;
    LapTracker lap;

    public VehicleController Vehicle => vehicle != null ? vehicle : (vehicle = GetComponent<VehicleController>());

    public LapTracker Lap
    {
        get
        {
            if (lap == null && Vehicle != null && Vehicle.sphere != null)
                lap = Vehicle.sphere.GetComponent<LapTracker>();
            return lap;
        }
    }

    public bool IsLocalHuman => isHuman && isLocal;

    void OnEnable()  { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    public static KartIdentity For(VehicleController v)
    {
        if (v == null) return null;
        var id = v.GetComponent<KartIdentity>();
        if (id == null) id = v.gameObject.AddComponent<KartIdentity>();
        return id;
    }

    public static readonly Color[] PlayerColors =
    {
        new Color(1.00f, 0.25f, 0.25f), // P1 red
        new Color(0.25f, 0.55f, 1.00f), // P2 blue
        new Color(0.30f, 0.90f, 0.35f), // P3 green
        new Color(1.00f, 0.85f, 0.20f), // P4 yellow
        new Color(0.85f, 0.40f, 1.00f),
        new Color(1.00f, 0.55f, 0.15f),
        new Color(0.30f, 0.95f, 0.95f),
        new Color(0.95f, 0.95f, 0.95f),
        new Color(1.00f, 0.45f, 0.70f), // pink
        new Color(0.65f, 1.00f, 0.25f), // lime
    };
}
