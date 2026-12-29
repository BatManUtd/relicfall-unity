using Relicfall.Cameras;
using Relicfall.Core;
using Relicfall.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Relicfall.UI
{
    /// <summary>
    /// Full interactive Hangar UI Controller:
    /// - Live 3D Hero preview stage with smooth rotation
    /// - Interactive HEROES, ARMORY FORGE, FRONTIER MAP, and SUPPLY VAULT (IAP) drawers
    /// - Mobile Safe Area binding + offline Fuel Cells / Tokens / Shards sync
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class HangarUIController : MonoBehaviour
    {
        [SerializeField] private HeroConfigSO[] heroRoster;
        [SerializeField] private LevelConfigSO[] allLevels;
        [SerializeField] private LevelConfigSO defaultLevel;
        [SerializeField] private HangarCameraDirector cameraDirector;
        [SerializeField] private Transform heroStageMount;
        [SerializeField] private Material heroBodyMaterial;
        [SerializeField] private Material heroGlowMaterial;

        private UIDocument _doc;
        private GameObject _spawnedHeroPreview;
        private HeroClassId _previewedHeroId = (HeroClassId)(-1);
        private HangarFocusView _activeTab = HangarFocusView.Hub;
        private LevelConfigSO _selectedLevel;

        private Label _levelLabel;
        private Label _heroNameLabel;
        private Label _fuelLabel;
        private Label _tokenLabel;
        private Label _shardLabel;
        private Label _offlineBadge;
        private VisualElement _portraitEl;
        private VisualElement _drawerMount;
        private Button _deployBtn;

        private void OnEnable()
        {
            _selectedLevel = defaultLevel != null ? defaultLevel : (allLevels != null && allLevels.Length > 0 ? allLevels[0] : null);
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
            _drawerMount = root.Q<VisualElement>("DrawerMount");
            _deployBtn = root.Q<Button>("DeployRunBtn");

            root.Q<Button>("ClassHunterBtn")?.RegisterCallback<ClickEvent>(_ => SelectHero(HeroClassId.Hunter));
            root.Q<Button>("ClassVanguardBtn")?.RegisterCallback<ClickEvent>(_ => SelectHero(HeroClassId.Vanguard));
            root.Q<Button>("ClassReconBtn")?.RegisterCallback<ClickEvent>(_ => SelectHero(HeroClassId.Recon));
            root.Q<Button>("ClassTechBtn")?.RegisterCallback<ClickEvent>(_ => SelectHero(HeroClassId.Tech));

            root.Q<Button>("NavHangarBtn")?.RegisterCallback<ClickEvent>(_ => SwitchTab(HangarFocusView.Hub));
            root.Q<Button>("NavHeroesBtn")?.RegisterCallback<ClickEvent>(_ => SwitchTab(HangarFocusView.Heroes));
            root.Q<Button>("NavArmoryBtn")?.RegisterCallback<ClickEvent>(_ => SwitchTab(HangarFocusView.Armory));
            root.Q<Button>("NavMapBtn")?.RegisterCallback<ClickEvent>(_ => SwitchTab(HangarFocusView.FrontierMap));
            root.Q<Button>("NavVaultBtn")?.RegisterCallback<ClickEvent>(_ => SwitchTab(HangarFocusView.SupplyVault));
            _deployBtn?.RegisterCallback<ClickEvent>(_ => DeploySelectedRun());

            if (GameBootstrap.Instance?.SaveService != null)
            {
                GameBootstrap.Instance.SaveService.OnSaveChanged += RefreshUI;
            }
            GameBootstrap.Instance?.AudioDirector?.SetMusicState(MusicStemState.HangarAmbient, 0.6f);
            RefreshUI();
        }

        private void OnDisable()
        {
            if (GameBootstrap.Instance?.SaveService != null)
            {
                GameBootstrap.Instance.SaveService.OnSaveChanged -= RefreshUI;
            }
        }

        private void Update()
        {
            if (_spawnedHeroPreview != null)
            {
                _spawnedHeroPreview.transform.Rotate(0f, 12f * Time.unscaledDeltaTime, 0f, Space.World);
            }
        }

        private void SwitchTab(HangarFocusView view)
        {
            _activeTab = view;
            GameBootstrap.Instance?.AudioDirector?.PlayUIClick();
            cameraDirector?.FocusView(view);
            RefreshUI();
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
            var target = _selectedLevel != null ? _selectedLevel : defaultLevel;
            if (target == null) return;
            var bootstrap = GameBootstrap.Instance;
            if (bootstrap == null) return;

            if (!bootstrap.SaveService.TryConsumeFuel(target.fuelCellCost))
            {
                SwitchTab(HangarFocusView.SupplyVault);
                return;
            }

            bootstrap.AudioDirector?.PlayCritImpact();
            bootstrap.BiomeLoader?.LoadSceneOffline(target.sceneName);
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
            if (_deployBtn != null && _selectedLevel != null)
            {
                _deployBtn.text = $"DEPLOY {_selectedLevel.zoneCode}\n{_selectedLevel.estimatedDurationLabel} • {_selectedLevel.fuelCellCost} CELL";
            }

            if (_portraitEl != null && activeHero != null && activeHero.portraitSprite != null)
            {
                _portraitEl.style.backgroundImage = new StyleBackground(activeHero.portraitSprite);
            }

            SpawnSculptedHeroPreview(activeHero);
            RebuildActiveDrawer(save, activeHero);
        }

        private void RebuildActiveDrawer(PlayerSaveData save, HeroConfigSO activeHero)
        {
            if (_drawerMount == null) return;
            _drawerMount.Clear();
            if (_activeTab == HangarFocusView.Hub) return;

            var panel = new VisualElement();
            panel.AddToClassList("glass-panel");
            panel.style.width = 480;
            panel.style.maxHeight = 460;
            panel.style.paddingLeft = 18;
            panel.style.paddingRight = 18;
            panel.style.paddingTop = 14;
            panel.style.paddingBottom = 14;

            var scroll = new ScrollView();
            panel.Add(scroll);

            if (_activeTab == HangarFocusView.Heroes && activeHero != null)
            {
                AddHeading(scroll, $"{activeHero.heroName} — {activeHero.heroTitle}", activeHero.lore);
                AddStatLine(scroll, $"HP: {activeHero.baseMaxHp}   ATK: {activeHero.baseAttack}   DEF: {activeHero.baseDefense}   CRIT: {Mathf.RoundToInt(activeHero.baseCritRate * 100)}%");
                if (activeHero.skills != null)
                {
                    foreach (var s in activeHero.skills)
                    {
                        if (string.IsNullOrEmpty(s.displayName)) continue;
                        AddStatLine(scroll, $"[{s.displayName}] ({s.cooldownSec:0.#}s CD) — {s.description}");
                    }
                }
            }
            else if (_activeTab == HangarFocusView.Armory)
            {
                AddHeading(scroll, "RELIC ARMORY & FORGE", $"Aether Shards Available: {save.aetherShards:N0}");
                var saveSvc = GameBootstrap.Instance.SaveService;
                foreach (var item in save.inventory)
                {
                    int cost = saveSvc.GetUpgradeCost(item);
                    var row = new VisualElement();
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.justifyContent = Justify.SpaceBetween;
                    row.style.alignItems = Align.Center;
                    row.style.marginBottom = 8;
                    row.style.paddingBottom = 6;
                    row.style.borderBottomWidth = 1;
                    row.style.borderBottomColor = new Color(1f, 1f, 1f, 0.1f);

                    var info = new Label($"{item.displayName} (LVL {item.level})\nATK +{item.atkBonus}  HP +{item.hpBonus}  DEF +{item.defBonus}");
                    info.style.fontSize = 12;
                    info.style.color = new Color(0.95f, 0.96f, 0.98f);

                    var btn = new Button(() =>
                    {
                        if (saveSvc.TryUpgradeGear(item.instanceId))
                        {
                            GameBootstrap.Instance.AudioDirector?.PlayPerfectDodge();
                        }
                    }) { text = $"FORGE ({cost})" };
                    btn.AddToClassList("class-btn");
                    btn.style.height = 34;
                    btn.style.width = 115;

                    row.Add(info);
                    row.Add(btn);
                    scroll.Add(row);
                }
            }
            else if (_activeTab == HangarFocusView.FrontierMap)
            {
                AddHeading(scroll, "FRONTIER EXPEDITION MAP", "Select a Sector & Zone to Deploy Offline");
                var levels = allLevels != null && allLevels.Length > 0 ? allLevels : (defaultLevel != null ? new[] { defaultLevel } : System.Array.Empty<LevelConfigSO>());
                foreach (var lvl in levels)
                {
                    if (lvl == null) continue;
                    var btn = new Button(() =>
                    {
                        _selectedLevel = lvl;
                        GameBootstrap.Instance?.AudioDirector?.PlayUIClick();
                        RefreshUI();
                    })
                    {
                        text = $"{lvl.zoneCode} — {lvl.levelName}  |  BOSS: {lvl.colossusBoss.displayName}"
                    };
                    btn.AddToClassList("class-btn");
                    if (_selectedLevel == lvl) btn.AddToClassList("class-btn--active");
                    btn.style.height = 42;
                    scroll.Add(btn);
                }
            }
            else if (_activeTab == HangarFocusView.SupplyVault)
            {
                AddHeading(scroll, "FRONTIER SUPPLY VAULT", $"Revive Cores Owned: {save.reviveCores} • StoreKit 2 / Play Billing");
                foreach (var prod in MonetizationIAPService.Catalog)
                {
                    var row = new VisualElement();
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.justifyContent = Justify.SpaceBetween;
                    row.style.alignItems = Align.Center;
                    row.style.marginBottom = 8;

                    var lbl = new Label($"{prod.title}\n{prod.subtitle}");
                    lbl.style.fontSize = 12;
                    lbl.style.color = new Color(0.95f, 0.96f, 0.98f);
                    lbl.style.whiteSpace = WhiteSpace.Normal;
                    lbl.style.maxWidth = 280;

                    var buyBtn = new Button(() =>
                    {
                        GameBootstrap.Instance?.IAPService?.PurchaseProduct(prod.productId);
                        GameBootstrap.Instance?.AudioDirector?.PlayPerfectDodge();
                    }) { text = prod.fallbackPrice };
                    buyBtn.AddToClassList("class-btn");
                    buyBtn.AddToClassList("class-btn--active");
                    buyBtn.style.height = 36;
                    buyBtn.style.width = 96;

                    row.Add(lbl);
                    row.Add(buyBtn);
                    scroll.Add(row);
                }
            }

            _drawerMount.Add(panel);
        }

        private static void AddHeading(VisualElement parent, string title, string sub)
        {
            var h = new Label(title);
            h.style.fontSize = 16;
            h.style.unityFontStyleAndWeight = FontStyle.Bold;
            h.style.color = new Color(0.90f, 0.72f, 0.42f);
            h.style.marginBottom = 3;
            parent.Add(h);

            if (!string.IsNullOrEmpty(sub))
            {
                var p = new Label(sub);
                p.style.fontSize = 11;
                p.style.color = new Color(0.62f, 0.68f, 0.76f);
                p.style.whiteSpace = WhiteSpace.Normal;
                p.style.marginBottom = 10;
                parent.Add(p);
            }
        }

        private static void AddStatLine(VisualElement parent, string text)
        {
            var l = new Label(text);
            l.style.fontSize = 12;
            l.style.color = new Color(0.92f, 0.95f, 0.98f);
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.marginBottom = 6;
            parent.Add(l);
        }

        private void SpawnSculptedHeroPreview(HeroConfigSO hero)
        {
            if (heroStageMount == null || hero == null) return;
            if (_previewedHeroId == hero.classId && _spawnedHeroPreview != null) return;

            _previewedHeroId = hero.classId;
            if (_spawnedHeroPreview != null) Destroy(_spawnedHeroPreview);

            if (hero.sculptedHeroPrefab != null)
            {
                _spawnedHeroPreview = Instantiate(hero.sculptedHeroPrefab, heroStageMount.position, heroStageMount.rotation, heroStageMount);
                Rendering.RelicfallMaterialStylizer.ApplyHeroMultiPartMaterials(
                    _spawnedHeroPreview,
                    heroBodyMaterial,
                    heroGlowMaterial,
                    hero.primaryEnergyColor,
                    hero.heroName);
            }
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
