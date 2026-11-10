using UnityEngine;

/// The 10 PEAK pilots in kart suits (Blender/peak_kart → Resources/Pilots/PEAK_Pilot_XX.fbx, imported
/// by Editor/PeakPilotKit). Skinned rig with Legacy clips: Idle (standing), Drive (seated, the rig
/// origin is the seat point), Wave, Cheer. Spawned in the kart seat by KartLook, standing on the
/// garage turntable by GarageStage, cheering on the podium statues.
public class PeakPilot : MonoBehaviour
{
    public static readonly string[] Keys =
        { "01_Azulito", "02_Limon", "03_Mandarina", "04_Morita", "05_Dorado", "06_Coral", "07_Menta", "08_Rosa", "09_Nieve", "10_Cacao" };

    public int index = -1;
    Animation anim;
    VehicleController kart;
    float lean;

    public static GameObject Prefab(int index)
    {
        int i = ((index % Keys.Length) + Keys.Length) % Keys.Length;
        return Resources.Load<GameObject>("Pilots/PEAK_Pilot_" + Keys[i]);
    }

    /// New pilot under `parent` (local origin = feet / seat point, facing +Z).
    public static PeakPilot Spawn(int index, Transform parent, string clip) => SpawnModel(Prefab(index), parent, clip, index);

    /// Any PEAK rig (pilot or pit crew prefab) with its Legacy clips.
    public static PeakPilot SpawnModel(GameObject prefab, Transform parent, string clip, int index)
    {
        if (prefab == null) return null;
        var holder = new GameObject("PeakPilot");
        holder.transform.SetParent(parent, false);
        var model = Instantiate(prefab, holder.transform, false);
        model.name = "Model";
        // Blender -Y (the pilots' front) lands on Unity +Z with the FBX axis change: same as the karts
        var p = holder.AddComponent<PeakPilot>();
        p.index = index;
        p.anim = model.GetComponent<Animation>();
        if (p.anim != null) p.anim.cullingType = AnimationCullingType.BasedOnRenderers;
        foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        p.kart = parent != null ? parent.GetComponentInParent<VehicleController>() : null;
        p.Play(clip, 0f);
        return p;
    }

    public void Play(string clip, float fade = 0.25f)
    {
        if (anim == null) anim = GetComponentInChildren<Animation>();
        PlayOn(anim, clip, fade);
    }

    /// Plays a clip on any copy (podium statues keep the Animation but lose this script).
    public static void PlayOn(Animation a, string clip, float fade = 0.25f)
    {
        if (a == null || a.GetClip(clip) == null) return;
        if (fade <= 0f) a.Play(clip); else a.CrossFade(clip, fade);
    }

    /// Wave once, then back to the idle loop.
    public void Hello()
    {
        if (anim == null || anim.GetClip("Wave") == null) return;
        anim.CrossFade("Wave", 0.15f);
        anim.CrossFadeQueued("Idle", 0.3f, QueueMode.CompleteOthers);
    }

    void Start()
    {
        if (kart == null) kart = GetComponentInParent<VehicleController>();     // clones of a kart template
    }

    void LateUpdate()
    {
        // In the kart: lean into the steering (the clip keeps the hands on the wheel)
        if (kart == null) return;
        lean = Mathf.Lerp(lean, Mathf.Clamp(kart.steerInput, -1f, 1f), 1f - Mathf.Exp(-8f * Time.deltaTime));
        transform.localRotation = Quaternion.Euler(0f, lean * 8f, -lean * 9f);
    }
}
