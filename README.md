# Hijack Highway

A portrait arcade endless runner built in Unity and C#. Jump between moving vehicles, manage fuel and chain hijacks while evading police.

## Run in Unity

1. Add the repository folder in Unity Hub and open it with Unity **6000.3.10f1**.
2. Wait for package resolution and the initial asset import.
3. Open [SampleScene](Assets/Scenes/SampleScene.unity), select a portrait Game view and press Play.

## Gameplay

- Drag to steer and release to catch another vehicle.
- Build Fever through hijacks and near misses. Look for marked vehicles to earn Wingsuit or Bounce Rush.
- Navigate police pursuits and helicopter encounters, then review crash photos after a run.

## Source guide

- [Player states](Assets/_Project/Scripts/Gameplay/Player/PlayerFSM) handle transitions between riding and jumping.
- [Traffic and events](Assets/_Project/Scripts/Gameplay/Environment) manage vehicle spawning, special rides and pursuits.
- [Scoring](Assets/_Project/Scripts/Gameplay/Managers/ScoreManager.cs) tracks distance, combos and Fever.
- [UI](Assets/_Project/Scripts/UI) contains the HUD, tutorial, garage and shop.

## Third-party content

Models, audio, fonts and UI packs have separate usage terms. See the license files included alongside assets. Review redistribution permissions before sharing the raw project publicly.
