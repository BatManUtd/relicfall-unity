using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Relicfall.Rendering
{
    /// <summary>
    /// Configures the full AAA Post-Processing & Atmospheric Stack on any URP Scene:
    /// - ACES Filmic Tone Mapping
    /// - HDR Emissive Bloom
    /// - Motion Blur (subtle cinematic action smear)
    /// - Arcane Color Grading (Split Toning warm ochre highlights / cool teal shadows + Vignette)
    /// - Exponential Squared Distance Fog
    /// </summary>
    [RequireComponent(typeof(Volume))]
    public sealed class RelicfallPostProcessRig : MonoBehaviour
    {
        [Header("Atmosphere & Fog")]
        [SerializeField] private Color exponentialFogColor = new(0.79f, 0.51f, 0.33f);
        [SerializeField] private float exponentialFogDensity = 0.013f;

        [Header("HDR Emissive Bloom")]
        [SerializeField] private float bloomThreshold = 1.05f;
        [SerializeField] private float bloomIntensity = 0.58f;
        [SerializeField] private float bloomScatter = 0.72f;

        [Header("Action Motion Blur")]
        [SerializeField] private float motionBlurIntensity = 0.28f;

        private void OnEnable()
        {
            ApplyExponentialFog();
            ConfigureVolumeProfile();
        }

        public void ApplyExponentialFog()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = exponentialFogColor;
            RenderSettings.fogDensity = exponentialFogDensity;
        }

        private void ConfigureVolumeProfile()
        {
            var volume = GetComponent<Volume>();
            volume.isGlobal = true;
            if (volume.sharedProfile == null)
            {
                volume.sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            }
            var profile = volume.sharedProfile;

            if (!profile.TryGet(out Tonemapping tone)) tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(bloomThreshold);
            bloom.intensity.Override(bloomIntensity);
            bloom.scatter.Override(bloomScatter);
            bloom.highQualityFiltering.Override(true);

            if (!profile.TryGet(out MotionBlur mb)) mb = profile.Add<MotionBlur>(true);
            mb.quality.Override(MotionBlurQuality.Medium);
            mb.intensity.Override(motionBlurIntensity);
            mb.clamp.Override(0.04f);

            if (!profile.TryGet(out ColorAdjustments ca)) ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.18f);
            ca.contrast.Override(14f);
            ca.saturation.Override(12f);

            if (!profile.TryGet(out SplitToning split)) split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.18f, 0.34f, 0.45f));
            split.highlights.Override(new Color(1.0f, 0.80f, 0.52f));
            split.balance.Override(10f);

            if (!profile.TryGet(out Vignette vig)) vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.24f);
            vig.smoothness.Override(0.45f);
        }
    }
}
