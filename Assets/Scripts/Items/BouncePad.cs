using DG.Tweening;
using UnityEngine;

/// SALTARINA (Circuitos.md §4): touching it throws the kart up and forwards, Momentum-First —
/// the horizontal speed is kept (never below MinSpeed) and aimed at `next` (the next saltarina of
/// the chain or the road after it), the vertical kick is computed so the kart lands right there.
/// Counts as a real jump (tricks). Only the kart's owner bounces it (online: the snapshots follow).
public class BouncePad : MonoBehaviour
{
    public const float Top = 1.2f;          // height of the bounce surface (Blender models)
    const float MinSpeed = 24f;              // m/s kept through the chain, even after wading in mud
    public Vector3 next;
    Transform look;
    readonly System.Collections.Generic.Dictionary<Rigidbody, float> cooldown = new System.Collections.Generic.Dictionary<Rigidbody, float>();

    public static BouncePad Create(Transform parent, Vector3 at, Vector3 forward, string model)
    {
        var go = new GameObject("Saltarina");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(forward, Vector3.up));
        var col = go.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.center = new Vector3(0f, 1.6f, 0f);
        col.size = new Vector3(5f, 3.2f, 5f);
        var pad = go.AddComponent<BouncePad>();

        var prefab = Resources.Load<GameObject>("Items/" + model);
        GameObject vis;
        if (prefab != null) vis = Instantiate(prefab, go.transform, false);
        else
        {
            vis = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(vis.GetComponent<Collider>());
            vis.transform.SetParent(go.transform, false);
            vis.transform.localPosition = new Vector3(0f, Top * 0.5f, 0f);
            vis.transform.localScale = new Vector3(5f, Top * 0.5f, 5f);
        }
        foreach (var c in vis.GetComponentsInChildren<Collider>()) Destroy(c);
        vis.name = "Look";
        pad.look = vis.transform;
        return pad;
    }

    void OnTriggerEnter(Collider other) => TryBounce(other);
    void OnTriggerStay(Collider other) => TryBounce(other);

    void TryBounce(Collider other)
    {
        var rb = other.attachedRigidbody;
        if (rb == null) return;
        if (cooldown.TryGetValue(rb, out float until) && Time.time < until) return;
        foreach (var v in VehicleController.All)
        {
            if (v == null || v.sphere != rb) continue;
            var id = v.GetComponent<KartIdentity>();
            if (id != null && !id.isLocal) return;
            cooldown[rb] = Time.time + 0.6f;

            Vector3 vel = rb.linearVelocity;
            Vector3 flat = new Vector3(vel.x, 0f, vel.z);
            Vector3 to = next - rb.position; Vector3 toFlat = new Vector3(to.x, 0f, to.z);
            float speed = Mathf.Max(flat.magnitude, MinSpeed);
            // keep the kart's own heading, bent towards the next saltarina (a chain must be catchable)
            Vector3 dir = flat.sqrMagnitude > 1f ? Vector3.Slerp(flat.normalized, toFlat.normalized, 0.7f).normalized : toFlat.normalized;
            float distance = Vector3.Dot(toFlat, dir);
            float g = -Physics.gravity.y + v.gravity * 1.9f;           // VehicleController air gravity
            float t = Mathf.Clamp(distance / speed, 0.45f, 1.6f);
            float vy = g * t * 0.5f + to.y / t;
            v.Launch(dir * speed + Vector3.up * Mathf.Clamp(vy, 7f, 22f));
            if (id != null && id.IsLocalHuman) Sfx.Play("BoostPad", 0.5f);
            if (look != null)
            {
                look.DOComplete();
                look.DOPunchScale(new Vector3(0.18f, -0.35f, 0.18f), 0.35f, 5, 0.6f);
            }
            KartVFX.WorldBurst(transform.position + Vector3.up * Top, 14, true, 5f);
            return;
        }
    }
}
