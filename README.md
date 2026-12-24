# RELICFALL — Unity 6 URP Stylized 3D Action RPG (iOS, iPadOS & Android)

Production **Unity 6 (URP / C# / HLSL / UI Toolkit)** architecture for **RELICFALL**, an offline-first stylized AAA 3D Sci-Fi Frontier Action RPG with an *Arcane* / *Genshin Impact* painterly visual pipeline, smooth sculpted-asset slots, 4 offline biomes (8 progressive levels), 4 playable Drifter heroes, adaptive 3-stem audio, and optional Apple StoreKit 2 / Google Play Billing IAP.

---

## Quick Start for Engineers (2 Minutes)

1. **Clone & Open in Unity Hub**
   - Install **Unity 6 LTS (`6000.0.28f1` or newer)** with **Android Build Support (IL2CPP + SDK/NDK)** and **iOS Build Support**.
   - Open this folder in Unity Hub — `Packages/manifest.json` automatically resolves **URP 17**, **Input System**, **Cinemachine 3**, **Addressables**, and **Unity IAP**.
2. **Run the 1-Click Project Bootstrapper**
   - In the Unity top menu, click:
     **`RELICFALL → 1. Generate All ScriptableObjects, Materials & Scenes`**
   - This automatically:
     - Imports all 4 studio-painted Hero portraits (`Assets/_Project/Art/Portraits/`) as Unity Sprites.
     - Creates all **4 `HeroConfigSO`**, **4 `BiomeConfigSO`**, **8 `LevelConfigSO`**, and **4 `AugmentConfigSO`** ScriptableObjects.
     - Instantiates the custom **URP HLSL Materials** (`ArcaneStylizedLit`, `EnergySlashVFX`, `TelegraphRing`, `AtmosphericSky`).
     - Builds and wires `HangarHub.unity` and `Combat_SunkenCanyons.unity` in Build Settings.
3. **Drop In Your Sculpted 3D Assets (Zero Primitive Blocks)**
   - Import your high-poly sculpted `.fbx` / `.glb` characters, Colossus Bosses, and canyon megastructures (from Blender / ZBrush / Maya).
   - Assign `Mat_ArcaneHeroDefault` / `Mat_ArcaneColossusArmor` (`Relicfall/ArcaneStylizedLit`) to get instant hand-painted shadow ramps, sunlit golden rim lighting, cool cyan shadow fill, and pulsing relic conduits.
   - Drag the rigged prefabs into `HeroConfigSO.sculptedHeroPrefab` and `LevelConfigSO.colossusBoss.sculptedBossPrefab`.
4. **Build for Android & iOS**
   - Use **`RELICFALL → 2. Build Android AAB (IL2CPP ARM64)`** or **`RELICFALL → 3. Export iOS Xcode Project (Metal + StoreKit 2)`**.

---

## Project Architecture

```text
Assets/_Project/
├── Art/
│   ├── Portraits/                 # 4 studio-painted Arcane-style Hero Portraits (Vance, Kael, Nyx, Orin)
│   └── Concepts/                  # Approved Key Art, Hangar Hub UI & Combat HUD visual targets
├── Shaders/
│   ├── Relicfall_ArcaneStylizedLit.shader   # URP HLSL painterly cel-ramp + dual warm/cool Fresnel rim + emissive conduits + _HitFlash
│   ├── Relicfall_EnergySlashVFX.shader      # Additive dual-tone plasma ribbon trail shader
│   ├── Relicfall_TelegraphRing.shader       # Animated radial ground boss hazard shader
│   └── Relicfall_AtmosphericSky.shader      # Golden-hour / biome atmospheric skybox shader
├── UI/
│   ├── Styles/RelicfallTheme.uss            # Matte-obsidian, champagne-gold & relic-cyan UI Toolkit theme
│   └── Layouts/
│       ├── HangarHUD.uxml                   # Safe-Area Hangar Hub, portrait badge, resource strip & Deploy CTA
│       └── CombatHUD.uxml                   # Virtual thumbstick, curved skill/attack/ult arc, Boss Phase & Stagger bars
└── Scripts/
    ├── Core/
    │   ├── GameBootstrap.cs                 # 60-120fps mobile setup, orientation lock, persistent service hub
    │   ├── OfflineSaveService.cs            # HMAC-SHA256 verified offline save + monotonic Fuel Cell regen
    │   ├── MonetizationIAPService.cs        # Unity IAP bridging Apple StoreKit 2 & Google Play Billing (offline-safe)
    │   ├── AdaptiveAudioDirector.cs         # 3-stem synchronized music crossfader + SFX & mobile haptics
    │   └── AddressableBiomeLoader.cs        # Memory-safe local biome streaming for phones & tablets
    ├── Data/
    │   ├── HeroConfigSO.cs                  # Playable Drifter ScriptableObject schema
    │   └── LevelAndBiomeSO.cs               # Biome, Level, Multi-Phase Boss & Augment ScriptableObjects
    ├── Combat/
    │   ├── HeroCombatController.cs          # 3-hit combos, Auto-Target Assist, Hit-Stop, Perfect Dodge Slow-Mo, Ultimates
    │   ├── ColossusBossController.cs        # NavMesh + 50% Phase II Overdrive + Armor Break + Telegraph Barrages
    │   ├── TelegraphHazard.cs               # Shader-driven ground telegraph + Perfect Dodge detection
    │   └── RunDirector.cs                   # Complete 3-Act Run Loop (Skirmish -> Augment Pick -> Wardens -> Boss)
    ├── Camera/
    │   └── CameraDirectors.cs               # Hangar orbit transitions + Boss-framing Combat follow camera
    ├── UI/
    │   ├── HangarUIController.cs            # UI Toolkit Hangar controller + SafeArea binding
    │   └── CombatUIController.cs            # UI Toolkit Combat HUD + multi-touch virtual thumbstick
    └── Editor/
        ├── RelicfallProjectBootstrapper.cs  # 1-click asset, material & scene generator
        └── RelicfallBuildPipeline.cs        # Automated Android AAB (ARM64) & iOS Xcode export
```
