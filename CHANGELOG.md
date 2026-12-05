# Changelog

## [1.1.0] — 2026-12-06
### Added & Improved
- **Sculpted 3D Troop Models (`TroopModels/Troop_0..8.fbx`)**: Upgraded all 9 troop archetypes (`Footman`, `Archer`, `Swarm`, `Bulwark`, `Skyraider`, `Mender`, `Mortar`, `Warlord`, `Lancer`) to multi-part beveled Blender `.fbx` models imported cleanly without duplicate materials via `TroopModelAssetPostprocessor`, preserving `UnitView` articulated pivots (`Spine`, `Head`, `ArmL`, `ArmR`, `SpecialPivot`), `MaterialPropertyBlock` team tinting, and studio-rendered card portraits (`CardIcon_0..11.png`).
- **Painted Clash UI & Compact Tower HUD**: Handcrafted Citadel/Arena Diorama UI pack (`ClashUiSkinGenerator`, `MainMenuView`, `MatchHudView`, `ArenaBoardView`) plus compact non-obstructive world-space tower HP bars (`BaseView`).
- **Mortar Range & Seamless Lane Pathing**: Tuned Mortar siege range to `4.2 m` so units must cross the bridge before firing on towers, and updated `MovementSystem` so trailing troops pass smoothly around stopped backline/siege units.
- **Verification**: `unity projects verify` clean, **59/59 EditMode** and **22/22 PlayMode** tests passing.

## [1.0.0] — 2026-12-04 (M7 Release)
### Added
- **2-Lane, 3-Tower Arena (`LaneCount = 2`, `LaneSpacing = 5.0 m`)**: Left and Right lane Watchtowers (`1500 HP`) guarding a sleep-until-engaged `3000 HP` King Keep (`Bases[0..1]`), with live `0–3` Crown scoring and open-lane forward Pocket Deploy (`+4.5 m`).
- **12-Card Roster & Interactive 8-Card Deck Builder**: `9` articulated 3D miniature troop archetypes (`Footman`, `Archer`, `Swarm x3`, `Bulwark`, `Skyraider`, `Mender`, `Mortar`, `Warlord`, plus new royal `Lancer`) and `3` cast-anywhere instant spells (`Fireball`, `Frost`, `Rage`), persisted via `ISettingsService.DeckMask` and synced over NGO.
- **2-Player Wi-Fi / Hotspot LAN & AR Multiplayer (`NgoMatchLink`)**: 7-character Crockford Base32 Room Codes, UDP auto-discovery, UGS Relay support, 10 Hz quantized snapshots, persistent rooms across rematches, mutual Accept/Decline rematch modal flow, and live `GG! / NICE! / OOPS! / WOW!` Emotes.
- **Automatic Last Match Replay (`LastMatchReplayStore` + `ReplayMatchLink`)**: Compact binary `.lfr` recording and deterministic replay playback accessible from `MainMenu` and the post-match Result screen.
- **Game Feel, Audio & Zero-GC Performance (`M5`–`M6`)**: 48-slot pooled geometric VFX bursts, procedural miniature combat animations, synthesized SFX + adaptive Normal/Surge music loops, smoothed frame-time telemetry overlay, `57/57` EditMode + `22/22` PlayMode tests, `0 B/frame` steady-state managed GC budgets, complete ADRs (`0001`–`0004`), and CI pure-C# + `.meta` checks.
