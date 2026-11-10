using UnityEngine;

/// Living things around the Colombian circuits (Nov 4, 2026). Models and their clips come from
/// Blender (Blender/kw_fauna.py, Resources/Fauna); this only moves them through the world. Purely
/// visual and off the race clock: no colliders, nothing online depends on it.
public class FaunaLife : MonoBehaviour
{
    public enum Motion { Circle, Leap, Wade }

    public Motion motion;
    public Vector3 centre;
    public float radius = 40f, height, speed = 1f, phase;
    public float surfaceY, jumpHeight = 4f, jumpLength = 16f, pause = 3f;
    Animation anim;

    /// Loads a model under a holder (FBX roots carry Blender's axis change: the holder stays clean).
    public static FaunaLife Spawn(string model, Transform parent, Motion motion, Vector3 centre, float scale, string clip, float clipSpeed = 1f)
    {
        var src = Resources.Load<GameObject>("Fauna/" + model);
        if (src == null) return null;
        var holder = new GameObject(model);
        holder.transform.SetParent(parent, false);
        var go = Instantiate(src, holder.transform);
        go.transform.localScale *= scale;
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * go.transform.localRotation;   // Blender +Y (nose) lands on -Z
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.updateWhenOffscreen = false;
        }
        var life = holder.AddComponent<FaunaLife>();
        life.motion = motion; life.centre = centre;
        life.anim = go.GetComponentInChildren<Animation>();
        if (life.anim != null)
        {
            life.anim.cullingType = AnimationCullingType.BasedOnRenderers;
            if (clip != null && life.anim.GetClip(clip) != null)
            {
                life.anim.Play(clip);
                life.anim[clip].speed = clipSpeed;
                life.anim[clip].normalizedTime = Random.value;
            }
        }
        return life;
    }

    void Update()
    {
        float t = Time.time * speed + phase;
        switch (motion)
        {
            case Motion.Circle:
            {
                // a wide loop that drifts up and down, banking into the turn
                float a = t * 40f / Mathf.Max(8f, radius);
                Vector3 p = centre + new Vector3(Mathf.Sin(a) * radius, height + Mathf.Sin(a * 2.3f) * height * 0.08f, Mathf.Cos(a) * radius * 0.8f);
                Vector3 d = new Vector3(Mathf.Cos(a) * radius, 0f, -Mathf.Sin(a) * radius * 0.8f);
                transform.SetPositionAndRotation(p, Quaternion.LookRotation(d.sqrMagnitude > 0.01f ? d : Vector3.forward) * Quaternion.Euler(0f, 0f, -14f));
                break;
            }
            case Motion.Leap:
            {
                // comes out of the water in an arc, every so often, along a slowly turning heading
                float period = 1.5f + pause;
                float cycle = (t + phase * 3f) / period;
                float k = Mathf.Repeat(cycle, 1f) * period / 1.5f;      // 0..1 during the leap
                int n = Mathf.FloorToInt(cycle);
                float h = n * 2.399f;
                Vector3 dir = new Vector3(Mathf.Sin(h), 0f, Mathf.Cos(h));
                Vector3 c = centre + new Vector3(Mathf.Sin(h * 0.37f), 0f, Mathf.Cos(h * 0.61f)) * radius;
                bool shown = k <= 1f;
                if (transform.childCount > 0) transform.GetChild(0).gameObject.SetActive(shown);
                if (!shown) break;
                Vector3 p = c + dir * ((k - 0.5f) * jumpLength);
                p.y = surfaceY - 1.2f + 4f * k * (1f - k) * (jumpHeight + 1.2f);
                Vector3 v = dir * jumpLength + Vector3.up * (4f * (1f - 2f * k) * (jumpHeight + 1.2f));
                transform.SetPositionAndRotation(p, Quaternion.LookRotation(v));
                break;
            }
            case Motion.Wade:
                transform.position = centre + new Vector3(Mathf.Sin(t * 0.07f), 0f, Mathf.Cos(t * 0.05f)) * radius;
                break;
        }
    }
}
