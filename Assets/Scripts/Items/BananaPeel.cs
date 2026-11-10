using System;
using System.Collections.Generic;
using UnityEngine;

/// Banana on the track: the kart that touches it spins out.
public class BananaPeel : MonoBehaviour
{
    public float spinDuration  = 1f;
    public float ownerGrace    = 1f;   // seconds during which the owner can't hit it
    public float lifetime      = 60f;

    [HideInInspector] public KartItemHolder owner;
    [HideInInspector] public int networkId;

    /// Raised when a banana is hit locally (online play removes it everywhere)
    public static event Action<int> OnBananaHit;
    public static readonly Dictionary<int, BananaPeel> Active = new Dictionary<int, BananaPeel>();

    static int localCounter;
    public static int LocalIdPrefix = 0;   // set per online slot so ids never collide
    public static int NextLocalId() => LocalIdPrefix * 100000 + (++localCounter);

    float spawnTime;
    Vector3 flyFrom, flyTo; float flyTime, flyT = -1f;
    Collider col;

    /// Thrown forward: fly in an arc from `from` to where it was spawned (no hits in the air).
    public void FlyFrom(Vector3 from, float time)
    {
        flyTo = transform.position; flyFrom = from; flyTime = Mathf.Max(0.1f, time); flyT = 0f;
        transform.position = from;
        if (col != null) col.enabled = false;
    }

    void Update()
    {
        if (flyT < 0f) return;
        flyT += Time.deltaTime / flyTime;
        float t = Mathf.Clamp01(flyT);
        transform.position = Vector3.Lerp(flyFrom, flyTo, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 4f;
        transform.Rotate(0f, 720f * Time.deltaTime, 0f);
        if (t >= 1f) { flyT = -1f; transform.position = flyTo; if (col != null) col.enabled = true; spawnTime = Time.time - ownerGrace; }
    }

    void Start()
    {
        spawnTime = Time.time;
        col = GetComponent<Collider>();
        if (col == null) col = gameObject.AddComponent<SphereCollider>();
        col.isTrigger = true;
        if (flyT >= 0f) col.enabled = false;
        if (networkId != 0) Active[networkId] = this;
        Destroy(gameObject, lifetime);
    }

    void OnDestroy()
    {
        if (networkId != 0 && Active.TryGetValue(networkId, out var b) && b == this) Active.Remove(networkId);
    }

    void OnTriggerEnter(Collider other)
    {
        KartItemHolder holder = KartItemHolder.FindFor(other);
        if (holder == null) return;
        if (holder == owner && Time.time - spawnTime < ownerGrace) return;

        // Only the kart's own machine decides it got hit (remote karts are ghosts)
        var id = holder.GetComponent<KartIdentity>();
        if (id != null && !id.isLocal) return;

        Weapons.TryHit(holder.Vehicle, spinDuration, 0f, owner != null ? owner.Vehicle : null, Rivalry.Banana);
        OnBananaHit?.Invoke(networkId);
        Destroy(gameObject);
    }

    public static void RemoveById(int id)
    {
        if (Active.TryGetValue(id, out var b) && b != null) Destroy(b.gameObject);
    }

    /// Default banana when no prefab is assigned.
    public static GameObject CreateDefault(Vector3 position)
    {
        var model = Resources.Load<GameObject>("Items/Banana");
        if (model != null)
        {
            var root = new GameObject("Banana");
            root.transform.position = position;
            var m = Instantiate(model, root.transform, false);
            m.transform.localPosition = new Vector3(0f, -0.3f, 0f);
            m.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            m.transform.localScale = Vector3.one * 1.15f;
            var sc = root.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 0.9f;
            return root;
        }
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Banana";
        go.transform.position   = position;
        go.transform.localScale = new Vector3(0.7f, 0.3f, 0.7f);
        go.GetComponent<Collider>().isTrigger = true;

        var rend = go.GetComponent<Renderer>();
        rend.material.color = new Color(1f, 0.9f, 0.1f);
        return go;
    }
}
