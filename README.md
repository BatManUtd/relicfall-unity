# RELICFALL — Unity 6 URP + Blender 4.0 + Authoritative WebSocket Action RPG

Production **Unity 6 (URP / C# / HLSL / UI Toolkit)** + **Blender 4.0 Procedural 3D Pipeline** + **60Hz Authoritative WebSocket Multiplayer Server** for **RELICFALL**, targeting **iOS, iPadOS & Android** with offline-first single-player + online multiplayer/spectator modes.

---

## Feature Checklist

### 1. Authoritative Multiplayer & Netcode (`Server/` + `Assets/_Project/Scripts/Networking/`)
- **WebSocket Transport**: Native `System.Net.WebSockets.ClientWebSocket` (`RelicfallWebSocketClient.cs`) + Node/TypeScript `ws` dedicated server (`Server/src/server.ts`).
- **Authoritative 60Hz Server**: Fixed-timestep server simulation (`Server/src/simulation.ts`) enforcing movement caps, cooldowns, arena boundaries, and multi-phase Boss AI.
- **Clock Synchronization**: NTP-style sliding-window RTT & clock-offset estimator (`ClockSyncEstimator.cs`) rejecting mobile jitter spikes.
- **Client-Side Prediction & Reconciliation**: Monotonic `seq`-tagged local prediction + unacknowledged input replay with smooth error decay (`ClientPredictionController.cs`).
- **Entity Snapshot Interpolation**: 100ms delayed ring-buffer interpolation (`SnapshotInterpolator.cs`) for remote players and the Colossus Boss.
- **Server-Side Lag Compensation**: 60Hz rolling 550ms historical hitbox ring buffer (`Server/src/lagCompensation.ts`) rewinding targets to the attacker's exact `renderServerTimeMs`.
- **Spectator Mode**: Read-only WebSocket observer join (`role: "spectator"`) with server-enforced write rejection and `FollowBoss` / `FollowPlayer` / `FreeOrbit` camera cycling.

### 2. Blender 4.0 Procedural 3D Models & PBR Baking (`BlenderPipeline/` + `Assets/_Project/Models/` + `Assets/_Project/Textures/Baked/`)
- Reproducible headless Blender 4.0 scripts (`generate_characters_and_boss.py`, `generate_environments_and_textures.py`) modeling smooth subdivided/beveled `.glb` + `.blend` assets:
  - `Hero_Vance.glb`, `Hero_Kael.glb`, `Hero_Nyx.glb`, `Hero_Orin.glb`
  - `Boss_ForgottenGuardian.glb`
  - `Env_SunkenCanyons_Arena.glb`, `Env_RelicMonolith_Instanced.glb`
- Cycles-baked seamless PBR texture maps: `Sandstone_Albedo/Normal/Roughness/AO.png`, `RelicSteel_Albedo/Normal/Roughness.png`, and `WaterCaustics_Mask.png`.

### 3. Full 18-Feature Unity URP Rendering Pipeline (`Assets/_Project/Shaders/` + `Assets/_Project/Scripts/Rendering/`)
- **Procedural 3D Noise**, **Roughness Maps**, **Tangent Normal Mapping**, **Ambient Occlusion**, **Soft Directional Shadows**, **Subsurface Scattering (SSS)**, **Dual Fresnel Rimlight**, **Baked Lighting / Light Probes / Reflection Probes**, **Exponential Squared Fog**, and **GPU Instancing (`UNITY_INSTANCING_BUFFER` + `Graphics.RenderMeshInstanced`)** in `Relicfall_ArcaneStylizedLit.shader` & `InstancedPropRenderer.cs`.
- **Real-Time Planar Reflections** & **Animated Dual-Layer Voronoi Water Caustics** in `PlanarReflectionController.cs` + `Relicfall_PlanarWaterCaustics.shader`.
- **Raymarched Volumetric Fog & Golden Mie Sunbeams** in `VolumetricFogFeature.cs` + `Relicfall_VolumetricFogScatter.shader`.
- **ACES Filmic Tone Mapping**, **HDR Emissive Bloom**, **Motion Blur**, and ***Arcane* Split-Toning Color Grading** in `RelicfallPostProcessRig.cs`.

---

## Quick Start

```bash
# Run & test the 60Hz Authoritative WebSocket Server
cd Server
npm install
npm test        # Verifies clock sync, prediction acks, lag-comp hits & spectator mode
npm start       # Launches ws://0.0.0.0:8765

# Regenerate all Blender 4.0 .glb models, baked PBR maps & Cycles renders
blender --background --python BlenderPipeline/generate_characters_and_boss.py
blender --background --python BlenderPipeline/generate_environments_and_textures.py
```

In **Unity 6 (`6000.0.28f1`+)**:
1. Open the repository folder in Unity Hub.
2. Click **`RELICFALL → 1. Generate All ScriptableObjects, Materials & Scenes`** to auto-wire all Blender `.glb` models, baked PBR textures, URP shaders, Post-Processing Volume, Planar Reflections, GPU Instancing, and WebSocket Netcode rigs.
3. Export native mobile builds via **`RELICFALL → 2. Build Android AAB`** or **`RELICFALL → 3. Export iOS Xcode Project`**.
