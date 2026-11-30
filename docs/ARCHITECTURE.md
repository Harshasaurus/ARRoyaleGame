# Architecture — ARRoyale (`Lanefront.*`)

## Core Principle
`Lanefront.Sim` is **pure C#** with `noEngineReferences: true` (no `UnityEngine`, no `MonoBehaviour`, no `Time.deltaTime`, no `UnityEngine.Random`). All dependencies point inward toward `Lanefront.Sim`.

## Assembly Dependency Graph

```mermaid
flowchart TD
    App[Lanefront.App] --> UI[Lanefront.UI]
    App --> Presentation[Lanefront.Presentation]
    App --> Net[Lanefront.Net]
    App --> AR[Lanefront.AR]
    App --> Data[Lanefront.Data]
    App --> Core[Lanefront.Core]
    App --> Sim[Lanefront.Sim]

    UI --> Core
    UI --> Presentation
    UI --> Data

    Presentation --> Sim
    Presentation --> Core
    Presentation --> Data
    Presentation --> AR

    Net --> Sim
    Net --> Core
    Net --> Data

    AR --> Core

    Data --> Sim
```

## Assemblies
| Assembly | Responsibility | Allowed Dependencies |
|---|---|---|
| `Lanefront.Sim` | Deterministic 20 Hz simulation, AI brain, snapshots | None (`noEngineReferences: true`) |
| `Lanefront.Data` | `ScriptableObject` definitions, baker to Sim structs, validators | `Lanefront.Sim` |
| `Lanefront.Core` | Event bus, state machine, service registry, logging, settings | None (no other `Lanefront.*`) |
| `Lanefront.Net` | `IMatchLink`, NGO/Unity Transport, Relay/Lobby, authority, replica | `Lanefront.Sim`, `Lanefront.Core`, `Lanefront.Data` |
| `Lanefront.AR` | Shared origin, tracking monitor, plane scan, light estimation | `Lanefront.Core` |
| `Lanefront.Presentation` | Views, pooling, VFX, audio, world mapping & interpolation | `Lanefront.Sim`, `Lanefront.Core`, `Lanefront.Data`, `Lanefront.AR` |
| `Lanefront.UI` | Screens, HUD, card hand, onboarding, presenters | `Lanefront.Core`, `Lanefront.Presentation` (read-only), `Lanefront.Data` |
| `Lanefront.App` | Scenes, composition root (`Boot`, `MatchInstaller`), settings service | Everything |
