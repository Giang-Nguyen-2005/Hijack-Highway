# Hijack Highway

**Unity 6 LTS · C# · URP · Input System · TextMeshPro**<br>
Portrait arcade endless runner · In development

Your fuel is running out. Pick a moving car, leap from the roof and time the catch. Chain clean landings to unlock aerial tricks, swing above traffic with Green Hook and escape a police pursuit.

[Engineering walkthrough and sequence diagram](ARCHITECTURE.md) · [Mission checks](Tests/MissionChecks/Program.cs)

## A 60-second source tour

1. [Lock a target](Assets/_Project/Scripts/Gameplay/Player/PlayerFSM/LandingTargetSelector.cs) using the vehicle footprint and the previous selection to keep a crowded landing ring readable.
2. [Track the moving roof](Assets/_Project/Scripts/Gameplay/Player/PlayerFSM/SlowMoJumpingState.cs) and validate its spawn generation during the dive. A pooled object may have been reused while the player was airborne.
3. [Award the catch](Assets/_Project/Scripts/Gameplay/Managers/CatchPayout.cs) after landing. The combo uses the time the target was locked, so the final animation cannot cost the player a valid streak.

## Performance notes

A [historical traffic benchmark](Tests/Performance/Perf42.md) recorded **149 → 97 draw calls** in the Windows Unity Editor at Mobile quality, 1076×605. The two 30-second drives had different traffic. Frame-time P95 was 17.81 → 18.06 ms. Android performance remains unverified.

[Performance measurements and reproducible benchmark](Tests/Performance/README.md) · WebGL and Unity Editor

## Run in Unity

1. Add the repository folder in Unity Hub and open it with Unity **6000.3.10f1**.
2. Wait for package resolution and the initial asset import.
3. Open [SampleScene](Assets/Scenes/SampleScene.unity), select a portrait Game view and press Play.

## Gameplay

- Hold and drag to steer. Release to jump, then tap when a vehicle enters the landing ring.
- Tap a nearby eligible vehicle for a direct transfer. With Wingsuit, drag to aim and release to catch.
- Build Fever through hijacks and near misses. Catch marked vehicles to activate Wingsuit, Bounce Rush or Green Hook.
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
