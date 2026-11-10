using UnityEngine;

/// Leader hunter ("blue shell"): an orbital EMP drone that flies along the circuit
/// to the race leader, locks on above him for 1.8 s (alarm) and fires a shockwave.
/// Dodge: a turbo fired in the last instant, or a shield. Rolled only by karts in
/// 4th or worse while the leader is more than 2.5 s ahead, one drone at a time.
/// Simulated on every machine like the other projectiles; each machine applies the
/// hit only to its own karts (Weapons.TryHit).
public class EmpDroneProjectile : Projectile
{
    public const float Speed = 85f, Height = 4.5f, LockTime = 1.8f, DodgeWindow = 0.35f, BlastRadius = 5.5f;
    public static EmpDroneProjectile Current { get; private set; }

    enum Phase { Hunt, Lock }
    Phase phase;
    float dist, lockTimer, beepTimer;
    int hint = -1, targetHint = -1;
    Transform rotors;
    Light lamp;

    public bool Locked => phase == Phase.Lock;
    public float LockLeft => phase == Phase.Lock ? lockTimer : -1f;

    /// Seconds left until the strike if this kart is locked, 0 if hunted but not locked yet, -1 if safe.
    public static float ThreatFor(VehicleController k)
    {
        if (Current == null || Current.target != k) return -1f;
        return Current.Locked ? Mathf.Max(0.001f, Current.lockTimer) : 0f;
    }

    /// Current leader (the drone never targets its own thrower's team-mate).
    public static VehicleController Leader(VehicleController owner)
    {
        var rm = RaceManager.Instance;
        if (rm == null) return null;
        foreach (var k in rm.Standings)
        {
            if (k == null || RelayRace.IsBenched(k)) continue;
            if (k != owner && KartIdentity.SameTeam(k, owner)) return null;
            return k;
        }
        return null;
    }

    /// Item box weight: only from 4th back, with the leader > 2.5 s up the road.
    public static float RollWeight(KartItemHolder holder)
    {
        var rm = RaceManager.Instance;
        if (holder == null || rm == null || rm.state != RaceState.Racing || Current != null || rm.Standings.Count < 4) return 0f;
        foreach (var h in KartItemHolder.All) if (h != null && (h.currentItem == ItemType.EmpDrone)) return 0f;
        int pos = rm.GetKartPosition(holder.Vehicle);
        if (pos < 4) return 0f;
        var timing = RaceTiming.Instance;
        float lead = timing != null ? timing.GapTo(holder.Vehicle, rm.Standings[0]) : float.NaN;
        if (float.IsNaN(lead) || lead < 2.5f) return 0f;
        return Mathf.Lerp(0.8f, 1.8f, Mathf.InverseLerp(4f, 10f, pos));
    }

    public override void Init(Weapons.Kind k, int projectileId, VehicleController ownerKart, Vector3 vel, VehicleController tgt)
    {
        base.Init(k, projectileId, ownerKart, vel, tgt);
        Current = this;
        // Drone body: flat disc + 4 rotors + glowing ring
        visual.localScale = new Vector3(1.3f, 0.35f, 1.3f);
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.12f, 0.14f, 0.2f) };
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.8f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.6f);
        var glowMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.3f, 0.65f, 1f) };
        glowMat.EnableKeyword("_EMISSION"); glowMat.SetColor("_EmissionColor", new Color(0.3f, 0.65f, 1f) * 3f);
        rotors = new GameObject("Rotors").transform;
        rotors.SetParent(transform, false);
        for (int i = 0; i < 4; i++)
        {
            Quaternion q = Quaternion.Euler(0f, 45f + i * 90f, 0f);
            var arm = Part(PrimitiveType.Cube, transform, q * new Vector3(0f, 0f, 0.75f), new Vector3(0.14f, 0.1f, 0.9f), q, mat);
            var rotor = Part(PrimitiveType.Cylinder, rotors, q * new Vector3(0f, 0.12f, 1.15f), new Vector3(0.9f, 0.02f, 0.9f), Quaternion.identity, glowMat);
            rotor.name = "Rotor" + i;
        }
        var eye = Part(PrimitiveType.Sphere, transform, new Vector3(0f, -0.2f, 0f), Vector3.one * 0.45f, Quaternion.identity, glowMat);
        eye.name = "Eye";
        lamp = gameObject.AddComponent<Light>();
        lamp.type = LightType.Point; lamp.range = 12f; lamp.intensity = 3f; lamp.color = new Color(0.35f, 0.65f, 1f);

        var path = AIWaypointPath.Get();
        dist = path != null ? path.Project(transform.position, ref hint, out _, out _) : 0f;
        Banner(target, "EMP DRONE INCOMING!", new Color(0.4f, 0.75f, 1f), 1.4f);
    }

    static Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Material m)
    {
        var g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localRotation = rot;
        var r = g.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g.transform;
    }

    void OnDestroy() { if (Current == this) Current = null; }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (age > 35f) { Kill(true); return; }
        var rm = RaceManager.Instance;
        if (rm == null || rm.state != RaceState.Racing) { Kill(false); return; }
        if (rotors != null) rotors.Rotate(0f, 1440f * dt, 0f, Space.Self);

        if (phase == Phase.Hunt)
        {
            // Always hunts whoever leads right now
            var lead = Leader(owner);
            if (lead != null) target = lead;
            if (target == null || !target.isActiveAndEnabled) { Kill(true); return; }

            var path = AIWaypointPath.Get();
            Vector3 tp = target.sphere.position;
            if (path == null)
            {
                transform.position = Vector3.MoveTowards(transform.position, tp + Vector3.up * Height, Speed * dt);
                if ((transform.position - tp).magnitude < Height + 3f) StartLock();
                return;
            }
            float L = path.TotalLength;
            float td = path.Project(tp, ref targetHint, out _, out _);
            float ahead = Mathf.Repeat(td - dist, L);
            if (ahead < 16f || (tp - transform.position).sqrMagnitude < 20f * 20f) { StartLock(); return; }
            dist += Mathf.Min(Speed * dt, ahead);
            Vector3 p = path.GetPointAtDistance(dist);
            Vector3 tan = path.GetTangentAtDistance(dist);
            float ground = p.y;
            if (Physics.Raycast(p + Vector3.up * 10f, Vector3.down, out RaycastHit g, 30f, ~(1 << 6), QueryTriggerInteraction.Ignore)) ground = g.point.y;
            transform.position = new Vector3(p.x, Mathf.Max(ground, p.y) + Height + Mathf.Sin(age * 6f) * 0.25f, p.z);
            if (tan.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(tan, Vector3.up);
        }
        else
        {
            if (target == null || !target.isActiveAndEnabled) { Kill(true); return; }
            Vector3 want = target.sphere.position + Vector3.up * 3.4f + target.transform.forward * Mathf.Min(6f, target.currentSpeedKmh * 0.02f);
            transform.position = Vector3.Lerp(transform.position, want, 1f - Mathf.Exp(-12f * dt));
            lockTimer -= dt;
            // Alarm: faster and faster beeps on the target's screen
            beepTimer -= dt;
            if (beepTimer <= 0f)
            {
                beepTimer = Mathf.Lerp(0.07f, 0.3f, lockTimer / LockTime);
                var id = KartIdentity.For(target);
                if (id != null && id.IsLocalHuman) Sfx.Play("RouletteTick", 0.9f);
                if (lamp != null) lamp.intensity = 9f;
            }
            if (lamp != null) lamp.intensity = Mathf.MoveTowards(lamp.intensity, 2f, dt * 40f);
            if (lockTimer <= 0f) Strike();
        }
    }

    void StartLock()
    {
        phase = Phase.Lock;
        lockTimer = LockTime;
        beepTimer = 0f;
        if (lamp != null) lamp.color = new Color(1f, 0.25f, 0.2f);
    }

    void Strike()
    {
        // Victim: a turbo in the last instant (or a shield) dodges it
        foreach (var k in VehicleController.All)
        {
            if (k == null || k.sphere == null || k == owner) continue;
            float d = Vector3.Distance(k.sphere.position, transform.position - Vector3.up * 3.4f);
            bool main = k == target;
            if (!main && (d > BlastRadius || KartIdentity.SameTeam(k, owner))) continue;
            if (main)
            {
                var holder = k.GetComponent<KartItemHolder>();
                if (holder != null && Time.time - holder.LastBoostItemTime <= DodgeWindow)
                {
                    Banner(k, "DODGED!", new Color(0.4f, 1f, 0.6f), 1.2f);
                    KartMomentum.For(k).Add(2f);
                    continue;
                }
                Weapons.TryHit(k, 1.9f, 8f, owner, Rivalry.Emp);
            }
            else Weapons.TryHit(k, 1.1f, 4f, owner, Rivalry.Emp);
        }
        foreach (var cam in FindObjectsByType<KartCamera>())
        {
            float d = Vector3.Distance(cam.transform.position, transform.position);
            if (d < 50f) cam.Shake(Mathf.Lerp(0.9f, 0.15f, d / 50f), 0.6f);
        }
        ShockwaveFX(transform.position - Vector3.up * 3.2f);
        Sfx.Play("Explosion", 1f);
        Kill(false);
    }

    static void ShockwaveFX(Vector3 p)
    {
        var holder = new GameObject("EmpShockwave");
        holder.transform.position = p;
        var ring = VFXLib.System("Ring", holder.transform, Vector3.zero, VFXLib.Additive("light_03"), true, 4);
        var rm = ring.main; rm.startLifetime = 0.5f; rm.startSpeed = 0f; rm.startSize = 22f; rm.startColor = new Color(0.6f, 1.2f, 2.6f);
        ring.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        VFXLib.Size(ring, 0.05f, 1f);
        ring.Emit(2);
        var bolts = VFXLib.System("Bolts", holder.transform, Vector3.up, VFXLib.Additive("spark_02"), true, 80);
        var bm = bolts.main; bm.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f); bm.startSpeed = new ParticleSystem.MinMaxCurve(8f, 20f);
        bm.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.4f); bm.startColor = new Color(0.7f, 1.3f, 2.8f);
        var sh = bolts.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.8f;
        VFXLib.Size(bolts, 1f, 0f);
        bolts.Emit(60);
        var light = holder.AddComponent<Light>();
        light.type = LightType.Point; light.range = 24f; light.intensity = 10f; light.color = new Color(0.4f, 0.7f, 1f);
        holder.AddComponent<FadeLight>();
        Destroy(holder, 2f);
    }

    static void Banner(VehicleController k, string text, Color c, float time)
    {
        if (k == null) return;
        foreach (var hud in FindObjectsByType<RaceHUD>()) if (hud.vehicle == k) hud.ShowBanner(text, c, time);
    }
}
