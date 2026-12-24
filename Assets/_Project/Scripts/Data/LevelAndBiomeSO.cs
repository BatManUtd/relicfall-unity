using System;
using UnityEngine;

namespace Relicfall.Data
{
    [CreateAssetMenu(fileName = "BiomeConfig", menuName = "RELICFALL/Biome Config")]
    public sealed class BiomeConfigSO : ScriptableObject
    {
        public BiomeId biomeId;
        public string displayName;
        public string sectorCode;
        [TextArea] public string description;
        public string environmentalHazard;
        public Vector2 mapNormalizedCoords;

        [Header("URP Atmosphere & Lighting")]
        public Material skyboxMaterial;
        public Color fogColor = new(0.79f, 0.51f, 0.33f);
        public float fogDensity = 0.014f;
        public Color sunColor = new(1f, 0.84f, 0.6f);
        public float sunIntensity = 2.6f;
        public Color energyAccentColor = new(0.21f, 0.89f, 0.97f);
    }

    [Serializable]
    public struct BossDefinition
    {
        public string bossId;
        public string displayName;
        public string subtitle;
        public BossArchetype archetype;
        public GameObject sculptedBossPrefab;
        public int maxHp;
        public int attackDamage;
        public float moveSpeed;
        public float staggerThreshold;
        [Range(0.2f, 0.8f)] public float phaseTwoHpRatio;
        public Color coreGlowColor;
    }

    [CreateAssetMenu(fileName = "LevelConfig", menuName = "RELICFALL/Level Config")]
    public sealed class LevelConfigSO : ScriptableObject
    {
        [Header("Zone Identity")]
        public string levelId;
        public int levelOrderIndex;
        public string zoneCode;
        public string levelName;
        [TextArea] public string subtitle;
        public BiomeConfigSO biome;
        public string sceneName = "Combat_SunkenCanyons";

        [Header("Difficulty & Offline Economy")]
        [Range(1, 5)] public int difficultyRating = 1;
        public int recommendedPower = 150;
        public string estimatedDurationLabel = "3 MIN";
        public int fuelCellCost = 1;
        public int rewardShards = 240;
        public int rewardXp = 180;
        public int firstClearRelicTokens = 120;

        [Header("3-Act Encounter Director")]
        public GameObject scoutEnemyPrefab;
        public GameObject eliteEnemyPrefab;
        public int actOneScoutCount = 4;
        public int actTwoWaveCount = 5;
        public BossDefinition colossusBoss;
    }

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
