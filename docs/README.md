# ARRoyale — Project Documentation

## Overview
ARRoyale (working title in GDD: *Lanefront AR*) is a 3-minute, two-player tabletop AR lane-battler built on Unity 6 LTS (URP Mobile), AR Foundation 6, Netcode for GameObjects 2, and Unity Multiplayer Services.

## Milestone Status
- [x] **M0 — Project Setup** (project skeleton, assemblies, Android/URP/ARCore config, CI workflow, `Boot`/`MainMenu`/`Match_AR` + Origin Spike, EditMode placeholder tests) — *pending on-device verification with two ARCore phones & GitHub Actions CI run*
- [x] **M1 — Simulation Core & Tests** (`Lanefront.Sim` 9-system 20 Hz engine, `Lanefront.Sim.Ai` + 100-match balance harness, `Lanefront.Data` ScriptableObjects/baker/build validator, EditMode test suite, `docs/BalanceLog.md` with all 8 cards in 42%–58%)
- [x] **M2 — Flat Playable Version** (`Match_Flat` + Clash-styled `MainMenu`, `SimRunner` 20 Hz/10 Hz + `LocalMatchLink`/`ReplayMatchLink`, `ClientReplica` 150 ms interp + 250 ms extrap cap, `BattlefieldMapper`, pooled `UnitView`/`ProjectileVisual`/`HealthBarView`, procedural tabletop diorama + 8 distinct silhouettes, `HudPresenter` + `MatchHudView` + triple-tap debug overlay, `0 B` steady-state GC verified in EditMode & PlayMode tests)
- [x] **M3 — AR Layer** (`Match_AR` full gameplay integration with Clash-styled `BattleMat.png` + `BattleMat_A4.pdf`, `SharedOriginAnchor` with BattleMat image tracking + horizontal plane tap fallback + tracking-loss auto-pause/relocalization, `ARCameraTorchController` flashlight button via `ARCameraManager.requestedCameraTorchMode`, `ARLightEstimationDriver`, `AROcclusionController` depth occlusion, `ArenaBoardView` AR mat pass-through + unit ground contact shadows, verified in EditMode & PlayMode tests)
- [x] **M4 — Multiplayer** (`Lanefront.Net` dual-mode Wi-Fi Direct / Hotspot 7-char Crockford Base32 Room Codes + optional UGS Relay 6-char sessions, authoritative Host 20 Hz `SimRunner` + 10 Hz zero-GC binary `NetworkPacketCodec` / `NgoMatchLink : IMatchLink`, Host `OwnerB` anti-spoofing guard, 10s disconnect grace forfeit, `Party` 2-Player Lobby UI, Player B 180° flipped `OrbitCameraController` & `OwnerB` deploy zone, EditMode + 2-peer UDP PlayMode loopback tests)
- [x] **M5 — Game Feel & Polish + Gameplay Expansions** (`EffectBurstView`/`MatchEffectPool` 48-slot zero-GC 3D tabletop VFX, archetype-specific procedural animations in `UnitView` & `BaseView` turret recoil/impact shake, velocity-aligned `ProjectileVisual` & breathing `GhostPreviewView`, `ClashMatchAudioGenerator` adaptive music & combat SFX, `OrbitCameraController` trauma shake, plus 3-tower arena with sleep-until-engaged 3000 HP King Towers & `0–3` Crowns, cast-anywhere `Fireball` / `Frost` / `Rage` spells, 12-card roster with sculpted 3D `Lancer` & interactive persistent `8-Card Deck` builder synced over NGO, dynamic open-lane Pocket Deploy, Quick Battle Emotes over NGO, and automatic binary `LastMatchReplayStore` playback)
- [x] **M6 — Performance & QA** (`MatchHudView` zero-GC smoothed frame-ms + FPS diagnostic overlay, `M6PerformanceAndQaTests` 32-unit+spells `0 B` GC / `<2 ms` tick budget, 20-match AI determinism/NaN soak, 20-unit NGO snapshot/replica `0 B` GC, 12-card asset & icon validation, `M6QaPlayModeTests` all-scene missing-script audit + interactive 12-card Deck Builder persistence + 120-frame spell/Lancer `0 B` GC loop, `.github/workflows/ci.yml` PlayMode CI runner, and `Docs/QA_M6.md`)
- [x] **M7 — Release & Portfolio** (`v1.0.0` / `AndroidBundleVersionCode 2`, complete ADRs `0001`–`0004`, `CHANGELOG.md`, `docs/media/` Unity showcase renders, portfolio root `README.md`, verified `ARRoyale-v1.0.0.apk` release build, and GitHub Release `v1.0.0`)
- [x] **v1.1.0 — Visual & Gameplay Polish** (Sculpted `.fbx` 3D troop models `Troop_0..8`, painted Citadel/Diorama Clash UI overhaul, compact tower HP bars, Mortar `4.2 m` range & two-pass unit pass-through movement, `59/59 EditMode` + `22/22 PlayMode` verified)

## Documents
- [`ARCHITECTURE.md`](ARCHITECTURE.md) — Assembly boundaries and dependency rules
- [`ASSUMPTIONS.md`](ASSUMPTIONS.md) — Recorded implementation assumptions (`// ASSUMPTION:`)
- [`BalanceLog.md`](BalanceLog.md) — Simulation balance harness outputs (M1+)
- [`QA_M6.md`](QA_M6.md) — M6 Performance & QA verification report
- [`decisions/`](decisions/README.md) — Architecture Decision Records (ADRs)

## Privacy
The game collects no personal data. Multiplayer sign-in (M4) is anonymous and used only for Unity Relay and Lobby. Camera frames are processed locally on-device for AR tracking and are never stored or transmitted.
