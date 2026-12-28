#if UNITY_EDITOR
using System.IO;
using Relicfall.Cameras;
using Relicfall.Combat;
using Relicfall.Core;
using Relicfall.Data;
using Relicfall.Networking;
using Relicfall.Rendering;
using Relicfall.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Relicfall.EditorTools
{
    /// <summary>
    /// One-click Studio Project Bootstrapper:
    /// Wires Blender 4.0 sculpted .glb models, baked PBR textures (Albedo/Normal/Roughness/AO),
    /// ArcaneStylizedLit + PlanarWaterCaustics + VolumetricFog materials, ACES/Bloom/MotionBlur/ColorGrading,
    /// LightProbes/ReflectionProbes (Baked Lighting), GPU Instancing, and WebSocket Netcode/Spectator rigs.
    /// </summary>
    public static class RelicfallProjectBootstrapper
    {
        private const string DataRoot = "Assets/_Project/ScriptableObjects";
        private const string MatRoot = "Assets/_Project/Materials";
        private const string SceneRoot = "Assets/_Project/Scenes";
        private const string ModelRoot = "Assets/_Project/Models";
        private const string TexRoot = "Assets/_Project/Textures/Baked";

        [MenuItem("RELICFALL/1. Generate All ScriptableObjects, Materials & Scenes", false, 10)]
        public static void GenerateFullProject()
        {
            // Wipe stale ScriptableObjects from older runs so split .cs GUIDs bind cleanly
            if (AssetDatabase.IsValidFolder(DataRoot))
            {
                AssetDatabase.DeleteAsset(DataRoot);
                AssetDatabase.Refresh();
            }

            EnsureFolders();
            ConfigureArtImportSettings();
            var mats = CreateStylizedMaterials();
            var heroes = CreateHeroConfigs();
            var biomes = CreateBiomeConfigs();
            var levels = CreateLevelConfigs(biomes);
            CreateAugmentConfigs();
            CreateStarterScenes(heroes, levels[0], mats);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RELICFALL] Full Unity 6 URP + Blender 4.0 + Authoritative Netcode project bootstrapped!");
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                $"{DataRoot}/Heroes",
                $"{DataRoot}/Biomes",
                $"{DataRoot}/Levels",
                $"{DataRoot}/Augments",
                MatRoot,
                SceneRoot
            };
            foreach (var d in dirs)
            {
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            }
            AssetDatabase.Refresh();
        }

        private static void ConfigureArtImportSettings()
        {
            if (Directory.Exists("Assets/_Project/Art/Portraits"))
            {
                foreach (var path in Directory.GetFiles("Assets/_Project/Art/Portraits", "*.jpg"))
                {
                    var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (imp != null && imp.textureType != TextureImporterType.Sprite)
                    {
                        imp.textureType = TextureImporterType.Sprite;
                        imp.spriteImportMode = SpriteImportMode.Single;
                        imp.mipmapEnabled = false;
                        imp.SaveAndReimport();
                    }
                }
            }

            if (Directory.Exists(TexRoot))
            {
                foreach (var path in Directory.GetFiles(TexRoot, "*_Normal.png"))
                {
                    var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (imp != null && imp.textureType != TextureImporterType.NormalMap)
                    {
                        imp.textureType = TextureImporterType.NormalMap;
                        imp.SaveAndReimport();
                    }
                }
            }
        }

        private struct MaterialBundle
        {
            public Material heroMat;
            public Material bossMat;
            public Material sandstoneMat;
            public Material waterMat;
            public Material volumetricFogMat;
            public Material skyMat;
        }

        private static MaterialBundle CreateStylizedMaterials()
        {
            var heroMat = CreateMaterial("Mat_ArcaneHeroDefault", "Relicfall/ArcaneStylizedLit");
            var bossMat = CreateMaterial("Mat_ArcaneColossusArmor", "Relicfall/ArcaneStylizedLit");
            var sandMat = CreateMaterial("Mat_ArcaneSunkenSandstone", "Relicfall/ArcaneStylizedLit");
            var waterMat = CreateMaterial("Mat_PlanarOasisWaterCaustics", "Relicfall/PlanarWaterCaustics");
            var volFogMat = CreateMaterial("Mat_VolumetricFogScatter", "Relicfall/VolumetricFogScatter");
            var skyMat = CreateMaterial("Mat_Sky_SunkenCanyons", "Relicfall/AtmosphericSky");
            CreateMaterial("Mat_EnergySlashCyanGold", "Relicfall/EnergySlashVFX");
            CreateMaterial("Mat_BossTelegraphRing", "Relicfall/TelegraphRing");

            // Bind Blender-baked PBR maps (Albedo, Normal, Roughness, AO)
            BindPbrTextures(sandMat, "Sandstone");
            BindPbrTextures(bossMat, "RelicSteel");
            sandMat.enableInstancing = true;
            bossMat.enableInstancing = true;
            heroMat.enableInstancing = true;

            return new MaterialBundle
            {
                heroMat = heroMat,
                bossMat = bossMat,
                sandstoneMat = sandMat,
                waterMat = waterMat,
                volumetricFogMat = volFogMat,
                skyMat = skyMat
            };
        }

        private static void BindPbrTextures(Material mat, string prefix)
        {
            if (mat == null) return;
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexRoot}/{prefix}_Albedo.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexRoot}/{prefix}_Normal.png");
            var rough = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexRoot}/{prefix}_Roughness.png");
            var ao = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexRoot}/{prefix}_AO.png");

            if (albedo != null) mat.SetTexture("_BaseMap", albedo);
            if (normal != null) mat.SetTexture("_BumpMap", normal);
            if (rough != null) mat.SetTexture("_RoughnessMap", rough);
            if (ao != null) mat.SetTexture("_OcclusionMap", ao);
            EditorUtility.SetDirty(mat);
        }

        private static Material CreateMaterial(string name, string shaderName)
        {
            string path = $"{MatRoot}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var shader = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static HeroConfigSO[] CreateHeroConfigs()
        {
            return new[]
            {
                SaveHero("Hero_Vance_Hunter", HeroClassId.Hunter, "VANCE", "Aether Blade-Drifter",
                    "Assets/_Project/Art/Portraits/Portrait_Vance_Hunter.jpg", $"{ModelRoot}/Hero_Vance.glb", 0, 1150, 128, 48, 9.8f, 0.24f, false),
                SaveHero("Hero_Kael_Vanguard", HeroClassId.Vanguard, "KAEL", "Bastion Core-Breaker",
                    "Assets/_Project/Art/Portraits/Portrait_Kael_Vanguard.jpg", $"{ModelRoot}/Hero_Kael.glb", 0, 1580, 112, 82, 8.5f, 0.16f, false),
                SaveHero("Hero_Nyx_Recon", HeroClassId.Recon, "NYX", "Dune Rail-Phantom",
                    "Assets/_Project/Art/Portraits/Portrait_Nyx_Recon.jpg", $"{ModelRoot}/Hero_Nyx.glb", 600, 980, 145, 38, 10.9f, 0.36f, true),
                SaveHero("Hero_Orin_Tech", HeroClassId.Tech, "ORIN", "Relic Arc-Artificer",
                    "Assets/_Project/Art/Portraits/Portrait_Orin_Tech.jpg", $"{ModelRoot}/Hero_Orin.glb", 900, 1100, 136, 54, 9.3f, 0.22f, true),
            };
        }

        private static HeroConfigSO SaveHero(string file, HeroClassId id, string name, string title, string portraitPath,
            string glbPath, int unlockCost, int hp, int atk, int def, float spd, float crit, bool ranged)
        {
            string path = $"{DataRoot}/Heroes/{file}.asset";
            var so = AssetDatabase.LoadAssetAtPath<HeroConfigSO>(path) ?? ScriptableObject.CreateInstance<HeroConfigSO>();
            so.classId = id;
            so.heroName = name;
            so.heroTitle = title;
            so.unlockTokenCost = unlockCost;
            so.portraitSprite = AssetDatabase.LoadAssetAtPath<Sprite>(portraitPath);
            so.sculptedHeroPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            so.baseMaxHp = hp;
            so.baseAttack = atk;
            so.baseDefense = def;
            so.moveSpeed = spd;
            so.baseCritRate = crit;
            so.isRanged = ranged;

            if (AssetDatabase.GetAssetPath(so) == string.Empty) AssetDatabase.CreateAsset(so, path);
            EditorUtility.SetDirty(so);
            return so;
        }

        private static BiomeConfigSO[] CreateBiomeConfigs()
        {
            return new[]
            {
                SaveBiome("Biome_01_SunkenCanyons", BiomeId.SunkenCanyons, "The Sunken Canyons", "SECTOR 01", new Vector2(0.22f, 0.66f), new Color(0.79f, 0.51f, 0.33f)),
                SaveBiome("Biome_02_GlassSaltFlats", BiomeId.GlassSaltFlats, "Glass Salt Flats", "SECTOR 02", new Vector2(0.43f, 0.34f), new Color(0.49f, 0.77f, 0.83f)),
                SaveBiome("Biome_03_OvergrownSpire", BiomeId.OvergrownSpire, "Overgrown Spire", "SECTOR 03", new Vector2(0.65f, 0.58f), new Color(0.16f, 0.39f, 0.35f)),
                SaveBiome("Biome_04_AshfallCaldera", BiomeId.AshfallCaldera, "Ashfall Caldera", "SECTOR 04", new Vector2(0.82f, 0.28f), new Color(0.36f, 0.13f, 0.11f)),
            };
        }

        private static BiomeConfigSO SaveBiome(string file, BiomeId id, string name, string code, Vector2 coords, Color fog)
        {
            string path = $"{DataRoot}/Biomes/{file}.asset";
            var so = AssetDatabase.LoadAssetAtPath<BiomeConfigSO>(path) ?? ScriptableObject.CreateInstance<BiomeConfigSO>();
            so.biomeId = id;
            so.displayName = name;
            so.sectorCode = code;
            so.mapNormalizedCoords = coords;
            so.fogColor = fog;
            if (AssetDatabase.GetAssetPath(so) == string.Empty) AssetDatabase.CreateAsset(so, path);
            EditorUtility.SetDirty(so);
            return so;
        }

        private static LevelConfigSO[] CreateLevelConfigs(BiomeConfigSO[] biomes)
        {
            var bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/Boss_ForgottenGuardian.glb");
            return new[]
            {
                SaveLevel("Level_1_1_GantryBreach", "lvl_1_1", 1, "ZONE 1-A", "Gantry Breach", biomes[0], "THE FORGOTTEN GUARDIAN", BossArchetype.SpiderMech, bossPrefab, 2600, 1),
                SaveLevel("Level_1_2_MonolithBasin", "lvl_1_2", 2, "ZONE 1-B", "Monolith Basin", biomes[0], "IRON DREDGER MK-IV", BossArchetype.SpiderMech, bossPrefab, 3800, 2),
                SaveLevel("Level_2_1_MirrorHorizon", "lvl_2_1", 3, "ZONE 2-A", "Mirror Horizon", biomes[1], "HELIOS WARDEN", BossArchetype.RingSentinel, bossPrefab, 4900, 2),
                SaveLevel("Level_2_2_StarshipGraveyard", "lvl_2_2", 4, "ZONE 2-B", "Starship Graveyard", biomes[1], "AETHER SERAPH", BossArchetype.RingSentinel, bossPrefab, 6400, 3),
                SaveLevel("Level_3_1_CanopyTether", "lvl_3_1", 5, "ZONE 3-A", "Canopy Tether", biomes[2], "SYLVAN LEVIATHAN", BossArchetype.BioStalker, bossPrefab, 8200, 3),
                SaveLevel("Level_3_2_VeridianSanctum", "lvl_3_2", 6, "ZONE 3-B", "Veridian Sanctum", biomes[2], "VERIDIAN MATRIARCH", BossArchetype.BioStalker, bossPrefab, 10400, 4),
                SaveLevel("Level_4_1_ObsidianCauseway", "lvl_4_1", 7, "ZONE 4-A", "Obsidian Causeway", biomes[3], "VULCAN JUGGERNAUT", BossArchetype.CoreTitan, bossPrefab, 13200, 4),
                SaveLevel("Level_4_2_TheCoreThrone", "lvl_4_2", 8, "ZONE 4-B", "The Core Throne", biomes[3], "IGNIS SOVEREIGN", BossArchetype.CoreTitan, bossPrefab, 17500, 5),
            };
        }

        private static LevelConfigSO SaveLevel(string file, string id, int order, string code, string name, BiomeConfigSO biome,
            string bossName, BossArchetype bossType, GameObject bossPrefab, int bossHp, int diff)
        {
            string path = $"{DataRoot}/Levels/{file}.asset";
            var so = AssetDatabase.LoadAssetAtPath<LevelConfigSO>(path) ?? ScriptableObject.CreateInstance<LevelConfigSO>();
            so.levelId = id;
            so.levelOrderIndex = order;
            so.zoneCode = code;
            so.levelName = name;
            so.biome = biome;
            so.difficultyRating = diff;
            so.recommendedPower = 120 * order;
            so.colossusBoss = new BossDefinition
            {
                bossId = $"boss_{order}",
                displayName = bossName,
                archetype = bossType,
                sculptedBossPrefab = bossPrefab,
                maxHp = bossHp,
                attackDamage = 85 + order * 28,
                moveSpeed = 4.5f + order * 0.25f,
                staggerThreshold = 140f,
                phaseTwoHpRatio = 0.5f,
                coreGlowColor = new Color(0.21f, 0.89f, 0.97f)
            };
            if (AssetDatabase.GetAssetPath(so) == string.Empty) AssetDatabase.CreateAsset(so, path);
            EditorUtility.SetDirty(so);
            return so;
        }

        private static void CreateAugmentConfigs()
        {
            SaveAugment("Aug_IonizedOverblade", "Ionized Overblade", ItemRarity.Epic, "+24% Attack Power", 0.24f, 0f, 0f, 0f, 0f);
            SaveAugment("Aug_AetherSiphon", "Aether Siphon", ItemRarity.Rare, "Heal 35% HP immediately", 0f, 0f, 0f, 0.35f, 0.07f);
            SaveAugment("Aug_ChronoCapacitor", "Chrono Capacitor", ItemRarity.Epic, "-28% Skill Cooldowns", 0f, 0f, 0.28f, 0f, 0f);
            SaveAugment("Aug_ColossusBreaker", "Colossus Breaker", ItemRarity.Legendary, "+36% Attack & +15% Crit", 0.36f, 0.15f, 0f, 0f, 0f);
        }

        private static void SaveAugment(string file, string title, ItemRarity rarity, string desc, float atk, float crit, float cdr, float heal, float vamp)
        {
            string path = $"{DataRoot}/Augments/{file}.asset";
            var so = AssetDatabase.LoadAssetAtPath<AugmentConfigSO>(path) ?? ScriptableObject.CreateInstance<AugmentConfigSO>();
            so.augmentId = file;
            so.displayName = title;
            so.rarity = rarity;
            so.description = desc;
            so.attackMultiplierBonus = atk;
            so.critRateBonus = crit;
            so.cooldownReductionBonus = cdr;
            so.immediateHealPercent = heal;
            so.lifestealRatio = vamp;
            if (AssetDatabase.GetAssetPath(so) == string.Empty) AssetDatabase.CreateAsset(so, path);
            EditorUtility.SetDirty(so);
        }

        private static void AttachBakedLightingAndPostProcess(Material skyMat)
        {
            if (skyMat != null) RenderSettings.skybox = skyMat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;

            // Global ACES Filmic Tone Mapping + Emissive Bloom + Motion Blur + Arcane Color Grading
            var volObj = new GameObject("GlobalPostProcessVolume");
            volObj.AddComponent<Volume>();
            volObj.AddComponent<RelicfallPostProcessRig>();

            // Baked GI Light Probe Grid + Reflection Probe
            var probeObj = new GameObject("Baked_LightProbeGroup");
            var lpg = probeObj.AddComponent<LightProbeGroup>();
            lpg.probePositions = new[]
            {
                new Vector3(-10, 1.5f, -10), new Vector3(10, 1.5f, -10),
                new Vector3(-10, 1.5f, 10),  new Vector3(10, 1.5f, 10),
                new Vector3(0, 4.5f, 0)
            };

            var reflObj = new GameObject("Baked_ReflectionProbe");
            reflObj.transform.position = new Vector3(0, 3.5f, 0);
            var rp = reflObj.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Baked;
            rp.size = new Vector3(50, 20, 50);
        }

        private static PanelSettings GetOrCreatePanelSettings()
        {
            const string path = "Assets/_Project/UI/RelicfallPanelSettings.asset";
            const string themePath = "Assets/_Project/UI/RelicfallDefaultTheme.tss";
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(themePath);

            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(ps, path);
            }

            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            if (theme != null) ps.themeStyleSheet = theme;
            EditorUtility.SetDirty(ps);
            return ps;
        }

        private static void CreateStarterScenes(HeroConfigSO[] heroes, LevelConfigSO firstLevel, MaterialBundle mats)
        {
            var panelSettings = GetOrCreatePanelSettings();
            var augments = new[]
            {
                AssetDatabase.LoadAssetAtPath<AugmentConfigSO>($"{DataRoot}/Augments/Aug_IonizedOverblade.asset"),
                AssetDatabase.LoadAssetAtPath<AugmentConfigSO>($"{DataRoot}/Augments/Aug_AetherSiphon.asset"),
                AssetDatabase.LoadAssetAtPath<AugmentConfigSO>($"{DataRoot}/Augments/Aug_ChronoCapacitor.asset"),
                AssetDatabase.LoadAssetAtPath<AugmentConfigSO>($"{DataRoot}/Augments/Aug_ColossusBreaker.asset"),
            };

            // 1. HangarHub Scene (fully wired with PanelSettings, Hero stage, CameraDirector & UI)
            var hangarScene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            AttachBakedLightingAndPostProcess(mats.skyMat);
            new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            var camDirector = Camera.main.gameObject.AddComponent<HangarCameraDirector>();

            // Hangar Deck Floor + Hero Stage Anchor
            var deck = GameObject.CreatePrimitive(PrimitiveType.Plane);
            deck.name = "HangarDeckFloor";
            deck.transform.localScale = new Vector3(2.4f, 1f, 2.4f);
            deck.GetComponent<Renderer>().sharedMaterial = mats.sandstoneMat;

            var stageAnchor = new GameObject("HeroStageMount");
            stageAnchor.transform.position = new Vector3(0.45f, 0f, 0.2f);
            stageAnchor.transform.rotation = Quaternion.Euler(0f, 165f, 0f);

            var uiObj = new GameObject("HangarUI");
            var uiDoc = uiObj.AddComponent<UIDocument>();
            uiDoc.panelSettings = panelSettings;
            uiDoc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/UI/Layouts/HangarHUD.uxml");
            var hangarCtrl = uiObj.AddComponent<HangarUIController>();

            var hangarSO = new SerializedObject(hangarCtrl);
            var rosterProp = hangarSO.FindProperty("heroRoster");
            rosterProp.arraySize = heroes.Length;
            for (int i = 0; i < heroes.Length; i++) rosterProp.GetArrayElementAtIndex(i).objectReferenceValue = heroes[i];
            hangarSO.FindProperty("defaultLevel").objectReferenceValue = firstLevel;
            hangarSO.FindProperty("cameraDirector").objectReferenceValue = camDirector;
            hangarSO.FindProperty("heroStageMount").objectReferenceValue = stageAnchor.transform;
            hangarSO.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(hangarScene, $"{SceneRoot}/HangarHub.unity");

            // 2. Combat_SunkenCanyons Scene (Blender Arena + Planar Water + GPU Instancing + Hero + Netcode/Spectator)
            var combatScene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            AttachBakedLightingAndPostProcess(mats.skyMat);
            new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            var combatCam = Camera.main.gameObject.AddComponent<CombatCameraRig>();

            var arenaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/Env_SunkenCanyons_Arena.glb");
            if (arenaPrefab != null)
            {
                Object.Instantiate(arenaPrefab);
            }
            else
            {
                var fallbackFloor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                fallbackFloor.name = "SunkenCanyons_Floor";
                fallbackFloor.transform.localScale = new Vector3(5.5f, 1f, 5.5f);
                fallbackFloor.GetComponent<Renderer>().sharedMaterial = mats.sandstoneMat;
            }

            // Real-time Planar Reflection + Voronoi Water Caustics plane
            var waterPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            waterPlane.name = "Oasis_PlanarReflectionWater";
            waterPlane.transform.position = new Vector3(0f, -0.05f, 0f);
            waterPlane.transform.localScale = new Vector3(1.5f, 1f, 1.5f);
            waterPlane.GetComponent<Renderer>().sharedMaterial = mats.waterMat;
            waterPlane.AddComponent<PlanarReflectionController>();

            // Playable Hero Root with CharacterController + Sculpted Blender .glb Visual Child
            var heroObj = new GameObject("PlayerHero_Vance");
            heroObj.transform.position = new Vector3(0f, 0.1f, -9f);
            var cc = heroObj.AddComponent<CharacterController>();
            cc.height = 2.0f;
            cc.center = new Vector3(0f, 1.0f, 0f);
            cc.radius = 0.45f;
            var heroCombat = heroObj.AddComponent<HeroCombatController>();
            if (heroes[0] != null && heroes[0].sculptedHeroPrefab != null)
            {
                var visual = Object.Instantiate(heroes[0].sculptedHeroPrefab, heroObj.transform);
                visual.transform.localPosition = Vector3.zero;
            }

            // Single-Draw-Call GPU Instancing Renderer
            var instObj = new GameObject("GPUInstanced_CanyonMonoliths");
            instObj.AddComponent<InstancedPropRenderer>();

            // Authoritative WebSocket Client + Client Prediction + Interpolation + Spectator Mode
            var netObj = new GameObject("NetworkingRig");
            var wsClient = netObj.AddComponent<RelicfallWebSocketClient>();
            var predCtrl = netObj.AddComponent<ClientPredictionController>();
            var interpCtrl = netObj.AddComponent<SnapshotInterpolator>();
            var predSO = new SerializedObject(predCtrl);
            predSO.FindProperty("netClient").objectReferenceValue = wsClient;
            predSO.FindProperty("localHeroTransform").objectReferenceValue = heroObj.transform;
            predSO.ApplyModifiedPropertiesWithoutUndo();
            var interpSO = new SerializedObject(interpCtrl);
            interpSO.FindProperty("netClient").objectReferenceValue = wsClient;
            interpSO.FindProperty("spectatorCamera").objectReferenceValue = Camera.main.transform;
            interpSO.ApplyModifiedPropertiesWithoutUndo();

            var directorObj = new GameObject("RunDirector");
            var runDirector = directorObj.AddComponent<RunDirector>();
            var dirSO = new SerializedObject(runDirector);
            dirSO.FindProperty("activeLevel").objectReferenceValue = firstLevel;
            dirSO.FindProperty("heroController").objectReferenceValue = heroCombat;
            var augProp = dirSO.FindProperty("augmentPool");
            augProp.arraySize = augments.Length;
            for (int i = 0; i < augments.Length; i++) augProp.GetArrayElementAtIndex(i).objectReferenceValue = augments[i];
            dirSO.ApplyModifiedPropertiesWithoutUndo();

            var entry = directorObj.AddComponent<CombatSceneEntry>();
            var entrySO = new SerializedObject(entry);
            entrySO.FindProperty("defaultHero").objectReferenceValue = heroes[0];
            entrySO.FindProperty("defaultLevel").objectReferenceValue = firstLevel;
            entrySO.FindProperty("heroController").objectReferenceValue = heroCombat;
            entrySO.FindProperty("runDirector").objectReferenceValue = runDirector;
            entrySO.FindProperty("cameraRig").objectReferenceValue = combatCam;
            entrySO.ApplyModifiedPropertiesWithoutUndo();

            var combatUiObj = new GameObject("CombatUI");
            var combatDoc = combatUiObj.AddComponent<UIDocument>();
            combatDoc.panelSettings = panelSettings;
            combatDoc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/UI/Layouts/CombatHUD.uxml");
            var combatUi = combatUiObj.AddComponent<CombatUIController>();
            var cuiSO = new SerializedObject(combatUi);
            cuiSO.FindProperty("heroController").objectReferenceValue = heroCombat;
            cuiSO.FindProperty("runDirector").objectReferenceValue = runDirector;
            cuiSO.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(combatScene, $"{SceneRoot}/Combat_SunkenCanyons.unity");

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene($"{SceneRoot}/HangarHub.unity", true),
                new EditorBuildSettingsScene($"{SceneRoot}/Combat_SunkenCanyons.unity", true),
            };

            // Leave HangarHub open so the user can press Play immediately!
            EditorSceneManager.OpenScene($"{SceneRoot}/HangarHub.unity", OpenSceneMode.Single);
        }
    }
}
#endif
