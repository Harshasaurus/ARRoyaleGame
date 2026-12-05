# ADR-0004: Procedural Animation & Pooled Geometric Bursts over Skeletal Rigs

- **Status:** Accepted (M2–M5)
- **Date:** 2026-12-04

## Context
ARRoyale renders up to `40` active tabletop miniature units plus projectiles, bases, health bars, and impact VFX simultaneously on mobile AR hardware (`ARM64` + ARCore background camera + depth occlusion) while enforcing `0 B/frame` steady-state managed GC allocations (`DeterminismAndAllocationTests` & `MatchFlatPlayModeTests`).

## Decision
Represent all 9 unit archetypes and combat bursts via **procedural hierarchical transforms (`UnitView`, `BaseView`) and pooled geometric bursts (`EffectBurstView`, `MatchEffectPool`)** backed by shared GPU-instanced URP Lit/Unlit materials and `MaterialPropertyBlock` tints rather than SkinnedMeshRenderer skeletal animation clips or dynamically allocated ParticleSystem prefabs:
1. Each `UnitView` composes multi-part modular meshes (`UnitModelBuilder`) around a local `VisualPivot` with cached rest poses.
2. `UpdateArticulatedSubParts` applies archetype-specific motion per `defId`: wing flapping (`Skyraider`), spinning halo (`Mender`), barrel recoil (`Mortar`), weapon/shield swing (`Footman`, `Bulwark`, `Warlord`, `Lancer` lance thrust), bow recoil (`Archer`), and high-cadence scurry hops (`Swarm`).
3. Combat impacts, spawns, mortar AoE blasts, heal pulses, death poofs, and victory bursts rent from a 48-slot pre-warmed `MatchEffectPool`, avoiding per-frame shader variants, coroutine allocations, or particle sub-emitter churn.
4. `OrbitCameraController.TriggerShake` shakes camera framing in `Match_Flat` while leaving AR camera tracking untouched in `Match_AR` (`BaseView` physically trembles on the mat instead).

## Consequences
- Zero runtime GC allocations across continuous 20 Hz combat and rendering frames.
- Tiny APK footprint and fast batch-mode asset generation/verification.
- Easily replaceable later with skeletal/VFX Graph packs per prefab slot without modifying `Lanefront.Sim`, `Lanefront.Net`, or `MatchPresentationFeed`.

## Addendum (2026-12-06 — Sculpted Static `.fbx` Hierarchy)
- Upgraded all 9 troop archetypes from runtime `GameObject.CreatePrimitive` blocks to sculpted, beveled multi-part `.fbx` hierarchies (`Assets/_Project/Resources/TroopModels/Troop_0..8.fbx`, imported material-free and non-readable via `TroopModelAssetPostprocessor`).
- `UnitModelBuilder.BuildArchetypeModel` binds the exact same `Spine / Head / ArmL / ArmR / SpecialPivot` transforms, `MiniVisualMaterials.GetSharedOpaqueLit()` shared material, and `__PRI` / `__SEC` / `__ACC` `MaterialPropertyBlock` tint zones—preserving procedural animation and `0 B/frame` steady-state GC with primitive builders kept as fallback.
