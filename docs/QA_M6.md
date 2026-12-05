# ARRoyale — M6 Performance & QA Report

**Project**: `D:\Unity\LanefrontAR` (Unity `6000.3.28f1`, URP Mobile, AR Foundation 6.5, Netcode for GameObjects 2.13)  
**Target Arena**: 2 Lanes (`Left = 0`, `Right = 1`, `LaneSpacing = 5.0 m`) · Sleep-Until-Engaged `3000 HP` King Towers · `1500 HP` Lane Guard Towers · `12` Cards (`9` Units + `3` Instant Spells)

---

## 1. Automated Verification Summary

| Suite / Check | Result | Scope Covered |
|---|---|---|
| `unity test --mode EditMode` | **59 passed, 0 failed, 0 skipped** | `Sim` determinism, 2-lane targeting & pocket bounds, dormant King Tower & `0–3` Crowns, `Fireball`/`Frost`/`Rage` spells, Mortar `4.2 m` range & `MovementSystem` pass-through, `LastMatchReplayStore` binary round-trip, `MatchDataValidator` (`12` cards / `9` units), `M6PerformanceAndQaTests` |
| `unity test --mode PlayMode` | **22 passed, 0 failed, 0 skipped** | `MainMenu` CTA/animations & 12-card interactive Deck Builder mask persistence, `Match_Flat` combat + Emotes + Crowns + Replay save, `Match_AR` BattleMat/plane placement & torch, 2-peer UDP NGO host/client soak, `M6QaPlayModeTests` missing-script check across all 3 scenes |
| `unity projects verify` | **Passed (exit code 0)** | Zero compile errors or asset/scene errors |
| `M0BuildRunner.BuildAndroid` | **Succeeded (exit code 0)** | `Builds/ARRoyale-M6.apk` (`52,956,794` bytes) |

---

## 2. Performance & Allocation Budgets (`0 B/Frame` Steady-State Target)

Verified via automated profiling assertions in `M6PerformanceAndQaTests.cs`, `DeterminismAndAllocationTests.cs`, `MultiplayerNetcodeTests.cs`, `MatchFlatPlayModeTests.cs`, and `M6QaPlayModeTests.cs`:

- **High-Density Simulation (`Qa_HighUnitDensityAndSpells_ZeroSteadyStateGcAndUnder2MsPerTick`)**:
  - `32+` simultaneous units across both lanes (including Lancers, Flyers, Healers, Mortars) + active `Frost` and `Rage` `SpellZones` over `200` ticks (`10s`).
  - Measured steady-state managed allocation: **`0 B`**.
  - Measured step duration: **`< 2.0 ms/tick`** (vs `50 ms` 20 Hz simulation tick budget).
- **20-Match AI Soak (`Qa_TwentyMatchAiSoak_DeterminismZeroNaNsAndBitExactReplay`)**:
  - `20` full seeded AI-vs-AI matches across `Easy`, `Normal`, and `Hard` difficulty tiers.
  - Zero `NaN`/`Infinity` HPs or coordinates; all `20` matches terminated cleanly with bit-exact `ReplayRunner.StateHash` reproduction.
- **Network Snapshot & Client Interpolation (`Qa_NetworkSnapshotCodecAndClientReplica_ZeroSteadyStateGc`)**:
  - `20`-unit `SnapshotFrame` binary encode/decode (`NetworkPacketCodec`) + `ClientReplica` ring-buffer interpolation across `60` frames -> **`0 B`** steady-state managed GC.
- **Full Runtime Scene & Spell/Lancer Frame Loop (`M6_CustomSpellAndLancerDuel_ZeroSteadyStateGcOver120Frames`)**:
  - `120` consecutive visual + simulation frames in `Match_Flat` with active `Fireball`, `Frost`, `Lancer`, pooled 3D VFX bursts, and live frame-time telemetry (`MatchHudView` debug overlay displaying smoothed `FPS` and `ms/frame` via pre-allocated `char[256]`) -> **`0 B`** steady-state managed GC.

---

## 3. Asset & Scene QA Matrix

- **`Assets/_Project/Data/MatchConfig.asset`**: Baked with `LaneCount = 2`, `LaneSpacing = 5.0f`, `12` validated `CardDefinition` assets (`Card_0`..`Card_11`), and `9` validated `UnitDefinition` assets (`Unit_0`..`Unit_8`).
- **`Assets/_Project/Art/UI/CardIcon_0.png`..`CardIcon_11.png`**: All `12` studio 3D / spell icon sprites verified non-null and referenced cleanly in `MatchConfig`.
- **Scenes**: `MainMenu.unity`, `Match_Flat.unity`, and `Match_AR.unity` verified free of missing `MonoBehaviour` components with active `MainCamera` rigs.
- **CI Pipeline (`.github/workflows/ci.yml`)**: Configured to run both `editmode-tests` and `playmode-tests` automatically on pushes and PRs to `main` / `develop`.
