using Relicfall.Cameras;
using Relicfall.Core;
using Relicfall.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Relicfall.UI
{
    /// <summary>
    /// Drives the Hangar UI Toolkit document, applying mobile Safe Area insets,
    /// binding Hero portraits, syncing offline Fuel Cells/Tokens/Shards,
    /// orchestrating HangarCameraDirector orbits, and launching offline Combat scenes.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class HangarUIController : MonoBehaviour
    {
        [SerializeField] private HeroConfigSO[] heroRoster;
        [SerializeField] private LevelConfigSO defaultLevel;
        [SerializeField] private HangarCameraDirector cameraDirector;
        [SerializeField] private Transform heroStageMount;

        private UIDocument _doc;
        private GameObject _spawnedHeroPreview;
        private Label _levelLabel;
        private Label _heroNameLabel;
        private Label _fuelLabel;
        private Label _tokenLabel;
        private Label _shardLabel;
        private Label _offlineBadge;
        private VisualElement _portraitEl;

        private void OnEnable()
        {
            _doc = GetComponent<UIDocument>();
            var root = _doc.rootVisualElement;
            ApplySafeArea(root.Q<VisualElement>("SafeAreaRoot"));

            _levelLabel = root.Q<Label>("PlayerLevelLabel");
            _heroNameLabel = root.Q<Label>("HeroNameLabel");
            _fuelLabel = root.Q<Label>("FuelValue");
            _tokenLabel = root.Q<Label>("TokenValue");
            _shardLabel = root.Q<Label>("ShardValue");
            _offlineBadge = root.Q<Label>("OfflineStatusBadge");
            _portraitEl = root.Q<VisualElement>("HeroPortrait");

            root.Q<Button>("ClassHunterBtn")?.RegisterCallback<ClickEvent>(_ => SelectHero(HeroClassId.Hunter));
            root.Q<Button>("ClassVanguardBtn")?.RegisterCallback<ClickEvent>(_ => SelectHero(HeroClassId.Vanguard));
            root.Q<Button>("ClassReconBtn")?.RegisterCallback<ClickEvent>(_ => SelectHero(HeroClassId.Recon));
            root.Q<Button>("ClassTechBtn")?.RegisterCallback<ClickEvent>(_ => SelectHero(HeroClassId.Tech));

            root.Q<Button>("NavHangarBtn")?.RegisterCallback<ClickEvent>(_ => SwitchCamera(HangarFocusView.Hub));
            root.Q<Button>("NavHeroesBtn")?.RegisterCallback<ClickEvent>(_ => SwitchCamera(HangarFocusView.Heroes));
            root.Q<Button>("NavArmoryBtn")?.RegisterCallback<ClickEvent>(_ => SwitchCamera(HangarFocusView.Armory));
            root.Q<Button>("NavMapBtn")?.RegisterCallback<ClickEvent>(_ => SwitchCamera(HangarFocusView.FrontierMap));
            root.Q<Button>("NavVaultBtn")?.RegisterCallback<ClickEvent>(_ => SwitchCamera(HangarFocusView.SupplyVault));
            root.Q<Button>("DeployRunBtn")?.RegisterCallback<ClickEvent>(_ => DeploySelectedRun());

            if (GameBootstrap.Instance?.SaveService != null)
            {
                GameBootstrap.Instance.SaveService.OnSaveChanged += RefreshUI;
            }
            RefreshUI();
        }

        private void OnDisable()
        {
            if (GameBootstrap.Instance?.SaveService != null)
            {
                GameBootstrap.Instance.SaveService.OnSaveChanged -= RefreshUI;
            }
        }

        private void SwitchCamera(HangarFocusView view)
        {
            GameBootstrap.Instance?.AudioDirector?.PlayUIClick();
            cameraDirector?.FocusView(view);
        }

        private void SelectHero(HeroClassId classId)
        {
            var save = GameBootstrap.Instance?.SaveService;
            if (save == null) return;
            GameBootstrap.Instance?.AudioDirector?.PlayUIClick();
            save.Data.selectedHero = classId;
            save.Persist();
        }

        private void DeploySelectedRun()
        {
            if (defaultLevel == null) return;
            var bootstrap = GameBootstrap.Instance;
            if (bootstrap == null) return;

            if (!bootstrap.SaveService.TryConsumeFuel(defaultLevel.fuelCellCost))
            {
                Debug.Log("[HangarUI] Not enough Fuel Cells — prompt Vault refill or offline wait.");
                SwitchCamera(HangarFocusView.SupplyVault);
                return;
            }

            bootstrap.AudioDirector?.PlayUIClick();
            bootstrap.BiomeLoader?.LoadSceneOffline(defaultLevel.sceneName);
        }

        private void RefreshUI()
        {
            var save = GameBootstrap.Instance?.SaveService?.Data;
            if (save == null) return;

            HeroConfigSO activeHero = FindHeroConfig(save.selectedHero);
            if (_levelLabel != null) _levelLabel.text = $"LVL {save.playerLevel} • {save.selectedHero.ToString().ToUpperInvariant()}";
            if (_heroNameLabel != null) _heroNameLabel.text = activeHero != null ? activeHero.heroName : save.selectedHero.ToString().ToUpperInvariant();
            if (_fuelLabel != null) _fuelLabel.text = $"{save.fuelCells}/{save.maxFuelCells}";
            if (_tokenLabel != null) _tokenLabel.text = save.relicTokens.ToString("N0");
            if (_shardLabel != null) _shardLabel.text = save.aetherShards.ToString("N0");
            if (_offlineBadge != null)
            {
                bool online = GameBootstrap.Instance?.IAPService?.IsOnline ?? false;
                _offlineBadge.text = online ? "ONLINE • READY" : "OFFLINE READY";
            }

            if (_portraitEl != null && activeHero != null && activeHero.portraitSprite != null)
            {
                _portraitEl.style.backgroundImage = new StyleBackground(activeHero.portraitSprite);
            }

            SpawnSculptedHeroPreview(activeHero);
        }

        private void SpawnSculptedHeroPreview(HeroConfigSO hero)
        {
            if (heroStageMount == null || hero == null || hero.sculptedHeroPrefab == null) return;
            if (_spawnedHeroPreview != null) Destroy(_spawnedHeroPreview);
            _spawnedHeroPreview = Instantiate(hero.sculptedHeroPrefab, heroStageMount.position, heroStageMount.rotation, heroStageMount);
        }

        private HeroConfigSO FindHeroConfig(HeroClassId id)
        {
            if (heroRoster == null) return null;
            foreach (var h in heroRoster)
            {
                if (h != null && h.classId == id) return h;
            }
            return heroRoster.Length > 0 ? heroRoster[0] : null;
        }

        public static void ApplySafeArea(VisualElement target)
        {
            if (target == null) return;
            Rect safe = Screen.safeArea;
            float left = safe.xMin;
            float right = Screen.width - safe.xMax;
            float top = Screen.height - safe.yMax;
            float bottom = safe.yMin;
            target.style.paddingLeft = Mathf.Max(18f, left);
            target.style.paddingRight = Mathf.Max(18f, right);
            target.style.paddingTop = Mathf.Max(14f, top);
            target.style.paddingBottom = Mathf.Max(14f, bottom);
        }
    }
}
