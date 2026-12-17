# Hijack Highway

A portrait arcade endless runner built in Unity and C#. Jump between moving vehicles, manage fuel and chain hijacks while evading police.

[Performance measurements and reproducible benchmark](Tests/Performance/README.md) · WebGL and Unity Editor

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

## Architecture walkthrough

- [TrafficSpawner](Assets/_Project/Scripts/Gameplay/Environment/TrafficSpawner.cs) owns the active vehicle list and the object pool lifecycle. [TrafficAvoidance](Assets/_Project/Scripts/Gameplay/Environment/TrafficAvoidance.cs) checks conflicts and escape lanes. [RareRideController](Assets/_Project/Scripts/Gameplay/Environment/RareRideController.cs) checks the spawn generation before awarding a marked ride because Unity can reuse a vehicle instance.
- [ShopView](Assets/_Project/Scripts/UI/ShopView.cs) submits a purchase or equip request. [JsonSaveService](Assets/_Project/Scripts/Systems/Save/JsonSaveService.cs) checks ownership and funds, saves the selection, then notifies traffic. A failed save rolls back the in-memory purchase.
- [RunMission](Assets/_Project/Scripts/Gameplay/Managers/RunMission.cs) consumes cumulative counters and signals completion once. ScoreManager owns the payout and checkpoints. [CutInPresenter](Assets/_Project/Scripts/UI/CutInPresenter.cs) handles HUD timing independently of gameplay rewards.

### Check mission rules

Run `dotnet run --project Tests/MissionChecks` with the .NET 8 SDK and runtime. The checks compile the same C# file used by Unity, covering all six objectives, tier caps, stale counters and duplicate completion after a revive.

## Third-party content

Models, audio, fonts and UI packs have separate usage terms. See the license files included alongside assets. Review redistribution permissions before sharing the raw project publicly.
