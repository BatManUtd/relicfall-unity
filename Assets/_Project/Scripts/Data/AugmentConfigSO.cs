using UnityEngine;

namespace Relicfall.Data
{
    [CreateAssetMenu(fileName = "AugmentConfig", menuName = "RELICFALL/Run Augment")]
    public sealed class AugmentConfigSO : ScriptableObject
    {
        public string augmentId;
        public string displayName;
        public ItemRarity rarity;
        [TextArea] public string description;
        public float attackMultiplierBonus;
        public float moveSpeedBonus;
        public float critRateBonus;
        public float cooldownReductionBonus;
        public float immediateHealPercent;
        public float lifestealRatio;
        public float ultimateChargeBonus;
    }
}
