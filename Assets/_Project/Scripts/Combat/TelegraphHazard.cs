using System;
using UnityEngine;

namespace Relicfall.Combat
{
    /// <summary>
    /// Drives readable circular crimson Boss & Elite telegraph zones on the canyon ground
    /// using guaranteed Universal Render Pipeline/Unlit transparency, exposing timing windows
    /// for Perfect Dodge slow-motion.
    /// </summary>
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class TelegraphHazard : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int FillProgressId = Shader.PropertyToID("_FillProgress");
        private static readonly int RingColorId = Shader.PropertyToID("_RingColor");

        private MaterialPropertyBlock _mpb;
        private MeshRenderer _renderer;
        private Color _baseColor;
        private float _elapsed;
        private float _duration;
        private float _radius;
        private int _damage;
        private Action<Vector3, float, int> _onDetonate;

        public float Radius => _radius;
        public float NormalizedProgress => _duration > 0f ? Mathf.Clamp01(_elapsed / _duration) : 1f;

        public void Initialize(float radius, float duration, int damage, Color color, Action<Vector3, float, int> onDetonate)
        {
            _radius = radius;
            _duration = Mathf.Max(0.25f, duration);
            _damage = damage;
            _baseColor = color;
            _onDetonate = onDetonate;
            _elapsed = 0f;

            Vector3 p = transform.position;
            transform.position = new Vector3(p.x, 0.08f, p.z);
            transform.rotation = Quaternion.identity;
            transform.localScale = new Vector3(radius * 2f, 0.03f, radius * 2f);

            _renderer = GetComponent<MeshRenderer>();
            _mpb = new MaterialPropertyBlock();
            UpdateVisuals(0f);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float progress = NormalizedProgress;
            UpdateVisuals(progress);

            if (_elapsed >= _duration)
            {
                _onDetonate?.Invoke(transform.position, _radius, _damage);
                Destroy(gameObject);
            }
        }

        private void UpdateVisuals(float progress)
        {
            if (_renderer == null || _mpb == null) return;
            float pulse = 0.85f + Mathf.Sin(Time.time * 16f) * 0.15f;
            Color c = Color.Lerp(_baseColor, new Color(1.4f, 0.28f, 0.18f, 1f), progress * 0.65f) * pulse;
            c.a = Mathf.Lerp(0.24f, 0.72f, progress);

            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(RingColorId, c);
            _mpb.SetFloat(FillProgressId, progress);
            _renderer.SetPropertyBlock(_mpb);
        }
    }
}
