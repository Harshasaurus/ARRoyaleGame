# ADR-0001: Host-Authoritative Pure-C# 20 Hz Simulation

- **Status:** Accepted (M1–M4)
- **Date:** 2026-12-04

## Context
ARRoyale must stay strictly synchronized across two Android devices over Wi-Fi Direct / Hotspot UDP or UGS Relay, support instant deterministic match replays, and run headless balance/soak simulations in CI without spinning up Unity scenes.

## Decision
Isolate the complete match simulation inside **`Lanefront.Sim`** with `noEngineReferences: true`:
1. **`SimWorld`** runs a fixed **20 Hz (`50 ms`)** 9-system pipeline (`Command -> Energy -> Timer -> Targeting -> Combat -> ApplyDamage -> Movement -> Death -> MatchRule`) driven exclusively by integer ticks and `DeterministicRng` (`xorshift32` deck shuffle).
2. In 2-player duels (`NgoMatchLink`), the **Host executes `SimRunner` authoritatively**, overwrites client command `PlayerSlot` strictly to `OwnerB` to block spoofing, and streams 10 Hz quantized snapshots + reliable events to the Guest.
3. **`LastMatchReplayStore`** records seeded deck masks + `ReplayCommandEntry` streams cleanly into compact binary `.lfr` files replayed deterministically by `ReplayRunner` / `ReplayMatchLink`.

## Consequences
- Zero engine-frame-rate drift or physics desync between devices or replays.
- Pure-C# simulation compiles and passes unit/soak verification directly under standard .NET SDK (`netstandard2.1`) without Unity Editor licenses in CI.
