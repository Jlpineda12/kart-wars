using UnityEngine;
using DG.Tweening;

public enum ItemType { None, Mushroom, TripleMushroom, Banana, GreenShell, RedShell, Bomb, Shield, Star, EmpDrone, Bullet, Lightning, Oil }

/// Caja de ítems: al tocarla, el kart recibe un ítem al azar.
/// La caja desaparece y reaparece tras `respawnTime` segundos.
[RequireComponent(typeof(Collider))]
public class ItemBox : MonoBehaviour
{
    [Header("Visual")]
    public Transform visual;              // malla de la caja (hijo). Si está vacío usa este transform
    public float spinSpeed = 90f;
    public float bobHeight = 0.25f;
    public float bobSpeed  = 2f;

    [Header("Respawn")]
    public float respawnTime = 2f;

    [Header("Probabilidades (peso relativo)")]
    public float mushroomWeight       = 4f;
    public float tripleMushroomWeight = 1f;
    public float bananaWeight         = 4f;

    [Header("Audio (opcional)")]
    public AudioClip pickupClip;

    Collider    trigger;
    Renderer[]  renderers;
    Vector3     visualStartPos;
    Vector3     visualStartScale;
    float       respawnTimer;
    bool        Active => respawnTimer <= 0f;

    void Awake()
    {
        trigger = GetComponent<Collider>();
        trigger.isTrigger = true;
        if (visual == null) visual = transform;
        visualStartPos   = visual.localPosition;
        visualStartScale = visual.localScale;
        renderers = visual.GetComponentsInChildren<Renderer>();
    }

    void Update()
    {
        // Animación: girar y flotar
        visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        if (visual != transform)
            visual.localPosition = visualStartPos
                + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobHeight;

        if (!Active)
        {
            respawnTimer -= Time.deltaTime;
            if (Active) SetVisible(true);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!Active) return;
        if (RaceManager.Instance != null && RaceManager.Instance.state == RaceState.Qualifying) return;   // no items in qualifying

        KartItemHolder holder = KartItemHolder.FindFor(other);
        if (holder == null) return;
        // Constructors lead driver: drives straight through, the box stays for the others
        var hid = KartIdentity.For(holder.Vehicle);
        if (hid != null && hid.IsLead) return;

        // Romper la caja aunque el kart ya tenga ítem (como en Mario Kart)
        holder.TryGiveItem(RollItem(holder));

        if (pickupClip != null)
            AudioSource.PlayClipAtPoint(pickupClip, transform.position);

        KartVFX.WorldBurst(transform.position, 30, true, 5f);
        respawnTimer = respawnTime;
        SetVisible(false);
    }

    /// Position-weighted roll (Mario Kart style): leaders get defensive items,
    /// karts at the back get more speed items.
    ItemType RollItem(KartItemHolder holder)
    {
        // Constructors PAYBACK: the lead was hit, his wingman gets a homing shell
        if (holder != null && Constructors.TakePayback(holder.Vehicle)) return ItemType.RedShell;
        float place01 = 0.5f;   // 0 = leading, 1 = last
        if (RaceManager.Instance != null && holder != null)
        {
            int pos = RaceManager.Instance.GetKartPosition(holder.Vehicle);
            int count = Mathf.Max(2, RaceManager.Instance.KartCount);
            place01 = (pos - 1f) / (count - 1f);
            // FINAL LAP FRENZY: everybody rolls like the back half of the pack
            var lt = RaceManager.Instance.GetLap(holder.Vehicle);
            if (lt != null && lt.currentLap >= RaceManager.Instance.totalLaps - 1 && RaceManager.Instance.totalLaps > 1)
                place01 = Mathf.Lerp(place01, 1f, 0.55f);
        }

        // weight(leader) → weight(last place). The back of the pack gets the comeback items
        // (bullet, lightning, star, triple turbo); `Back` makes them appear only from mid-pack
        // and grow steeply towards last place.
        float Back(float from) => place01 <= from ? 0f : Mathf.Pow((place01 - from) / (1f - from), 1.5f);
        bool lightningFree = Time.time - LightningProjectile.LastStrike > 30f;
        var table = new (ItemType item, float lead, float last)[]
        {
            (ItemType.Banana,         5f,   0.2f),
            (ItemType.Oil,            2.5f, 0.2f),
            (ItemType.GreenShell,     4.5f, 0.8f),
            (ItemType.Shield,         2.5f, 0.6f),
            (ItemType.Mushroom,       2f,   2f),
            (ItemType.RedShell,       0.6f, 2.8f),
            (ItemType.Bomb,           0.5f, 1.8f),
            (ItemType.TripleMushroom, 0.2f, 3.2f),
            (ItemType.Star,           0f,   2.4f * Back(0.35f) / Mathf.Max(0.01f, place01)),
            (ItemType.Bullet,         0f,   4.5f * Back(0.55f) / Mathf.Max(0.01f, place01)),
            (ItemType.Lightning,      0f,   lightningFree ? 1.6f * Back(0.7f) / Mathf.Max(0.01f, place01) : 0f),
            (ItemType.EmpDrone,       0f,   EmpDroneProjectile.RollWeight(holder)),
        };
        // Constructors wingman: more defensive tools to protect the lead
        var wid = holder != null ? KartIdentity.For(holder.Vehicle) : null;
        if (wid != null && wid.IsWingman)
            for (int k = 0; k < table.Length; k++)
                if (table[k].item == ItemType.Shield || table[k].item == ItemType.Banana || table[k].item == ItemType.GreenShell)
                    table[k] = (table[k].item, table[k].lead + 2.5f, table[k].last + 2f);
        float total = 0f;
        foreach (var e in table) total += Mathf.Lerp(e.lead, e.last, place01);
        float r = Random.value * total;
        foreach (var e in table)
        {
            r -= Mathf.Lerp(e.lead, e.last, place01);
            if (r < 0f) return e.item;
        }
        return ItemType.Mushroom;
    }

    void SetVisible(bool on)
    {
        trigger.enabled = on;
        foreach (var r in renderers) r.enabled = on;

        if (on)
        {
            visual.localScale = Vector3.zero;
            visual.DOScale(visualStartScale, .3f).SetEase(Ease.OutBack);
        }
    }
}
