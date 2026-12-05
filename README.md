# ARRoyale — Tabletop AR Real-Time Strategy Battler

[![CI](https://github.com/Harshasaurus/ARRoyaleGame/actions/workflows/ci.yml/badge.svg)](https://github.com/Harshasaurus/ARRoyaleGame/actions/workflows/ci.yml)

**ARRoyale** (*Lanefront AR*) is a real-time, two-player tabletop AR lane-battler built in **Unity 6 LTS (`6000.3.28f1`, URP Mobile)** combining **AR Foundation 6.5 (ARCore)**, **Netcode for GameObjects 2.13**, and a **pure-C# deterministic 20 Hz simulation engine** enforcing **`0 B/frame` steady-state managed GC allocations**.

---

## Showcase

| Main Menu (`Tabletop Arena · 2 Lanes`) | Live 3D Match (`Flat Tabletop` + Crowns & Emotes) |
|---|---|
| ![Main Menu](docs/media/mainmenu.png) | ![Live 3D Match](docs/media/match_flat.png) |

| 12-Card Interactive Deck Builder & UI | 2-Player Wi-Fi / Hotspot Party Room |
|---|---|
| ![UI & Deck Builder Showcase](docs/media/ui_showcase.png) | ![Multiplayer Lobby](docs/media/party_lobby.png) |

---

## Key Features

- **Dual Play Modes — AR Tabletop & Flat 3D Camera**:
  - **AR Duel (`Match_AR`)**: Anchors onto the printable A4 Clash-style [`BattleMat_A4.pdf`](docs/BattleMat_A4.pdf) via `ARTrackedImageManager` with real-surface pass-through (`OpaqueSurfaceRoot` toggle) or instant horizontal plane tap fallback, AR depth occlusion, camera torch toggle, light estimation, and pinch-to-scale.
  - **Flat 3D (`Match_Flat`)**: Full-touch orbit & pinch camera mode for instant solo AI skirmishes (`Easy` / `Normal` / `Hard`), LAN duels, and replay review.
- **2-Lane, 3-Tower Tactical Arena**:
  - Two flanking bridges (`Left` / `Right`) guarded by `1500 HP` Watchtowers shielding a centered, **sleep-until-engaged `3000 HP` King Tower** (`IsAwake` activates on King damage or Side Tower collapse).
  - Live **`0–3` Crown** scoring (`3` on King fall, `+1` per destroyed Side Tower) and dynamic **Pocket Deploy Unlock** (`+4.5 m` forward expansion along open lanes).
- **12-Card Roster & Custom 8-Card Deck Builder**:
  - **9 Sculpted 3D Troop Miniatures**: `Footman`, `Archer`, `Swarm x3`, `Bulwark`, `Skyraider`, `Mender`, `Mortar`, `Warlord`, and **Lancer** — sculpted `.fbx` models (`Assets/_Project/Resources/TroopModels/`) preserving articulated animation pivots, dynamic team color zoning, and studio-rendered 3D portrait card icons (`CardIcon_0..11`).
  - **3 Cast-Anywhere Instant Spells**: `Fireball` (meteor AoE blast + tower damage), `Frost` (`4.0s` slow zone), and `Rage` (`4.5s` haste zone).
  - **Seamless Lane Movement & Painted Clash UI**: Two-pass `MovementSystem` routing lets trailing allies bypass stationary units (including `4.2 m` siege Mortars), paired with painted Citadel/BattleMat menus and compact tower HP bars.
  - Interactive modal swaps active `8/8` decks seamlessly, persists via `ISettingsService.DeckMask`, and syncs over NGO.
- **Authoritative 2-Player Multiplayer + Emotes + Match Replay**:
  - Zero-cloud **Wi-Fi / Hotspot LAN** hosting (`7`-character Crockford Base32 room codes + UDP auto-discovery) with optional Unity Relay fallback.
  - Host-authoritative **20 Hz** sim + **10 Hz** quantized binary snapshots (`NetworkPacketCodec`), client `OwnerB` anti-spoofing, mutual Accept/Decline rematch handshake, persistent party rooms, Quick Emotes (`GG!`, `NICE!`, `OOPS!`, `WOW!`), and automatic binary replay recording (`LastMatchReplayStore`).

---

## Architecture & Quality

`Lanefront.Sim` contains zero UnityEngine dependencies (`noEngineReferences: true`), ensuring strict determinism across Editor, Android ARM64 IL2CPP builds, replays, and CI:

```
Lanefront.App  ──▶  UI / Presentation / Net / AR / Data  ──▶  Lanefront.Sim (pure C#)
                                                          ──▶  Lanefront.Core
```

- **Automated Tests (`Unity CLI`)**: **59/59 EditMode** and **22/22 PlayMode** tests passing cleanly ([QA_M6.md](docs/QA_M6.md)).
- **Performance & Memory**: **`0 B` steady-state managed GC allocations** verified across 32+ active units + active SpellZones, 20-unit NGO snapshot codec/replica loops, and 120-frame Spell/Lancer combat runs (`< 2.0 ms` per 20 Hz sim tick).
- **Architecture Decision Records**: [`0001`](docs/decisions/0001-host-authoritative-lane-simulation.md), [`0002`](docs/decisions/0002-printed-marker-shared-origin.md), [`0003`](docs/decisions/0003-plain-data-units-over-networkobject.md), [`0004`](docs/decisions/0004-procedural-animation-over-rigs.md).

---

## Build, Test & Play

- **Run EditMode Tests**: `unity test <project-path> --mode EditMode`
- **Run PlayMode Tests**: `unity test <project-path> --mode PlayMode`
- **Build Android APK**: `unity run <project-path> -- -executeMethod Lanefront.App.Editor.M0BuildRunner.BuildAndroid -buildOutput Builds/ARRoyale-v1.0.0.apk`
- **Documentation & Printable AR Mat**: See [`docs/README.md`](docs/README.md) and [`docs/BattleMat_A4.pdf`](docs/BattleMat_A4.pdf).
