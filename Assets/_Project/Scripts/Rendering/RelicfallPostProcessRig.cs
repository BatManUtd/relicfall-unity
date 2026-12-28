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
    /// - Arcane Color Grading (Split Toning warm ochre highlights / cool teal shadows + Lift/Gamma/Gain + Vignette)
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

            // 1. ACES Filmic Tone Mapping
            if (!profile.TryGet(out Tonemapping tone)) tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            // 2. HDR Emissive Bloom
            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(bloomThreshold);
            bloom.intensity.Override(bloomIntensity);
            bloom.scatter.Override(bloomScatter);
            bloom.highQualityFiltering.Override(true);

            // 3. Cinematic Motion Blur
            if (!profile.TryGet(out MotionBlur mb)) mb = profile.Add<MotionBlur>(true);
            mb.quality.Override(MotionBlurQuality.Medium);
            mb.intensity.Override(motionBlurIntensity);
            mb.clamp.Override(0.04f);

            // 4. Arcane Color Grading (Warm Golden Highlights + Cool Teal Shadows)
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

    /// <summary>
    /// High-Performance GPU Instancing Renderer for Mobile & Tablets.
    /// Draws hundreds of sculpted Blender canyon boulders, monoliths, and crystal clusters
    /// in a SINGLE GPU draw call via Graphics.RenderMeshInstanced.
    /// </summary>
    public sealed class InstancedPropRenderer : MonoBehaviour
    {
        [SerializeField] private Mesh propMesh;
        [SerializeField] private Material instancedMaterial;
        [SerializeField] private int instanceCount = 120;
        [SerializeField] private float innerRadius = 18f;
        [SerializeField] private float outerRadius = 46f;
        [SerializeField] private int deterministicSeed = 42;

        private Matrix4x4[] _matrices;
        private RenderParams _renderParams;

        private void Start()
        {
            if (propMesh == null || instancedMaterial == null) return;
            instancedMaterial.enableInstancing = true;

            var rng = new System.Random(deterministicSeed);
            _matrices = new Matrix4x4[instanceCount];
            for (int i = 0; i < instanceCount; i++)
            {
                float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                float dist = Mathf.Lerp(innerRadius, outerRadius, (float)rng.NextDouble());
                float scale = Mathf.Lerp(0.65f, 2.25f, (float)rng.NextDouble());
                Vector3 pos = new(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                Quaternion rot = Quaternion.Euler(
                    (float)(rng.NextDouble() * 14 - 7),
                    (float)(rng.NextDouble() * 360),
                    (float)(rng.NextDouble() * 14 - 7)
                );
                _matrices[i] = Matrix4x4.TRS(pos, rot, Vector3.one * scale);
            }

            _renderParams = new RenderParams(instancedMaterial)
            {
                shadowCastingMode = ShadowCastingMode.On,
                receiveShadows = true,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * (outerRadius * 2.5f))
            };
        }

        private void Update()
        {
            if (propMesh == null || instancedMaterial == null || _matrices == null) return;
            Graphics.RenderMeshInstanced(_renderParams, propMesh, 0, _matrices, _matrices.Length);
        }
    }
}
