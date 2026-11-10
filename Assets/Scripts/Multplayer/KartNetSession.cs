using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

/// Online / LAN sessions on top of Netcode for GameObjects.
///
/// Model: every machine simulates its own kart (client-side prediction for
/// free, zero input lag) and sends compact snapshots 20x per second. The host
/// simulates the CPU karts, owns the race flow (lobby, start, restart) and
/// relays snapshots between clients. No network prefabs are needed: all
/// traffic uses named messages, so the scene works as-is.
///
/// Connection: LAN by IP on port 7777, or Internet through Unity Relay join codes.

/// One player in the online lobby.
public class NetPlayer
{
    public ulong id;
    public string name;
    public byte character, color;
    public ushort kart;
    public byte team;        // constructors: the team he picked (Teams.Names index)
    public bool ready;
}

/// Online rejoin: where a returning player's kart was when the connection dropped (host's copy).
public class RejoinState
{
    public int slot, lap, next, gpRace;
    public float clock, lapTime, best, wear;
    public TyreCompound compound;
    public readonly Dictionary<string, int> gpTotals = new Dictionary<string, int>();
    public readonly List<int> absent = new List<int>();       // slots still disconnected
}

/// Event settings the host shows to everyone in the lobby (the start message stays authoritative).
public struct LobbySettings : INetworkSerializeByMemcpy
{
    public byte mode, laps, diff, racers;
    public sbyte track;      // -1 = Grand Prix
    public bool quali;
}
public class KartNetSession : MonoBehaviour
{
    public static KartNetSession Instance;

    public const ushort Port = 7777;
    public const int MaxPlayers = 10;
    /// Bump when the network messages change: Mac and Windows copies must be the same version.
    public const int ProtocolVersion = 19;
    const float SendRate = 20f;

    const string MsgHello = "KW_Hello", MsgLobby = "KW_Lobby", MsgStart = "KW_Start",
                 MsgState = "KW_State", MsgEvent = "KW_Event", MsgRestart = "KW_Restart", MsgNext = "KW_Next",
                 MsgVoice = "KW_Voice", MsgPref = "KW_Pref";

    public readonly List<NetPlayer> Players = new List<NetPlayer>();
    /// Host settings as last received (guests) or current (host).
    public LobbySettings Settings;
    public bool IsRelay { get; private set; }
    public NetPlayer Me { get { foreach (var p in Players) if (p.id == LocalId) return p; return null; } }
    public string JoinCode { get; private set; } = "";
    public string HostAddress { get; private set; } = "";

    public bool IsActive => nm != null && nm.IsListening && !nm.ShutdownInProgress;
    public bool IsHost   => nm != null && nm.IsHost;
    public ulong LocalId => nm != null ? nm.LocalClientId : 0;

    NetworkManager nm;
    UnityTransport utp;
    string localName = "Player";
    bool handlersRegistered;
    bool raceRunning;
    float sendTimer;
    readonly List<VehicleController> slotKarts = new List<VehicleController>();
    readonly List<ulong> slotOwners = new List<ulong>();
    List<RosterEntry> lastRoster;
    /// Players who lost the connection during a race: their slot waits for them until the session ends.
    readonly List<NetPlayer> dropped = new List<NetPlayer>();
    readonly Dictionary<VehicleController, List<Behaviour>> ghosted = new Dictionary<VehicleController, List<Behaviour>>();
    readonly Dictionary<VehicleController, List<Renderer>> ghostedR = new Dictionary<VehicleController, List<Renderer>>();
    readonly Dictionary<VehicleController, List<Collider>> ghostedC = new Dictionary<VehicleController, List<Collider>>();
    bool connecting;      // Relay sign-in / allocation in flight (a second click used to start a second host)

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void OnDestroy()
    {
        Unhook();
        if (Instance == this) Instance = null;
    }

    static KartGameModeManager Menu => KartGameModeManager.Instance;
    void Status(string s) { Menu?.SetOnlineStatus(s); Debug.Log("[KartNet] " + s); }

    // ════════════════════════════════════════════════════════════
    //  Connection
    // ════════════════════════════════════════════════════════════
    /// The NetworkManager lives for the whole game and is reused by every session. Destroying it
    /// while Netcode was closing the transport crashed the game (native segfault in
    /// UnityTransport.DisconnectLocalClient on a disposed driver) when leaving an online race.
    bool callbacksHooked;
    void EnsureManager()
    {
        if (nm != null)
        {
            if (!callbacksHooked) { nm.OnClientConnectedCallback += OnClientConnected; nm.OnClientDisconnectCallback += OnClientDisconnected; callbacksHooked = true; }
            return;
        }
        var go = new GameObject("NetworkManager");
        DontDestroyOnLoad(go);
        utp = go.AddComponent<UnityTransport>();
        nm  = go.AddComponent<NetworkManager>();
        nm.NetworkConfig = new NetworkConfig
        {
            NetworkTransport      = utp,
            EnableSceneManagement = false,   // everyone already has the race scene loaded
            ConnectionApproval    = false,
            TickRate              = 30,
        };
        nm.RunInBackground = true;
        Application.runInBackground = true;

        nm.OnClientConnectedCallback  += OnClientConnected;
        nm.OnClientDisconnectCallback += OnClientDisconnected;
        callbacksHooked = true;
    }

    /// A previous session is still closing (one or two frames after Shutdown).
    bool Busy(string what)
    {
        if (nm == null || !nm.ShutdownInProgress) return false;
        Status($"Closing the previous session ... press {what} again in a second.");
        return true;
    }

    public void HostLan(string playerName)
    {
        if (IsActive) { Status("Already connected."); return; }
        if (Busy("HOST")) return;
        localName = playerName;
        EnsureManager();
        utp.SetConnectionData("127.0.0.1", Port, "0.0.0.0");
        if (!nm.StartHost()) { Status("Could not host (is port 7777 in use?)"); return; }
        IsRelay = false;
        OnHostStarted();
        HostAddress = LocalIPv4();
        JoinCode = "";
        Status($"Hosting on LAN.  Friends join with IP:  <b>{HostAddress}</b>");
    }

    public void JoinLan(string ip, string playerName)
    {
        if (IsActive) { Status("Already connected."); return; }
        if (Busy("JOIN")) return;
        localName = playerName;
        EnsureManager();
        utp.SetConnectionData(ip, Port);
        if (!nm.StartClient()) { Status("Could not start client."); return; }
        IsRelay = false; HostAddress = ip;
        RegisterHandlers();
        Status($"Connecting to {ip}:{Port} ...");
    }

    public async void HostRelay(string playerName)
    {
        if (IsActive || connecting) { Status(connecting ? "Connecting ..." : "Already connected."); return; }
        if (Busy("HOST")) return;
        localName = playerName;
        connecting = true;
        try
        {
            Status("Signing in to Unity Services ...");
            await SignIn();
            var alloc = await RelayService.Instance.CreateAllocationAsync(MaxPlayers - 1);
            JoinCode = await RelayService.Instance.GetJoinCodeAsync(alloc.AllocationId);
            EnsureManager();
            utp.SetRelayServerData(alloc.ToRelayServerData("dtls"));
            if (!nm.StartHost()) { Status("Could not host through Relay."); return; }
            IsRelay = true;
            OnHostStarted();
            Status($"Hosting online.  Join code:  <b>{JoinCode}</b>");
        }
        catch (Exception e)
        {
            Status("Internet hosting failed: " + e.Message + "\n(Use HOST LAN, or enable Relay in the Unity Cloud dashboard.)");
        }
        finally { connecting = false; }
    }

    public async void JoinRelay(string code, string playerName)
    {
        if (IsActive || connecting) { Status(connecting ? "Connecting ..." : "Already connected."); return; }
        if (Busy("JOIN")) return;
        localName = playerName;
        connecting = true;
        try
        {
            Status("Signing in to Unity Services ...");
            await SignIn();
            var join = await RelayService.Instance.JoinAllocationAsync(code);
            EnsureManager();
            utp.SetRelayServerData(join.ToRelayServerData("dtls"));
            if (!nm.StartClient()) { Status("Could not join through Relay."); return; }
            IsRelay = true; JoinCode = code;
            RegisterHandlers();
            Status($"Joining {code} ...");
        }
        catch (Exception e)
        {
            Status("Join failed: " + e.Message);
        }
        finally { connecting = false; }
    }

    static async System.Threading.Tasks.Task SignIn()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
            await UnityServices.InitializeAsync();
        if (!AuthenticationService.Instance.IsSignedIn)
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    void OnHostStarted()
    {
        RegisterHandlers();
        Players.Clear();
        Players.Add(new NetPlayer { id = NetworkManager.ServerClientId, name = localName, character = (byte)PlayerProfile.Character, color = (byte)PlayerProfile.ColorIndex, kart = PlayerProfile.MyLook(), team = (byte)PlayerProfile.Team, ready = true });
        Settings = KartGameModeManager.CurrentLobbySettings();
        Menu?.RefreshOnline();
    }

    /// Leaves the session cleanly: no more messages are handled or sent, ghosted karts come back,
    /// then the transport closes. Safe to call twice and from inside a network callback.
    public void Shutdown()
    {
        raceRunning = false;
        Unhook();
        foreach (var k in new List<VehicleController>(ghosted.Keys)) Ghost(k, false);
        Players.Clear();
        dropped.Clear();
        slotKarts.Clear();
        slotOwners.Clear();
        lastRoster = null;
        JoinCode = HostAddress = "";
        if (nm != null)
        {
            if (callbacksHooked)
            {
                nm.OnClientConnectedCallback  -= OnClientConnected;
                nm.OnClientDisconnectCallback -= OnClientDisconnected;
                callbacksHooked = false;
            }
            try
            {
                var cm = nm.CustomMessagingManager;
                if (handlersRegistered && cm != null)
                    foreach (var m in new[] { MsgHello, MsgLobby, MsgStart, MsgState, MsgEvent, MsgRestart, MsgNext, MsgVoice, MsgPref })
                        cm.UnregisterNamedMessageHandler(m);
                // Netcode finishes the shutdown itself on its next update: never destroy the manager here
                if (nm.IsListening && !nm.ShutdownInProgress) nm.Shutdown(true);
            }
            catch (Exception e) { Debug.LogWarning("[KartNet] shutdown: " + e.Message); }
        }
        handlersRegistered = false;
        Menu?.RefreshOnline();
    }

    void OnClientConnected(ulong id)
    {
        if (!nm.IsHost && id == nm.LocalClientId)
        {
            Status("Connected! Waiting for the host to start ...");
            using var w = new FastBufferWriter(128, Allocator.Temp);
            w.WriteValueSafe(new FixedString64Bytes(Trim(localName)));
            w.WriteValueSafe((byte)PlayerProfile.Character);
            w.WriteValueSafe((byte)PlayerProfile.ColorIndex);
            w.WriteValueSafe(ProtocolVersion);
            w.WriteValueSafe(PlayerProfile.MyLook());
            w.WriteValueSafe((byte)PlayerProfile.Team);
            nm.CustomMessagingManager.SendNamedMessage(MsgHello, NetworkManager.ServerClientId, w, NetworkDelivery.ReliableSequenced);
        }
    }

    void OnClientDisconnected(ulong id)
    {
        if (nm == null) return;
        if (nm.IsHost)
        {
            if (id == NetworkManager.ServerClientId) return;
            var p = Players.Find(x => x.id == id);
            Players.RemoveAll(x => x.id == id);
            if (raceRunning && p != null && slotOwners.Contains(id))
            {
                // Mid-race: keep the slot (lap, checkpoint, tyres stay on the kart) for a rejoin
                dropped.RemoveAll(d => d.name == p.name);
                dropped.Add(p);
                for (int s = 0; s < slotOwners.Count; s++)
                    if (slotOwners[s] == id) { SetPresence(s, false); SendPresence(s, false, id); }
                Banner($"{p.name.ToUpper()} LOST THE CONNECTION\n<size=55%>SLOT KEPT  -  JOIN AGAIN WITH THE SAME CODE AND NAME</size>", new Color(1f, 0.6f, 0.25f));
            }
            BroadcastLobby();
            Menu?.RefreshOnline();
        }
        else if (id == nm.LocalClientId || id == NetworkManager.ServerClientId)
        {
            string reason = string.IsNullOrEmpty(nm.DisconnectReason) ? "Disconnected from host." : nm.DisconnectReason;
            Shutdown();
            Menu?.OnNetworkLost(reason);
        }
    }

    // ════════════════════════════════════════════════════════════
    //  Messages
    // ════════════════════════════════════════════════════════════
    void RegisterHandlers()
    {
        if (handlersRegistered || nm == null) return;
        var cm = nm.CustomMessagingManager;
        if (cm == null) return;
        cm.RegisterNamedMessageHandler(MsgHello,   OnHello);
        cm.RegisterNamedMessageHandler(MsgLobby,   OnLobby);
        cm.RegisterNamedMessageHandler(MsgStart,   OnStart);
        cm.RegisterNamedMessageHandler(MsgState,   OnState);
        cm.RegisterNamedMessageHandler(MsgEvent,   OnEvent);
        cm.RegisterNamedMessageHandler(MsgRestart, OnRestart);
        cm.RegisterNamedMessageHandler(MsgNext,    OnNextRace);
        cm.RegisterNamedMessageHandler(MsgVoice,   OnVoice);
        cm.RegisterNamedMessageHandler(MsgPref,    OnPref);
        handlersRegistered = true;
        Hook();
    }

    void Hook()
    {
        KartItemHolder.OnBananaDropped += LocalBananaDropped;
        BananaPeel.OnBananaHit += LocalBananaHit;
        Weapons.OnFired += LocalWeaponFired;
        Weapons.OnProjectileHit += LocalProjectileHit;
        TeamRadio.SendVoice = LocalVoice;
        TeamRadio.SendQuick = LocalQuick;
        QualifyingSession.SendProgress -= LocalQuali; QualifyingSession.SendProgress += LocalQuali;
        QualifyingSession.SendResult -= LocalQualiResult; QualifyingSession.SendResult += LocalQualiResult;
        QualifyingSession.SendTyrePick -= LocalTyrePick; QualifyingSession.SendTyrePick += LocalTyrePick;
        RelayRace.SendSwap = LocalRelaySwap;
        Rivalry.SendHit = LocalHitFeed;
        KartItemHolder.SendMateShield = LocalMateShield;
        SafetyCar.Send -= LocalVsc; SafetyCar.Send += LocalVsc;
        RepairBubbles.SendTaken -= LocalBubble; RepairBubbles.SendTaken += LocalBubble;
    }

    void Unhook()
    {
        KartItemHolder.OnBananaDropped -= LocalBananaDropped;
        BananaPeel.OnBananaHit -= LocalBananaHit;
        Weapons.OnFired -= LocalWeaponFired;
        Weapons.OnProjectileHit -= LocalProjectileHit;
        if (TeamRadio.SendVoice == (Action<int, byte[], int>)LocalVoice) TeamRadio.SendVoice = null;
        if (TeamRadio.SendQuick == (Action<int, int>)LocalQuick) TeamRadio.SendQuick = null;
        QualifyingSession.SendProgress -= LocalQuali;
        QualifyingSession.SendResult -= LocalQualiResult;
        QualifyingSession.SendTyrePick -= LocalTyrePick;
        RelayRace.SendSwap = null;
        Rivalry.SendHit = null;
        KartItemHolder.SendMateShield = null;
        SafetyCar.Send -= LocalVsc;
        RepairBubbles.SendTaken -= LocalBubble;
        if (RaceManager.Instance != null) RaceManager.Instance.OnRaceFinished -= HostClassification;
    }

    public int SlotOf(VehicleController k) => slotKarts.IndexOf(k);
    VehicleController KartAt(int slot) => slot >= 0 && slot < slotKarts.Count ? slotKarts[slot] : null;

    // ── Team radio ──
    void LocalVoice(int slot, byte[] data, int length)
    {
        if (!IsActive || slot < 0) return;
        using var w = new FastBufferWriter(length + 8, Allocator.Temp);
        w.WriteValueSafe((byte)slot);
        w.WriteValueSafe((ushort)length);
        w.WriteBytesSafe(data, length);
        if (nm.IsHost)
            foreach (var cid in OtherClients(ulong.MaxValue))
                nm.CustomMessagingManager.SendNamedMessage(MsgVoice, cid, w, NetworkDelivery.UnreliableSequenced);
        else
            nm.CustomMessagingManager.SendNamedMessage(MsgVoice, NetworkManager.ServerClientId, w, NetworkDelivery.UnreliableSequenced);
    }

    void OnVoice(ulong sender, FastBufferReader r)
    {
        r.ReadValueSafe(out byte slot);
        r.ReadValueSafe(out ushort length);
        var data = new byte[length];
        r.ReadBytesSafe(ref data, length);
        if (nm.IsHost)
        {
            using var w = new FastBufferWriter(length + 8, Allocator.Temp);
            w.WriteValueSafe(slot); w.WriteValueSafe(length); w.WriteBytesSafe(data, length);
            foreach (var cid in OtherClients(sender))
                nm.CustomMessagingManager.SendNamedMessage(MsgVoice, cid, w, NetworkDelivery.UnreliableSequenced);
        }
        if (slot < slotOwners.Count && slotOwners[slot] == LocalId) return;
        TeamRadio.Ensure().ReceiveVoice(KartAt(slot), slot, data, length);
    }

    // ── Qualifying ──
    void LocalQuali(int slot, byte status, float time)
    {
        if (!IsActive) return;
        using var w = new FastBufferWriter(16, Allocator.Temp);
        w.WriteValueSafe(EvQuali); w.WriteValueSafe((byte)slot); w.WriteValueSafe(status); w.WriteValueSafe(time);
        SendEvent(w, ulong.MaxValue);
    }

    void LocalQualiResult(int[] order, float[] times)
    {
        if (!IsActive || !IsHost) return;
        using var w = new FastBufferWriter(16 + order.Length * 6, Allocator.Temp);
        w.WriteValueSafe(EvQualiResult); w.WriteValueSafe((byte)order.Length);
        for (int i = 0; i < order.Length; i++) { w.WriteValueSafe((byte)order[i]); w.WriteValueSafe(i < times.Length ? times[i] : 9999f); }
        SendEvent(w, ulong.MaxValue);
    }

    void LocalBubble(int index, VehicleController k)
    {
        if (!IsActive) return;
        int slot = SlotOf(k);
        if (slot < 0) return;
        using var w = new FastBufferWriter(8, Allocator.Temp);
        w.WriteValueSafe(EvBubble); w.WriteValueSafe((byte)index); w.WriteValueSafe((byte)slot);
        SendEvent(w, ulong.MaxValue);
    }

    void LocalTyrePick(int slot, byte compound)
    {
        if (!IsActive) return;
        using var w = new FastBufferWriter(8, Allocator.Temp);
        w.WriteValueSafe(EvTyrePick); w.WriteValueSafe((byte)slot); w.WriteValueSafe(compound);
        SendEvent(w, ulong.MaxValue);
    }

    void LocalQuick(int slot, int index)
    {
        if (!IsActive || slot < 0) return;
        using var w = new FastBufferWriter(16, Allocator.Temp);
        w.WriteValueSafe(EvRadio); w.WriteValueSafe((byte)slot); w.WriteValueSafe((byte)index);
        SendEvent(w, ulong.MaxValue);
    }

    IEnumerable<ulong> OtherClients(ulong except)
    {
        foreach (var id in nm.ConnectedClientsIds)
            if (id != NetworkManager.ServerClientId && id != except) yield return id;
    }

    static string Trim(string s) => string.IsNullOrEmpty(s) ? "Player" : (s.Length > 14 ? s.Substring(0, 14) : s);

    // ── Lobby ──
    void OnHello(ulong sender, FastBufferReader r)
    {
        if (!nm.IsHost) return;
        r.ReadValueSafe(out FixedString64Bytes name);
        r.ReadValueSafe(out byte character);
        r.ReadValueSafe(out byte color);
        int version = 0;
        if (r.TryBeginRead(sizeof(int))) r.ReadValueSafe(out version);
        ushort kartLook = 0; byte team = 0;
        if (version == ProtocolVersion && r.TryBeginRead(3)) { r.ReadValueSafe(out kartLook); r.ReadValueSafe(out team); }
        if (version != ProtocolVersion)
        {
            nm.DisconnectClient(sender, $"Different game version (host v{ProtocolVersion}, you v{version}). Everyone needs the same build.");
            return;
        }
        if (raceRunning)
        {
            var back = dropped.Find(d => string.Equals(d.name, name.ToString(), StringComparison.OrdinalIgnoreCase));
            var rm = RaceManager.Instance;
            if (back != null && rm != null && rm.state == RaceState.Racing) { Rejoin(sender, back); return; }
            nm.DisconnectClient(sender, back != null ? "The race is between rounds. Try to rejoin in a few seconds."
                                                     : "Race already in progress. Try again after it ends.\n(Dropped players rejoin with the SAME name.)");
            return;
        }
        if (Players.Count >= MaxPlayers) { nm.DisconnectClient(sender, "Lobby is full."); return; }
        Players.RemoveAll(p => p.id == sender);
        // Avoid colour clashes: take the next free colour if someone already has it
        for (int tries = 0; tries < 8 && Players.Exists(pl => pl.color == color); tries++) color = (byte)((color + 1) % 8);
        Players.Add(new NetPlayer { id = sender, name = name.ToString(), character = character, color = color, kart = kartLook, team = FreeTeam(team, sender) });
        BroadcastLobby();
        Menu?.RefreshOnline();
        Status($"{name} joined. {Players.Count}/{MaxPlayers} players.");
    }

    /// A constructor seats two drivers: a full one sends the player to the next with room.
    byte FreeTeam(byte wish, ulong who)
    {
        for (int k = 0; k < Teams.Count; k++)
        {
            int t = (wish + k) % Teams.Count;
            if (Players.FindAll(p => p.id != who && p.team == t).Count < 2) return (byte)t;
        }
        return wish;
    }

    public void BroadcastLobby()
    {
        if (nm == null || !nm.IsHost) return;
        Settings = KartGameModeManager.CurrentLobbySettings();
        using var w = new FastBufferWriter(1400, Allocator.Temp);
        w.WriteValueSafe(Settings);
        w.WriteValueSafe((byte)Players.Count);
        foreach (var p in Players)
        {
            w.WriteValueSafe(p.id);
            w.WriteValueSafe(new FixedString64Bytes(p.name));
            w.WriteValueSafe(p.character);
            w.WriteValueSafe(p.color);
            w.WriteValueSafe(p.kart);
            w.WriteValueSafe(p.team);
            w.WriteValueSafe(p.ready);
        }
        foreach (var id in OtherClients(ulong.MaxValue))
            nm.CustomMessagingManager.SendNamedMessage(MsgLobby, id, w, NetworkDelivery.ReliableSequenced);
        Menu?.RefreshOnline();
    }

    void OnLobby(ulong sender, FastBufferReader r)
    {
        r.ReadValueSafe(out Settings);
        r.ReadValueSafe(out byte count);
        Players.Clear();
        for (int i = 0; i < count; i++)
        {
            r.ReadValueSafe(out ulong id);
            r.ReadValueSafe(out FixedString64Bytes name);
            r.ReadValueSafe(out byte ch);
            r.ReadValueSafe(out byte co);
            r.ReadValueSafe(out ushort look);
            r.ReadValueSafe(out byte team);
            r.ReadValueSafe(out bool ready);
            Players.Add(new NetPlayer { id = id, name = name.ToString(), character = ch, color = co, kart = look, team = team, ready = ready });
        }
        Teams.Mode = (TeamMode)Settings.mode;
        Menu?.RefreshOnline();
    }

    /// Lobby: this player's constructor and READY state (guests ask the host, who re-broadcasts).
    public void SetMyPrefs(int team, bool ready)
    {
        if (!IsActive) return;
        team = ((team % Teams.Count) + Teams.Count) % Teams.Count;
        if (IsHost)
        {
            var me = Me; if (me == null) return;
            me.team = FreeTeam((byte)team, me.id); me.ready = ready;
            BroadcastLobby();
            return;
        }
        using var w = new FastBufferWriter(8, Allocator.Temp);
        w.WriteValueSafe((byte)team);
        w.WriteValueSafe(ready);
        nm.CustomMessagingManager.SendNamedMessage(MsgPref, NetworkManager.ServerClientId, w, NetworkDelivery.ReliableSequenced);
    }

    void OnPref(ulong sender, FastBufferReader r)
    {
        if (!nm.IsHost) return;
        r.ReadValueSafe(out byte team);
        r.ReadValueSafe(out bool ready);
        var p = Players.Find(x => x.id == sender);
        if (p == null) return;
        p.team = FreeTeam(team, sender); p.ready = ready;
        BroadcastLobby();
    }

    // ── Race start ──
    public void HostStartRace(int laps, AIDifficulty difficulty, int track, bool grandPrix)
    {
        if (!IsHost) return;
        var roster = KartGameModeManager.OnlineRoster(Players);
        var log = new System.Text.StringBuilder("[KW] online start: ");
        foreach (var p in Players) log.Append($"{p.name} wish {p.team}  ");
        foreach (var e in roster) if (e.isHuman) log.Append($"| {e.name} -> {e.team}{(e.wingman ? "W" : "L")} ");
        Debug.Log(log.ToString());

        dropped.Clear();
        using var w = new FastBufferWriter(2048, Allocator.Temp);
        WriteStart(w, roster, laps, difficulty, track, grandPrix);
        w.WriteValueSafe(false);                              // not a rejoin
        foreach (var id in OtherClients(ulong.MaxValue))
            nm.CustomMessagingManager.SendNamedMessage(MsgStart, id, w, NetworkDelivery.ReliableSequenced);

        StartLocal(roster, laps, difficulty, track);
    }

    static void WriteStart(FastBufferWriter w, List<RosterEntry> roster, int laps, AIDifficulty difficulty, int track, bool grandPrix)
    {
        w.WriteValueSafe((byte)laps);
        w.WriteValueSafe((byte)difficulty);
        w.WriteValueSafe((byte)track);
        w.WriteValueSafe(grandPrix);
        w.WriteValueSafe((byte)Teams.Mode);
        w.WriteValueSafe(QualifyingSession.Enabled);      // the host decides: everyone qualifies or nobody does
        w.WriteValueSafe((byte)Weather.Setting);          // same weather on every machine
        w.WriteValueSafe((byte)roster.Count);
        foreach (var e in roster)
        {
            w.WriteValueSafe(new FixedString64Bytes(e.name));
            w.WriteValueSafe(e.isHuman);
            w.WriteValueSafe(e.owner);
            w.WriteValueSafe(e.colorIndex);
            w.WriteValueSafe(e.character);
            w.WriteValueSafe(e.kart);
            w.WriteValueSafe(e.team);
            w.WriteValueSafe(e.wingman);
        }
    }

    // ── Rejoin (host): the returning player gets the race as it is now and his kart back ──
    void Rejoin(ulong sender, NetPlayer back)
    {
        var rm = RaceManager.Instance;
        ulong old = back.id;
        back.id = sender; back.ready = true;
        dropped.Remove(back);
        Players.Add(back);
        int slot = -1;
        for (int s = 0; s < slotOwners.Count; s++)
            if (slotOwners[s] == old) { slotOwners[s] = sender; if (slot < 0) slot = s; }
        if (lastRoster != null)
            for (int s = 0; s < lastRoster.Count; s++)
                if (lastRoster[s].owner == old) { var e = lastRoster[s]; e.owner = sender; lastRoster[s] = e; }
        var kart = KartAt(slot);
        if (slot < 0 || kart == null || lastRoster == null) { nm.DisconnectClient(sender, "Could not find your kart. Wait for the next race."); return; }
        var lt = rm.GetLap(kart);

        using var w = new FastBufferWriter(4096, Allocator.Temp);
        WriteStart(w, lastRoster, rm.totalLaps, KartAIInput.GlobalDifficulty, TrackSelector.Current, GrandPrix.Active);
        w.WriteValueSafe(true);
        w.WriteValueSafe((byte)slot);
        w.WriteValueSafe((short)(lt != null ? lt.currentLap : 0));
        w.WriteValueSafe((byte)(lt != null ? lt.nextCheckpoint : 0));
        w.WriteValueSafe(rm.RaceClock);
        w.WriteValueSafe(lt != null ? lt.currentLapTime : 0f);
        w.WriteValueSafe(lt != null ? lt.bestLapTime : 0f);
        w.WriteValueSafe((byte)kart.tyreCompound);
        w.WriteValueSafe(kart.tireWear);
        w.WriteValueSafe((byte)GrandPrix.Race);
        w.WriteValueSafe((byte)GrandPrix.Total.Count);
        foreach (var kv in GrandPrix.Total) { w.WriteValueSafe(new FixedString64Bytes(kv.Key)); w.WriteValueSafe(kv.Value); }
        var absent = new List<int>();
        for (int s = 0; s < slotKarts.Count; s++) if (slotKarts[s] != null && KartIdentity.For(slotKarts[s]).disconnected && s != slot) absent.Add(s);
        w.WriteValueSafe((byte)absent.Count);
        foreach (int s in absent) w.WriteValueSafe((byte)s);
        nm.CustomMessagingManager.SendNamedMessage(MsgStart, sender, w, NetworkDelivery.ReliableFragmentedSequenced);

        for (int s = 0; s < slotOwners.Count; s++)
            if (slotOwners[s] == sender) { SetPresence(s, true); SendPresence(s, true, sender); }
        Banner($"{back.name.ToUpper()} IS BACK!", new Color(0.35f, 1f, 0.5f));
        Status($"{back.name} rejoined the race.");
        BroadcastLobby();
    }

    // ── Presence: a dropped player's kart is hidden and never blocks the finish ──
    void SetPresence(int slot, bool present)
    {
        var k = KartAt(slot);
        if (k == null) return;
        var id = KartIdentity.For(k);
        id.disconnected = !present;
        Ghost(k, !present);
        var tag = k.GetComponentInChildren<KartNameTag>(true);
        if (tag == null) foreach (var t in FindObjectsByType<KartNameTag>()) if (t.Owner == k) tag = t;
        if (tag != null) tag.gameObject.SetActive(present);
    }

    void Ghost(VehicleController k, bool hide)
    {
        if (k == null) return;
        var root = k.transform.parent != null ? k.transform.parent : k.transform;
        if (hide)
        {
            if (ghostedR.ContainsKey(k)) return;
            var rs = new List<Renderer>(); var cs = new List<Collider>(); var bs = new List<Behaviour>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (r.enabled) { rs.Add(r); r.enabled = false; }
            foreach (var c in root.GetComponentsInChildren<Collider>(true)) if (c.enabled) { cs.Add(c); c.enabled = false; }
            foreach (var a in root.GetComponentsInChildren<AudioSource>(true)) if (a.enabled) { bs.Add(a); a.enabled = false; }
            ghostedR[k] = rs; ghostedC[k] = cs; ghosted[k] = bs;
            return;
        }
        if (ghostedR.TryGetValue(k, out var rr)) foreach (var r in rr) if (r != null) r.enabled = true;
        if (ghostedC.TryGetValue(k, out var cc)) foreach (var c in cc) if (c != null) c.enabled = true;
        if (ghosted.TryGetValue(k, out var bb)) foreach (var b in bb) if (b != null) b.enabled = true;
        ghostedR.Remove(k); ghostedC.Remove(k); ghosted.Remove(k);
    }

    void SendPresence(int slot, bool present, ulong owner)
    {
        if (!IsActive) return;
        using var w = new FastBufferWriter(16, Allocator.Temp);
        w.WriteValueSafe(EvPresence); w.WriteValueSafe((byte)slot); w.WriteValueSafe(present); w.WriteValueSafe(owner);
        foreach (var cid in OtherClients(owner))
            nm.CustomMessagingManager.SendNamedMessage(MsgEvent, cid, w, NetworkDelivery.ReliableSequenced);
    }

    static void Banner(string text, Color c)
    {
        foreach (var hud in FindObjectsByType<RaceHUD>()) hud.ShowBanner(text, c, 3f);
    }

    // ── Results: the host's classification is the official one ──
    void HostClassification()
    {
        if (!IsActive || !IsHost) return;
        var rm = RaceManager.Instance;
        if (rm == null) return;
        var order = new List<VehicleController>(rm.Standings);
        var timing = RaceTiming.Instance;
        var fl = timing != null ? timing.FastestKart : null;
        float flt = timing != null ? timing.FastestLap : 0f;
        rm.ApplyClassification(order, fl, flt);          // freeze the host's own board too
        using var w = new FastBufferWriter(64 + order.Count * 8, Allocator.Temp);
        w.WriteValueSafe(EvClassification);
        w.WriteValueSafe((byte)order.Count);
        foreach (var k in order) w.WriteValueSafe((byte)Mathf.Max(0, slotKarts.IndexOf(k)));
        w.WriteValueSafe((byte)(fl != null ? Mathf.Max(0, slotKarts.IndexOf(fl)) : 255));
        w.WriteValueSafe(flt);
        SendEvent(w, ulong.MaxValue);
    }

    void OnStart(ulong sender, FastBufferReader r)
    {
        r.ReadValueSafe(out byte laps);
        r.ReadValueSafe(out byte diff);
        r.ReadValueSafe(out byte track);
        r.ReadValueSafe(out bool gp);
        if (gp) GrandPrix.Begin(); else GrandPrix.Stop();
        r.ReadValueSafe(out byte teams);
        Teams.Mode = Teams.Sanitize(teams);
        r.ReadValueSafe(out bool quali);
        QualifyingSession.Enabled = quali;
        r.ReadValueSafe(out byte weather);
        Weather.Setting = weather;                         // the host's choice, for this session only
        r.ReadValueSafe(out byte count);
        var roster = new List<RosterEntry>();
        for (int i = 0; i < count; i++)
        {
            r.ReadValueSafe(out FixedString64Bytes name);
            r.ReadValueSafe(out bool human);
            r.ReadValueSafe(out ulong owner);
            r.ReadValueSafe(out byte color);
            r.ReadValueSafe(out byte chr);
            r.ReadValueSafe(out ushort look);
            r.ReadValueSafe(out sbyte team);
            r.ReadValueSafe(out bool wing);
            roster.Add(new RosterEntry { name = name.ToString(), isHuman = human, owner = owner, colorIndex = color, character = chr, kart = look, team = team, wingman = wing });
        }
        RejoinState rejoin = null;
        if (r.TryBeginRead(1))
        {
            r.ReadValueSafe(out bool isRejoin);
            if (isRejoin)
            {
                rejoin = new RejoinState();
                r.ReadValueSafe(out byte slot); rejoin.slot = slot;
                r.ReadValueSafe(out short lap); rejoin.lap = lap;
                r.ReadValueSafe(out byte next); rejoin.next = next;
                r.ReadValueSafe(out rejoin.clock);
                r.ReadValueSafe(out rejoin.lapTime);
                r.ReadValueSafe(out rejoin.best);
                r.ReadValueSafe(out byte comp); rejoin.compound = (TyreCompound)comp;
                r.ReadValueSafe(out rejoin.wear);
                r.ReadValueSafe(out byte gpRace); rejoin.gpRace = gpRace;
                r.ReadValueSafe(out byte n);
                for (int i = 0; i < n; i++) { r.ReadValueSafe(out FixedString64Bytes nm2); r.ReadValueSafe(out int pts); rejoin.gpTotals[nm2.ToString()] = pts; }
                r.ReadValueSafe(out byte na);
                for (int i = 0; i < na; i++) { r.ReadValueSafe(out byte a); rejoin.absent.Add(a); }
            }
        }
        StartLocal(roster, laps, (AIDifficulty)diff, track, rejoin);
    }

    void StartLocal(List<RosterEntry> roster, int laps, AIDifficulty diff, int track, RejoinState rejoin = null)
    {
        slotOwners.Clear();
        foreach (var e in roster) slotOwners.Add(e.owner);
        lastRoster = new List<RosterEntry>(roster);
        raceRunning = true;
        var rm = RaceManager.Instance;
        if (rm != null) { rm.OnRaceFinished -= HostClassification; rm.OnRaceFinished += HostClassification; }
        Menu?.BeginOnlineRace(roster, LocalId, laps, diff, track, rejoin);
        if (rejoin != null) foreach (int s in rejoin.absent) SetPresence(s, false);
    }

    public void RegisterKarts(List<VehicleController> karts)
    {
        foreach (var k in new List<VehicleController>(ghosted.Keys)) Ghost(k, false);
        slotKarts.Clear();
        slotKarts.AddRange(karts);
        // Players still away from an earlier race keep their slot hidden
        if (IsHost)
            foreach (var d in dropped)
                for (int s = 0; s < slotOwners.Count; s++)
                    if (slotOwners[s] == d.id) { SetPresence(s, false); SendPresence(s, false, d.id); }
    }

    public void HostRestart()
    {
        if (!IsHost) return;
        using var w = new FastBufferWriter(8, Allocator.Temp);
        w.WriteValueSafe((byte)1);
        foreach (var id in OtherClients(ulong.MaxValue))
            nm.CustomMessagingManager.SendNamedMessage(MsgRestart, id, w, NetworkDelivery.ReliableSequenced);
        Menu?.OnNetworkRestart();
    }

    void OnRestart(ulong sender, FastBufferReader r) => Menu?.OnNetworkRestart();

    public void HostNextRace(int track)
    {
        if (!IsHost) return;
        using var w = new FastBufferWriter(8, Allocator.Temp);
        w.WriteValueSafe((byte)track);
        foreach (var id in OtherClients(ulong.MaxValue))
            nm.CustomMessagingManager.SendNamedMessage(MsgNext, id, w, NetworkDelivery.ReliableSequenced);
        Menu?.OnNetworkNextRace(track);
    }

    void OnNextRace(ulong sender, FastBufferReader r)
    {
        r.ReadValueSafe(out byte track);
        Menu?.OnNetworkNextRace(track);
    }

    // ── Kart snapshots ──
    void Update()
    {
        if (!IsActive || !raceRunning || slotKarts.Count == 0) return;
        sendTimer -= Time.unscaledDeltaTime;
        if (sendTimer > 0f) return;
        sendTimer = 1f / SendRate;

        var mine = new List<int>();
        for (int i = 0; i < slotKarts.Count && i < slotOwners.Count; i++)
            if (slotOwners[i] == LocalId && slotKarts[i] != null) mine.Add(i);
        if (mine.Count == 0) return;

        using var w = new FastBufferWriter(64 + mine.Count * 64, Allocator.Temp);
        w.WriteValueSafe((byte)mine.Count);
        foreach (int slot in mine) WriteKart(w, slot, slotKarts[slot]);

        if (nm.IsHost)
        {
            foreach (var id in OtherClients(ulong.MaxValue))
                nm.CustomMessagingManager.SendNamedMessage(MsgState, id, w, NetworkDelivery.UnreliableSequenced);
        }
        else
        {
            nm.CustomMessagingManager.SendNamedMessage(MsgState, NetworkManager.ServerClientId, w, NetworkDelivery.UnreliableSequenced);
        }
    }

    void WriteKart(FastBufferWriter w, int slot, VehicleController k)
    {
        var lt = RaceManager.Instance != null ? RaceManager.Instance.GetLap(k) : null;
        byte flags = 0;
        if (k.drifting) flags |= RemoteKartDriver.FlagDrifting;
        if (k.CurrentDriftDirection > 0) flags |= RemoteKartDriver.FlagDriftRight;
        if (k.isBoosting) flags |= RemoteKartDriver.FlagBoosting;
        if (k.isSpunOut) flags |= RemoteKartDriver.FlagSpun;
        if (lt != null && lt.finished) flags |= RemoteKartDriver.FlagFinished;
        if (k.IsInvulnerable) flags |= RemoteKartDriver.FlagStar;
        var shield = k.GetComponent<KartShield>();
        if (shield != null && shield.IsUp) flags |= RemoteKartDriver.FlagShield;
        var pit = k.GetComponent<PitStop>();
        if (pit != null && pit.InPitLane) flags |= RemoteKartDriver.FlagPit;
        // mode byte: bits 0-1 drift level, 2-3 tyre compound, 4-7 tyre wear (0..15)
        byte packed = (byte)((k.driftMode & 3) | (((int)k.tyreCompound & 3) << 2) | (Mathf.Clamp(Mathf.RoundToInt(k.tireWear * 15f), 0, 15) << 4));

        w.WriteValueSafe((byte)slot);
        w.WriteValueSafe(k.sphere.position);
        w.WriteValueSafe(k.transform.eulerAngles.y);
        w.WriteValueSafe(k.sphere.linearVelocity);
        w.WriteValueSafe((short)(k.steerInput * 1000f));
        w.WriteValueSafe(flags);
        w.WriteValueSafe(packed);
        w.WriteValueSafe((byte)(lt != null ? lt.currentLap : 0));
        w.WriteValueSafe((byte)(lt != null ? lt.nextCheckpoint : 0));
        w.WriteValueSafe(lt != null ? lt.finishTime : 0f);
        w.WriteValueSafe(lt != null ? lt.lastLapTime : 0f);
        w.WriteValueSafe(lt != null ? lt.bestLapTime : 0f);
        w.WriteValueSafe(pit != null ? pit.BestStopTime : 0f);
    }

    void OnState(ulong sender, FastBufferReader r)
    {
        r.ReadValueSafe(out byte count);
        bool relay = nm.IsHost;
        FastBufferWriter w = relay ? new FastBufferWriter(64 + count * 64, Allocator.Temp) : default;
        try
        {
            if (relay) w.WriteValueSafe(count);
            for (int i = 0; i < count; i++)
            {
                r.ReadValueSafe(out byte slot);
                r.ReadValueSafe(out Vector3 pos);
                r.ReadValueSafe(out float yaw);
                r.ReadValueSafe(out Vector3 vel);
                r.ReadValueSafe(out short steer);
                r.ReadValueSafe(out byte flags);
                r.ReadValueSafe(out byte mode);
                r.ReadValueSafe(out byte lap);
                r.ReadValueSafe(out byte next);
                r.ReadValueSafe(out float finTime);
                r.ReadValueSafe(out float lastLap);
                r.ReadValueSafe(out float bestLap);
                r.ReadValueSafe(out float bestStop);

                if (relay)
                {
                    w.WriteValueSafe(slot); w.WriteValueSafe(pos); w.WriteValueSafe(yaw); w.WriteValueSafe(vel);
                    w.WriteValueSafe(steer); w.WriteValueSafe(flags); w.WriteValueSafe(mode);
                    w.WriteValueSafe(lap); w.WriteValueSafe(next); w.WriteValueSafe(finTime);
                    w.WriteValueSafe(lastLap); w.WriteValueSafe(bestLap); w.WriteValueSafe(bestStop);
                }

                if (slot >= slotKarts.Count || slot >= slotOwners.Count || slotOwners[slot] == LocalId) continue;
                var kart = slotKarts[slot];
                if (kart == null) continue;
                var driver = kart.GetComponent<RemoteKartDriver>();
                if (driver == null || !driver.enabled) continue;
                kart.tyreCompound = (TyreCompound)Mathf.Min(2, (mode >> 2) & 3);
                kart.tireWear = (mode >> 4) / 15f;
                kart.remoteInPit = (flags & RemoteKartDriver.FlagPit) != 0;
                if (bestStop > 0f) PitStop.For(kart).SetRemoteBestStop(bestStop);
                driver.Push(new RemoteKartDriver.Snapshot
                {
                    position = pos, yaw = yaw, velocity = vel, steer = steer / 1000f, flags = flags, driftMode = (byte)(mode & 3)
                }, lap, next, finTime, lastLap, bestLap);
            }

            if (relay)
                foreach (var id in OtherClients(sender))
                    nm.CustomMessagingManager.SendNamedMessage(MsgState, id, w, NetworkDelivery.UnreliableSequenced);
        }
        finally
        {
            if (relay) w.Dispose();
        }
    }

    // ── Item events (bananas) ──
    const byte EvBananaDrop = 1, EvBananaHit = 2, EvFire = 3, EvProjectileHit = 4, EvRadio = 5, EvQuali = 6, EvQualiResult = 7, EvRelaySwap = 8, EvHitFeed = 9, EvMateShield = 10, EvVsc = 11, EvPresence = 12, EvClassification = 13, EvTyrePick = 14, EvBubble = 15;

    void LocalWeaponFired(Weapons.Kind kind, int id, VehicleController owner, Vector3 pos, Vector3 vel, VehicleController target)
    {
        if (!IsActive) return;
        using var w = new FastBufferWriter(96, Allocator.Temp);
        w.WriteValueSafe(EvFire); w.WriteValueSafe((byte)kind); w.WriteValueSafe(id);
        w.WriteValueSafe((byte)Mathf.Max(0, slotKarts.IndexOf(owner)));
        w.WriteValueSafe(pos); w.WriteValueSafe(vel);
        w.WriteValueSafe((byte)(target != null ? Mathf.Max(0, slotKarts.IndexOf(target)) : 255));
        SendEvent(w, ulong.MaxValue);
    }

    // ── Relay driver change (sent by the outgoing kart's owner) ──
    void LocalRelaySwap(VehicleController outgoing, VehicleController incoming, TyreCompound compound, int lap, int next, float lapTime, float best)
    {
        if (!IsActive) return;
        int a = slotKarts.IndexOf(outgoing), b = slotKarts.IndexOf(incoming);
        if (a < 0 || b < 0) return;
        using var w = new FastBufferWriter(32, Allocator.Temp);
        WriteSwap(w, (byte)a, (byte)b, (byte)compound, (short)lap, (byte)next, lapTime, best);
        SendEvent(w, ulong.MaxValue);
    }

    // ── Hit feed (who hit whom: revenge / bounty FLOW for the attacker) ──
    void LocalHitFeed(VehicleController victim, VehicleController attacker, byte what)
    {
        if (!IsActive) return;
        int v = slotKarts.IndexOf(victim), a = attacker != null ? slotKarts.IndexOf(attacker) : -1;
        if (v < 0) return;
        using var w = new FastBufferWriter(16, Allocator.Temp);
        w.WriteValueSafe(EvHitFeed); w.WriteValueSafe((byte)v); w.WriteValueSafe((byte)(a < 0 ? 255 : a)); w.WriteValueSafe(what);
        SendEvent(w, ulong.MaxValue);
    }

    // ── Constructors: the wingman's shield also covers his (remote) lead ──
    void LocalMateShield(VehicleController lead)
    {
        if (!IsActive) return;
        int v = slotKarts.IndexOf(lead);
        if (v < 0) return;
        using var w = new FastBufferWriter(8, Allocator.Temp);
        w.WriteValueSafe(EvMateShield); w.WriteValueSafe((byte)v);
        SendEvent(w, ulong.MaxValue);
    }

    // ── Virtual safety car (host only: start / end) ──
    void LocalVsc(bool on, float seconds)
    {
        if (!IsActive || !IsHost) return;
        using var w = new FastBufferWriter(16, Allocator.Temp);
        w.WriteValueSafe(EvVsc); w.WriteValueSafe(on); w.WriteValueSafe(seconds);
        SendEvent(w, ulong.MaxValue);
    }

    static void WriteSwap(FastBufferWriter w, byte a, byte b, byte compound, short lap, byte next, float lapTime, float best)
    {
        w.WriteValueSafe(EvRelaySwap); w.WriteValueSafe(a); w.WriteValueSafe(b); w.WriteValueSafe(compound);
        w.WriteValueSafe(lap); w.WriteValueSafe(next); w.WriteValueSafe(lapTime); w.WriteValueSafe(best);
    }

    void LocalProjectileHit(int id)
    {
        if (!IsActive) return;
        using var w = new FastBufferWriter(32, Allocator.Temp);
        w.WriteValueSafe(EvProjectileHit); w.WriteValueSafe(id);
        SendEvent(w, ulong.MaxValue);
    }

    void LocalBananaDropped(KartItemHolder holder, Vector3 pos, int id)
    {
        if (!IsActive) return;
        int slot = slotKarts.IndexOf(holder.Vehicle);
        using var w = new FastBufferWriter(64, Allocator.Temp);
        w.WriteValueSafe(EvBananaDrop); w.WriteValueSafe(id); w.WriteValueSafe(pos); w.WriteValueSafe((byte)Mathf.Max(0, slot));
        SendEvent(w, ulong.MaxValue);
    }

    void LocalBananaHit(int id)
    {
        if (!IsActive || id == 0) return;
        using var w = new FastBufferWriter(32, Allocator.Temp);
        w.WriteValueSafe(EvBananaHit); w.WriteValueSafe(id);
        SendEvent(w, ulong.MaxValue);
    }

    void SendEvent(FastBufferWriter w, ulong except)
    {
        if (nm == null || nm.CustomMessagingManager == null) return;
        if (nm.IsHost)
            foreach (var cid in OtherClients(except))
                nm.CustomMessagingManager.SendNamedMessage(MsgEvent, cid, w, NetworkDelivery.ReliableSequenced);
        else
            nm.CustomMessagingManager.SendNamedMessage(MsgEvent, NetworkManager.ServerClientId, w, NetworkDelivery.ReliableSequenced);
    }

    void OnEvent(ulong sender, FastBufferReader r)
    {
        r.ReadValueSafe(out byte type);
        if (type == EvBananaDrop)
        {
            r.ReadValueSafe(out int id); r.ReadValueSafe(out Vector3 pos); r.ReadValueSafe(out byte slot);
            var owner = slot < slotKarts.Count && slotKarts[slot] != null ? slotKarts[slot].GetComponent<KartItemHolder>() : null;
            KartItemHolder.SpawnBanana(pos, owner, id);
            if (nm.IsHost)
            {
                using var w = new FastBufferWriter(64, Allocator.Temp);
                w.WriteValueSafe(type); w.WriteValueSafe(id); w.WriteValueSafe(pos); w.WriteValueSafe(slot);
                SendEvent(w, sender);
            }
        }
        else if (type == EvFire)
        {
            r.ReadValueSafe(out byte kind); r.ReadValueSafe(out int id); r.ReadValueSafe(out byte ownerSlot);
            r.ReadValueSafe(out Vector3 pos); r.ReadValueSafe(out Vector3 vel); r.ReadValueSafe(out byte targetSlot);
            var owner = ownerSlot < slotKarts.Count ? slotKarts[ownerSlot] : null;
            var target = targetSlot < slotKarts.Count ? slotKarts[targetSlot] : null;
            if (owner != null) Weapons.Spawn((Weapons.Kind)kind, id, owner, pos, vel, target);
            if (nm.IsHost)
            {
                using var w = new FastBufferWriter(96, Allocator.Temp);
                w.WriteValueSafe(type); w.WriteValueSafe(kind); w.WriteValueSafe(id); w.WriteValueSafe(ownerSlot);
                w.WriteValueSafe(pos); w.WriteValueSafe(vel); w.WriteValueSafe(targetSlot);
                SendEvent(w, sender);
            }
        }
        else if (type == EvQuali)
        {
            r.ReadValueSafe(out byte slot); r.ReadValueSafe(out byte status); r.ReadValueSafe(out float time);
            if (QualifyingSession.Instance != null) QualifyingSession.Instance.Remote(slot, (QualifyingSession.Status)status, time);
            if (nm.IsHost)
            {
                using var w = new FastBufferWriter(16, Allocator.Temp);
                w.WriteValueSafe(type); w.WriteValueSafe(slot); w.WriteValueSafe(status); w.WriteValueSafe(time);
                SendEvent(w, sender);
            }
        }
        else if (type == EvQualiResult)
        {
            r.ReadValueSafe(out byte count);
            var order = new int[count]; var times = new float[count];
            for (int i = 0; i < count; i++) { r.ReadValueSafe(out byte s); r.ReadValueSafe(out float t); order[i] = s; times[i] = t; }
            if (!nm.IsHost && QualifyingSession.Instance != null) QualifyingSession.Instance.RemoteResult(order, times);
        }
        else if (type == EvRelaySwap)
        {
            r.ReadValueSafe(out byte a); r.ReadValueSafe(out byte b); r.ReadValueSafe(out byte compound);
            r.ReadValueSafe(out short lap); r.ReadValueSafe(out byte next); r.ReadValueSafe(out float lapTime); r.ReadValueSafe(out float best);
            if (RelayRace.Instance != null)
                RelayRace.Instance.ApplySwap(KartAt(a), KartAt(b), (TyreCompound)compound, lap, next, lapTime, best);
            if (nm.IsHost)
            {
                using var w = new FastBufferWriter(32, Allocator.Temp);
                WriteSwap(w, a, b, compound, lap, next, lapTime, best);
                SendEvent(w, sender);
            }
        }
        else if (type == EvMateShield)
        {
            r.ReadValueSafe(out byte v);
            var k = KartAt(v);
            if (k != null && KartIdentity.For(k).isLocal) KartItemHolder.RaiseShield(k);
            if (nm.IsHost)
            {
                using var w = new FastBufferWriter(8, Allocator.Temp);
                w.WriteValueSafe(type); w.WriteValueSafe(v);
                SendEvent(w, sender);
            }
        }
        else if (type == EvPresence)
        {
            r.ReadValueSafe(out byte slot); r.ReadValueSafe(out bool present); r.ReadValueSafe(out ulong owner);
            if (nm.IsHost) return;
            if (slot < slotOwners.Count && present) slotOwners[slot] = owner;
            SetPresence(slot, present);
            var k = KartAt(slot);
            if (k != null) Banner(present ? $"{KartIdentity.For(k).displayName.ToUpper()} IS BACK!" : $"{KartIdentity.For(k).displayName.ToUpper()} LOST THE CONNECTION",
                                  present ? new Color(0.35f, 1f, 0.5f) : new Color(1f, 0.6f, 0.25f));
        }
        else if (type == EvBubble)
        {
            r.ReadValueSafe(out byte index); r.ReadValueSafe(out byte slot);
            RepairBubbles.RemoteTaken(index, KartAt(slot));
            if (nm.IsHost)
            {
                using var w = new FastBufferWriter(8, Allocator.Temp);
                w.WriteValueSafe(type); w.WriteValueSafe(index); w.WriteValueSafe(slot);
                SendEvent(w, sender);
            }
        }
        else if (type == EvTyrePick)
        {
            r.ReadValueSafe(out byte slot); r.ReadValueSafe(out byte comp);
            var k = KartAt(slot);
            if (k != null && !KartIdentity.For(k).isLocal && QualifyingSession.Instance != null) QualifyingSession.Instance.RemoteTyrePick(k, (TyreCompound)Mathf.Min(2, (int)comp));
            if (nm.IsHost)
            {
                using var w = new FastBufferWriter(8, Allocator.Temp);
                w.WriteValueSafe(type); w.WriteValueSafe(slot); w.WriteValueSafe(comp);
                SendEvent(w, sender);
            }
        }
        else if (type == EvClassification)
        {
            r.ReadValueSafe(out byte count);
            var order = new List<VehicleController>();
            for (int i = 0; i < count; i++) { r.ReadValueSafe(out byte s); var k = KartAt(s); if (k != null) order.Add(k); }
            r.ReadValueSafe(out byte fs); r.ReadValueSafe(out float ft);
            if (!nm.IsHost && RaceManager.Instance != null) RaceManager.Instance.ApplyClassification(order, fs == 255 ? null : KartAt(fs), ft);
        }
        else if (type == EvVsc)
        {
            r.ReadValueSafe(out bool on); r.ReadValueSafe(out float seconds);
            if (!nm.IsHost) SafetyCar.Ensure().Remote(on, seconds);
        }
        else if (type == EvHitFeed)
        {
            r.ReadValueSafe(out byte v); r.ReadValueSafe(out byte a); r.ReadValueSafe(out byte what);
            Rivalry.Ensure().Apply(KartAt(v), a == 255 ? null : KartAt(a), what);
            if (nm.IsHost)
            {
                using var w = new FastBufferWriter(16, Allocator.Temp);
                w.WriteValueSafe(type); w.WriteValueSafe(v); w.WriteValueSafe(a); w.WriteValueSafe(what);
                SendEvent(w, sender);
            }
        }
        else if (type == EvRadio)
        {
            r.ReadValueSafe(out byte slot); r.ReadValueSafe(out byte index);
            TeamRadio.Ensure().ReceiveQuick(KartAt(slot), index);
            if (nm.IsHost)
            {
                using var w = new FastBufferWriter(16, Allocator.Temp);
                w.WriteValueSafe(type); w.WriteValueSafe(slot); w.WriteValueSafe(index);
                SendEvent(w, sender);
            }
        }
        else if (type == EvProjectileHit)
        {
            r.ReadValueSafe(out int id);
            Weapons.RemoveById(id);
            if (nm.IsHost)
            {
                using var w = new FastBufferWriter(32, Allocator.Temp);
                w.WriteValueSafe(type); w.WriteValueSafe(id);
                SendEvent(w, sender);
            }
        }
        else if (type == EvBananaHit)
        {
            r.ReadValueSafe(out int id);
            BananaPeel.RemoveById(id);
            if (nm.IsHost)
            {
                using var w = new FastBufferWriter(32, Allocator.Temp);
                w.WriteValueSafe(type); w.WriteValueSafe(id);
                SendEvent(w, sender);
            }
        }
    }

    // ── Helpers ──
    static string LocalIPv4()
    {
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address))
                        return ua.Address.ToString();
            }
        }
        catch { }
        return "127.0.0.1";
    }
}
