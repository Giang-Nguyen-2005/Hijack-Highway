<p align="center"><img src="Docs/media/logo.png" width="560" alt="Hijack Highway logo with a grappling hook for the J and a thief's eyes in the A"></p>

<p align="center"><b>Unity 6 LTS · C# · URP · Input System · TextMeshPro</b><br>
Portrait arcade endless runner · Played on iPhone · In development</p>

Your fuel is running out. Pick a moving car, leap from the roof and time the catch. Chain clean landings to unlock aerial tricks, swing above traffic with Green Hook and escape a police pursuit.

<table>
  <tr>
    <td align="center" width="25%"><img src="Docs/media/hijack.gif" width="200" alt="The runner leaps from car to car and triggers Fever"><br><b>Hijack</b><br>Leap and catch</td>
    <td align="center" width="25%"><img src="Docs/media/green-hook.gif" width="200" alt="The runner swings through rings above traffic on the Green Hook"><br><b>Green Hook</b><br>Release on gold</td>
    <td align="center" width="25%"><img src="Docs/media/shark-breach.gif" width="200" alt="A shark carries the runner through traffic"><br><b>Shark Breach</b><br>Skyfang Striker</td>
    <td align="center" width="25%"><img src="Docs/media/nine-tails.gif" width="200" alt="A flame fox runs through a row of shrine gates"><br><b>Nine Tails</b><br>Kitsune Striker</td>
  </tr>
</table>

<sub>GIFs are recorded in Unity with a scripted player and run at 12.5 frames per second.</sub>

[Engineering walkthrough and sequence diagram](ARCHITECTURE.md) · [iPhone measurements](Tests/Performance/FramePacing.md) · [Mission checks](Tests/MissionChecks/Program.cs)

## A 60-second source tour

1. [Lock a target](Assets/_Project/Scripts/Gameplay/Player/PlayerFSM/LandingTargetSelector.cs) using the vehicle footprint and the previous selection to keep a crowded landing ring readable.
2. [Track the moving roof](Assets/_Project/Scripts/Gameplay/Player/PlayerFSM/SlowMoJumpingState.cs) and validate its spawn generation during the dive. A pooled object may have been reused while the player was airborne.
3. [Award the catch](Assets/_Project/Scripts/Gameplay/Managers/CatchPayout.cs) after landing. The combo uses the time the target was locked, so the final animation cannot cost the player a valid streak.

## Performance on a phone

Measured on an iPhone 11 on battery, in a native build of 25 December 2026, played by hand for 14.5 minutes. [Method and full notes](Tests/Performance/FramePacing.md)

| Quality | Seconds in play | Average FPS | Slowest 2 s | GPU ms | CPU ms | Longest frame |
|---|---:|---:|---:|---:|---:|---:|
| HIGH, scale 1.0 | 358 | 60.0 | 59.5 | 9.8 | 4.1 | 33.6 ms |
| MEDIUM, scale 0.85 | 318 | 60.0 | 59.6 | 8.4 | 4.1 | 27.1 ms |

Loading and menu changes still have longer frames, up to 264 ms. Later content has not been measured again, and Android performance remains unverified.

An earlier [traffic benchmark](Tests/Performance/Perf42.md) recorded **149 → 97 draw calls** in the Windows Unity Editor at Mobile quality, 1076×605. The two 30-second drives had different traffic. Frame-time P95 was 17.81 → 18.06 ms. [WebGL and Editor captures](Tests/Performance/README.md)

## Gameplay

- Hold and drag to steer. Release to jump, then tap when a vehicle enters the landing ring.
- Tap a nearby eligible vehicle for a direct transfer. With Wingsuit, drag to aim and release to catch.
- Build Fever through hijacks and near misses. Steal the pickup truck that carries a skill, and the next jump is Bounce Rush, Wingsuit or Green Hook.
- Eight maps follow each other in one run, 1,500 m each. Every map ends with its own event, such as a fireworks truck that opens up for a jump, a supercar convoy or a race against another thief.
- Shake off a police pursuit by finishing its task and swiping into the exit. Stay out of the helicopter's red light.
- Hunt the special cars of each map to add them to the garage, then review crash photos after a run.

<table>
  <tr>
    <td align="center" width="33%"><img src="Docs/media/finale.gif" width="220" alt="A fireworks truck throws its load, then the runner jumps onto it"><br><b>Closing event</b><br>Blossom Street</td>
    <td align="center" width="33%"><img src="Docs/media/police-exit.gif" width="220" alt="The runner swipes into a side road and loses two police cars"><br><b>Police exit</b><br>Swipe into the turn</td>
    <td align="center" width="33%"><img src="Docs/media/lobby-chase.gif" width="220" alt="An officer spots Street Thief in the lobby and chases him off the screen"><br><b>Lobby</b><br>Street Thief gets caught</td>
  </tr>
</table>

### From a run on an iPhone

<table>
  <tr>
    <td align="center" width="25%"><img src="Docs/media/lobby.jpg" width="200" alt="Lobby with Skyfang Striker next to a blue roadster"></td>
    <td align="center" width="25%"><img src="Docs/media/iphone-wingsuit.jpg" width="200" alt="Skyfang glides over a snowy bridge and aims at a yellow car"></td>
    <td align="center" width="25%"><img src="Docs/media/iphone-helicopter.jpg" width="200" alt="A helicopter puts its red light on the player's car"></td>
    <td align="center" width="25%"><img src="Docs/media/iphone-results.jpg" width="200" alt="Results after 3,337 m with 28 hijacks"></td>
  </tr>
</table>

## Skins

Eight playable characters. Each one has its own set of moves through the rings of the Green Hook and plays short scenes in the lobby. Skyfang and Kitsune also change a skill in the run.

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

Run and ring animations are posed in Blender with scripts. [Pose files](Tools/Blender/run_moves)

## Source guide

- [Player states](Assets/_Project/Scripts/Gameplay/Player/PlayerFSM) handle transitions between riding and jumping.
- [TrafficSpawner](Assets/_Project/Scripts/Gameplay/Environment/TrafficSpawner.cs) owns the active vehicle list and the object pool lifecycle. [TrafficAvoidance](Assets/_Project/Scripts/Gameplay/Environment/TrafficAvoidance.cs) checks conflicts and escape lanes. [RoadSkills](Assets/_Project/Scripts/Gameplay/Environment/RoadSkills.cs) sends the truck that carries the next skill.
- [HighwayZoneDirector](Assets/_Project/Scripts/Gameplay/Environment/HighwayZoneDirector.cs) sets the order and mood of the maps. [StageFinale](Assets/_Project/Scripts/Gameplay/Environment/StageFinale.cs) runs their closing events from one table.
- [FirstDrive](Assets/_Project/Scripts/Gameplay/Environment/FirstDrive.cs) keeps the road safe while a new player learns to steer, jump and hijack. [HUDView.Tutorial](Assets/_Project/Scripts/UI/HUDView.Tutorial.cs) decides what the coach says, there and later when something new turns up.
- [ScoreManager](Assets/_Project/Scripts/Gameplay/Managers/ScoreManager.cs) tracks distance, combos and Fever, and owns payout and checkpoints. [RunMission](Assets/_Project/Scripts/Gameplay/Managers/RunMission.cs) consumes cumulative counters and signals completion once.
- [ShopView](Assets/_Project/Scripts/UI/ShopView.cs) submits a purchase or equip request. [JsonSaveService](Assets/_Project/Scripts/Systems/Save/JsonSaveService.cs) checks ownership and funds, saves the selection, then notifies traffic. A failed save rolls back the in-memory purchase.
- [Masthead](Assets/_Project/Scripts/UI/Masthead.cs) animates the logo at launch: the J is a hook that pulls the word into place. [CutInPresenter](Assets/_Project/Scripts/UI/CutInPresenter.cs) handles HUD timing independently of gameplay rewards.

## Run in Unity

1. Add the repository folder in Unity Hub and open it with Unity **6000.3.10f1**.
2. Wait for package resolution and the initial asset import.
3. Open [SampleScene](Assets/Scenes/SampleScene.unity), select a portrait Game view and press Play.

### Check mission rules

Run `dotnet run --project Tests/MissionChecks` with the .NET 8 SDK and runtime. The checks compile the same C# file used by Unity, covering all six objectives, tier caps, stale counters and duplicate completion after a revive.

## Third-party content

Models, audio, fonts and UI packs have separate usage terms. See the license files included alongside assets. Review redistribution permissions before sharing the raw project publicly.
