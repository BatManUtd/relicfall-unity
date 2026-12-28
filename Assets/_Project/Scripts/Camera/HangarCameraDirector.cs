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
            Vector3 breathing = new(Mathf.Sin(Time.unscaledTime * 0.45f) * 0.12f, Mathf.Cos(Time.unscaledTime * 0.6f) * 0.05f, 0f);
            targetCamera.position = Vector3.Lerp(targetCamera.position, _desiredPos + breathing, t);
            _currentLook = Vector3.Lerp(_currentLook, _desiredLook, t);
            targetCamera.LookAt(_currentLook);
        }
    }
}
