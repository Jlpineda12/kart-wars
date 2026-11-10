using System;
using System.Collections.Generic;
using UnityEngine;

/// Holds and uses the kart's current item. Added automatically to every kart.
/// Humans fire with the Item button (read by KartInputHandler); bots decide
/// with simple tactics (mushroom on straights, banana when someone is behind).
[RequireComponent(typeof(VehicleController))]
public class KartItemHolder : MonoBehaviour
{
    [Header("Control")]
    public bool isAI = false;
    public Vector2 aiUseDelay = new Vector2(1f, 4f);

    [Header("Champiñón")]
    public float mushroomAccel    = 40f;
    public float mushroomDuration = 1.2f;

    [Header("Plátano")]
    public GameObject bananaPrefab;
    public float bananaDropDistance = 2.2f;

    [Header("Audio (opcional)")]
    public AudioClip useClip;

    [HideInInspector] public ItemType currentItem = ItemType.None;
    [HideInInspector] public int      charges;
    [HideInInspector] public bool     isRolling;          // roulette animation in progress
    [HideInInspector] public ItemType rouletteDisplay;    // what the roulette is showing

    public VehicleController Vehicle { get; private set; }

    /// Raised when this kart drops a banana (used by online play to replicate it)
    public static event Action<KartItemHolder, Vector3, int> OnBananaDropped;

    static readonly List<KartItemHolder> all = new List<KartItemHolder>();
    public static IReadOnlyList<KartItemHolder> All => all;

    float aiTimer;
    float rouletteTimer;
    ItemType pendingItem;
    KartIdentity identity;

    /// Last mushroom use (an EMP drone strike can be dodged with a well-timed turbo).
    [System.NonSerialized] public float LastBoostItemTime = -99f;

    void Awake()
    {
        Vehicle  = GetComponent<VehicleController>();
        identity = KartIdentity.For(Vehicle);
    }

    void OnEnable()  => all.Add(this);
    void OnDisable() => all.Remove(this);

    void Update()
    {
        if (isRolling)
        {
            rouletteTimer -= Time.deltaTime;
            if (Mathf.FloorToInt(rouletteTimer * 12f) != Mathf.FloorToInt((rouletteTimer + Time.deltaTime) * 12f))
            {
                rouletteDisplay = (ItemType)UnityEngine.Random.Range(1, 13);
                if (identity != null && identity.IsLocalHuman) Sfx.Play("RouletteTick", 0.35f);
            }
            if (rouletteTimer <= 0f)
            {
                isRolling   = false;
                currentItem = pendingItem;
                charges     = currentItem == ItemType.TripleMushroom ? 3 : 1;
                rouletteDisplay = currentItem;
                aiTimer     = UnityEngine.Random.Range(aiUseDelay.x, aiUseDelay.y);
                if (identity != null && identity.IsLocalHuman) Sfx.Play("ItemGet", 0.6f);
            }
            return;
        }

        if (currentItem == ItemType.None || Vehicle.inputLocked) return;
        if (identity != null && !identity.isLocal) return;   // remote karts are driven by the network

        bool ai = isAI || GetComponent<KartAIInput>() is KartAIInput a && a.enabled;
        if (ai)
        {
            aiTimer -= Time.deltaTime;
            if (aiTimer <= 0f && AIWantsToUse())
            {
                UseItem();
                aiTimer = UnityEngine.Random.Range(aiUseDelay.x, aiUseDelay.y);
            }
        }
        else HumanInput();
    }

    // ── Aiming (humans): hold the item button to aim, release to fire; a quick tap fires straight ──
    public const float TapTime = 0.16f;
    public bool Aiming { get; private set; }
    float aimHeld;
    AimShot shot;

    public static bool Aimable(ItemType t) => t == ItemType.GreenShell || t == ItemType.RedShell || t == ItemType.Bomb || t == ItemType.Banana;

    /// Test flag -kwaimtest: hold the item button from code.
    [System.NonSerialized] public bool ForceAim;

    void HumanInput()
    {
        if (ForceAim && !Aiming && Aimable(currentItem)) { Aiming = true; aimHeld = 0f; }
        if (Vehicle.useItemPressed && Vehicle.pitOverride) Vehicle.useItemPressed = false;   // in the pit box the item button is a combo key
        if (Vehicle.useItemPressed)
        {
            Vehicle.useItemPressed = false;
            if (Aimable(currentItem)) { Aiming = true; aimHeld = 0f; }
            else UseItem();
        }
        if (!Aiming) return;
        if (currentItem == ItemType.None || !Aimable(currentItem)) { StopAim(); return; }
        aimHeld += Time.deltaTime;
        shot = ComputeAim(currentItem, aimHeld);
        if (aimHeld > TapTime)
        {
            Color c = currentItem == ItemType.GreenShell ? new Color(0.3f, 1f, 0.4f) : currentItem == ItemType.RedShell ? new Color(1f, 0.3f, 0.25f)
                    : currentItem == ItemType.Bomb ? new Color(1f, 0.6f, 0.15f) : new Color(1f, 0.9f, 0.2f);
            float ringR = currentItem == ItemType.Bomb ? 7f : 1.4f;
            bool showRing = currentItem == ItemType.Bomb || (currentItem == ItemType.Banana && shot.thrown);
            ItemAim.For(Vehicle).Show(c, shot.points, showRing ? shot.landing : (Vector3?)null, ringR, currentItem == ItemType.RedShell ? shot.target : null);
        }
        if (!Vehicle.useItemHeld && !ForceAim)
        {
            bool aimed = aimHeld > TapTime;
            StopAim();
            if (aimed) UseAimed(shot); else UseItem();
        }
    }

    void StopAim()
    {
        Aiming = false;
        var a = GetComponent<ItemAim>(); if (a != null) a.Hide();
    }

    /// Direction from the steering (±32°), backwards with the brake; bombs / bananas reach further the longer you hold.
    AimShot ComputeAim(ItemType item, float held)
    {
        var s = new AimShot { valid = true, points = new List<Vector3>() };
        s.backwards = Vehicle.brakeHeld;
        Vector3 fwd = Vehicle.transform.forward; fwd.y = 0f; fwd.Normalize();
        if (s.backwards) fwd = -fwd;
        s.dir = Quaternion.Euler(0f, Mathf.Clamp(Vehicle.steerInput, -1f, 1f) * 32f, 0f) * fwd;
        Vector3 start = Weapons.LaunchPoint(Vehicle, s.dir);
        float charge = Mathf.Clamp01((held - TapTime) / 1.0f);
        switch (item)
        {
            case ItemType.GreenShell:
                s.vel = s.dir * 44f;
                BouncePath(start, s.dir, 75f, 3, s.points);
                break;
            case ItemType.RedShell:
                s.vel = s.dir * 46f;
                if (!s.backwards) s.target = PickTarget(s.dir);
                if (s.target != null) { s.points.Add(start); s.points.Add(s.target.sphere.position + Vector3.up * 0.4f); }
                else BouncePath(start, s.dir, 45f, 0, s.points);
                break;
            case ItemType.Bomb:
            {
                float range = s.backwards ? 8f : Mathf.Lerp(14f, 52f, charge);
                float vy = s.backwards ? 3f : 8f;
                float t = 2f * vy / (9.81f * 1.4f);
                s.vel = s.dir * (range / t) + Vector3.up * vy + Vehicle.sphere.linearVelocity * 0.6f;
                s.landing = ArcPath(start, s.vel, s.points);
                break;
            }
            case ItemType.Banana:
                s.thrown = !s.backwards;
                if (s.thrown)
                {
                    float range = Mathf.Lerp(10f, 32f, charge);
                    float vy = 6f, t = 2f * vy / (9.81f * 1.4f);
                    s.vel = s.dir * (range / t) + Vector3.up * vy + Vehicle.sphere.linearVelocity * 0.8f;
                    s.landing = ArcPath(start + Vector3.up * 0.6f, s.vel, s.points);
                }
                break;
        }
        return s;
    }

    static void BouncePath(Vector3 p, Vector3 dir, float length, int bounces, List<Vector3> pts)
    {
        pts.Add(p);
        for (int b = 0; b <= bounces && length > 0.5f; b++)
        {
            if (Physics.Raycast(p, dir, out RaycastHit hit, length, 1 << 7, QueryTriggerInteraction.Ignore))
            {
                pts.Add(hit.point - dir * 0.3f);
                length -= hit.distance;
                Vector3 n = hit.normal; n.y = 0f; n.Normalize();
                dir = Vector3.Reflect(dir, n);
                p = hit.point - dir * -0.3f;
            }
            else { pts.Add(p + dir * length); break; }
        }
    }

    /// Same integration as BombProjectile: gravity × 1.4 until the ground.
    static Vector3 ArcPath(Vector3 p, Vector3 v, List<Vector3> pts)
    {
        pts.Add(p);
        const float dt = 0.04f;
        for (int i = 0; i < 120; i++)
        {
            v += Physics.gravity * 1.4f * dt;
            Vector3 step = v * dt;
            if (Physics.Raycast(p, step.normalized, out RaycastHit hit, step.magnitude + 0.5f, ~(1 << 6), QueryTriggerInteraction.Ignore))
            {
                pts.Add(hit.point);
                return hit.point;
            }
            p += step;
            if (i % 2 == 0) pts.Add(p);
        }
        return p;
    }

    /// Red shell lock-on: the rival nearest the aim line inside a 40° cone (≤ 150 m).
    VehicleController PickTarget(Vector3 dir)
    {
        VehicleController best = null; float bestScore = float.MaxValue;
        foreach (var k in VehicleController.All)
        {
            if (k == null || k == Vehicle || !k.isActiveAndEnabled || KartIdentity.SameTeam(k, Vehicle)) continue;
            Vector3 to = k.sphere.position - Vehicle.sphere.position; to.y = 0f;
            float dist = to.magnitude;
            if (dist < 3f || dist > 150f) continue;
            float ang = Vector3.Angle(dir, to);
            if (ang > 40f) continue;
            float score = ang * 2f + dist * 0.15f;
            if (score < bestScore) { bestScore = score; best = k; }
        }
        return best;
    }

    void UseAimed(AimShot s)
    {
        if (currentItem == ItemType.None || Vehicle.IsSpinningOut) return;
        switch (currentItem)
        {
            case ItemType.GreenShell: Weapons.FireAimed(Weapons.Kind.GreenShell, Vehicle, s.dir, s.vel, null); break;
            case ItemType.RedShell:
                Weapons.FireAimed(Weapons.Kind.RedShell, Vehicle, s.dir, s.vel, s.target != null ? s.target : (s.backwards ? null : Weapons.TargetAhead(Vehicle)));
                break;
            case ItemType.Bomb: Weapons.FireAimed(Weapons.Kind.Bomb, Vehicle, s.dir, s.vel, null); break;
            case ItemType.Banana:
                if (s.thrown) ThrowBanana(s); else DropBanana();
                break;
            default: UseItem(); return;
        }
        ConsumeCharge();
    }

    void ConsumeCharge()
    {
        charges--;
        if (charges <= 0)
        {
            currentItem = ItemType.None;
            rouletteDisplay = ItemType.None;
            charges = 0;
        }
    }

    void ThrowBanana(AimShot s)
    {
        int id = BananaPeel.NextLocalId();
        var peel = SpawnBanana(s.landing + Vector3.up * 0.3f, this, id);
        peel.FlyFrom(Weapons.LaunchPoint(Vehicle, s.dir) + Vector3.up * 0.6f, 0.55f);
        OnBananaDropped?.Invoke(this, s.landing + Vector3.up * 0.3f, id);
        Sfx.Play("Throw", 0.55f);
    }

    bool AIWantsToUse()
    {
        var aiInput = GetComponent<KartAIInput>();
        switch (currentItem)
        {
            case ItemType.Mushroom:
            case ItemType.TripleMushroom:
                // Hunted by an EMP drone: save the turbo for the last instant (dodge)
                float lockLeft = EmpDroneProjectile.ThreatFor(Vehicle);
                if (lockLeft > 0f) return lockLeft < 0.25f;
                return aiInput == null || aiInput.IsOnStraight || aiTimer < -4f;
            case ItemType.Banana:
                // Drop when a rival is close behind, or eventually anyway
                foreach (var other in VehicleController.All)
                {
                    if (other == Vehicle) continue;
                    Vector3 to = other.transform.position - Vehicle.transform.position;
                    if (to.magnitude < 14f && Vector3.Dot(to.normalized, Vehicle.transform.forward) < -0.6f) return true;
                }
                return aiTimer < -6f;
            case ItemType.GreenShell:
                return RivalInCone(30f, 14f) || aiTimer < -6f;
            case ItemType.RedShell:
                return (RaceManager.Instance != null && RaceManager.Instance.GetKartPosition(Vehicle) > 1) || aiTimer < -8f;
            case ItemType.Bomb:
                return RivalInCone(35f, 30f) || aiTimer < -6f;
            case ItemType.Shield:
                return true;
            case ItemType.Star:
                return aiInput == null || aiInput.IsOnStraight || aiTimer < -3f;
            case ItemType.EmpDrone:
                return EmpDroneProjectile.Current == null || aiTimer < -6f;
            case ItemType.Bullet:
                return EmpDroneProjectile.ThreatFor(Vehicle) <= 0f || aiTimer < -2f;
            case ItemType.Lightning:
                return true;
            case ItemType.Oil:
                foreach (var other in VehicleController.All)
                {
                    if (other == Vehicle) continue;
                    Vector3 to = other.transform.position - Vehicle.transform.position;
                    if (to.magnitude < 18f && Vector3.Dot(to.normalized, Vehicle.transform.forward) < -0.6f) return true;
                }
                return aiTimer < -6f;

        }
        return true;
    }

    bool RivalInCone(float range, float angle)
    {
        foreach (var other in VehicleController.All)
        {
            if (other == Vehicle) continue;
            Vector3 to = other.transform.position - Vehicle.transform.position;
            if (to.magnitude < range && Vector3.Angle(Vehicle.transform.forward, to) < angle) return true;
        }
        return false;
    }

    public void ClearItem()
    {
        currentItem = ItemType.None;
        rouletteDisplay = ItemType.None;
        isRolling = false;
        charges = 0;
    }

    /// Returns false if the kart already had an item.
    public bool TryGiveItem(ItemType item)
    {
        if (currentItem != ItemType.None || isRolling || item == ItemType.None) return false;
        if (identity != null && identity.IsLead) return false;            // constructors: the lead races without items

        // Short roulette like Mario Kart (bots skip straight to the result faster)
        pendingItem   = item;
        isRolling     = true;
        rouletteTimer = isAI ? 0.6f : 1.1f;
        rouletteDisplay = (ItemType)UnityEngine.Random.Range(1, 13);
        return true;
    }

    public void UseItem()
    {
        if (currentItem == ItemType.None || Vehicle.IsSpinningOut) return;

        switch (currentItem)
        {
            case ItemType.Mushroom:
            case ItemType.TripleMushroom:
                Vehicle.ApplyItemBoost(mushroomAccel, mushroomDuration);
                LastBoostItemTime = Time.time;
                break;
            case ItemType.EmpDrone:
                Weapons.Fire(Weapons.Kind.EmpDrone, Vehicle, false);
                break;

            case ItemType.Banana:
                DropBanana();
                break;

            case ItemType.GreenShell:
                Weapons.Fire(Weapons.Kind.GreenShell, Vehicle, Vehicle.brakeHeld);
                break;
            case ItemType.RedShell:
                Weapons.Fire(Weapons.Kind.RedShell, Vehicle, false);
                break;
            case ItemType.Bomb:
                Weapons.Fire(Weapons.Kind.Bomb, Vehicle, Vehicle.brakeHeld);
                break;
            case ItemType.Shield:
                var shield = GetComponent<KartShield>(); if (shield == null) shield = gameObject.AddComponent<KartShield>();
                shield.Raise(10f);
                Sfx.Play("ShieldPop", 0.5f);
                // Constructors wingman: the bubble also covers the team's lead driver
                if (identity != null && identity.IsWingman) ShieldMate(Vehicle);
                break;
            case ItemType.Star:
                var star = GetComponent<KartStar>(); if (star == null) star = gameObject.AddComponent<KartStar>();
                star.Activate(7f);
                break;
            case ItemType.Bullet:
                KartBullet.Launch(Vehicle);
                LastBoostItemTime = Time.time;
                break;
            case ItemType.Lightning:
                Weapons.Fire(Weapons.Kind.Lightning, Vehicle, false);
                break;
            case ItemType.Oil:
                Weapons.Fire(Weapons.Kind.Oil, Vehicle, true);
                break;
        }

        if (useClip != null)
            AudioSource.PlayClipAtPoint(useClip, transform.position, 0.6f);

        ConsumeCharge();
    }

    /// Network: the wingman shielded his lead (the lead's own machine applies it).
    public static System.Action<VehicleController> SendMateShield;

    static void ShieldMate(VehicleController wingman)
    {
        foreach (var other in VehicleController.All)
        {
            if (other == null || other == wingman || !KartIdentity.SameTeam(other, wingman)) continue;
            var oid = KartIdentity.For(other);
            if (oid == null || !oid.IsLead) continue;
            if (oid.isLocal) RaiseShield(other);
            else SendMateShield?.Invoke(other);
            foreach (var hud in FindObjectsByType<RaceHUD>())
                if (hud.vehicle == other || hud.vehicle == wingman) hud.ShowBanner(hud.vehicle == other ? "WINGMAN SHIELD!" : "LEAD SHIELDED!", new Color(0.4f, 0.85f, 1f), 1.2f);
        }
    }

    public static void RaiseShield(VehicleController k)
    {
        if (k == null) return;
        var s = k.GetComponent<KartShield>(); if (s == null) s = k.gameObject.AddComponent<KartShield>();
        s.Raise(10f);
    }

    void DropBanana()
    {
        Transform model = Vehicle.kartModel != null ? Vehicle.kartModel : Vehicle.transform;
        Vector3 pos = Vehicle.sphere.position - model.forward * bananaDropDistance;
        int id = BananaPeel.NextLocalId();
        SpawnBanana(pos, this, id);
        OnBananaDropped?.Invoke(this, pos, id);
    }

    /// Creates a banana (also used for bananas received over the network).
    public static BananaPeel SpawnBanana(Vector3 pos, KartItemHolder owner, int networkId)
    {
        GameObject prefab = owner != null ? owner.bananaPrefab : null;
        GameObject banana = prefab != null
            ? Instantiate(prefab, pos, Quaternion.identity)
            : BananaPeel.CreateDefault(pos);

        var peel = banana.GetComponent<BananaPeel>();
        if (peel == null) peel = banana.AddComponent<BananaPeel>();
        peel.owner = owner;
        peel.networkId = networkId;
        return peel;
    }

    /// Finds the holder of a kart from any of its colliders (usually the sphere).
    public static KartItemHolder FindFor(Collider other)
    {
        var h = other.GetComponentInParent<KartItemHolder>();
        if (h != null) return h;

        Rigidbody rb = other.attachedRigidbody;
        if (rb == null) return null;

        foreach (var holder in all)
            if (holder.Vehicle.sphere == rb) return holder;
        return null;
    }
}
