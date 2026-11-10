using System.Collections.Generic;
using UnityEngine;

/// Vehicle customisation (Mario Kart style): DRIVER (CharacterRoster) + BODY + WHEELS.
/// Bodies are the 11 garage karts from Blender (Blender/Karts_Colombia_Modular_Garage.blend →
/// Resources/Vehicles/Colombia, imported by ColombiaKartKit), fitted to kart size (ApplyGarageKart);
/// the kart's own rolling/steering wheels are moved onto the body's axles so wheel
/// spin, steering and drift effects keep working. Every part adds stat modifiers.
public static class KartLook
{
    public class Body
    {
        public string name, archetype, model;   // model == null → classic kart (driver's own)
        public bool openCockpit;                 // driver visible
        public Vector3 seat;                     // driver position in model units (open bodies)
        public float driverScale = 1f, size = 1f;
        public bool garage;                      // Blender garage kart: own wheels + sockets (Socket_Driver, Rear_Turbo…)
        public bool ownPilot;                    // the model carries its own pilot (hide the racer)
        public int speed, accel, handling, weight, offroad;
    }

    public class Wheels
    {
        public string name, model;               // model == null → the body's own wheels
        public int speed, accel, handling, weight, offroad;
    }

    /// Aero part bolted on the body (Kenney Car Kit debris parts).
    public class Aero
    {
        public string name, model;
        public bool front;                       // bull bar: front bumper, wings: rear
        public float driftCharge = 1f;
        public int speed, accel, handling, weight, offroad;
    }

    public static readonly Aero[] AeroParts =
    {
        new Aero { name = "NONE" },
        new Aero { name = "STREET WING", model = "debris-spoiler-b", accel = 1 },
        new Aero { name = "GT PRO WING", model = "debris-spoiler-a", handling = 1, driftCharge = 1.05f },
        new Aero { name = "BULL BAR",    model = "debris-bumper", front = true, weight = 1 },
    };
    public static Aero GetAero(int i) => AeroParts[((i % AeroParts.Length) + AeroParts.Length) % AeroParts.Length];

    public static readonly Body[] Bodies =
    {
        new Body { name = "EMBAJADOR AZUL",  archetype = "All-rounder",    model = "Colombia/Kart_01_Millonarios",       garage = true },
        new Body { name = "LEON CARDENAL",   archetype = "Top speed",      model = "Colombia/Kart_02_SantaFe",           garage = true, speed = 2, accel = -1, handling = -1 },
        new Body { name = "YIPAO CAFETERO",  archetype = "Off-road",       model = "Colombia/Kart_03_Cafe_Yipao",        garage = true, speed = -1, accel = 1, handling = 1, weight = 1, offroad = 2 },
        new Body { name = "CHIVA RUMBERA",   archetype = "Heavyweight",    model = "Colombia/Kart_04_Chiva_Rumbera",     garage = true, speed = 1, accel = -1, handling = -1, weight = 3 },
        new Body { name = "MARIMONDA TURBO", archetype = "Acceleration",   model = "Colombia/Kart_05_Carnaval_Marimonda",garage = true, accel = 2, handling = 1, weight = -1 },
        new Body { name = "EL DORADO",       archetype = "Speed + bulk",   model = "Colombia/Kart_06_ElDorado_Muisca",   garage = true, speed = 2, accel = -1, handling = -1, weight = 1 },
        new Body { name = "TIENDA RETRO",    archetype = "Drifter",        model = "Colombia/Kart_07_Tienda_Chocoramo",  garage = true, speed = -1, accel = 1, handling = 2 },
        new Body { name = "EXPRESO B99",     archetype = "Bully",          model = "Colombia/Kart_08_TransMilenio_B99",  garage = true, speed = 1, accel = -1, handling = -1, weight = 2 },
        new Body { name = "SILLETERO",       archetype = "Nimble",         model = "Colombia/Kart_09_Silletero_Flores",  garage = true, speed = -1, accel = 2, handling = 2, weight = -1 },
        new Body { name = "CHIGUIRO LLANERO",archetype = "All-terrain",    model = "Colombia/Kart_10_Chiguiro_Llanero",  garage = true, weight = 1, offroad = 2 },
        new Body { name = "MIAO MECH",       archetype = "Walker brawler", model = "Colombia/Kart_11_Miao_Mech",         garage = true, ownPilot = true, accel = -1, handling = 1, weight = 3, offroad = 1 },
        // Wave 2 from the Blender garage (Oct 2026): two more karts and two motorbikes
        new Body { name = "TIENDA DE BARRIO",archetype = "Sprinter",       model = "Colombia/Kart_12_CocaCola_Tienda",   garage = true, accel = 1, handling = -1, weight = 1 },
        new Body { name = "MOTO MENSAJERA",  archetype = "Featherweight",  model = "Colombia/Moto_13_Mensajera_Urbana", garage = true, speed = 1, accel = 1, weight = -2 },
        new Body { name = "TORITO MOTOTAXI", archetype = "Corner king",    model = "Colombia/Moto_14_Torito_Mototaxi",  garage = true, speed = -1, accel = 2, handling = 1, weight = -1 },
        new Body { name = "CARRITO HELADOS", archetype = "Cruiser",        model = "Colombia/Kart_15_Carrito_Helados",   garage = true, speed = -1, accel = 1, handling = 1, weight = 1 },
    };

    public static readonly Wheels[] WheelSets =
    {
        new Wheels { name = "STOCK" },
        new Wheels { name = "RACING",  model = "wheel-racing",  speed = 1, handling = -1 },
        new Wheels { name = "SLICKS",  model = "wheel-dark",    accel = 1, handling = 1, offroad = -1 },
        new Wheels { name = "OFF-ROAD",model = "wheel-truck",   speed = -1, handling = 1, weight = 1, offroad = 2 },
        new Wheels { name = "MONSTER", model = "wheel-tractor-back", speed = -1, weight = 1, offroad = 3 },
    };

    public static Body GetBody(int i) => Bodies[((i % Bodies.Length) + Bodies.Length) % Bodies.Length];
    public static Wheels GetWheels(int i) => WheelSets[((i % WheelSets.Length) + WheelSets.Length) % WheelSets.Length];

    public const int MinSpeedStat = 3;

    /// Combined stats (1..6; speed 3..6) of driver + body + wheels, as used for tuning and the menu bars.
    public static void Stats(int character, int body, int wheels, out int speed, out int accel, out int handling, out int weight, out int offroad)
        => Stats(character, body, wheels, 0, out speed, out accel, out handling, out weight, out offroad);

    public static void Stats(int character, int body, int wheels, int aero, out int speed, out int accel, out int handling, out int weight, out int offroad)
    {
        var r = CharacterRoster.Get(character);
        var b = GetBody(body); var w = GetWheels(wheels); var a = GetAero(aero);
        // Top speed never shows fewer than 4 of the 10 garage bars: the 1..6 sum is squeezed into 3..6
        // (= 5 / 7 / 8 / 10 bars, order kept, nobody is a snail)
        int rawSpeed = Mathf.Clamp((r != null ? r.speed : 3) + b.speed + w.speed + a.speed, 1, 6);
        speed    = MinSpeedStat + Mathf.RoundToInt((rawSpeed - 1) * (6 - MinSpeedStat) / 5f);
        accel    = Mathf.Clamp((r != null ? r.accel : 3) + b.accel + w.accel + a.accel, 1, 6);
        handling = Mathf.Clamp((r != null ? r.handling : 3) + b.handling + w.handling + a.handling, 1, 6);
        weight   = Mathf.Clamp((r != null ? r.weight : 3) + b.weight + w.weight + a.weight, 1, 6);
        offroad  = Mathf.Clamp(b.offroad + w.offroad + a.offroad, 0, 4);
    }

    // ── Visual swap ────────────────────────────────────────────
    const float Ground = -0.43f;          // KartModel-space height of the road

    public static void Apply(VehicleController kart, int body, int wheels) => Apply(kart, body, wheels, 0);

    public static void Apply(VehicleController kart, int body, int wheels, int aero)
    {
        if (kart == null || kart.kartModel == null) return;
        var state = State.For(kart);
        state.Restore();
        state.body = body; state.wheelSet = wheels; state.aero = aero;
        ApplyBody(kart, state, body, wheels);
        AttachAero(kart, GetAero(aero));
    }

    static void ApplyBody(VehicleController kart, State state, int body, int wheels)
    {
        var b = GetBody(body);
        var w = GetWheels(wheels);
        Mesh customWheel = w.model != null ? WheelMesh(w.model) : null;

        state.seatOk = false;
        if (b.model == null)
        {
            // Classic kart: driver's own body, optional wheel swap
            if (customWheel != null)
                foreach (var wh in state.wheels)
                {
                    wh.filter.sharedMesh = customWheel;
                    float s = 0.42f / 0.6f;
                    wh.t.localScale = new Vector3(wh.left ? -s : s, s, s);
                }
            return;
        }

        var prefab = Resources.Load<GameObject>("Vehicles/" + b.model);
        if (prefab == null) return;
        if (b.garage) { ApplyGarageKart(kart, state, b, prefab, customWheel); return; }

        var shell = Object.Instantiate(prefab, kart.kartModel, false);
        shell.name = "BodyShell";
        // Size from the body mesh (wheels excluded)
        Bounds bb = new Bounds(); bool first = true;
        var carWheels = new Dictionary<string, Transform>();
        foreach (var mf in shell.GetComponentsInChildren<MeshFilter>())
        {
            var r = mf.GetComponent<MeshRenderer>();
            if (mf.name.StartsWith("wheel")) { carWheels[mf.name] = mf.transform; if (r != null) r.enabled = false; continue; }
            var mb = mf.sharedMesh.bounds;
            var c = mf.transform.localPosition + mb.center;
            var bmesh = new Bounds(c, mb.size);
            if (first) { bb = bmesh; first = false; } else bb.Encapsulate(bmesh);
        }
        float scale = Mathf.Min(1.8f / Mathf.Max(0.1f, bb.size.z), 1.15f / Mathf.Max(0.1f, bb.size.x)) * b.size;
        shell.transform.localPosition = new Vector3(0f, Ground, 0f);
        shell.transform.localRotation = Quaternion.identity;
        shell.transform.localScale = Vector3.one * scale;

        // Hide the kart body; the driver sits in open cockpits only
        if (state.box != null) state.box.enabled = false;
        if (state.driver != null)
        {
            state.driver.enabled = b.openCockpit;
            if (b.openCockpit)
            {
                state.driver.transform.localPosition = new Vector3(0f, Ground, 0f) + b.seat * scale;
                state.driver.transform.localScale = state.driverScale * b.driverScale;
            }
        }

        // Rolling wheels onto the body's axles (front group pivots on the front axle for steering)
        float frontZ = 0f, backZ = 0f;
        foreach (var wh in state.wheels)
        {
            string key = (wh.front ? "wheel-front-" : "wheel-back-") + (wh.left ? "left" : "right");
            if (!carWheels.TryGetValue(key, out var cw)) continue;
            Vector3 p = cw.localPosition * scale;
            if (wh.front) frontZ = p.z; else backZ = p.z;
            wh.t.localPosition = new Vector3(p.x, Ground + p.y, 0f);
            if (customWheel != null)
            {
                wh.filter.sharedMesh = customWheel;
                float dia = cw.GetComponent<MeshFilter>().sharedMesh.bounds.size.y * scale;
                float s = dia / 0.6f;
                wh.t.localScale = new Vector3(wh.left ? -s : s, s, s);
            }
            else
            {
                wh.filter.sharedMesh = cw.GetComponent<MeshFilter>().sharedMesh;
                wh.t.localScale = Vector3.one * scale;
            }
        }
        if (state.frontGroup != null) state.frontGroup.localPosition = new Vector3(0f, 0f, frontZ);
        if (state.backGroup != null) state.backGroup.localPosition = new Vector3(0f, 0f, backZ);

        // Effects follow the new rear axle / bumper
        float rearX = 0f;
        foreach (var wh in state.wheels) if (!wh.front) rearX = Mathf.Max(rearX, Mathf.Abs(wh.t.localPosition.x));
        float bumper = (bb.center.z - bb.size.z * 0.5f) * scale;
        foreach (var fx in state.effects)
        {
            Vector3 o = fx.original;
            if (fx.exhaust) fx.t.localPosition = new Vector3(o.x, o.y + 0.1f, bumper - 0.1f);
            else fx.t.localPosition = new Vector3(Mathf.Sign(o.x) * rearX, o.y, backZ);
        }
    }

    // Garage karts are fitted into this footprint (the classic kart is ~1.5 x 1.15 m; bodies a bit bigger)
    const float FitLength = 2.0f, FitWidth = 1.34f;
    const float PilotScale = 0.92f;       // PEAK pilot size relative to the kart's own scale (Blender proportions)

    /// Blender garage kart: flat FBX (body, props, 4 wheel meshes, Socket_* empties), +Z forward, ground at y≈0.
    /// The kart's own rolling / steering wheels take the model's wheel meshes and positions.
    static void ApplyGarageKart(VehicleController kart, State state, Body b, GameObject prefab, Mesh customWheel)
    {
        var shell = Object.Instantiate(prefab, kart.kartModel, false);
        shell.name = "BodyShell";
        shell.transform.localPosition = Vector3.zero;
        shell.transform.localRotation = Quaternion.identity;
        shell.transform.localScale = Vector3.one;

        // Parts and sockets (the FBX is flat: every part is a direct child of the root)
        var wheelsSrc = new List<Transform>();
        Transform seat = null, turbo = null;
        var feet = new List<Transform>();
        foreach (Transform c in shell.transform)
        {
            string n = c.name;
            if (n.Contains("Wheel") && c.GetComponent<MeshFilter>() != null) wheelsSrc.Add(c);
            else if (n.Contains("Socket_Driver")) seat = c;
            else if (n.Contains("Socket_Rear_Turbo") && c.GetComponent<MeshFilter>() == null) turbo = c;
            else if (n.Contains("Socket_Foot")) feet.Add(c);
        }
        if (!LocalBounds(shell.transform, shell.transform, out Bounds bb, true)) { Object.Destroy(shell); return; }
        float scale = Mathf.Min(FitLength / Mathf.Max(0.1f, bb.size.z), FitWidth / Mathf.Max(0.1f, bb.size.x)) * b.size;
        Vector3 origin = new Vector3(0f, Ground - bb.min.y * scale, -bb.center.z * scale);
        shell.transform.localPosition = origin;
        shell.transform.localScale = Vector3.one * scale;
        foreach (var r in shell.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        if (state.box != null) state.box.enabled = false;
        // The PEAK pilot sits on the Blender seat socket (KartLook.SetPilot); the old Kenney driver stays hidden
        if (state.driver != null) state.driver.enabled = false;
        state.seatOk = !b.ownPilot && seat != null;
        state.seat = seat != null ? origin + seat.localPosition * scale : new Vector3(0f, Ground + 0.25f, 0f);
        state.seatScale = scale * b.driverScale;

        // Rolling wheels: the model's wheel meshes on the kart's own wheel transforms
        float frontZ = 0f, backZ = 0f;
        var used = new HashSet<Transform>();
        foreach (var wh in state.wheels)
        {
            Transform best = null; float bestD = float.MaxValue;
            foreach (var src in wheelsSrc)
            {
                if (used.Contains(src)) continue;
                bool front = src.localPosition.z > bb.center.z, left = src.localPosition.x < 0f;
                if (front != wh.front || left != wh.left) continue;
                float d = Mathf.Abs(src.localPosition.x);
                if (d < bestD) { best = src; bestD = d; }
            }
            if (best == null) { wh.renderer.enabled = false; continue; }    // walkers / missing wheel: no rolling wheel
            used.Add(best);
            best.GetComponent<MeshRenderer>().enabled = false;
            Vector3 p = origin + best.localPosition * scale;
            if (wh.front) frontZ = p.z; else backZ = p.z;
            wh.t.localPosition = new Vector3(p.x, p.y, 0f);
            var srcMesh = best.GetComponent<MeshFilter>().sharedMesh;
            float s = scale * best.localScale.x;
            if (customWheel != null)
            {
                wh.filter.sharedMesh = customWheel;
                float ws = srcMesh.bounds.size.y * s / 0.6f;
                wh.t.localScale = new Vector3(wh.left ? -ws : ws, ws, ws);
            }
            else
            {
                wh.filter.sharedMesh = srcMesh;
                var mr = wh.filter.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterials = best.GetComponent<MeshRenderer>().sharedMaterials;
                bool mirrored = Mathf.Abs(Mathf.DeltaAngle(best.localEulerAngles.y, 180f)) < 5f;
                wh.t.localScale = new Vector3(mirrored ? -s : s, s, s);
            }
        }
        if (state.frontGroup != null) state.frontGroup.localPosition = new Vector3(0f, 0f, frontZ);
        if (state.backGroup != null) state.backGroup.localPosition = new Vector3(0f, 0f, backZ);

        // Effects: tyre smoke / sparks on the rear axle (or the walker's feet), exhaust on the turbo
        float rearX = 0f, rearZ = backZ;
        foreach (var wh in state.wheels) if (!wh.front && wh.renderer.enabled) rearX = Mathf.Max(rearX, Mathf.Abs(wh.t.localPosition.x));
        if (rearX <= 0f && feet.Count > 0)
            foreach (var f in feet) { Vector3 fp = origin + f.localPosition * scale; rearX = Mathf.Max(rearX, Mathf.Abs(fp.x)); rearZ = fp.z; }
        if (rearX <= 0f) rearX = 0.35f;
        Vector3 exhaust = turbo != null ? origin + turbo.localPosition * scale + new Vector3(0f, 0f, -0.12f)
                                        : new Vector3(0f, Ground + 0.35f, origin.z + bb.min.z * scale - 0.1f);
        foreach (var fx in state.effects)
        {
            Vector3 o = fx.original;
            if (fx.exhaust) fx.t.localPosition = exhaust;
            else fx.t.localPosition = new Vector3(Mathf.Sign(o.x) * rearX, o.y, rearZ);
        }
    }

    /// Seats the PEAK pilot `character` in the kart (kept when it is already the same pilot).
    public static void SetPilot(VehicleController kart, int character)
    {
        if (kart == null || kart.kartModel == null) return;
        var state = State.For(kart);
        var model = kart.kartModel;
        PeakPilot current = null;
        foreach (Transform c in model) if (c.name == "PeakPilot") { current = c.GetComponent<PeakPilot>(); break; }
        if (!state.seatOk)
        {
            if (current != null) current.gameObject.SetActive(false);
            return;
        }
        if (current != null && current.index != character) { current.gameObject.SetActive(false); Object.Destroy(current.gameObject); current = null; }
        if (current == null) current = PeakPilot.Spawn(character, model, "Drive");
        if (current == null) { if (state.driver != null) state.driver.enabled = true; return; }
        current.gameObject.SetActive(true);
        current.transform.localPosition = state.seat;
        current.transform.localScale = Vector3.one * state.seatScale * PilotScale;
        current.Play("Drive", 0f);
    }

    /// Bolts the aero part onto the current body: wings on the rear deck, bull bar on the nose.
    static void AttachAero(VehicleController kart, Aero a)
    {
        if (a == null || a.model == null) return;
        var prefab = Resources.Load<GameObject>("Vehicles/" + a.model);
        if (prefab == null) return;
        Transform model = kart.kartModel;
        if (!LocalBounds(model, model, out Bounds body)) return;
        var part = Object.Instantiate(prefab, model, false);
        part.name = "AeroPart";
        part.transform.localRotation = Quaternion.identity;
        part.transform.localScale = Vector3.one;
        if (!LocalBounds(part.transform, part.transform, out Bounds pb)) { Object.Destroy(part); return; }
        float width = body.size.x * (a.front ? 0.92f : 0.82f);
        float s = width / Mathf.Max(0.01f, pb.size.x);
        part.transform.localScale = Vector3.one * s;
        float y = a.front ? body.min.y + body.size.y * 0.12f : Mathf.Lerp(body.min.y, body.max.y, 0.72f);
        float z = a.front ? body.max.z - pb.size.z * s * 0.25f : body.min.z + pb.size.z * s * 0.55f;
        part.transform.localPosition = new Vector3(body.center.x - pb.center.x * s, y - pb.min.y * s, z - pb.center.z * s);
        foreach (var r in part.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
    }

    /// Bounds of the visible meshes under `root`, in `space` coordinates (wheels, driver and aero parts excluded).
    static bool LocalBounds(Transform root, Transform space, out Bounds b) => LocalBounds(root, space, out b, false);

    /// withWheels: the garage karts are fitted on their whole footprint (wheels included).
    static bool LocalBounds(Transform root, Transform space, out Bounds b, bool withWheels)
    {
        b = default; bool first = true;
        var toLocal = space.worldToLocalMatrix;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
        {
            var r = mf.GetComponent<MeshRenderer>();
            if (r == null || !r.enabled || mf.sharedMesh == null) continue;
            string n = mf.name.ToLowerInvariant();
            if ((!withWheels && n.Contains("wheel")) || n.StartsWith("character")) continue;
            bool aero = false;
            for (Transform t = mf.transform; t != null && t != root; t = t.parent) if (t.name == "AeroPart") { aero = true; break; }
            if (aero) continue;
            var m = toLocal * mf.transform.localToWorldMatrix;
            var mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(c);
                if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
            }
        }
        return !first;
    }

    /// Current look of a kart (false when it was never customised).
    public static bool Current(VehicleController kart, out int body, out int wheels) => Current(kart, out body, out wheels, out _);

    public static bool Current(VehicleController kart, out int body, out int wheels, out int aero)
    {
        body = wheels = aero = 0;
        var s = kart != null && kart.kartModel != null ? kart.kartModel.GetComponent<State>() : null;
        if (s == null || !s.captured) return false;
        body = s.body; wheels = s.wheelSet; aero = s.aero;
        return true;
    }

    /// Back to the kart's original parts (no body shell, own wheels) — e.g. before cloning a template.
    public static void Reset(VehicleController kart)
    {
        if (kart == null || kart.kartModel == null) return;
        var s = kart.kartModel.GetComponent<State>();
        if (s != null && s.captured) s.Restore();
    }

    static readonly Dictionary<string, Mesh> wheelMeshes = new Dictionary<string, Mesh>();
    static Mesh WheelMesh(string model)
    {
        if (wheelMeshes.TryGetValue(model, out var m) && m != null) return m;
        var go = Resources.Load<GameObject>("Vehicles/" + model);
        var mf = go != null ? go.GetComponentInChildren<MeshFilter>() : null;
        m = mf != null ? mf.sharedMesh : null;
        wheelMeshes[model] = m;
        return m;
    }

    /// Remembers the kart's original layout so looks can be swapped any number of times.
    class State : MonoBehaviour
    {
        public class Wheel { public Transform t; public MeshFilter filter; public MeshRenderer renderer; public Mesh mesh; public Material[] mats; public Vector3 pos, scale; public bool front, left; }
        public class Fx { public Transform t; public Vector3 original; public bool exhaust; }
        // Nothing here is serialized: a cloned kart starts uncaptured and captures its own parts
        [System.NonSerialized] public List<Wheel> wheels = new List<Wheel>();
        [System.NonSerialized] public List<Fx> effects = new List<Fx>();
        [System.NonSerialized] public MeshRenderer box, driver;
        [System.NonSerialized] public Vector3 driverPos, driverScale;
        [System.NonSerialized] public Transform frontGroup, backGroup;
        [System.NonSerialized] public Vector3 frontPos, backPos;
        [System.NonSerialized] public bool captured;
        [System.NonSerialized] public bool seatOk;
        [System.NonSerialized] public Vector3 seat;
        [System.NonSerialized] public float seatScale = 1f;
        [System.NonSerialized] public int body, wheelSet, aero;

        public static State For(VehicleController kart)
        {
            var s = kart.kartModel.GetComponent<State>();
            if (s == null) s = kart.kartModel.gameObject.AddComponent<State>();
            if (!s.captured) s.Capture(kart);
            return s;
        }

        void Capture(VehicleController kart)
        {
            captured = true;
            if (wheels == null) wheels = new List<Wheel>();
            if (effects == null) effects = new List<Fx>();
            wheels.Clear();
            var model = kart.kartModel;
            frontGroup = kart.frontWheels; backGroup = kart.backWheels;
            if (frontGroup != null) frontPos = frontGroup.localPosition;
            if (backGroup != null) backPos = backGroup.localPosition;
            foreach (var group in new[] { frontGroup, backGroup })
            {
                if (group == null) continue;
                foreach (var mf in group.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    wheels.Add(new Wheel { t = mf.transform, filter = mf, renderer = mr, mesh = mf.sharedMesh, mats = mr != null ? mr.sharedMaterials : null,
                                           pos = mf.transform.localPosition, scale = mf.transform.localScale,
                                           front = group == frontGroup, left = mf.name.Contains("left") });
                }
            }
            foreach (Transform child in model)
            {
                var r = child.GetComponent<MeshRenderer>();
                string n = child.name.ToLowerInvariant();
                if (n == "box" && r != null)
                {
                    box = r;
                    // The body carries static duplicates of the driver and wheels: keep them hidden
                    foreach (var dup in child.GetComponentsInChildren<MeshRenderer>(true)) if (dup != r) dup.enabled = false;
                }
                else if (n.StartsWith("character") && r != null) { driver = r; driverPos = child.localPosition; driverScale = child.localScale; }
            }
            CaptureEffects();
        }

        // VFX children are created by KartVFX at runtime (maybe after the first capture)
        void CaptureEffects()
        {
            effects.Clear();
            foreach (Transform child in transform)
            {
                string n = child.name.ToLowerInvariant();
                if (n.StartsWith("drift") || n == "tiresmoke" || n == "skidmark" || n == "speedribbon") effects.Add(new Fx { t = child, original = child.localPosition });
                else if (n == "turboflame" || n == "turbocore" || n == "revpuffs" || n == "neonexhaust") effects.Add(new Fx { t = child, original = child.localPosition, exhaust = true });
            }
        }

        public void Restore()
        {
            if (effects.Count == 0) CaptureEffects();
            // Remove any body shell (also one copied into a clone)
            foreach (Transform child in transform)
                if (child.name == "BodyShell" || child.name == "AeroPart") { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            foreach (var w in wheels)
            {
                w.filter.sharedMesh = w.mesh; w.t.localPosition = w.pos; w.t.localScale = w.scale;
                if (w.renderer != null) { w.renderer.enabled = true; if (w.mats != null) w.renderer.sharedMaterials = w.mats; }
            }
            if (frontGroup != null) frontGroup.localPosition = frontPos;
            if (backGroup != null) backGroup.localPosition = backPos;
            if (box != null) box.enabled = true;
            if (driver != null) { driver.enabled = true; driver.transform.localPosition = driverPos; driver.transform.localScale = driverScale; }
            foreach (var fx in effects) fx.t.localPosition = fx.original;
        }
    }
}
