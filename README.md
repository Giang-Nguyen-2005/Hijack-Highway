# Hijack Highway

**Unity 6 LTS · C# · URP · Input System · TextMeshPro**<br>
Portrait arcade endless runner · In development

Your fuel is running out. Pick a moving car, leap from the roof and time the catch. Chain clean landings to unlock aerial tricks, swing above traffic with Green Hook and escape a police pursuit.

<table>
  <tr>
    <td align="center" width="25%"><img src="Docs/media/hijack.gif" width="200" alt="The runner leaps from car to car and triggers Fever"><br><b>Hijack</b><br>Leap and catch</td>
    <td align="center" width="25%"><img src="Docs/media/green-hook.gif" width="200" alt="The runner swings above traffic on the Green Hook"><br><b>Green Hook</b><br>Release on gold</td>
    <td align="center" width="25%"><img src="Docs/media/shark-breach.gif" width="200" alt="A shark breaks through the road and carries the runner"><br><b>Shark Breach</b><br>Skyfang Striker</td>
    <td align="center" width="25%"><img src="Docs/media/nine-tails.gif" width="200" alt="A flame fox runs through a row of shrine gates"><br><b>Nine Tails</b><br>Kitsune Striker</td>
  </tr>
</table>

<sub>Captured from a WebGL build. The GIFs run at 12.5 frames per second.</sub>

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
- Build Fever through hijacks and near misses. Steal the pickup truck that carries a skill, and the next jump is Bounce Rush, Wingsuit or Green Hook.
- Navigate police pursuits and helicopter encounters, then review crash photos after a run.

<table>
  <tr>
    <td align="center" width="33%"><img src="Docs/media/lobby.jpg" width="240" alt="Lobby with the runner on a taxi"><br><b>Lobby</b></td>
    <td align="center" width="33%"><img src="Docs/media/fever.jpg" width="240" alt="Fever flames behind the car and a x3 combo"><br><b>Fever and combo</b></td>
    <td align="center" width="33%"><img src="Docs/media/police-pursuit.jpg" width="240" alt="Two police cars chase the runner along a pier"><br><b>Police pursuit</b></td>
  </tr>
</table>

## Skins

Eight playable characters. These are the three newest, shown in the Skin Shop. Skyfang and Kitsune also change a skill in the run.

<table>
  <tr>
    <td align="center" width="33%"><img src="Docs/media/skyfang.gif" width="260" alt="Skyfang Striker lands on ink wings"><br><b>Skyfang Striker</b></td>
    <td align="center" width="33%"><img src="Docs/media/kitsune.gif" width="260" alt="Kitsune Striker appears from a blue flame fox"><br><b>Kitsune Striker</b></td>
    <td align="center" width="33%"><img src="Docs/media/ember.gif" width="260" alt="Ember Gearheart adjusts her goggles"><br><b>Ember Gearheart</b></td>
  </tr>
</table>

- **Skyfang Striker** turns Wingsuit into a hunt. She dives onto two cars, then a shark breaks through the road and she steers it through traffic. [Skill rules](Assets/_Project/Scripts/Gameplay/Player/PlayerFSM/SlowMoJumpingState.Skyfang.cs) · [Shark motion and camera](Assets/_Project/Scripts/Gameplay/Player/SkyfangHunt.cs) · [Performance](Tests/Performance/Skyfang.md)
- **Kitsune Striker** grows fox tails on Green Hook, one step for every Perfect release. Nine tails turn him into a flame fox that runs through shrine gates. [Skill rules](Assets/_Project/Scripts/Gameplay/Player/PlayerFSM/SlowMoJumpingState.Kitsune.cs) · [Fire and tails](Assets/_Project/Scripts/Gameplay/Player/KitsuneFoxfire.cs)
- **Ember Gearheart** has bones for her goggles, jaw and pigtails, which her shop animation uses.

The run animations of these three are posed in Blender on each character's own skeleton. [Pose files](Tools/Blender/run_moves)

## Source guide

- [Player states](Assets/_Project/Scripts/Gameplay/Player/PlayerFSM) handle transitions between riding and jumping.
- [Traffic and events](Assets/_Project/Scripts/Gameplay/Environment) manage vehicle spawning, skill icons and pursuits.
- [Scoring](Assets/_Project/Scripts/Gameplay/Managers/ScoreManager.cs) tracks distance, combos and Fever.
- [UI](Assets/_Project/Scripts/UI) contains the HUD, tutorial, garage and shop.

## Architecture walkthrough

- [TrafficSpawner](Assets/_Project/Scripts/Gameplay/Environment/TrafficSpawner.cs) owns the active vehicle list and the object pool lifecycle. [TrafficAvoidance](Assets/_Project/Scripts/Gameplay/Environment/TrafficAvoidance.cs) checks conflicts and escape lanes. [RoadSkills](Assets/_Project/Scripts/Gameplay/Environment/RoadSkills.cs) places the skill icons in a lane that is free of traffic when the player gets there.
- [FirstDrive](Assets/_Project/Scripts/Gameplay/Environment/FirstDrive.cs) keeps the road safe while a new player learns to steer, jump and hijack. [HUDView.Tutorial](Assets/_Project/Scripts/UI/HUDView.Tutorial.cs) decides what the coach says, there and later when something new turns up. [CoachView](Assets/_Project/Scripts/UI/CoachView.cs) draws it.
- [ShopView](Assets/_Project/Scripts/UI/ShopView.cs) submits a purchase or equip request. [JsonSaveService](Assets/_Project/Scripts/Systems/Save/JsonSaveService.cs) checks ownership and funds, saves the selection, then notifies traffic. A failed save rolls back the in-memory purchase.
- [RunMission](Assets/_Project/Scripts/Gameplay/Managers/RunMission.cs) consumes cumulative counters and signals completion once. ScoreManager owns the payout and checkpoints. [CutInPresenter](Assets/_Project/Scripts/UI/CutInPresenter.cs) handles HUD timing independently of gameplay rewards.

### Check mission rules

Run `dotnet run --project Tests/MissionChecks` with the .NET 8 SDK and runtime. The checks compile the same C# file used by Unity, covering all six objectives, tier caps, stale counters and duplicate completion after a revive.

## Third-party content

Models, audio, fonts and UI packs have separate usage terms. See the license files included alongside assets. Review redistribution permissions before sharing the raw project publicly.
