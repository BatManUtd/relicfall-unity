using System;
using System.Collections.Generic;
using Relicfall.Core;
using Relicfall.Data;
using UnityEngine;

namespace Relicfall.Combat
{
    public enum RunAct { Act1Skirmish = 1, Act2Wardens = 2, Act3ColossusBoss = 3 }

    /// <summary>
    /// Orchestrates the complete 2-5 minute 3-Act Expedition Loop:
    /// Act I Skirmish -> Relic Surge Augment Selection -> Act II Elite Ambush -> Act III Multi-Phase Colossus Boss -> Extraction.
    /// </summary>
    public sealed class RunDirector : MonoBehaviour
    {
        [Header("Encounter Config")]
        [SerializeField] private LevelConfigSO activeLevel;
        [SerializeField] private AugmentConfigSO[] augmentPool;
        [SerializeField] private HeroCombatController heroController;
        [SerializeField] private TelegraphHazard telegraphPrefab;
        [SerializeField] private Transform[] spawnPoints;

        public RunAct CurrentAct { get; private set; } = RunAct.Act1Skirmish;
        public float ElapsedSeconds { get; private set; }
        public int HostilesRemaining => _activeEnemies.Count;
        public ColossusBossController ActiveBoss { get; private set; }

        public event Action<RunAct, string> OnActChanged;
        public event Action<AugmentConfigSO[]> OnRequestAugmentChoice;
        public event Action<ColossusBossController> OnBossSpawned;
        public event Action<bool, int, int, int> OnRunCompleted; // victory, stars, shards, tokens

        private readonly List<ColossusBossController> _activeEnemies = new();
        private bool _runActive;
        private bool _awaitingAugment;

        public void BeginExpedition(LevelConfigSO level)
        {
            activeLevel = level;
            ElapsedSeconds = 0f;
            CurrentAct = RunAct.Act1Skirmish;
            _runActive = true;
            _awaitingAugment = false;

            ApplyBiomeAtmosphere(level.biome);
            GameBootstrap.Instance?.AudioDirector?.SetMusicState(MusicStemState.SkirmishCombat);
            OnActChanged?.Invoke(CurrentAct, $"ACT I // {level.levelName.ToUpperInvariant()}");
            SpawnWave(level.actOneScoutCount, false);
        }

        private void ApplyBiomeAtmosphere(BiomeConfigSO biome)
        {
            if (biome == null) return;
            if (biome.skyboxMaterial != null) RenderSettings.skybox = biome.skyboxMaterial;
            RenderSettings.fog = true;
            RenderSettings.fogColor = biome.fogColor;
            RenderSettings.fogDensity = biome.fogDensity;
        }

        public void ConfirmAugmentChoice(AugmentConfigSO chosen)
        {
            if (!_awaitingAugment) return;
            _awaitingAugment = false;
            Time.timeScale = 1f;
            heroController?.ApplyAugment(chosen);

            CurrentAct = RunAct.Act2Wardens;
            OnActChanged?.Invoke(CurrentAct, "ACT II // RELIC WARDEN AMBUSH");
            SpawnWave(activeLevel.actTwoWaveCount, true);
        }

        public void CompleteForfeit()
        {
            FinishExpedition(false);
        }

        private void Update()
        {
            if (!_runActive || _awaitingAugment) return;
            ElapsedSeconds += Time.deltaTime;
        }

        private void SpawnWave(int count, bool includeElites)
        {
            for (int i = 0; i < count; i++)
            {
                bool elite = includeElites && i < 2;
                GameObject prefab = elite ? activeLevel.eliteEnemyPrefab : activeLevel.scoutEnemyPrefab;
                if (prefab == null) continue;

                Vector3 pos = GetSpawnPosition(i, count);
                var obj = Instantiate(prefab, pos, Quaternion.identity);
                var ctrl = obj.GetComponent<ColossusBossController>() ?? obj.AddComponent<ColossusBossController>();

                float scale = 1f + (activeLevel.levelOrderIndex - 1) * 0.3f;
                int hp = Mathf.RoundToInt((elite ? 680 : 320) * scale);
                int atk = Mathf.RoundToInt((elite ? 76 : 48) * (1f + (activeLevel.levelOrderIndex - 1) * 0.18f));
                ctrl.InitializeAsMob(elite ? "Relic Warden" : "Frontier Scout", hp, atk, elite ? 4.4f : 5.1f, heroController, telegraphPrefab);
                ctrl.OnDefeated += HandleEnemyDefeated;
                _activeEnemies.Add(ctrl);
            }
        }

        private void SpawnColossusBoss()
        {
            var bossDef = activeLevel.colossusBoss;
            if (bossDef.sculptedBossPrefab == null)
            {
                FinishExpedition(true);
                return;
            }

            Vector3 spawnPos = spawnPoints != null && spawnPoints.Length > 0
                ? spawnPoints[0].position
                : new Vector3(0f, 0f, -10f);

            var bossObj = Instantiate(bossDef.sculptedBossPrefab, spawnPos, Quaternion.identity);
            ActiveBoss = bossObj.GetComponent<ColossusBossController>() ?? bossObj.AddComponent<ColossusBossController>();
            ActiveBoss.InitializeAsBoss(bossDef, heroController, telegraphPrefab);
            ActiveBoss.OnDefeated += HandleEnemyDefeated;
            _activeEnemies.Add(ActiveBoss);

            GameBootstrap.Instance?.AudioDirector?.SetMusicState(MusicStemState.BossClimax);
            OnBossSpawned?.Invoke(ActiveBoss);
        }

        private void HandleEnemyDefeated(ColossusBossController unit)
        {
            _activeEnemies.Remove(unit);
            if (_activeEnemies.Count > 0) return;

            if (CurrentAct == RunAct.Act1Skirmish)
            {
                _awaitingAugment = true;
                Time.timeScale = 0f;
                OnRequestAugmentChoice?.Invoke(PickAugments(3));
            }
            else if (CurrentAct == RunAct.Act2Wardens)
            {
                CurrentAct = RunAct.Act3ColossusBoss;
                OnActChanged?.Invoke(CurrentAct, $"ACT III // {activeLevel.colossusBoss.displayName}");
                SpawnColossusBoss();
            }
            else if (CurrentAct == RunAct.Act3ColossusBoss)
            {
                FinishExpedition(true);
            }
        }

        private void FinishExpedition(bool victory)
        {
            if (!_runActive) return;
            _runActive = false;
            Time.timeScale = 1f;

            int stars = 0;
            if (victory && heroController != null)
            {
                stars = 1;
                float hpRatio = (float)heroController.CurrentHp / Mathf.Max(1, heroController.MaxHp);
                if (hpRatio >= 0.45f) stars = 2;
                if (hpRatio >= 0.65f && ElapsedSeconds <= 210f) stars = 3;
            }

            int shards = victory ? activeLevel.rewardShards : Mathf.RoundToInt(activeLevel.rewardShards * 0.25f);
            int tokens = victory ? activeLevel.firstClearRelicTokens : 0;
            int xp = victory ? activeLevel.rewardXp : Mathf.RoundToInt(activeLevel.rewardXp * 0.35f);

            GameBootstrap.Instance?.SaveService?.RecordLevelResult(
                activeLevel.levelId,
                victory,
                stars,
                ElapsedSeconds,
                heroController != null ? heroController.MaxCombo : 0,
                shards,
                tokens,
                xp
            );

            GameBootstrap.Instance?.AudioDirector?.SetMusicState(MusicStemState.Victory);
            OnRunCompleted?.Invoke(victory, stars, shards, tokens);
        }

        private Vector3 GetSpawnPosition(int idx, int total)
        {
            if (spawnPoints != null && spawnPoints.Length > 0)
            {
                return spawnPoints[idx % spawnPoints.Length].position;
            }
            float ang = (idx / (float)Mathf.Max(1, total)) * Mathf.PI * 2f;
            return new Vector3(Mathf.Cos(ang) * 12f, 0f, Mathf.Sin(ang) * 12f);
        }

        private AugmentConfigSO[] PickAugments(int count)
        {
            if (augmentPool == null || augmentPool.Length == 0) return Array.Empty<AugmentConfigSO>();
            var list = new List<AugmentConfigSO>(augmentPool);
            var chosen = new List<AugmentConfigSO>();
            for (int i = 0; i < count && list.Count > 0; i++)
            {
                int r = UnityEngine.Random.Range(0, list.Count);
                chosen.Add(list[r]);
                list.RemoveAt(r);
            }
            return chosen.ToArray();
        }
    }
}
