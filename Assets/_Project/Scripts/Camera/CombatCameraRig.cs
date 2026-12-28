using UnityEngine;

namespace Relicfall.Cameras
{
    /// <summary>
    /// Smooth Action RPG follow camera with dynamic Colossus Boss framing and impact impulse shake.
    /// </summary>
    public sealed class CombatCameraRig : MonoBehaviour
    {
        [SerializeField] private Transform heroTarget;
        [SerializeField] private Transform bossTarget;
        [SerializeField] private Vector3 offset = new(0f, 11.2f, -12.4f);
        [SerializeField] private float followLerp = 6.5f;

        private float _shakeAmplitude;

        public void SetTargets(Transform hero, Transform boss = null)
        {
            heroTarget = hero;
            bossTarget = boss;
        }

        public void AddImpulse(float strength)
        {
            _shakeAmplitude = Mathf.Min(1.2f, Mathf.Max(_shakeAmplitude, strength));
        }

        private void LateUpdate()
        {
            if (heroTarget == null) return;

            Vector3 focus = heroTarget.position;
            if (bossTarget != null)
            {
                focus = Vector3.Lerp(focus, bossTarget.position, 0.22f);
            }

            Vector3 desiredPos = focus + offset;
            float t = 1f - Mathf.Exp(-Time.unscaledDeltaTime * followLerp);
            transform.position = Vector3.Lerp(transform.position, desiredPos, t);

            if (_shakeAmplitude > 0.005f)
            {
                transform.position += UnityEngine.Random.insideUnitSphere * (_shakeAmplitude * 0.45f);
                _shakeAmplitude = Mathf.Max(0f, _shakeAmplitude - Time.unscaledDeltaTime * 3.2f);
            }

            transform.LookAt(focus + Vector3.up * 1.1f);
        }
    }
}
