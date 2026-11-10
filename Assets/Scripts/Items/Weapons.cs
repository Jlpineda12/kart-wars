using System;
using System.Collections.Generic;
using UnityEngine;

/// Combat items: green shell (bounces), red shell (homing), bomb (area blast),
/// shield (blocks one hit), star (invincible + speed, spins out anyone touched).
/// Projectiles are simulated on every machine; only the victim's own machine
/// applies a hit (then tells everyone to remove the projectile).
public static class Weapons
{
    public enum Kind : byte { GreenShell = 1, RedShell = 2, Bomb = 3, EmpDrone = 4, Lightning = 5, Oil = 6 }

    /// (kind, id, owner, position, velocity, target) — for online replication.
    public static event Action<Kind, int, VehicleController, Vector3, Vector3, VehicleController> OnFired;
    public static event Action<int> OnProjectileHit;
    /// A hit landed (victim's machine): (victim, attacker or null, what: Rivalry.What index).
    public static event Action<VehicleController, VehicleController, byte> OnHit;
    public static readonly Dictionary<int, Projectile> Active = new Dictionary<int, Projectile>();

    public static Projectile Fire(Kind kind, VehicleController owner, bool backwards, bool replicate = true)
    {
        Vector3 fwd = owner.transform.forward * (backwards ? -1f : 1f);
        Vector3 pos = owner.sphere.position + fwd * 2.2f + Vector3.up * 0.2f;
        Vector3 vel = kind == Kind.Bomb
            ? fwd * (backwards ? 6f : 16f) + Vector3.up * (backwards ? 3f : 7f) + owner.sphere.linearVelocity * 0.6f
            : fwd * (kind == Kind.RedShell ? 46f : 44f);
        if (kind == Kind.EmpDrone) pos = owner.sphere.position + Vector3.up * EmpDroneProjectile.Height;
        if (kind == Kind.Lightning) { pos = owner.sphere.position; vel = Vector3.zero; }
        if (kind == Kind.Oil) { pos = owner.sphere.position - owner.transform.forward * 2.6f; vel = Vector3.zero; }
        VehicleController target = kind == Kind.RedShell && !backwards ? TargetAhead(owner)
                                 : kind == Kind.EmpDrone ? EmpDroneProjectile.Leader(owner) : null;
        int id = BananaPeel.NextLocalId();
        var p = Spawn(kind, id, owner, pos, vel, target);
        if (replicate) OnFired?.Invoke(kind, id, owner, pos, vel, target);
        if (kind != Kind.Lightning && kind != Kind.Oil) Sfx.Play(kind == Kind.Bomb ? "Throw" : "Fire", kind == Kind.EmpDrone ? 0.8f : 0.55f);
        return p;
    }

    /// Aimed shot (humans holding the item button): direction / velocity / target from ItemAim.
    public static Projectile FireAimed(Kind kind, VehicleController owner, Vector3 dir, Vector3 vel, VehicleController target, bool replicate = true)
    {
        dir.y = 0f; dir = dir.sqrMagnitude > 0.001f ? dir.normalized : owner.transform.forward;
        Vector3 pos = LaunchPoint(owner, dir);
        if (kind == Kind.RedShell && target != null) target = Constructors.Bodyguard(target, owner);
        int id = BananaPeel.NextLocalId();
        var p = Spawn(kind, id, owner, pos, vel, target);
        if (replicate) OnFired?.Invoke(kind, id, owner, pos, vel, target);
        Sfx.Play(kind == Kind.Bomb ? "Throw" : "Fire", 0.6f);
        return p;
    }

    public static Vector3 LaunchPoint(VehicleController owner, Vector3 dir) => owner.sphere.position + dir * 2.2f + Vector3.up * 0.2f;

    public static Projectile Spawn(Kind kind, int id, VehicleController owner, Vector3 pos, Vector3 vel, VehicleController target)
    {
        var go = new GameObject(kind.ToString());
        go.transform.position = pos;
        Projectile p = kind == Kind.Bomb ? go.AddComponent<BombProjectile>() : kind == Kind.EmpDrone ? go.AddComponent<EmpDroneProjectile>()
                     : kind == Kind.Lightning ? go.AddComponent<LightningProjectile>() : kind == Kind.Oil ? go.AddComponent<OilSlickProjectile>()
                     : (Projectile)go.AddComponent<ShellProjectile>();
        Active[id] = p;
        p.Init(kind, id, owner, vel, target);
        return p;
    }

    public static void RemoveById(int id)
    {
        if (Active.TryGetValue(id, out var p) && p != null) p.Kill(false);
    }

    internal static void RaiseHit(int id) => OnProjectileHit?.Invoke(id);

    /// The kart just ahead in the standings (falls back to nearest kart in front).
    public static VehicleController TargetAhead(VehicleController owner)
    {
        var rm = RaceManager.Instance;
        if (rm != null)
        {
            // The nearest rival ahead in the race (team-mates and dropped players are skipped)
            int pos = rm.GetKartPosition(owner);
            for (int i = pos - 2; i >= 0 && i < rm.Standings.Count; i--)
            {
                var k = rm.Standings[i];
                if (k == null || k == owner || KartIdentity.SameTeam(k, owner) || KartIdentity.For(k).disconnected) continue;
                var lt = rm.GetLap(k);
                if (lt != null && lt.finished) continue;
                return Constructors.Bodyguard(k, owner);
            }
        }
        VehicleController best = null; float bestD = 80f;
        foreach (var k in VehicleController.All)
        {
            if (k == owner || KartIdentity.SameTeam(k, owner) || KartIdentity.For(k).disconnected) continue;
            Vector3 to = k.transform.position - owner.transform.position;
            if (Vector3.Dot(to, owner.transform.forward) <= 0f) continue;
            if (to.magnitude < bestD) { bestD = to.magnitude; best = k; }
        }
        return Constructors.Bodyguard(best, owner);
    }

    /// Applies a hit to a kart if this machine owns it. Returns true if hit applied.
    public static bool TryHit(VehicleController victim, float spin, float launch = 0f, VehicleController attacker = null, byte what = 0)
    {
        var id = victim.GetComponent<KartIdentity>();
        if (id != null && !id.isLocal) return false;
        if (victim.IsInvulnerable) return true;               // star: absorbs silently
        var shield = victim.GetComponent<KartShield>();
        if (shield != null && shield.Absorb()) return true;
        victim.SpinOut(spin);
        if (launch > 0f && victim.sphere != null && !victim.sphere.isKinematic)
            victim.sphere.AddForce(Vector3.up * launch, ForceMode.VelocityChange);
        if (id != null && id.IsLocalHuman) Sfx.Play("Hit", 0.8f);
        OnHit?.Invoke(victim, attacker, what);
        return true;
    }
}

/// Base projectile: visuals + kart hit test.
public abstract class Projectile : MonoBehaviour
{
    public Weapons.Kind kind;
    public int id;
    public VehicleController owner;
    public VehicleController target;
    protected Vector3 velocity;
    protected float age;
    protected Transform visual;
    bool dead;

    public virtual void Init(Weapons.Kind k, int projectileId, VehicleController ownerKart, Vector3 vel, VehicleController tgt)
    {
        kind = k; id = projectileId; owner = ownerKart; velocity = vel; target = tgt;
        Color c = k == Weapons.Kind.GreenShell ? new Color(0.2f, 1f, 0.35f) : k == Weapons.Kind.RedShell ? new Color(1f, 0.2f, 0.15f) : k == Weapons.Kind.EmpDrone ? new Color(0.25f, 0.6f, 1f) : new Color(0.15f, 0.15f, 0.2f);
        // Blender models (Blender/kw_items.py → Resources/Items), primitive fallback below
        string model = k == Weapons.Kind.GreenShell ? "Items/Shell_Green" : k == Weapons.Kind.RedShell ? "Items/Shell_Red" : k == Weapons.Kind.Bomb ? "Items/Bomb" : null;
        var prefab = model != null ? Resources.Load<GameObject>(model) : null;
        if (prefab != null)
        {
            var holder = new GameObject("Visual").transform;
            holder.SetParent(transform, false);
            var m3 = Instantiate(prefab, holder, false);
            m3.transform.localPosition = new Vector3(0f, k == Weapons.Kind.Bomb ? -0.62f : -0.42f, 0f);
            foreach (var r in m3.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            visual = holder;
            if (vel.sqrMagnitude > 0.01f) holder.rotation = Quaternion.LookRotation(new Vector3(vel.x, 0f, vel.z));
            AddTrail(c);
            return;
        }
        var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(transform, false);
        body.transform.localScale = k == Weapons.Kind.Bomb ? Vector3.one * 1.1f : new Vector3(0.95f, 0.6f, 0.95f);
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.85f);
        if (k != Weapons.Kind.Bomb) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", c * 0.9f); }
        body.GetComponent<Renderer>().sharedMaterial = mat;
        visual = body.transform;
        AddTrail(c);
    }

    static Material trailMat;

    void AddTrail(Color c)
    {
        // Trail + glow so projectiles read at speed
        var trail = gameObject.AddComponent<TrailRenderer>();
        if (trailMat == null) trailMat = new Material(VFXLib.Additive("trace_01")) { mainTexture = VFXLib.Soft() };
        trail.sharedMaterial = trailMat;          // shared: no new material per shot (GC / draw-call spikes)
        trail.time = 0.25f;
        trail.widthCurve = AnimationCurve.EaseInOut(0f, 0.6f, 1f, 0f);
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(c * 2f, 0f), new GradientColorKey(c, 1f) }, new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;
        var glow = VFXLib.System("Glow", transform, Vector3.zero, VFXLib.Additive("circle_05"), false, 20);
        var m = glow.main; m.startLifetime = 0.08f; m.startSpeed = 0f; m.startSize = 1.8f; m.startColor = c * 2f;
        var em = glow.emission; em.rateOverTime = 30f;
    }

    protected void CheckKartHits(float radius, float spin, float launch, float ownerGrace)
    {
        foreach (var k in VehicleController.All)
        {
            if (k == null || k.sphere == null) continue;
            if (k == owner && age < ownerGrace) continue;
            if (KartIdentity.SameTeam(k, owner)) continue;          // team mode: no friendly fire
            if ((k.sphere.position - transform.position).sqrMagnitude > radius * radius) continue;
            OnKartHit(k);
            if (Weapons.TryHit(k, spin, launch, owner, kind == Weapons.Kind.RedShell ? Rivalry.Rocket : Rivalry.Shell)) { Weapons.RaiseHit(id); Kill(true); }
            return;
        }
    }

    protected virtual void OnKartHit(VehicleController k) { }

    public void Kill(bool burst)
    {
        if (dead) return;
        dead = true;
        Weapons.Active.Remove(id);
        if (burst) KartVFX.WorldBurst(transform.position, 25, false, 6f);
        Destroy(gameObject);
    }
}

/// Green (bouncing) and red (homing) shells. Hug the ground, bounce off walls.
public class ShellProjectile : Projectile
{
    int bounces;
    int pathHint = -1, targetHint = -1;
    float verticalSpeed;
    const int KartLayer = 6;

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (age > (kind == Weapons.Kind.RedShell ? 10f : 8f)) { Kill(true); return; }

        // Homing: follow the middle of the road (around the corners, not into the walls),
        // then lock straight onto the target once it is close
        if (kind == Weapons.Kind.RedShell && age > 0.15f)
        {
            var path = AIWaypointPath.Get();
            if (target != null && (!target.isActiveAndEnabled || KartIdentity.For(target).disconnected)) target = null;
            Vector3 aim; float turn = 5f;
            float d = path != null ? path.Project(transform.position, ref pathHint, out _, out _) : 0f;
            float toTarget = 999f;
            if (target != null && path != null)
            {
                var lt = RaceManager.Instance != null ? RaceManager.Instance.GetLap(target) : null;
                float td = lt != null ? lt.DistanceAlongPath : path.Project(target.sphere.position, ref targetHint, out _, out _);
                toTarget = Mathf.Repeat(td - d, path.TotalLength);
                if (toTarget > path.TotalLength * 0.5f) toTarget -= path.TotalLength;      // just passed it
            }
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            if (target != null && (toTarget < 22f || path == null || (target.sphere.position - transform.position).sqrMagnitude < 22f * 22f))
            {
                aim = target.sphere.position + target.NetVelocity * 0.08f;
                turn = 11f;
            }
            else if (path != null)
            {
                // Centre line ahead, drifting towards the target's side of the road as it closes in
                float look = Mathf.Clamp(flat.magnitude * 0.3f, 8f, 16f);
                aim = path.GetPointAtDistance(d + look);
                if (target != null)
                {
                    Vector3 tan = path.GetTangentAtDistance(d + look);
                    Vector3 right = Vector3.Cross(Vector3.up, tan).normalized;
                    float side = Mathf.Clamp(Vector3.Dot(target.sphere.position - path.GetPointAtDistance(d + toTarget), right), -4f, 4f);
                    aim += right * side * Mathf.Clamp01(1f - toTarget / 80f);
                }
            }
            else aim = transform.position + velocity;
            Vector3 want = aim - transform.position; want.y = 0f;
            if (want.sqrMagnitude > 0.01f) flat = Vector3.RotateTowards(flat, want.normalized * flat.magnitude, turn * dt, 0f);
            velocity = new Vector3(flat.x, velocity.y, flat.z);
        }

        // Walls: bounce (green) / slide along them (red, still homing) / explode
        Vector3 step = velocity * dt; step.y = 0f;
        if (step.sqrMagnitude > 1e-6f && Physics.SphereCast(transform.position, 0.45f, step.normalized, out RaycastHit wall, step.magnitude + 0.1f, 1 << 7, QueryTriggerInteraction.Ignore))
        {
            Vector3 n = wall.normal; n.y = 0f; n.Normalize();
            if (kind == Weapons.Kind.GreenShell && bounces < 4)
            {
                bounces++;
                velocity = Vector3.Reflect(velocity, n);
            }
            else if (kind == Weapons.Kind.RedShell && bounces < 6 && Vector3.Dot(velocity.normalized, -n) < 0.85f)
            {
                bounces++;
                float sp = new Vector3(velocity.x, 0f, velocity.z).magnitude;
                Vector3 along = Vector3.ProjectOnPlane(new Vector3(velocity.x, 0f, velocity.z), n).normalized;
                velocity = new Vector3(along.x * sp, velocity.y, along.z * sp) + n * 2f;
            }
            else { Kill(true); return; }
            step = velocity * dt; step.y = 0f;
        }
        transform.position += step;

        // Gravity: shells fired in the air (or over a crest / off a ledge) fall to the road,
        // then ride its surface. They used to keep their height and float.
        float ride = 0.45f;
        float drop = Mathf.Max(0f, -verticalSpeed * dt);
        if (Physics.Raycast(transform.position + Vector3.up * 1.2f, Vector3.down, out RaycastHit g, 1.2f + ride + drop + 0.35f, ~(1 << KartLayer), QueryTriggerInteraction.Ignore))
        {
            transform.position = new Vector3(transform.position.x, g.point.y + ride, transform.position.z);
            verticalSpeed = 0f;
        }
        else
        {
            verticalSpeed -= 9.81f * 2.2f * dt;
            transform.position += Vector3.up * verticalSpeed * dt;
            if (transform.position.y < -30f || age > 0.5f && transform.position.y < -10f) { Kill(false); return; }
        }

        visual.Rotate(0f, 900f * dt, 0f, Space.World);
        CheckKartHits(1.3f, 1.2f, 0f, 0.5f);
    }
}

/// Bomb: thrown in an arc, explodes on landing after a short fuse (or on contact).
public class BombProjectile : Projectile
{
    bool landed;
    float fuse = 1.2f;
    const int KartLayer = 6;

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (!landed)
        {
            velocity += Physics.gravity * 1.4f * dt;
            Vector3 step = velocity * dt;
            if (Physics.Raycast(transform.position, step.normalized, out RaycastHit hit, step.magnitude + 0.5f, ~(1 << KartLayer), QueryTriggerInteraction.Ignore))
            {
                transform.position = hit.point + hit.normal * 0.55f;
                landed = true;
            }
            else transform.position += step;
            if (age > 4f) landed = true;
        }
        else
        {
            fuse -= dt;
            float pulse = 1f + Mathf.Sin(age * (12f + (1.2f - fuse) * 20f)) * 0.12f;
            visual.localScale = Vector3.one * (visual.name == "Visual" ? 1f : 1.1f) * pulse;
            if (fuse <= 0f) { Explode(); return; }
        }

        // Contact with a kart (not the thrower right away) = instant explosion
        foreach (var k in VehicleController.All)
        {
            if (k == null || (k == owner && age < 0.8f)) continue;
            if ((k.sphere.position - transform.position).sqrMagnitude < 1.6f * 1.6f) { Explode(); return; }
        }
    }

    void Explode()
    {
        const float radius = 7f;
        foreach (var k in VehicleController.All)
        {
            if (k == null || k.sphere == null) continue;
            float d = Vector3.Distance(k.sphere.position, transform.position);
            if (d > radius || KartIdentity.SameTeam(k, owner)) continue;
            Weapons.TryHit(k, 1.5f, 7f * (1f - d / radius) + 2f, owner, Rivalry.Bomb);
        }
        foreach (var cam in UnityEngine.Object.FindObjectsByType<KartCamera>())
        {
            float d = Vector3.Distance(cam.transform.position, transform.position);
            if (d < 40f) cam.Shake(Mathf.Lerp(0.8f, 0.1f, d / 40f), 0.5f);
        }
        ExplosionFX(transform.position);
        Sfx.Play("Explosion", 0.9f);
        Kill(false);
    }

    static void ExplosionFX(Vector3 p)
    {
        var holder = new GameObject("Explosion");
        holder.transform.position = p;
        var fire = VFXLib.System("Fire", holder.transform, Vector3.zero, VFXLib.Additive("muzzle_03"), true, 80);
        var m = fire.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f); m.startSpeed = new ParticleSystem.MinMaxCurve(4f, 12f);
        m.startSize = new ParticleSystem.MinMaxCurve(2f, 4f); m.startColor = new Color(2.4f, 1.2f, 0.3f); m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        var sh = fire.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 1f;
        VFXLib.Size(fire, 1f, 0.3f);
        fire.Emit(40);
        var smoke = VFXLib.System("Smoke", holder.transform, Vector3.zero, VFXLib.Alpha("smoke_07"), true, 60);
        var sm = smoke.main; sm.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f); sm.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
        sm.startSize = new ParticleSystem.MinMaxCurve(3f, 6f); sm.startColor = new Color(0.25f, 0.22f, 0.2f, 0.8f); sm.gravityModifier = -0.15f;
        var sh2 = smoke.shape; sh2.enabled = true; sh2.shapeType = ParticleSystemShapeType.Sphere; sh2.radius = 1.5f;
        VFXLib.Size(smoke, 0.6f, 1.6f); VFXLib.Fade(smoke, Color.white, Color.white, 0.05f);
        smoke.Emit(25);
        var ring = VFXLib.System("Ring", holder.transform, Vector3.zero, VFXLib.Additive("light_03"), true, 4);
        var rm = ring.main; rm.startLifetime = 0.35f; rm.startSpeed = 0f; rm.startSize = 16f; rm.startColor = new Color(2f, 1.5f, 0.8f);
        ring.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        VFXLib.Size(ring, 0.1f, 1f);
        ring.Emit(1);
        var light = holder.AddComponent<Light>();
        light.type = LightType.Point; light.range = 18f; light.intensity = 8f; light.color = new Color(1f, 0.6f, 0.25f);
        holder.AddComponent<FadeLight>();
        UnityEngine.Object.Destroy(holder, 2.5f);
    }
}

/// Fades a point light out quickly (explosion flash).
public class FadeLight : MonoBehaviour
{
    Light l;
    void Awake() => l = GetComponent<Light>();
    void Update() { if (l != null) l.intensity = Mathf.MoveTowards(l.intensity, 0f, Time.deltaTime * 20f); }
}

/// Bubble shield: blocks the next hit for up to 10 s.
public class KartShield : MonoBehaviour
{
    public float duration = 10f;
    public bool IsUp => timer > 0f;
    float timer;
    Transform bubble;
    Material mat;

    public void Raise(float time)
    {
        timer = time;
        if (bubble == null)
        {
            var v = GetComponent<VehicleController>();
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "ShieldBubble";
            go.transform.SetParent(v.kartModel != null ? v.kartModel.parent : transform, false);
            go.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            go.transform.localScale = Vector3.one * 2.3f;
            mat = new Material(VFXLib.Additive("light_01"));
            mat.color = new Color(0.3f, 0.8f, 1.6f, 0.6f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bubble = go.transform;
        }
        bubble.gameObject.SetActive(true);
    }

    /// Returns true if the shield absorbed the hit.
    public bool Absorb()
    {
        if (!IsUp) return false;
        timer = 0f;
        KartVFX.WorldBurst(transform.position + Vector3.up, 40, false, 7f);
        Sfx.Play("ShieldPop", 0.8f);
        if (bubble != null) bubble.gameObject.SetActive(false);
        return true;
    }

    void Update()
    {
        if (timer <= 0f) { if (bubble != null && bubble.gameObject.activeSelf) bubble.gameObject.SetActive(false); return; }
        timer -= Time.deltaTime;
        if (bubble != null)
        {
            bubble.Rotate(0f, 90f * Time.deltaTime, 0f, Space.Self);
            float blink = timer < 2f && Mathf.Repeat(Time.time, 0.2f) < 0.1f ? 0f : 1f;
            bubble.gameObject.SetActive(blink > 0.5f);
        }
    }
}

/// Star: invincible + fast for a few seconds, rainbow paint, karts you touch spin out.
public class KartStar : MonoBehaviour
{
    public bool IsActive => timer > 0f;
    float timer;
    VehicleController v;
    ParticleSystem sparkles;

    public void Activate(float time)
    {
        v = GetComponent<VehicleController>();
        timer = time;
        v.ApplyExternalBoost(1.3f, time, 4);
        if (sparkles == null)
        {
            sparkles = VFXLib.System("StarSparkles", transform, Vector3.up * 0.6f, VFXLib.Additive("star_06"), true, 120);
            var m = sparkles.main; m.startLifetime = 0.4f; m.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3f); m.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            var sh = sparkles.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 1f;
            VFXLib.Size(sparkles, 1f, 0f);
        }
        var em = sparkles.emission; em.rateOverTime = 60f;
        Sfx.Play("Star", 0.7f);
    }

    void Update()
    {
        if (v == null) v = GetComponent<VehicleController>();
        if (timer <= 0f) return;
        timer -= Time.deltaTime;
        var id = GetComponent<KartIdentity>();
        Color rainbow = Color.HSVToRGB(Mathf.Repeat(Time.time * 2f, 1f), 0.8f, 1f);
        KartPaint.Apply(v, rainbow);
        var m = sparkles.main; m.startColor = rainbow * 2f;
        if (timer <= 0f)
        {
            var em = sparkles.emission; em.rateOverTime = 0f;
            KartPaint.Apply(v, id != null ? id.color : Color.white);
        }
    }

    /// Remote karts show the star from the network flag.
    public void SetRemote(bool on)
    {
        if (on && timer <= 0f) Activate(0.3f);
        else if (on) timer = Mathf.Max(timer, 0.3f);
    }
}
