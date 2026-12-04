# Changelog

## [1.0.0] — 2026-12-04 (M7 Release)
### Added
- **2-Lane, 3-Tower Arena (`LaneCount = 2`, `LaneSpacing = 5.0 m`)**: Left and Right lane Watchtowers (`1500 HP`) guarding a sleep-until-engaged `3000 HP` King Keep (`Bases[0..1]`), with live `0–3` Crown scoring and open-lane forward Pocket Deploy (`+4.5 m`).
- **12-Card Roster & Interactive 8-Card Deck Builder**: `9` articulated 3D miniature troop archetypes (`Footman`, `Archer`, `Swarm x3`, `Bulwark`, `Skyraider`, `Mender`, `Mortar`, `Warlord`, plus new royal `Lancer`) and `3` cast-anywhere instant spells (`Fireball`, `Frost`, `Rage`), persisted via `ISettingsService.DeckMask` and synced over NGO.
- **2-Player Wi-Fi / Hotspot LAN & AR Multiplayer (`NgoMatchLink`)**: 7-character Crockford Base32 Room Codes, UDP auto-discovery, UGS Relay support, 10 Hz quantized snapshots, persistent rooms across rematches, mutual Accept/Decline rematch modal flow, and live `GG! / NICE! / OOPS! / WOW!` Emotes.
- **Automatic Last Match Replay (`LastMatchReplayStore` + `ReplayMatchLink`)**: Compact binary `.lfr` recording and deterministic replay playback accessible from `MainMenu` and the post-match Result screen.
- **Game Feel, Audio & Zero-GC Performance (`M5`–`M6`)**: 48-slot pooled geometric VFX bursts, procedural miniature combat animations, synthesized SFX + adaptive Normal/Surge music loops, smoothed frame-time telemetry overlay, `57/57` EditMode + `22/22` PlayMode tests, `0 B/frame` steady-state managed GC budgets, complete ADRs (`0001`–`0004`), and CI pure-C# + `.meta` checks.
