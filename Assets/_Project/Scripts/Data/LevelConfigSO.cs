using System;
using UnityEngine;

namespace Relicfall.Data
{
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
}
