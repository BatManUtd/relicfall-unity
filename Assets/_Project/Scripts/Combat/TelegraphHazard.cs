using System;
using UnityEngine;

namespace Relicfall.Combat
{
    /// <summary>
    /// Drives the Relicfall/TelegraphRing HLSL shader on the ground for readable
    /// Boss & Elite attack zones, exposing timing windows for Perfect Dodge slow-motion.
    /// </summary>
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class TelegraphHazard : MonoBehaviour
    {
        private static readonly int FillProgressId = Shader.PropertyToID("_FillProgress");
        private static readonly int RingColorId = Shader.PropertyToID("_RingColor");

        private MaterialPropertyBlock _mpb;
        private MeshRenderer _renderer;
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
            _onDetonate = onDetonate;
            _elapsed = 0f;

            transform.localScale = new Vector3(radius * 2f, 1f, radius * 2f);
            _renderer = GetComponent<MeshRenderer>();
            _mpb = new MaterialPropertyBlock();
            _mpb.SetColor(RingColorId, color);
            _mpb.SetFloat(FillProgressId, 0f);
            _renderer.SetPropertyBlock(_mpb);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float progress = NormalizedProgress;
            _mpb.SetFloat(FillProgressId, progress);
            _renderer.SetPropertyBlock(_mpb);

            if (_elapsed >= _duration)
            {
                _onDetonate?.Invoke(transform.position, _radius, _damage);
                Destroy(gameObject);
            }
        }
    }
}
