using UnityEngine;

namespace Relicfall.Rendering
{
    /// <summary>
    /// Smoothly animates Voronoi water caustics UV scrolling and subtle emissive shimmer
    /// on standard Universal Render Pipeline/Lit water materials with zero custom-shader risk.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class CausticsUVScroller : MonoBehaviour
    {
        [SerializeField] private Vector2 scrollSpeed = new(0.045f, 0.032f);
        [SerializeField] private Vector2 tiling = new(5f, 5f);
        [SerializeField] private Color emissionTint = new(0.14f, 0.68f, 0.78f, 1f);
        [SerializeField] private float pulseAmplitude = 0.22f;
        [SerializeField] private float pulseSpeed = 1.6f;

        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private Renderer _renderer;
        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            _renderer = GetComponent<Renderer>();
            _mpb = new MaterialPropertyBlock();
        }

        private void Update()
        {
            if (_renderer == null) return;
            float t = Time.time;
            float ox = (t * scrollSpeed.x) % 1f;
            float oy = (t * scrollSpeed.y) % 1f;
            float pulse = 0.85f + Mathf.Sin(t * pulseSpeed) * pulseAmplitude;

            _renderer.GetPropertyBlock(_mpb);
            _mpb.SetVector(BaseMapStId, new Vector4(tiling.x, tiling.y, ox, oy));
            _mpb.SetColor(EmissionColorId, emissionTint * pulse);
            _renderer.SetPropertyBlock(_mpb);
        }
    }
}
