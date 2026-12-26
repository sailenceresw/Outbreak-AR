using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Horror look over the whole view (camera feed included): bloom on flashes and explosions,
// a cold desaturated grade, film grain and a vignette that reacts to danger.
public class PostFX : MonoBehaviour
{
    public static PostFX Instance { get; private set; }

    Bloom bloom;
    FilmGrain grain;
    Vignette vignette;
    ChromaticAberration aberration;
    ColorAdjustments colorAdjustments;
    float danger;
    float infection;
    bool turned;
    bool rushing;
    float roomExposure;
    // how dark it is, where it's heading, and what a shot has just lit up
    float dark, darkTarget, lit;
    const float Darkness = 2.1f;
    Color roomFilter = new Color(0.95f, 1f, 0.96f);
    float jolt;

    public static PostFX Create(Camera camera)
    {
        if (camera == null) return null;
        camera.allowHDR = GameSettings.HighQuality;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

        GameObject holder = new GameObject("PostFX");
        PostFX fx = holder.AddComponent<PostFX>();
        fx.Build(holder);
        fx.ApplyQuality();
        GameSettings.QualityChanged += fx.ApplyQuality;
        Instance = fx;
        return fx;
    }

    void OnDestroy()
    {
        GameSettings.QualityChanged -= ApplyQuality;
        if (Instance == this) Instance = null;
    }

    // bloom and film grain are the costly passes; Low quality drops them
    void ApplyQuality()
    {
        bool high = GameSettings.HighQuality;
        bloom.active = high;
        grain.active = high;
    }

    void Build(GameObject holder)
    {
        Volume volume = holder.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.profile = profile;

        bloom = profile.Add<Bloom>(true);
        // above 1 so only muzzle flashes and explosions bloom, not a bright wall in the camera feed
        bloom.threshold.Override(1.1f);
        bloom.intensity.Override(0.7f);
        bloom.scatter.Override(0.6f);

        colorAdjustments = profile.Add<ColorAdjustments>(true);
        colorAdjustments.contrast.Override(14f);
        colorAdjustments.saturation.Override(-8f);
        colorAdjustments.colorFilter.Override(new Color(0.95f, 1f, 0.96f));

        vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.3f);
        vignette.smoothness.Override(0.45f);
        vignette.color.Override(Color.black);

        grain = profile.Add<FilmGrain>(true);
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(0.12f);
        grain.response.Override(0.8f);

        aberration = profile.Add<ChromaticAberration>(true);
        aberration.intensity.Override(0f);
    }

    // the scanned room drawn as ruins: darker and sicklier, so what's still camera picture fits in
    // amount runs from 0, a clean room, to 1, when the rot is all around
    public void SetRuined(float amount)
    {
        roomExposure = -0.3f * amount;
        roomFilter = Color.Lerp(new Color(0.95f, 1f, 0.96f), new Color(0.9f, 0.98f, 0.86f), amount);
    }

    // 0 = safe, 1 = about to die
    public void SetDanger(float amount)
    {
        danger = Mathf.Clamp01(amount);
    }

    // 0 = well, 1 = about to turn: the room goes sour and swims
    public void SetInfection(float amount)
    {
        infection = Mathf.Clamp01(amount);
    }

    // the world through a zombie's eyes
    public void SetTurned(bool on)
    {
        turned = on;
    }

    public void SetRush(bool on)
    {
        rushing = on;
    }

    public void SetDark(bool on)
    {
        darkTarget = on ? 1f : 0f;
    }

    // muzzle light in the dark. It fades slowly on purpose: an automatic gun then keeps the room dimly lit
    // instead of flickering, which can make people ill
    public void LightUp()
    {
        lit = 1f;
    }

    // short lens punch for explosions and heavy hits
    public void Jolt(float strength)
    {
        jolt = Mathf.Max(jolt, Mathf.Clamp01(strength));
    }

    void Update()
    {
        jolt = Mathf.MoveTowards(jolt, 0f, Time.unscaledDeltaTime * 2.5f);
        float pulse = danger * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));

        vignette.intensity.Override(Mathf.Lerp(0.3f, 0.5f, danger) + 0.08f * pulse);
        vignette.color.Override(Color.Lerp(Color.black, new Color(0.45f, 0f, 0f), danger));
        colorAdjustments.saturation.Override(Mathf.Lerp(-8f, -55f, danger));
        aberration.intensity.Override(Mathf.Max(jolt, danger * 0.25f));
        bloom.intensity.Override(0.7f + jolt * 1.2f);
        colorAdjustments.colorFilter.Override(Color.Lerp(roomFilter, new Color(0.78f, 1f, 0.5f), infection * 0.8f));
        colorAdjustments.contrast.Override(turned ? 38f : rushing ? 26f : 14f);
        dark = Mathf.MoveTowards(dark, darkTarget, Time.deltaTime * 2.5f);
        lit = Mathf.MoveTowards(lit, 0f, Time.deltaTime * 1.2f);
        colorAdjustments.postExposure.Override(roomExposure - Darkness * dark * (1f - 0.55f * lit));
        if (rushing)
        {
            colorAdjustments.saturation.Override(18f);
            colorAdjustments.colorFilter.Override(new Color(1f, 0.87f, 0.74f));
        }
        if (infection > 0f)
        {
            float swim = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 1.7f);
            aberration.intensity.Override(Mathf.Max(jolt, danger * 0.25f, infection * (0.35f + 0.35f * swim)));
        }
        if (!turned) return;
        colorAdjustments.colorFilter.Override(new Color(1f, 0.34f, 0.28f));
        colorAdjustments.saturation.Override(-75f);
        vignette.intensity.Override(0.5f);
        aberration.intensity.Override(Mathf.Max(jolt, 0.45f));
    }
}
