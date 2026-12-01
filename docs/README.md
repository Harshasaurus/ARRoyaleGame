# ARRoyale — Project Documentation

## Overview
ARRoyale (working title in GDD: *Lanefront AR*) is a 3-minute, two-player tabletop AR lane-battler built on Unity 6 LTS (URP Mobile), AR Foundation 6, Netcode for GameObjects 2, and Unity Multiplayer Services.

## Milestone Status
- [x] **M0 — Project Setup** (project skeleton, assemblies, Android/URP/ARCore config, CI workflow, `Boot`/`MainMenu`/`Match_AR` + Origin Spike, EditMode placeholder tests) — *pending on-device verification with two ARCore phones & GitHub Actions CI run*
- [x] **M1 — Simulation Core & Tests** (`Lanefront.Sim` 9-system 20 Hz engine, `Lanefront.Sim.Ai` + 100-match balance harness, `Lanefront.Data` ScriptableObjects/baker/build validator, EditMode test suite, `docs/BalanceLog.md` with all 8 cards in 42%–58%)
- [x] **M2 — Flat Playable Version** (`Match_Flat` + Clash-styled `MainMenu`, `SimRunner` 20 Hz/10 Hz + `LocalMatchLink`/`ReplayMatchLink`, `ClientReplica` 150 ms interp + 250 ms extrap cap, `BattlefieldMapper`, pooled `UnitView`/`ProjectileVisual`/`HealthBarView`, procedural tabletop diorama + 8 distinct silhouettes, `HudPresenter` + `MatchHudView` + triple-tap debug overlay, `0 B` steady-state GC verified in EditMode & PlayMode tests)
- [x] **M3 — AR Layer** (`Match_AR` full gameplay integration with Clash-styled `BattleMat.png` + `BattleMat_A4.pdf`, `SharedOriginAnchor` with BattleMat image tracking + horizontal plane tap fallback + tracking-loss auto-pause/relocalization, `ARCameraTorchController` flashlight button via `ARCameraManager.requestedCameraTorchMode`, `ARLightEstimationDriver`, `AROcclusionController` depth occlusion, `ArenaBoardView` AR mat pass-through + unit ground contact shadows, verified in EditMode & PlayMode tests)
- [ ] **M4 — Multiplayer**
- [ ] **M5 — Game Feel & Polish**
- [ ] **M6 — Performance & QA**
- [ ] **M7 — Release & Portfolio**

## Documents
- [`ARCHITECTURE.md`](ARCHITECTURE.md) — Assembly boundaries and dependency rules
- [`ASSUMPTIONS.md`](ASSUMPTIONS.md) — Recorded implementation assumptions (`// ASSUMPTION:`)
- [`BalanceLog.md`](BalanceLog.md) — Simulation balance harness outputs (M1+)
- [`decisions/`](decisions/README.md) — Architecture Decision Records (ADRs)

## Privacy
The game collects no personal data. Multiplayer sign-in (M4) is anonymous and used only for Unity Relay and Lobby. Camera frames are processed locally on-device for AR tracking and are never stored or transmitted.
