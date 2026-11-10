using System.Collections.Generic;
using UnityEngine;

/// Classic comeback items (Oct 2026):
///  • BULLET  – the kart turns into a rocket: autopilot along the middle of the road at ~1.5×
///              top speed, invincible, rivals it touches spin out.
///  • LIGHTNING – strikes every rival AHEAD of the user (never constructor team-mates): short spin,
///              shrunk and slowed for a few seconds, and they drop their item.
///  • OIL     – a slick dropped behind; karts that drive through it spin.
/// Lightning and oil travel like the shells (Weapons.Fire → EvFire): every machine spawns them and
/// each victim's own machine applies the hit.

/// Bullet: rails the kart along the racing line.
[DefaultExecutionOrder(200)]          // after VehicleController.FixedUpdate: our velocity wins
public class KartBullet : MonoBehaviour
{
    public const float Duration = 4f, SpeedFactor = 1.5f;
    VehicleController v;
    float timer;
    int pathHint = -1;
    ParticleSystem trail;

    public bool IsActive => timer > 0f;

    public static void Launch(VehicleController k)
    {
        var b = k.GetComponent<KartBullet>(); if (b == null) b = k.gameObject.AddComponent<KartBullet>();
        b.Begin();
    }

    void Begin()
    {
        v = GetComponent<VehicleController>();
        timer = Duration;
        v.invulnerableUntil = Time.time + Duration + 0.3f;
        v.ApplyExternalBoost(SpeedFactor, Duration, 4);
        if (trail == null)
        {
            trail = VFXLib.System("BulletFlame", transform, new Vector3(0f, 0.6f, -1.4f), VFXLib.Additive("fire_01"), true, 200);
            var m = trail.main; m.startLifetime = 0.35f; m.startSpeed = 0f; m.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            m.startColor = new Color(1f, 0.55f, 0.15f, 0.9f);
            VFXLib.Size(trail, 1f, 0.2f);
        }
        var em = trail.emission; em.rateOverTime = 90f;
        Sfx.Play("Fire", 0.9f);
        foreach (var hud in FindObjectsByType<RaceHUD>()) if (hud.vehicle == v) hud.ShowBanner("BULLET!", new Color(1f, 0.6f, 0.2f), 1.2f);
    }

    void FixedUpdate()
    {
        if (timer <= 0f || v == null || v.sphere == null || v.remoteControlled) return;
        timer -= Time.fixedDeltaTime;
        if (timer <= 0f) { var em = trail.emission; em.rateOverTime = 0f; return; }
        var path = AIWaypointPath.Get();
        if (path == null) return;
        Vector3 pos = v.sphere.position;
        float d = path.Project(pos, ref pathHint, out Vector3 closest, out _);
        float speed = v.TopSpeed * SpeedFactor;
        // Middle of the road (side-step track hazards), aim 12 m ahead
        float lateral = TrackHazard.AvoidLateral(d, path.TotalLength, speed, 0f);
        if (float.IsNaN(lateral)) lateral = 0f;
        Vector3 aimT = path.GetTangentAtDistance(d + 12f);
        Vector3 aimR = Vector3.Cross(Vector3.up, aimT).normalized;
        Vector3 aim = path.GetPointAtDistance(d + 12f) + aimR * lateral;
        Vector3 dir = aim - pos; dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = aimT;
        dir.Normalize();
        Vector3 vel = v.sphere.linearVelocity;
        v.sphere.linearVelocity = dir * speed + Vector3.up * Mathf.Min(vel.y, 6f);
        v.SteerYawTowards(Quaternion.LookRotation(dir).eulerAngles.y, 360f * Time.fixedDeltaTime);
        v.throttleHeld = true; v.brakeHeld = false; v.driftHeld = false;
    }
}

/// Lightning strike: applied once, then gone.
public class LightningProjectile : Projectile
{
    public static float LastStrike = -999f;
    public const float ShrinkTime = 5f;

    public override void Init(Weapons.Kind k, int projectileId, VehicleController ownerKart, Vector3 vel, VehicleController tgt)
    {
        kind = k; id = projectileId; owner = ownerKart; velocity = vel; target = tgt;
        LastStrike = Time.time;
        Strike();
        Destroy(gameObject, 0.6f);
        Weapons.Active.Remove(id);
    }

    void Strike()
    {
        var rm = RaceManager.Instance;
        int ownerPos = rm != null ? rm.GetKartPosition(owner) : 99;
        foreach (var k in new List<VehicleController>(VehicleController.All))
        {
            if (k == null || k == owner || k.sphere == null || KartIdentity.SameTeam(k, owner)) continue;
            var id = KartIdentity.For(k);
            if (id.disconnected || RelayRace.IsBenched(k)) continue;
            if (rm != null && rm.GetKartPosition(k) >= ownerPos) continue;            // only the karts ahead
            var lt = rm != null ? rm.GetLap(k) : null;
            if (lt != null && lt.finished) continue;
            Bolt(k.sphere.position);
            var shield = k.GetComponent<KartShield>();
            if (id.isLocal)
            {
                if (k.IsInvulnerable) continue;
                if (shield != null && shield.Absorb()) continue;
                Weapons.TryHit(k, 0.6f, 1.5f, owner, Rivalry.Bomb);
                KartShrink.Apply(k, ShrinkTime);
                var holder = k.GetComponent<KartItemHolder>();
                if (holder != null && !holder.isRolling) holder.ClearItem();
                if (id.IsLocalHuman)
                {
                    foreach (var hud in FindObjectsByType<RaceHUD>()) if (hud.vehicle == k) hud.ShowBanner("LIGHTNING!", new Color(1f, 0.95f, 0.3f), 1.4f);
                    foreach (var cam in FindObjectsByType<KartCamera>()) if (cam.Owner == k) cam.Shake(0.5f, 0.35f);
                }
            }
            else if (!k.IsInvulnerable && (shield == null || !shield.IsUp)) KartShrink.Apply(k, ShrinkTime);   // visual only
        }
        Sfx.Play("Explosion", 0.55f);
    }

    static Material boltMat;

    static void Bolt(Vector3 at)
    {
        var go = new GameObject("Bolt");
        var lr = go.AddComponent<LineRenderer>();
        if (boltMat == null) boltMat = new Material(VFXLib.Additive("trace_01")) { mainTexture = VFXLib.Soft() };
        lr.sharedMaterial = boltMat;
        lr.widthMultiplier = 0.55f;
        lr.startColor = new Color(1f, 1f, 0.75f); lr.endColor = new Color(0.6f, 0.8f, 1f);
        const int n = 9;
        lr.positionCount = n;
        for (int i = 0; i < n; i++)
        {
            float t = i / (n - 1f);
            Vector3 p = at + Vector3.up * (26f * (1f - t));
            if (i > 0 && i < n - 1) p += new Vector3(Random.Range(-1.6f, 1.6f), 0f, Random.Range(-1.6f, 1.6f));
            lr.SetPosition(i, p);
        }
        KartVFX.WorldBurst(at + Vector3.up, 30, true, 5f);
        Destroy(go, 0.22f);
    }
}

/// Shrunk by lightning: smaller and slower for a while.
public class KartShrink : MonoBehaviour
{
    public const float SlowFactor = 0.72f;
    VehicleController v;
    float timer;
    Transform body;
    Vector3 baseScale;

    public static void Apply(VehicleController k, float time)
    {
        var s = k.GetComponent<KartShrink>(); if (s == null) s = k.gameObject.AddComponent<KartShrink>();
        s.v = k;
        if (s.timer <= 0f)
        {
            s.body = k.kartNormal != null ? k.kartNormal : k.kartModel;
            if (s.body != null) s.baseScale = s.body.localScale;
        }
        s.timer = Mathf.Max(s.timer, time);
    }

    void Update()
    {
        if (timer <= 0f) return;
        timer -= Time.deltaTime;
        float target = timer > 0f ? 0.6f : 1f;
        if (body != null) body.localScale = Vector3.Lerp(body.localScale, baseScale * target, 1f - Mathf.Exp(-10f * Time.deltaTime));
        if (v != null && !v.remoteControlled) v.itemSpeedFactor = timer > 0f ? SlowFactor : 1f;
        if (timer <= 0f && body != null) body.localScale = baseScale;
    }

    void OnDisable()
    {
        if (body != null && timer > 0f) body.localScale = baseScale;
        if (v != null) v.itemSpeedFactor = 1f;
        timer = 0f;
    }
}

/// Oil slick: lies on the road for a while; karts that drive through spin.
public class OilSlickProjectile : Projectile
{
    public const float Radius = 2.1f, Life = 14f;
    readonly Dictionary<VehicleController, float> lastHit = new Dictionary<VehicleController, float>();
    Transform puddle, sheen;
    Renderer puddleR, sheenR;
    ParticleSystem bubbles;
    MaterialPropertyBlock block;
    static Material oilMat, sheenMat;
    static readonly Texture2D[] oilTex = new Texture2D[3];
    static Texture2D sheenTex;

    public override void Init(Weapons.Kind k, int projectileId, VehicleController ownerKart, Vector3 vel, VehicleController tgt)
    {
        kind = k; id = projectileId; owner = ownerKart; velocity = vel; target = tgt;
        // Sit on the road, flat on its surface
        Vector3 n = Vector3.up;
        if (Physics.Raycast(transform.position + Vector3.up * 3f, Vector3.down, out RaycastHit g, 10f, ~(1 << 6), QueryTriggerInteraction.Ignore))
        { transform.position = g.point + g.normal * 0.05f; n = g.normal; }
        transform.rotation = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        // Cel-shaded puddle (irregular splat, ink outline, toon highlight, oily rainbow ring) + a sheen
        // layer that turns slowly, both on the transparent glass material (its variant ships in builds)
        if (oilMat == null)
        {
            var glass = Resources.Load<Material>("Items/Materials/M_ItemBox_Panel");
            oilMat = glass != null ? new Material(glass) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            oilMat.name = "OilPuddle"; oilMat.SetFloat("_Cull", 2f);
            sheenMat = new Material(oilMat) { name = "OilSheen" };
            sheenMat.SetTexture("_BaseMap", SheenTexture());
        }
        int variant = Mathf.Abs(projectileId) % oilTex.Length;
        block = new MaterialPropertyBlock();
        puddle = Quad("Puddle", Radius * 2.3f, 0f, oilMat, out puddleR);
        block.SetTexture("_BaseMap", OilTexture(variant));
        block.SetColor("_BaseColor", Color.white);
        puddleR.SetPropertyBlock(block);
        sheen = Quad("Sheen", Radius * 1.5f, 0.012f, sheenMat, out sheenR);
        puddle.localScale = sheen.localScale = Vector3.one * 0.05f;

        // Splash: dark droplets fly out as it lands, then the odd bubble pops
        var splash = VFXLib.System("Splash", transform, Vector3.up * 0.1f, VFXLib.Alpha("circle_05"), true, 40);
        var m = splash.main; m.startLifetime = 0.55f; m.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5.5f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f); m.startColor = new Color(0.08f, 0.05f, 0.14f, 1f);
        m.gravityModifier = 2.2f;
        var em = splash.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 26) });
        var sh = splash.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.4f;
        splash.Play();
        bubbles = VFXLib.System("Bubbles", transform, Vector3.up * 0.05f, VFXLib.Alpha("circle_05"), true, 20);
        var bm = bubbles.main; bm.startLifetime = 0.7f; bm.startSpeed = 0.15f;
        bm.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f); bm.startColor = new Color(0.22f, 0.16f, 0.32f, 0.9f);
        var be = bubbles.emission; be.rateOverTime = 3f;
        var bs = bubbles.shape; bs.shapeType = ParticleSystemShapeType.Circle; bs.radius = Radius * 0.8f; bs.rotation = new Vector3(90f, 0f, 0f);
        var bsz = bubbles.sizeOverLifetime; bsz.enabled = true; bsz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 1.4f));
        bubbles.Play();
        Sfx.Play("Throw", 0.45f);
    }

    Transform Quad(string name, float size, float lift, Material mat, out Renderer r)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.up * lift;
        var mesh = new Mesh { name = "Oil" + name };
        float h = size * 0.5f;
        mesh.vertices = new[] { new Vector3(-h, 0, -h), new Vector3(h, 0, -h), new Vector3(-h, 0, h), new Vector3(h, 0, h) };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateNormals();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    /// Irregular splat: wobbly outline + satellite drops, ink rim, toon highlight, rainbow ring.
    static Texture2D OilTexture(int variant)
    {
        if (oilTex[variant] != null) return oilTex[variant];
        const int N = 256;
        var rng = new System.Random(4021 + variant * 77);
        float P() => (float)rng.NextDouble() * 6.283f;
        float a1 = P(), a2 = P(), a3 = P();
        var drops = new List<Vector3>();
        for (int i = 0; i < 7; i++)
        {
            float ang = P(), dist = 0.36f + (float)rng.NextDouble() * 0.1f;
            drops.Add(new Vector3(0.5f + Mathf.Cos(ang) * dist, 0.5f + Mathf.Sin(ang) * dist, 0.02f + (float)rng.NextDouble() * 0.035f));
        }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        Color ink = new Color(0.03f, 0.015f, 0.05f), body = new Color(0.08f, 0.05f, 0.14f), mid = new Color(0.17f, 0.11f, 0.28f);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N, v = (y + 0.5f) / N;
                float dx = u - 0.5f, dy = v - 0.5f, d = Mathf.Sqrt(dx * dx + dy * dy), th = Mathf.Atan2(dy, dx);
                float R = 0.3f * (1f + 0.16f * Mathf.Sin(3f * th + a1) + 0.09f * Mathf.Sin(5f * th + a2) + 0.05f * Mathf.Sin(9f * th + a3));
                float edge = R - d;                                   // > 0 inside the main blob
                foreach (var dr in drops)
                {
                    float e2 = dr.z - Vector2.Distance(new Vector2(u, v), new Vector2(dr.x, dr.y));
                    if (e2 > edge) edge = e2;
                }
                Color c = new Color(0, 0, 0, 0);
                if (edge > 0f)
                {
                    c = body; c.a = 0.96f;
                    // toon highlight band (light from the top-left) and a hard specular spot
                    float hl = Vector2.Distance(new Vector2(u, v), new Vector2(0.43f, 0.58f));
                    if (hl < R * 0.62f) c = mid;
                    float spec = Vector2.Distance(new Vector2(u, v), new Vector2(0.4f, 0.64f));
                    if (spec < 0.035f || Vector2.Distance(new Vector2(u, v), new Vector2(0.47f, 0.69f)) < 0.016f) c = new Color(0.86f, 0.84f, 1f, 1f);
                    // oily rainbow ring just inside the rim
                    if (d < R && d > R * 0.74f && d < R * 0.88f)
                    {
                        Color rb = Color.HSVToRGB(Mathf.Repeat(th / 6.283f + d * 3f, 1f), 0.5f, 0.55f);
                        c = Color.Lerp(c, rb, 0.32f); c.a = 0.96f;
                    }
                    if (edge < 0.012f) c = new Color(ink.r, ink.g, ink.b, 1f);           // ink outline
                }
                px[y * N + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply(true);
        oilTex[variant] = tex;
        return tex;
    }

    static Texture2D SheenTexture()
    {
        if (sheenTex != null) return sheenTex;
        const int N = 128;
        sheenTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N - 0.5f, v = (y + 0.5f) / N - 0.5f;
                float d = Mathf.Sqrt(u * u + v * v), th = Mathf.Atan2(v, u);
                // two soft rainbow swirls
                float swirl = Mathf.Sin(th * 2f + d * 18f);
                float a = d < 0.42f ? Mathf.Clamp01(swirl - 0.55f) * 1.6f * Mathf.Clamp01((0.42f - d) * 8f) : 0f;
                Color c = Color.HSVToRGB(Mathf.Repeat(th / 6.283f + d * 2f, 1f), 0.6f, 1f);
                c.a = a * 0.25f;
                sheenTex.SetPixel(x, y, c);
            }
        sheenTex.Apply(true);
        return sheenTex;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (puddle != null)
        {
            // spread with a little overshoot, wobble, then shrink and fade at the end
            float t = Mathf.Clamp01(age / 0.45f);
            float grow = 1f + 2.70158f * Mathf.Pow(t - 1f, 3f) + 1.70158f * Mathf.Pow(t - 1f, 2f);
            float fade = Mathf.Clamp01((Life - age) / 0.8f);
            float wob = 1f + Mathf.Sin(age * 3.1f) * 0.025f;
            puddle.localScale = new Vector3(grow * fade * wob, 1f, grow * fade / wob);
            sheen.localScale = puddle.localScale;
            sheen.localRotation = Quaternion.Euler(0f, age * 14f, 0f);
            block.SetColor("_BaseColor", new Color(1f, 1f, 1f, fade));
            puddleR.SetPropertyBlock(block);
            if (age > Life - 1f && bubbles != null) { var e = bubbles.emission; e.rateOverTime = 0f; }
        }
        if (age > Life) { Kill(false); return; }
        foreach (var k in VehicleController.All)
        {
            if (k == null || k.sphere == null || !k.isGrounded) continue;
            if (k == owner && age < 1f) continue;
            if (!KartIdentity.For(k).isLocal) continue;                // the victim's machine decides
            if ((k.sphere.position - transform.position).sqrMagnitude > Radius * Radius) continue;
            if (lastHit.TryGetValue(k, out float t) && Time.time - t < 2f) continue;
            lastHit[k] = Time.time;
            Weapons.TryHit(k, 0.75f, 0f, owner, Rivalry.Banana);
        }
    }
}
