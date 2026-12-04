# ADR-0002: Printed BattleMat Marker + Horizontal Plane Shared Origin

- **Status:** Accepted (M3)
- **Date:** 2026-12-04

## Context
Two mobile players sitting across a real table in `Match_AR` need aligned spatial origins on shared tabletop surfaces without requiring pre-scanned cloud anchors or cloud project credentials when playing offline over Hotspot / LAN.

## Decision
Implement **`SharedOriginAnchor`** (`ISharedOrigin`) supporting dual placement paths cleanly separated from `Lanefront.Sim`:
1. **Primary (`BattleMat` Tracked Image)**: Uses `ARTrackedImageManager` matching the asymmetric A4 `BattleMat.png` (`docs/BattleMat_A4.pdf`) so both players lock automatically onto identical world axes and pass-through (`ArenaBoardView.SetArMatPassthrough(true)` hides opaque floor slabs so physical printed lanes show underneath 3D bridges, towers, and contact shadows).
2. **Immediate Fallback (Tap Horizontal Plane)**: Uses `ARRaycastManager` / detected horizontal `ARPlane` aligned to the player's camera yaw, plus a `2x`/`1`-finger pinch-to-scale gesture without mutating simulation meters (`BattlefieldMapper.RenderScale`).
3. **Multiplayer Safety**: Local AR relocalization never pauses a competitive multiplayer duel (`CanPauseLocally == false`).

## Consequences
- Zero-cloud peer setup works immediately on Wi-Fi/Hotspot tables with or without a printed mat.
- Simulation stays strictly in canonical `[0..16m]` tabletop meters cleanly decoupled from AR world scaling.
