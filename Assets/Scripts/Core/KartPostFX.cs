using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Runtime post-processing: a punchy arcade grade (bloom, saturation, contrast,
/// vignette) plus a speed "warp" while boosting (chromatic aberration + lens
/// distortion + vignette pulse). The boost warp only runs with one local player
/// (a global volume would otherwise affect every split-screen view).
public class KartPostFX : MonoBehaviour
{
    static KartPostFX instance;

    Volume volume;
    Bloom bloom;
    Vignette vignette;
    ChromaticAberration chroma;
    LensDistortion lens;
    ColorAdjustments grade;
    float warp;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (instance != null || FindAnyObjectByType<RaceManager>() == null) return;
        new GameObject("KartPostFX").AddComponent<KartPostFX>();
    }

    void Awake()
    {
        instance = this;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();

        bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(0.65f);
        bloom.scatter.Override(0.65f);

        grade = profile.Add<ColorAdjustments>(true);
        grade.saturation.Override(14f);
        grade.contrast.Override(10f);
        grade.postExposure.Override(0.05f);

        vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.2f);
        vignette.smoothness.Override(0.45f);

        chroma = profile.Add<ChromaticAberration>(true);
        chroma.intensity.Override(0f);

        lens = profile.Add<LensDistortion>(true);
        lens.intensity.Override(0f);
        lens.scale.Override(1f);


        volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 50f;
        volume.sharedProfile = profile;
    }

    void LateUpdate()
    {
        // Make sure every game camera renders post-processing (split-screen clones too)
        foreach (var cam in Camera.allCameras)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            if (data == null) continue;
            if (!data.renderPostProcessing) data.renderPostProcessing = true;
            if (!data.stopNaN) data.stopNaN = true;   // never let a NaN pixel bloom over the screen
        }

        // Boost warp follows the single local player
        VehicleController me = null;
        int locals = 0;
        foreach (var id in KartIdentity.All)
            if (id.IsLocalHuman) { locals++; me = id.Vehicle; }

        float target = 0f;
        if (locals == 1 && me != null)
        {
            if (me.isBoosting) target = 1f;
            else target = Mathf.Clamp01((me.currentSpeedKmh / me.topSpeedKmh - 0.85f) * 2f) * 0.3f;
        }
        warp = Mathf.MoveTowards(warp, target, Time.deltaTime * (target > warp ? 5f : 1.8f));

        chroma.intensity.value   = warp * 0.18f;
        lens.intensity.value     = -warp * 0.1f;
        lens.scale.value         = 1f + warp * 0.03f;
        vignette.intensity.value = 0.2f + warp * 0.12f;
    }
}
