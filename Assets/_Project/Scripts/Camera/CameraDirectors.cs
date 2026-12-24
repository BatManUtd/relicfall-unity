using UnityEngine;

namespace Relicfall.Cameras
{
    public enum HangarFocusView { Hub, Heroes, Armory, FrontierMap, SupplyVault }

    /// <summary>
    /// Smoothly blends the live 3D Hangar camera between Hub, Hero Close-Up,
    /// Armory Forge, Holographic Map Table, and Supply Vault with zero loading screens.
    /// </summary>
    public sealed class HangarCameraDirector : MonoBehaviour
    {
        [SerializeField] private Transform targetCamera;
        [SerializeField] private float blendSpeed = 4.8f;

        [Header("Preset Anchors")]
        [SerializeField] private Vector3 hubPosition = new(0.45f, 2.2f, 6.2f);
        [SerializeField] private Vector3 hubLookAt = new(0.3f, 1.4f, -0.4f);

        [SerializeField] private Vector3 heroPosition = new(2.2f, 1.9f, 4.1f);
        [SerializeField] private Vector3 heroLookAt = new(0.35f, 1.45f, 0.2f);

        [SerializeField] private Vector3 armoryPosition = new(-1.3f, 2.0f, 4.4f);
        [SerializeField] private Vector3 armoryLookAt = new(0.75f, 1.45f, 0.2f);

        [SerializeField] private Vector3 mapPosition = new(3.1f, 2.75f, 3.1f);
        [SerializeField] private Vector3 mapLookAt = new(3.15f, 1.6f, -1.2f);

        private Vector3 _desiredPos;
        private Vector3 _desiredLook;
        private Vector3 _currentLook;

        private void Awake()
        {
            if (targetCamera == null && Camera.main != null) targetCamera = Camera.main.transform;
            _desiredPos = hubPosition;
            _desiredLook = hubLookAt;
            _currentLook = hubLookAt;
        }

        public void FocusView(HangarFocusView view)
        {
            switch (view)
            {
                case HangarFocusView.Heroes:
                    _desiredPos = heroPosition;
                    _desiredLook = heroLookAt;
                    break;
                case HangarFocusView.Armory:
                    _desiredPos = armoryPosition;
                    _desiredLook = armoryLookAt;
                    break;
                case HangarFocusView.FrontierMap:
                    _desiredPos = mapPosition;
                    _desiredLook = mapLookAt;
                    break;
                default:
                    _desiredPos = hubPosition;
                    _desiredLook = hubLookAt;
                    break;
            }
        }

        private void LateUpdate()
        {
            if (targetCamera == null) return;
            float t = 1f - Mathf.Exp(-Time.unscaledDeltaTime * blendSpeed);
            Vector3 breathing = new Vector3(Mathf.Sin(Time.unscaledTime * 0.45f) * 0.12f, Mathf.Cos(Time.unscaledTime * 0.6f) * 0.05f, 0f);
            targetCamera.position = Vector3.Lerp(targetCamera.position, _desiredPos + breathing, t);
            _currentLook = Vector3.Lerp(_currentLook, _desiredLook, t);
            targetCamera.LookAt(_currentLook);
        }
    }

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
