# Assumptions Log

All unspecified implementation choices marked with `// ASSUMPTION:` in code are recorded here per GDD Section 1 Rule 8.

## M0 — Project Setup
1. **Android Package Identifier & Product Name**: Product name set to `ARRoyale` (`com.arroyale.ar` package identifier; `Lanefront.*` assembly/namespace names retained per GDD Section 8 architecture).
2. **Package Versions on Unity 6.3 LTS (`6000.3.28f1`)**: Selected `com.unity.xr.arfoundation` `6.5.0`, `com.unity.xr.arcore` `6.5.0`, `com.unity.xr.management` `4.6.0`, `com.unity.netcode.gameobjects` `2.13.1`, `com.unity.services.multiplayer` `2.3.0`, `com.unity.multiplayer.playmode` `2.0.2`, matching the Unity 6.3 template registry.
3. **Additional Helper Packages**: Kept `com.unity.pipeline` (`1.0.1`) for Unity CLI editor inspection and added `com.unity.mobile.android-logcat` (`1.4.7`) for Section 11 Android logcat verification; removed unused `com.unity.ai.navigation`, `com.unity.visualscripting`, and `com.unity.cinemachine`.
4. **Android Orientation**: Enabled `AutoRotation` restricted strictly to `LandscapeLeft` and `LandscapeRight` (portrait disabled) so players can hold phones naturally in landscape regardless of USB cable side.
5. **M0 Scene Flow & Origin Spike**: `Boot` initializes minimal bootstrap state and loads `MainMenu`. `MainMenu` offers direct entry to `Match_AR` (live camera feed + M0 Origin Spike tracked-image cube anchored at the `BattleMat` marker pose so both M0 camera feed and origin spike criteria can be tested immediately on two phones).
6. **M0 BattleMat Starter Marker**: Generated a high-contrast, asymmetric non-repeating procedural starter `BattleMat` image (`Assets/_Project/Data/BattleMat.png`, physical A4 landscape width `0.297 m` x `0.210 m` with `"PLAYER A"` on `-Z` and `"PLAYER B"` on `+Z`) and printable A4 PDF (`docs/BattleMat_A4.pdf`) for the M0 Origin Spike; final illustrated art is planned for M3/M5.
7. **Unity Transport Reference**: Referenced `com.unity.transport` explicitly (`2.6.0`) in `Packages/manifest.json` so `Lanefront.Net` can link `Unity.Networking.Transport` cleanly for M4.
8. **Project Location (`D:\Unity\LanefrontAR`)**: Placed the Unity project under the local Unity Hub default projects folder (`D:\Unity\LanefrontAR`) so the ~8 GB `Library/` IL2CPP/Gradle build cache has ample disk headroom (`C:` had 0 GB free during the initial Android build).
