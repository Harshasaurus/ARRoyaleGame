# ADR-0003: Fixed-Capacity Plain-Data Snapshots over Per-Unit NetworkObjects

- **Status:** Accepted (M4)
- **Date:** 2026-12-04

## Context
Matches spawn swarms of up to `40` active units per player (`SimConstants.MaxUnits = 128`) plus turrets, spells, and projectiles while enforcing **`0 B/frame`** steady-state managed GC allocations on Android AR hardware.

## Decision
Do **not** attach `NetworkObject` / `NetworkTransform` prefabs per troop:
1. Keep NGO `NetworkConfig.EnableSceneManagement = false` and transmit fixed-capacity plain-data packets over `CustomMessagingManager` in **`NetworkPacketCodec`** (`LF_Snap`, `LF_Player`, `LF_Event`, `LF_Cmd`, `LF_Ctrl`).
2. Quantize each unit's longitudinal lane coordinate (`ushort QuantizedS`) and HP ratio (`byte HpRatio`) into pre-allocated `SnapshotFrame` scratch arrays (`Count <= 128`).
3. **`ClientReplica`** ingests snapshots into a fixed 16-slot ring buffer with **150 ms** interpolation delay (capped at **250 ms** extrapolation) driving pooled **`UnitViewManager`** instances locally.

## Consequences
- Zero NGO spawn/despawn prefab churn, zero per-unit `NetworkBehaviour` overhead, and `0 B` steady-state managed GC verified across 20-unit codec + replica tests.
- Clean rematch & persistent Room return (`PeerReturnedToLobby` / `RematchFlowState`) without scene-synchronization deadlocks.
