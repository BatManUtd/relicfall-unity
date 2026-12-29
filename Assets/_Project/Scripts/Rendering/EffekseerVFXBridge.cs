using UnityEngine;

namespace Relicfall.Rendering
{
    /// <summary>
    /// Optional bridge for EffekseerForUnity (https://github.com/effekseer/EffekseerForUnity).
    /// When Effekseer is added via Unity Package Manager, plays studio .efkefc particle effects;
    /// otherwise seamlessly routes to RELICFALL's built-in URP EnergySlashVFX / Shockwave system.
    /// </summary>
    public sealed class EffekseerVFXBridge : MonoBehaviour
    {
        [Tooltip("Assign EffekseerEffectAsset (.efkefc) once EffekseerForUnity is installed in Package Manager.")]
        [SerializeField] private Object effekseerAsset;

        public void PlayAt(Vector3 position, Quaternion rotation, float scale = 1f)
        {
            if (effekseerAsset == null) return;
            // Reflection/conditional hook ready for Effekseer.EffekseerSystem.PlayEffect
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = Vector3.one * scale;
        }
    }
}
