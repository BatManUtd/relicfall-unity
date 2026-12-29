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
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Relicfall.EditorTools
{
    /// <summary>
    /// One-click Studio Project Bootstrapper:
    /// Generates playable Enemy/Boss/Telegraph prefabs with Colliders, upright Blender .glb heroes,
    /// guaranteed URP 17 Lit PBR materials (FastNoiseLite Albedo/Normal/MetallicSmoothness/AO + Voronoi Caustics),
    /// multi-part Arcane hero & boss shading, cinematic 3D Hangar Camp, and fully wired HangarHub & Combat_SunkenCanyons scenes.
    /// </summary>
    public static class RelicfallProjectBootstrapper
    {
        private const string DataRoot = "Assets/_Project/ScriptableObjects";
        private const string MatRoot = "Assets/_Project/Materials";
        private const string PrefabRoot = "Assets/_Project/Prefabs";
        private const string SceneRoot = "Assets/_Project/Scenes";
        private const string ModelRoot = "Assets/_Project/Models";
        private const string TexRoot = "Assets/_Project/Textures/Baked";
        private const string SettingsRoot = "Assets/_Project/Settings";

        [MenuItem("RELICFALL/1. Generate All ScriptableObjects, Materials & Scenes", false, 10)]
        public static void GenerateFullProject()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("RELICFALL Bootstrapper", "Stop Play Mode first, then click Generate again.", "OK");
                return;
            }

            if (AssetDatabase.IsValidFolder(DataRoot))
            {
                AssetDatabase.DeleteAsset(DataRoot);
                AssetDatabase.Refresh();
            }

            EnsureFolders();
            EnsureUrpPipelineConfigured();
            ConfigureArtImportSettings();
            var mats = CreateStylizedMaterials();
            var prefabs = CreateCombatPrefabs(mats);
            var heroes = CreateHeroConfigs();
            var biomes = CreateBiomeConfigs();
            var levels = CreateLevelConfigs(biomes, prefabs);
            CreateAugmentConfigs();
            CreateStarterScenes(heroes, levels, mats, prefabs);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RELICFALL] URP 17 Pipeline activated + PBR materials, upright Blender heroes & scenes bootstrapped — press Play!");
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
                PrefabRoot,
                SceneRoot,
                SettingsRoot
            };
            foreach (var d in dirs)
            {
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            }
            AssetDatabase.Refresh();
        }

        /// <summary>
        /// Creates and activates a Unity 6 URP 17 UniversalRenderPipelineAsset + UniversalRendererData
        /// (with PostProcessData, HDR, 4x MSAA, Soft Shadows, and Reflection Probe blending) across
        /// GraphicsSettings.defaultRenderPipeline and every QualitySettings tier.
        /// Without an assigned URP asset, Unity falls back to Built-in RP and renders every URP shader magenta.
        /// </summary>
        private static void EnsureUrpPipelineConfigured()
        {
            const string rendererPath = SettingsRoot + "/Relicfall_URP_Renderer.asset";
            const string pipelinePath = SettingsRoot + "/Relicfall_URP_PipelineAsset.asset";

            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, rendererPath);
            }

            // Locate URP's built-in PostProcessData asset so ACES, HDR Bloom, Motion Blur & Split Toning run cleanly
            if (rendererData.postProcessData == null)
            {
                string[] ppGuids = AssetDatabase.FindAssets("t:PostProcessData");
                foreach (var guid in ppGuids)
                {
                    var pp = AssetDatabase.LoadAssetAtPath<PostProcessData>(AssetDatabase.GUIDToAssetPath(guid));
                    if (pp != null)
                    {
                        rendererData.postProcessData = pp;
                        break;
                    }
                }
            }
            EditorUtility.SetDirty(rendererData);

            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urpAsset, pipelinePath);
            }

            // Configure AAA URP settings safely via SerializedObject across all Unity 6 URP 17 versions
            var urpSO = new SerializedObject(urpAsset);
            void SetBool(string prop, bool val) { var p = urpSO.FindProperty(prop); if (p != null) p.boolValue = val; }
            void SetInt(string prop, int val) { var p = urpSO.FindProperty(prop); if (p != null) p.intValue = val; }
            void SetFloat(string prop, float val) { var p = urpSO.FindProperty(prop); if (p != null) p.floatValue = val; }

            var listProp = urpSO.FindProperty("m_RendererDataList");
            if (listProp != null)
            {
                if (listProp.arraySize == 0) listProp.arraySize = 1;
                listProp.GetArrayElementAtIndex(0).objectReferenceValue = rendererData;
            }
            SetInt("m_DefaultRendererIndex", 0);
            SetBool("m_SupportsHDR", true);
            SetInt("m_MSAA", 4);
            SetFloat("m_RenderScale", 1.0f);
            SetBool("m_RequireDepthTexture", true);
            SetBool("m_RequireOpaqueTexture", true);
            SetInt("m_MainLightRenderingMode", 1);          // PerPixel
            SetBool("m_MainLightShadowsSupported", true);
            SetInt("m_MainLightShadowmapResolution", 2048);
            SetInt("m_AdditionalLightsRenderingMode", 1);   // PerPixel (Campfire + HoloMap + Crystals)
            SetInt("m_AdditionalLightsPerObjectLimit", 4);
            SetBool("m_AdditionalLightShadowsSupported", true);
            SetFloat("m_ShadowDistance", 75f);
            SetInt("m_ShadowCascadeCount", 4);
            SetBool("m_SoftShadowsSupported", true);
            SetBool("m_ReflectionProbeBlending", true);
            SetBool("m_ReflectionProbeBoxProjection", true);
            urpSO.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urpAsset);

            // Activate URP globally across GraphicsSettings AND every QualitySettings level
            GraphicsSettings.defaultRenderPipeline = urpAsset;
            int prevQuality = QualitySettings.GetQualityLevel();
            int levelCount = QualitySettings.names.Length;
            for (int q = 0; q < levelCount; q++)
            {
                QualitySettings.SetQualityLevel(q, false);
                QualitySettings.renderPipeline = urpAsset;
            }
            if (prevQuality >= 0 && prevQuality < levelCount)
            {
                QualitySettings.SetQualityLevel(prevQuality, true);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[RELICFALL] Activated Unity 6 URP 17 Pipeline Asset ({pipelinePath}) across GraphicsSettings & {levelCount} Quality levels.");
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
            public Material bossBronzeMat;
            public Material sandstoneMat;
            public Material waterMat;
            public Material crystalMat;
            public Material energyMat;
            public Material amberGlowMat;
            public Material telegraphMat;
            public Material skyMat;
        }

        private struct PrefabBundle
        {
            public GameObject scoutEnemy;
            public GameObject eliteEnemy;
            public GameObject playableBoss;
            public TelegraphHazard telegraphHazard;
        }

        private static MaterialBundle CreateStylizedMaterials()
        {
            const string UrpLit = "Universal Render Pipeline/Lit";
            const string UrpUnlit = "Universal Render Pipeline/Unlit";

            var heroMat = CreateOrResetMaterial("Mat_ArcaneHeroDefault", UrpLit);
            var bossMat = CreateOrResetMaterial("Mat_ArcaneColossusArmor", UrpLit);
            var bossBronzeMat = CreateOrResetMaterial("Mat_ArcaneBossBronze", UrpLit);
            var sandMat = CreateOrResetMaterial("Mat_ArcaneSunkenSandstone", UrpLit);
            var crystalMat = CreateOrResetMaterial("Mat_AetherCrystal", UrpLit);
            var energyMat = CreateOrResetMaterial("Mat_RelicEnergyGlow", UrpLit);
            var amberGlowMat = CreateOrResetMaterial("Mat_AmberEnergyGlow", UrpLit);
            var waterMat = CreateOrResetMaterial("Mat_PlanarOasisWaterCaustics", UrpLit);
            var telegraphMat = CreateOrResetMaterial("Mat_BossTelegraphRing", UrpUnlit);
            var skyMat = CreateOrResetMaterial("Mat_Sky_SunkenCanyons", "Relicfall/AtmosphericSky");

            // Synthesize multi-channel PBR maps via Auburn/FastNoiseLite (OpenSimplex2 + Cellular + Domain Warp)
            var sandPbr = FastNoisePBRGenerator.SynthesizeSet(
                "FN_SunkenSandstone",
                new Color(0.84f, 0.50f, 0.28f),
                new Color(0.50f, 0.23f, 0.13f),
                new Color(0.24f, 0.11f, 0.08f),
                0.018f, 0.35f, 0.58f, 0.88f, 3.0f, 101, 512, 0.06f
            );
            var steelPbr = FastNoisePBRGenerator.SynthesizeSet(
                "FN_RelicTitanium",
                new Color(0.36f, 0.42f, 0.50f),
                new Color(0.18f, 0.21f, 0.27f),
                new Color(0.34f, 0.20f, 0.13f),
                0.025f, 0.25f, 0.28f, 0.58f, 2.2f, 202, 512, 0.68f
            );
            var bronzePbr = FastNoisePBRGenerator.SynthesizeSet(
                "FN_ColossusBronze",
                new Color(0.74f, 0.52f, 0.30f),
                new Color(0.38f, 0.25f, 0.15f),
                new Color(0.20f, 0.14f, 0.10f),
                0.022f, 0.28f, 0.30f, 0.60f, 2.4f, 255, 512, 0.64f
            );
            var heroPbr = FastNoisePBRGenerator.SynthesizeSet(
                "FN_HeroCeramic",
                new Color(0.76f, 0.80f, 0.86f),
                new Color(0.50f, 0.54f, 0.62f),
                new Color(0.28f, 0.31f, 0.38f),
                0.032f, 0.18f, 0.28f, 0.52f, 1.6f, 303, 512, 0.50f
            );
            var causticsTex = FastNoisePBRGenerator.SynthesizeCausticsTexture("FN_WaterCaustics", 512, 707);

            ApplyUrpLitPbrSet(sandMat, sandPbr, new Vector2(8f, 8f), Color.white, 0.08f, 0.28f, 1.15f);
            ApplyUrpLitPbrSet(bossMat, steelPbr, new Vector2(2f, 2f), Color.white, 0.65f, 0.58f, 1.0f);
            ApplyUrpLitPbrSet(bossBronzeMat, bronzePbr, new Vector2(2f, 2f), Color.white, 0.62f, 0.55f, 1.0f);
            ApplyUrpLitPbrSet(heroMat, heroPbr, new Vector2(2f, 2f), Color.white, 0.45f, 0.62f, 0.9f);

            // Radiant Emerald-Teal Aether Crystal (with HDR bloom emission)
            crystalMat.SetColor("_BaseColor", new Color(0.18f, 0.92f, 0.74f, 1f));
            crystalMat.SetFloat("_Metallic", 0.15f);
            crystalMat.SetFloat("_Smoothness", 0.92f);
            crystalMat.EnableKeyword("_EMISSION");
            crystalMat.SetColor("_EmissionColor", new Color(0.22f, 1.35f, 1.05f, 1f) * 2.1f);
            crystalMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            crystalMat.enableInstancing = true;
            EditorUtility.SetDirty(crystalMat);

            // Electric Cyan Energy Conduit / Blade / Holo-Map Glow
            energyMat.SetColor("_BaseColor", new Color(0.21f, 0.89f, 0.97f, 1f));
            energyMat.SetFloat("_Metallic", 0.10f);
            energyMat.SetFloat("_Smoothness", 0.94f);
            energyMat.EnableKeyword("_EMISSION");
            energyMat.SetColor("_EmissionColor", new Color(0.24f, 1.15f, 1.40f, 1f) * 3.0f);
            energyMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            energyMat.enableInstancing = true;
            EditorUtility.SetDirty(energyMat);

            // Warm Amber Campfire / Boss Exhaust Vent Glow
            amberGlowMat.SetColor("_BaseColor", new Color(1.0f, 0.58f, 0.16f, 1f));
            amberGlowMat.SetFloat("_Metallic", 0.08f);
            amberGlowMat.SetFloat("_Smoothness", 0.85f);
            amberGlowMat.EnableKeyword("_EMISSION");
            amberGlowMat.SetColor("_EmissionColor", new Color(1.45f, 0.62f, 0.14f, 1f) * 3.0f);
            amberGlowMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            amberGlowMat.enableInstancing = true;
            EditorUtility.SetDirty(amberGlowMat);

            // Shimmering Reflective Oasis Water + FastNoise Voronoi Caustics (URP Lit)
            waterMat.SetColor("_BaseColor", new Color(0.45f, 0.92f, 0.98f, 1f));
            if (causticsTex != null)
            {
                waterMat.SetTexture("_BaseMap", causticsTex);
                waterMat.SetTexture("_EmissionMap", causticsTex);
            }
            if (sandPbr.normal != null)
            {
                waterMat.SetTexture("_BumpMap", sandPbr.normal);
                waterMat.EnableKeyword("_NORMALMAP");
                waterMat.SetFloat("_BumpScale", 0.28f);
            }
            waterMat.SetTextureScale("_BaseMap", new Vector2(5f, 5f));
            waterMat.SetFloat("_Metallic", 0.32f);
            waterMat.SetFloat("_Smoothness", 0.95f);
            waterMat.EnableKeyword("_EMISSION");
            waterMat.SetColor("_EmissionColor", new Color(0.14f, 0.68f, 0.78f, 1f));
            waterMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            waterMat.enableInstancing = true;
            EditorUtility.SetDirty(waterMat);

            // Readable Transparent Crimson Telegraph Disc (URP Unlit)
            telegraphMat.SetFloat("_Surface", 1f);
            telegraphMat.SetFloat("_Blend", 0f);
            telegraphMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            telegraphMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            telegraphMat.SetFloat("_ZWrite", 0f);
            telegraphMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            telegraphMat.renderQueue = (int)RenderQueue.Transparent;
            telegraphMat.SetColor("_BaseColor", new Color(1.0f, 0.18f, 0.16f, 0.45f));
            EditorUtility.SetDirty(telegraphMat);

            return new MaterialBundle
            {
                heroMat = heroMat,
                bossMat = bossMat,
                bossBronzeMat = bossBronzeMat,
                sandstoneMat = sandMat,
                waterMat = waterMat,
                crystalMat = crystalMat,
                energyMat = energyMat,
                amberGlowMat = amberGlowMat,
                telegraphMat = telegraphMat,
                skyMat = skyMat
            };
        }

        private static void ApplyUrpLitPbrSet(
            Material mat,
            GeneratedPBRSet set,
            Vector2 tiling,
            Color tint,
            float metallicFallback,
            float smoothness,
            float bumpScale)
        {
            if (mat == null) return;
            mat.SetColor("_BaseColor", tint);
            if (set.albedo != null) mat.SetTexture("_BaseMap", set.albedo);
            mat.SetTextureScale("_BaseMap", tiling);

            if (set.normal != null)
            {
                mat.SetTexture("_BumpMap", set.normal);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (set.metallicSmoothness != null)
            {
                mat.SetTexture("_MetallicGlossMap", set.metallicSmoothness);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (set.ao != null)
            {
                mat.SetTexture("_OcclusionMap", set.ao);
                mat.SetFloat("_OcclusionStrength", 0.85f);
            }

            mat.SetFloat("_Metallic", metallicFallback);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_WorkflowMode", 1f); // Metallic workflow
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
        }

        private static void ApplyArenaMaterials(GameObject root, MaterialBundle mats)
        {
            if (root == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name.ToLowerInvariant();
                if (n.Contains("water") || n.Contains("oasis"))
                {
                    r.sharedMaterial = mats.waterMat;
                    if (r.GetComponent<CausticsUVScroller>() == null)
                    {
                        r.gameObject.AddComponent<CausticsUVScroller>();
                    }
                }
                else if (n.Contains("crystal") || n.Contains("icosphere"))
                {
                    r.sharedMaterial = mats.crystalMat;
                }
                else if (n.Contains("gantry") || n.Contains("monolith") || n.Contains("pillar") || n.Contains("span"))
                {
                    r.sharedMaterial = mats.bossMat;
                }
                else
                {
                    r.sharedMaterial = mats.sandstoneMat;
                }
            }
        }

        private static Material CreateOrResetMaterial(string name, string shaderName)
        {
            string path = $"{MatRoot}/{name}.mat";
            var shader = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Lit");
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.shader = shader;
                EditorUtility.SetDirty(existing);
                return existing;
            }
            var mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static PrefabBundle CreateCombatPrefabs(MaterialBundle mats)
        {
            // 1. Circular Crimson Telegraph Hazard Prefab (Cylinder disc = true circle, zero square corners)
            var teleObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            teleObj.name = "TelegraphHazard";
            Object.DestroyImmediate(teleObj.GetComponent<Collider>());
            teleObj.transform.localScale = new Vector3(4f, 0.03f, 4f);
            var teleRenderer = teleObj.GetComponent<Renderer>();
            teleRenderer.sharedMaterial = mats.telegraphMat;
            teleRenderer.shadowCastingMode = ShadowCastingMode.Off;
            teleObj.AddComponent<TelegraphHazard>();
            var telePrefabGo = PrefabUtility.SaveAsPrefabAsset(teleObj, $"{PrefabRoot}/TelegraphHazard.prefab");
            Object.DestroyImmediate(teleObj);

            // 2. Frontier Scout Enemy Prefab (Dark Titanium + Glowing Amber Visor)
            var scoutObj = new GameObject("Enemy_FrontierScout");
            var scoutCol = scoutObj.AddComponent<CapsuleCollider>();
            scoutCol.center = new Vector3(0f, 1.1f, 0f);
            scoutCol.radius = 0.75f;
            scoutCol.height = 2.2f;
            var scoutMesh = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(scoutMesh.GetComponent<Collider>());
            scoutMesh.transform.SetParent(scoutObj.transform);
            scoutMesh.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            scoutMesh.GetComponent<Renderer>().sharedMaterial = mats.bossMat;
            var scoutEye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(scoutEye.GetComponent<Collider>());
            scoutEye.transform.SetParent(scoutObj.transform);
            scoutEye.transform.localPosition = new Vector3(0f, 1.48f, 0.48f);
            scoutEye.transform.localScale = Vector3.one * 0.36f;
            scoutEye.GetComponent<Renderer>().sharedMaterial = mats.amberGlowMat;
            scoutObj.AddComponent<ColossusBossController>();
            var scoutPrefab = PrefabUtility.SaveAsPrefabAsset(scoutObj, $"{PrefabRoot}/Enemy_FrontierScout.prefab");
            Object.DestroyImmediate(scoutObj);

            // 3. Elite Relic Warden Prefab (Weathered Bronze + Glowing Cyan Core)
            var eliteObj = new GameObject("Enemy_RelicWarden");
            var eliteCol = eliteObj.AddComponent<CapsuleCollider>();
            eliteCol.center = new Vector3(0f, 1.5f, 0f);
            eliteCol.radius = 1.05f;
            eliteCol.height = 3.0f;
            var eliteMesh = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(eliteMesh.GetComponent<Collider>());
            eliteMesh.transform.SetParent(eliteObj.transform);
            eliteMesh.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            eliteMesh.transform.localScale = new Vector3(1.45f, 1.45f, 1.45f);
            eliteMesh.GetComponent<Renderer>().sharedMaterial = mats.bossBronzeMat;
            var eliteCore = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(eliteCore.GetComponent<Collider>());
            eliteCore.transform.SetParent(eliteObj.transform);
            eliteCore.transform.localPosition = new Vector3(0f, 1.85f, 0.65f);
            eliteCore.transform.localScale = Vector3.one * 0.52f;
            eliteCore.GetComponent<Renderer>().sharedMaterial = mats.energyMat;
            eliteObj.AddComponent<ColossusBossController>();
            var elitePrefab = PrefabUtility.SaveAsPrefabAsset(eliteObj, $"{PrefabRoot}/Enemy_RelicWarden.prefab");
            Object.DestroyImmediate(eliteObj);

            // 4. Playable Forgotten Guardian Boss Prefab (Upright Blender .glb + multi-part URP Lit PBR + Collider)
            var bossObj = new GameObject("Boss_ForgottenGuardian_Playable");
            var bossCol = bossObj.AddComponent<SphereCollider>();
            bossCol.center = new Vector3(0f, 2.2f, 0f);
            bossCol.radius = 2.8f;
            var rawBossGlb = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/Boss_ForgottenGuardian.glb");
            if (rawBossGlb != null)
            {
                var inst = Object.Instantiate(rawBossGlb, bossObj.transform);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                RelicfallMaterialStylizer.ApplyBossMultiPartMaterials(
                    inst, mats.bossBronzeMat, mats.bossMat, mats.energyMat, mats.amberGlowMat);
            }
            else
            {
                var fallback = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(fallback.GetComponent<Collider>());
                fallback.transform.SetParent(bossObj.transform);
                fallback.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                fallback.transform.localScale = new Vector3(3.4f, 2.6f, 3.4f);
                fallback.GetComponent<Renderer>().sharedMaterial = mats.bossBronzeMat;
            }
            bossObj.AddComponent<ColossusBossController>();
            var bossPrefab = PrefabUtility.SaveAsPrefabAsset(bossObj, $"{PrefabRoot}/Boss_ForgottenGuardian_Playable.prefab");
            Object.DestroyImmediate(bossObj);

            return new PrefabBundle
            {
                scoutEnemy = scoutPrefab,
                eliteEnemy = elitePrefab,
                playableBoss = bossPrefab,
                telegraphHazard = telePrefabGo.GetComponent<TelegraphHazard>()
            };
        }

        private static HeroConfigSO[] CreateHeroConfigs()
        {
            return new[]
            {
                SaveHero("Hero_Vance_Hunter", HeroClassId.Hunter, "VANCE", "Aether Blade-Drifter",
                    "Former orbital salvage captain wielding a fractured plasma-relic blade.",
                    "Assets/_Project/Art/Portraits/Portrait_Vance_Hunter.jpg", $"{ModelRoot}/Hero_Vance.glb",
                    0, 1150, 128, 48, 9.8f, 0.24f, false, new Color(0.21f, 0.89f, 0.97f), "HELIOS OVERDRIVE"),
                SaveHero("Hero_Kael_Vanguard", HeroClassId.Vanguard, "KAEL", "Bastion Core-Breaker",
                    "Heavy breach specialist shattering Colossus armor with gravity slams.",
                    "Assets/_Project/Art/Portraits/Portrait_Kael_Vanguard.jpg", $"{ModelRoot}/Hero_Kael.glb",
                    0, 1580, 112, 82, 8.5f, 0.16f, false, new Color(0.96f, 0.65f, 0.14f), "CATACLYSM ANVIL"),
                SaveHero("Hero_Nyx_Recon", HeroClassId.Recon, "NYX", "Dune Rail-Phantom",
                    "Ghost marksman pairing twin magnetic rail-pistols with hyper-agile evades.",
                    "Assets/_Project/Art/Portraits/Portrait_Nyx_Recon.jpg", $"{ModelRoot}/Hero_Nyx.glb",
                    600, 980, 145, 38, 10.9f, 0.36f, true, new Color(0.75f, 0.42f, 1.0f), "ECLIPSE BARRAGE"),
                SaveHero("Hero_Orin_Tech", HeroClassId.Tech, "ORIN", "Relic Arc-Artificer",
                    "Architect of ancient conduits commanding resonant shockwaves and beams.",
                    "Assets/_Project/Art/Portraits/Portrait_Orin_Tech.jpg", $"{ModelRoot}/Hero_Orin.glb",
                    900, 1100, 136, 54, 9.3f, 0.22f, true, new Color(0.25f, 0.95f, 0.66f), "ORBITAL SKYBREAKER"),
            };
        }

        private static HeroConfigSO SaveHero(string file, HeroClassId id, string name, string title, string lore,
            string portraitPath, string glbPath, int unlockCost, int hp, int atk, int def, float spd, float crit,
            bool ranged, Color primaryCol, string ultName)
        {
            string path = $"{DataRoot}/Heroes/{file}.asset";
            var so = ScriptableObject.CreateInstance<HeroConfigSO>();
            so.classId = id;
            so.heroName = name;
            so.heroTitle = title;
            so.lore = lore;
            so.unlockTokenCost = unlockCost;
            so.portraitSprite = AssetDatabase.LoadAssetAtPath<Sprite>(portraitPath);
            so.sculptedHeroPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            so.primaryEnergyColor = primaryCol;
            so.baseMaxHp = hp;
            so.baseAttack = atk;
            so.baseDefense = def;
            so.moveSpeed = spd;
            so.baseCritRate = crit;
            so.isRanged = ranged;
            so.skills = new[]
            {
                new SkillDefinition { skillId = $"{id}_s1", displayName = "Arc Surge", description = "Phase-dash forward slicing all targets.", deliveryType = SkillDeliveryType.DashSlash, cooldownSec = 4.5f, damageMultiplier = 2.2f, range = 8f, aoeRadius = 4.0f, energyTint = primaryCol },
                new SkillDefinition { skillId = $"{id}_s2", displayName = "Solar Crescent", description = "High-impact radial energy wave.", deliveryType = SkillDeliveryType.ArcBurst, cooldownSec = 6.5f, damageMultiplier = 2.8f, range = 6f, aoeRadius = 5.0f, energyTint = new Color(0.96f, 0.65f, 0.14f) },
                new SkillDefinition { skillId = $"{id}_s3", displayName = "Aegis Rift", description = "Kinetic pulse barrier + AoE stagger.", deliveryType = SkillDeliveryType.Shockwave, cooldownSec = 8.5f, damageMultiplier = 3.1f, range = 6f, aoeRadius = 5.8f, energyTint = primaryCol }
            };
            so.ultimateSkill = new SkillDefinition
            {
                skillId = $"{id}_ult",
                displayName = ultName,
                description = "Devastating Overdrive shockwave shattering Colossus armor.",
                deliveryType = SkillDeliveryType.UltimateOverdrive,
                cooldownSec = 0f,
                damageMultiplier = 6.6f,
                range = 10f,
                aoeRadius = 8.8f,
                energyTint = new Color(1f, 0.72f, 0.18f)
            };

            AssetDatabase.CreateAsset(so, path);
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
            var so = ScriptableObject.CreateInstance<BiomeConfigSO>();
            so.biomeId = id;
            so.displayName = name;
            so.sectorCode = code;
            so.mapNormalizedCoords = coords;
            so.fogColor = fog;
            AssetDatabase.CreateAsset(so, path);
            EditorUtility.SetDirty(so);
            return so;
        }

        private static LevelConfigSO[] CreateLevelConfigs(BiomeConfigSO[] biomes, PrefabBundle prefabs)
        {
            return new[]
            {
                SaveLevel("Level_1_1_GantryBreach", "lvl_1_1", 1, "ZONE 1-A", "Gantry Breach", biomes[0], "THE FORGOTTEN GUARDIAN", BossArchetype.SpiderMech, prefabs, 2600, 1),
                SaveLevel("Level_1_2_MonolithBasin", "lvl_1_2", 2, "ZONE 1-B", "Monolith Basin", biomes[0], "IRON DREDGER MK-IV", BossArchetype.SpiderMech, prefabs, 3800, 2),
                SaveLevel("Level_2_1_MirrorHorizon", "lvl_2_1", 3, "ZONE 2-A", "Mirror Horizon", biomes[1], "HELIOS WARDEN", BossArchetype.RingSentinel, prefabs, 4900, 2),
                SaveLevel("Level_2_2_StarshipGraveyard", "lvl_2_2", 4, "ZONE 2-B", "Starship Graveyard", biomes[1], "AETHER SERAPH", BossArchetype.RingSentinel, prefabs, 6400, 3),
                SaveLevel("Level_3_1_CanopyTether", "lvl_3_1", 5, "ZONE 3-A", "Canopy Tether", biomes[2], "SYLVAN LEVIATHAN", BossArchetype.BioStalker, prefabs, 8200, 3),
                SaveLevel("Level_3_2_VeridianSanctum", "lvl_3_2", 6, "ZONE 3-B", "Veridian Sanctum", biomes[2], "VERIDIAN MATRIARCH", BossArchetype.BioStalker, prefabs, 10400, 4),
                SaveLevel("Level_4_1_ObsidianCauseway", "lvl_4_1", 7, "ZONE 4-A", "Obsidian Causeway", biomes[3], "VULCAN JUGGERNAUT", BossArchetype.CoreTitan, prefabs, 13200, 4),
                SaveLevel("Level_4_2_TheCoreThrone", "lvl_4_2", 8, "ZONE 4-B", "The Core Throne", biomes[3], "IGNIS SOVEREIGN", BossArchetype.CoreTitan, prefabs, 17500, 5),
            };
        }

        private static LevelConfigSO SaveLevel(string file, string id, int order, string code, string name, BiomeConfigSO biome,
            string bossName, BossArchetype bossType, PrefabBundle prefabs, int bossHp, int diff)
        {
            string path = $"{DataRoot}/Levels/{file}.asset";
            var so = ScriptableObject.CreateInstance<LevelConfigSO>();
            so.levelId = id;
            so.levelOrderIndex = order;
            so.zoneCode = code;
            so.levelName = name;
            so.biome = biome;
            so.sceneName = "Combat_SunkenCanyons";
            so.difficultyRating = diff;
            so.recommendedPower = 120 * order;
            so.scoutEnemyPrefab = prefabs.scoutEnemy;
            so.eliteEnemyPrefab = prefabs.eliteEnemy;
            so.actOneScoutCount = 4;
            so.actTwoWaveCount = 5;
            so.colossusBoss = new BossDefinition
            {
                bossId = $"boss_{order}",
                displayName = bossName,
                archetype = bossType,
                sculptedBossPrefab = prefabs.playableBoss,
                maxHp = bossHp,
                attackDamage = 85 + order * 28,
                moveSpeed = 4.5f + order * 0.25f,
                staggerThreshold = 140f,
                phaseTwoHpRatio = 0.5f,
                coreGlowColor = new Color(0.21f, 0.89f, 0.97f)
            };
            AssetDatabase.CreateAsset(so, path);
            EditorUtility.SetDirty(so);
            return so;
        }

        private static void CreateAugmentConfigs()
        {
            SaveAugment("Aug_IonizedOverblade", "Ionized Overblade", ItemRarity.Epic, "+24% Attack Power", 0.24f, 0f, 0f, 0f, 0f);
            SaveAugment("Aug_AetherSiphon", "Aether Siphon", ItemRarity.Rare, "Heal 35% HP immediately + 7% Lifesteal", 0f, 0f, 0f, 0.35f, 0.07f);
            SaveAugment("Aug_ChronoCapacitor", "Chrono Capacitor", ItemRarity.Epic, "-28% Skill Cooldowns", 0f, 0f, 0.28f, 0f, 0f);
            SaveAugment("Aug_ColossusBreaker", "Colossus Breaker", ItemRarity.Legendary, "+36% Attack & +15% Crit", 0.36f, 0.15f, 0f, 0f, 0f);
        }

        private static void SaveAugment(string file, string title, ItemRarity rarity, string desc, float atk, float crit, float cdr, float heal, float vamp)
        {
            string path = $"{DataRoot}/Augments/{file}.asset";
            var so = ScriptableObject.CreateInstance<AugmentConfigSO>();
            so.augmentId = file;
            so.displayName = title;
            so.rarity = rarity;
            so.description = desc;
            so.attackMultiplierBonus = atk;
            so.critRateBonus = crit;
            so.cooldownReductionBonus = cdr;
            so.immediateHealPercent = heal;
            so.lifestealRatio = vamp;
            AssetDatabase.CreateAsset(so, path);
            EditorUtility.SetDirty(so);
        }

        private static void AttachBakedLightingAndPostProcess(Material skyMat, bool realtimeOasisProbe)
        {
            if (skyMat != null) RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.50f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.31f, 0.22f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.18f, 0.24f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.79f, 0.51f, 0.33f);
            RenderSettings.fogDensity = 0.011f;

            // Tune golden-hour directional sun + crisp soft shadows
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional)
                {
                    l.transform.rotation = Quaternion.Euler(36f, -38f, 0f);
                    l.color = new Color(1.0f, 0.86f, 0.66f);
                    l.intensity = 2.15f;
                    l.shadows = LightShadows.Soft;
                    l.shadowStrength = 0.82f;
                }
            }

            // Enable URP Post-Processing (ACES, HDR Bloom, Motion Blur, Split Toning) + FXAA on Main Camera
            if (Camera.main != null)
            {
                var camData = Camera.main.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                    camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                }
            }

            var volObj = new GameObject("GlobalPostProcessVolume");
            volObj.AddComponent<Volume>();
            volObj.AddComponent<RelicfallPostProcessRig>();

            var probeObj = new GameObject("Baked_LightProbeGroup");
            var lpg = probeObj.AddComponent<LightProbeGroup>();
            lpg.probePositions = new[]
            {
                new Vector3(-10, 1.5f, -10), new Vector3(10, 1.5f, -10),
                new Vector3(-10, 1.5f, 10),  new Vector3(10, 1.5f, 10),
                new Vector3(0, 4.5f, 0)
            };

            var reflObj = new GameObject(realtimeOasisProbe ? "Oasis_RealtimeReflectionProbe" : "Baked_ReflectionProbe");
            reflObj.transform.position = new Vector3(0, realtimeOasisProbe ? 1.8f : 3.5f, 0);
            var rp = reflObj.AddComponent<ReflectionProbe>();
            rp.mode = realtimeOasisProbe ? ReflectionProbeMode.Realtime : ReflectionProbeMode.Baked;
            if (realtimeOasisProbe)
            {
                rp.refreshMode = ReflectionProbeRefreshMode.EveryFrame;
                rp.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                rp.resolution = 256;
                rp.boxProjection = true;
            }
            rp.size = new Vector3(50, 20, 50);
        }

        private static PanelSettings GetOrCreatePanelSettings()
        {
            const string path = "Assets/_Project/UI/RelicfallPanelSettings.asset";
            const string themePath = "Assets/_Project/UI/RelicfallDefaultTheme.tss";
            AssetDatabase.ImportAsset(themePath, ImportAssetOptions.ForceSynchronousImport);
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
            ps.sortingOrder = 10f;
            if (theme != null) ps.themeStyleSheet = theme;
            EditorUtility.SetDirty(ps);
            return ps;
        }

        private static void BuildHangarCampEnvironment(MaterialBundle mats)
        {
            // Ground sandstone plateau
            var deck = GameObject.CreatePrimitive(PrimitiveType.Plane);
            deck.name = "HangarDeckFloor";
            deck.transform.localScale = new Vector3(8f, 1f, 8f);
            deck.GetComponent<Renderer>().sharedMaterial = mats.sandstoneMat;

            // Hero Relic Pedestal Dais beneath Vance
            var daisBase = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            daisBase.name = "HeroPedestal_Base";
            daisBase.transform.position = new Vector3(0.45f, 0.05f, 0.2f);
            daisBase.transform.localScale = new Vector3(2.35f, 0.05f, 2.35f);
            daisBase.GetComponent<Renderer>().sharedMaterial = mats.bossMat;

            var daisRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            daisRing.name = "HeroPedestal_EnergyRing";
            Object.DestroyImmediate(daisRing.GetComponent<Collider>());
            daisRing.transform.position = new Vector3(0.45f, 0.105f, 0.2f);
            daisRing.transform.localScale = new Vector3(2.12f, 0.012f, 2.12f);
            daisRing.GetComponent<Renderer>().sharedMaterial = mats.energyMat;

            // Campfire Stone Ring + Glowing Amber Core (Left of Hero)
            var fireRoot = new GameObject("Hangar_CampfireSet");
            fireRoot.transform.position = new Vector3(-2.35f, 0f, -1.15f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                var stone = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                stone.name = $"CampfireStone_{i}";
                stone.transform.SetParent(fireRoot.transform);
                stone.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.62f, 0.14f, Mathf.Sin(a) * 0.62f);
                stone.transform.localScale = new Vector3(0.36f, 0.24f, 0.34f);
                stone.GetComponent<Renderer>().sharedMaterial = mats.sandstoneMat;
            }
            var embers = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            embers.name = "Campfire_EmberCore";
            Object.DestroyImmediate(embers.GetComponent<Collider>());
            embers.transform.SetParent(fireRoot.transform);
            embers.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            embers.transform.localScale = new Vector3(0.55f, 0.62f, 0.55f);
            embers.GetComponent<Renderer>().sharedMaterial = mats.amberGlowMat;

            var fireLightObj = new GameObject("Hangar_CampfireLight");
            fireLightObj.transform.position = new Vector3(-2.35f, 1.35f, -1.15f);
            var fl = fireLightObj.AddComponent<Light>();
            fl.type = LightType.Point;
            fl.color = new Color(1f, 0.52f, 0.18f);
            fl.intensity = 14f;
            fl.range = 12f;

            // Holographic Frontier Map Table (Right of Hero)
            var holoRoot = new GameObject("Hangar_HoloMapTable");
            holoRoot.transform.position = new Vector3(3.15f, 0f, -1.15f);
            var tableBase = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tableBase.transform.SetParent(holoRoot.transform);
            tableBase.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            tableBase.transform.localScale = new Vector3(1.1f, 0.55f, 1.1f);
            tableBase.GetComponent<Renderer>().sharedMaterial = mats.bossMat;

            var holoDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(holoDisc.GetComponent<Collider>());
            holoDisc.transform.SetParent(holoRoot.transform);
            holoDisc.transform.localPosition = new Vector3(0f, 1.24f, 0f);
            holoDisc.transform.localScale = new Vector3(1.45f, 0.03f, 1.45f);
            holoDisc.GetComponent<Renderer>().sharedMaterial = mats.energyMat;

            var holoLightObj = new GameObject("Hangar_HoloMapLight");
            holoLightObj.transform.position = new Vector3(3.15f, 2.0f, -1.15f);
            var hl = holoLightObj.AddComponent<Light>();
            hl.type = LightType.Point;
            hl.color = new Color(0.21f, 0.89f, 0.97f);
            hl.intensity = 12f;
            hl.range = 11f;

            // Distant Canyon Silhouettes framing left & right edges (leaving golden sun open behind hero)
            Vector3[] pillarPositions =
            {
                new(-14.5f, 3.6f, -15.0f), new(-9.2f, 2.4f, -18.5f),
                new(10.2f, 2.8f, -18.0f),  new(15.5f, 4.2f, -14.5f)
            };
            for (int i = 0; i < pillarPositions.Length; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = $"CanyonBackdrop_Monolith_{i}";
                p.transform.position = pillarPositions[i];
                p.transform.rotation = Quaternion.Euler(0f, i * 32f, (i % 2 == 0 ? 7f : -8f));
                p.transform.localScale = new Vector3(2.2f, pillarPositions[i].y * 1.9f, 2.0f);
                p.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? mats.sandstoneMat : mats.bossMat;
            }

            Vector3[] crystalPositions =
            {
                new(-4.8f, 0.7f, -4.6f), new(5.4f, 0.85f, -5.2f), new(-2.8f, 0.55f, -7.2f)
            };
            for (int i = 0; i < crystalPositions.Length; i++)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                c.name = $"Hangar_AetherCrystal_{i}";
                c.transform.position = crystalPositions[i];
                c.transform.rotation = Quaternion.Euler(14f, i * 65f, -12f);
                c.transform.localScale = new Vector3(0.45f, 1.15f, 0.45f);
                c.GetComponent<Renderer>().sharedMaterial = mats.crystalMat;
            }
        }

        private static void CreateStarterScenes(HeroConfigSO[] heroes, LevelConfigSO[] levels, MaterialBundle mats, PrefabBundle prefabs)
        {
            var panelSettings = GetOrCreatePanelSettings();
            var augments = new[]
            {
                AssetDatabase.LoadAssetAtPath<AugmentConfigSO>($"{DataRoot}/Augments/Aug_IonizedOverblade.asset"),
                AssetDatabase.LoadAssetAtPath<AugmentConfigSO>($"{DataRoot}/Augments/Aug_AetherSiphon.asset"),
                AssetDatabase.LoadAssetAtPath<AugmentConfigSO>($"{DataRoot}/Augments/Aug_ChronoCapacitor.asset"),
                AssetDatabase.LoadAssetAtPath<AugmentConfigSO>($"{DataRoot}/Augments/Aug_ColossusBreaker.asset"),
            };

            // 1. HangarHub Scene
            var hangarScene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            AttachBakedLightingAndPostProcess(mats.skyMat, false);
            new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            var camDirector = Camera.main.gameObject.AddComponent<HangarCameraDirector>();
            Camera.main.transform.position = new Vector3(0.45f, 2.2f, 6.2f);
            Camera.main.transform.LookAt(new Vector3(0.3f, 1.4f, -0.4f));

            BuildHangarCampEnvironment(mats);

            var stageAnchor = new GameObject("HeroStageMount");
            stageAnchor.transform.position = new Vector3(0.45f, 0.10f, 0.2f);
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
            var lvlProp = hangarSO.FindProperty("allLevels");
            lvlProp.arraySize = levels.Length;
            for (int i = 0; i < levels.Length; i++) lvlProp.GetArrayElementAtIndex(i).objectReferenceValue = levels[i];
            hangarSO.FindProperty("defaultLevel").objectReferenceValue = levels[0];
            hangarSO.FindProperty("cameraDirector").objectReferenceValue = camDirector;
            hangarSO.FindProperty("heroStageMount").objectReferenceValue = stageAnchor.transform;
            hangarSO.FindProperty("heroBodyMaterial").objectReferenceValue = mats.heroMat;
            hangarSO.FindProperty("heroGlowMaterial").objectReferenceValue = mats.energyMat;
            hangarSO.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(hangarScene, $"{SceneRoot}/HangarHub.unity");

            // 2. Combat_SunkenCanyons Scene
            var combatScene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            AttachBakedLightingAndPostProcess(mats.skyMat, true);
            new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            var combatCam = Camera.main.gameObject.AddComponent<CombatCameraRig>();
            Camera.main.transform.position = new Vector3(0f, 11.2f, -21.4f);
            Camera.main.transform.LookAt(new Vector3(0f, 1.1f, -9f));

            Mesh instancedMonolithMesh = null;
            bool hasArenaWater = false;
            var arenaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/Env_SunkenCanyons_Arena.glb");
            if (arenaPrefab != null)
            {
                var arenaInst = Object.Instantiate(arenaPrefab);
                ApplyArenaMaterials(arenaInst, mats);
                foreach (var mf in arenaInst.GetComponentsInChildren<MeshFilter>())
                {
                    string n = mf.gameObject.name.ToLowerInvariant();
                    if (n.Contains("water") || n.Contains("oasis"))
                    {
                        hasArenaWater = true;
                        continue;
                    }
                    if (instancedMonolithMesh == null && n.Contains("monolith"))
                    {
                        instancedMonolithMesh = mf.sharedMesh;
                    }
                    if (mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<MeshCollider>();
                }
            }

            var groundCol = GameObject.CreatePrimitive(PrimitiveType.Plane);
            groundCol.name = "ArenaFloorCollider";
            groundCol.transform.position = new Vector3(0f, -0.02f, 0f);
            groundCol.transform.localScale = new Vector3(8f, 1f, 8f);
            groundCol.GetComponent<Renderer>().enabled = arenaPrefab == null;
            groundCol.GetComponent<Renderer>().sharedMaterial = mats.sandstoneMat;

            if (!hasArenaWater)
            {
                var waterPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
                waterPlane.name = "Oasis_PlanarReflectionWater";
                Object.DestroyImmediate(waterPlane.GetComponent<Collider>());
                waterPlane.transform.position = new Vector3(0f, 0.03f, 0f);
                waterPlane.transform.localScale = new Vector3(1.5f, 1f, 1.5f);
                waterPlane.GetComponent<Renderer>().sharedMaterial = mats.waterMat;
                waterPlane.AddComponent<CausticsUVScroller>();
            }

            var heroObj = new GameObject("PlayerHero_Vance");
            heroObj.transform.position = new Vector3(0f, 0.2f, -9f);
            var cc = heroObj.AddComponent<CharacterController>();
            cc.height = 2.0f;
            cc.center = new Vector3(0f, 1.0f, 0f);
            cc.radius = 0.45f;
            var heroCombat = heroObj.AddComponent<HeroCombatController>();
            if (heroes[0] != null && heroes[0].sculptedHeroPrefab != null)
            {
                var visual = Object.Instantiate(heroes[0].sculptedHeroPrefab, heroObj.transform);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
                {
                    var orig = r.sharedMaterials;
                    var mapped = new Material[orig.Length];
                    for (int i = 0; i < orig.Length; i++)
                    {
                        string sn = orig[i] != null ? orig[i].name.ToLowerInvariant() : r.gameObject.name.ToLowerInvariant();
                        mapped[i] = (sn.Contains("energy") || sn.Contains("core") || sn.Contains("blade")) ? mats.energyMat : mats.heroMat;
                    }
                    r.sharedMaterials = mapped;
                }
            }
            else
            {
                var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.DestroyImmediate(cap.GetComponent<Collider>());
                cap.transform.SetParent(heroObj.transform);
                cap.transform.localPosition = new Vector3(0f, 1.0f, 0f);
                cap.GetComponent<Renderer>().sharedMaterial = mats.heroMat;
            }

            var instObj = new GameObject("GPUInstanced_CanyonMonoliths");
            var instRenderer = instObj.AddComponent<InstancedPropRenderer>();
            if (instancedMonolithMesh != null)
            {
                var instSO = new SerializedObject(instRenderer);
                instSO.FindProperty("propMesh").objectReferenceValue = instancedMonolithMesh;
                instSO.FindProperty("instancedMaterial").objectReferenceValue = mats.sandstoneMat;
                instSO.FindProperty("instanceCount").intValue = 80;
                instSO.FindProperty("innerRadius").floatValue = 25f;
                instSO.FindProperty("outerRadius").floatValue = 58f;
                instSO.ApplyModifiedPropertiesWithoutUndo();
            }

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
            dirSO.FindProperty("activeLevel").objectReferenceValue = levels[0];
            dirSO.FindProperty("heroController").objectReferenceValue = heroCombat;
            dirSO.FindProperty("telegraphPrefab").objectReferenceValue = prefabs.telegraphHazard;
            var augProp = dirSO.FindProperty("augmentPool");
            augProp.arraySize = augments.Length;
            for (int i = 0; i < augments.Length; i++) augProp.GetArrayElementAtIndex(i).objectReferenceValue = augments[i];
            dirSO.ApplyModifiedPropertiesWithoutUndo();

            var entry = directorObj.AddComponent<CombatSceneEntry>();
            var entrySO = new SerializedObject(entry);
            entrySO.FindProperty("defaultHero").objectReferenceValue = heroes[0];
            var entryRoster = entrySO.FindProperty("heroRoster");
            entryRoster.arraySize = heroes.Length;
            for (int i = 0; i < heroes.Length; i++) entryRoster.GetArrayElementAtIndex(i).objectReferenceValue = heroes[i];
            entrySO.FindProperty("defaultLevel").objectReferenceValue = levels[0];
            entrySO.FindProperty("heroController").objectReferenceValue = heroCombat;
            entrySO.FindProperty("runDirector").objectReferenceValue = runDirector;
            entrySO.FindProperty("cameraRig").objectReferenceValue = combatCam;
            entrySO.FindProperty("heroBodyMaterial").objectReferenceValue = mats.heroMat;
            entrySO.FindProperty("heroGlowMaterial").objectReferenceValue = mats.energyMat;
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

            EditorSceneManager.OpenScene($"{SceneRoot}/HangarHub.unity", OpenSceneMode.Single);
        }
    }
}
#endif
