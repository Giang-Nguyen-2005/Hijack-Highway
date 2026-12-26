# Hijack Highway | Engineering walkthrough

**The player taps a car before a combo expires. What if that car disappears before landing?** The game records the timing at lock, checks the car again while diving, and awards the catch only after a successful landing.

[Run the project](README.md) · [Player state machine](Assets/_Project/Scripts/Gameplay/Player/PlayerFSM) · [Mission checks](Tests/MissionChecks) · [Benchmark protocol](Tests/Performance/README.md)

## One manual catch

```mermaid
sequenceDiagram
    participant Input as MobileInputService
    participant FSM as Player FSM
    participant Ring as LandingTargetSelector
    participant Score as ScoreManager
    participant Player as PlayerController
    participant Views as HUD, effects, audio and skill icons
    Input->>FSM: Release while riding
    FSM->>FSM: Exit Riding, enter Jumping
    loop While gliding
        FSM->>Ring: Find candidate using current ring and recent target
        Ring-->>FSM: Eligible vehicle or none
    end
    Input->>FSM: Tap to catch
    FSM->>Score: LockCatch
    Score-->>FSM: CatchLock with combo, streak, stunt and time
    FSM->>FSM: Keep vehicle reference and SpawnVersion
    alt Target disappears, changes generation or becomes invalid
        FSM->>Player: Transition to Falling
    else Same target at touchdown
        FSM->>Player: LandCatch with lock and airtime
        Player->>Player: Set vehicle and enter Riding
        Player->>Score: RecordCatch
        Score->>Score: Calculate payout, apply multiplier, update missions
        Player-->>Views: OnCatchLanded
    end
```

This diagram follows a regular jump. Direct taps, Wingsuit releases and automatic Rush hops have distinct input or scoring rules.

## Code tour

| Open | What to inspect |
|---|---|
| [GameSessionManager](Assets/_Project/Scripts/Core/GameSessionManager.cs) | Pause clears queued input and preserves the time scale and physics step for resume. |
| [PlayerController](Assets/_Project/Scripts/Gameplay/Player/PlayerController.cs) | Failure classification runs before the old state clears its references. The controller dispatches state updates and landing events. |
| [RidingState](Assets/_Project/Scripts/Gameplay/Player/PlayerFSM/RidingState.cs) | A short input buffer bridges the end of landing cooldown. A queued tap retains the selected vehicle generation. |
| [Jump](Assets/_Project/Scripts/Gameplay/Player/PlayerFSM/SlowMoJumpingState.cs) · [Grapple](Assets/_Project/Scripts/Gameplay/Player/PlayerFSM/SlowMoJumpingState.Grapple.cs) | Two files implement one state. The grapple handles the anchor, release, bonus route and final glide. Both flows share the dive and landing path. |
| [LandingTargetSelector](Assets/_Project/Scripts/Gameplay/Player/PlayerFSM/LandingTargetSelector.cs) | A reusable 24-collider query followed by XZ bounds checks. The nearest edge determines eligibility. Lane alignment, longitudinal distance and recent selection affect rank. A full buffer can omit candidates. |
| [CatchLock and CatchFeedback](Assets/_Project/Scripts/Gameplay/Player/CatchFeedback.cs) · [CatchPayout](Assets/_Project/Scripts/Gameplay/Managers/CatchPayout.cs) | A lock captures intent. A payout calculates coins and Fever. Feedback describes the completed transfer. These values have distinct lifetimes. |
| [ScoreManager](Assets/_Project/Scripts/Gameplay/Managers/ScoreManager.cs) · [RunMission](Assets/_Project/Scripts/Gameplay/Managers/RunMission.cs) | The manager owns the 4.5-second game-time chain, reward application and checkpoints. A mission accepts cumulative progress for its metric and completes once. |
| [ObjectPooler](Assets/_Project/Scripts/Systems/Pool/ObjectPooler.cs) · [TrafficSpawner](Assets/_Project/Scripts/Gameplay/Environment/TrafficSpawner.cs) | Per-prefab queues reuse instances. A car's identity for a delayed action includes its spawn generation. |
| [TrafficAvoidance](Assets/_Project/Scripts/Gameplay/Environment/TrafficAvoidance.cs) | Road cells limit candidate comparisons for forward obstacle avoidance. Crowded cells still cost more. Other scans have different scopes. |
| [JsonSaveService](Assets/_Project/Scripts/Systems/Save/JsonSaveService.cs) | CommitSelection rolls back a failed purchase in memory. SaveAll checks the pending file and rotates a backup. Local files remain user-controlled. |
| [HUD](Assets/_Project/Scripts/UI/HUDView.cs) · [First-run tutorial](Assets/_Project/Scripts/UI/HUDView.Tutorial.cs) | One Unity component owns the event lifecycle. A partial file groups the gesture prompts and focus timing. |

## Three cases for a reviewer

1. **Last-moment catch.** Lock at 4.45 seconds and land after 4.5. The existing chain should continue. Lock at or after 4.5 seconds and a new chain starts. A failed dive pays nothing.
2. **Pool reuse.** If a selected car is returned and rented again during a dive, the same object has a different SpawnVersion. The player must not teleport to its new location.
3. **Revive.** Compare career counters and coins before pausing, after a revive and after the final crash. Checkpoints pay positive deltas and count a run once. A revive does not reset completed objectives.

## Performance evidence

[The historical traffic experiment](Tests/Performance/Perf42.md) measured 149 → 97 draw calls in the Windows Editor using the Mobile quality tier. The player build and Editor are separate measurement environments. [Raw samples](Tests/Performance/samples42.txt) include both. That comparison predates the latest gameplay changes.

A later Windows development-player probe returned zero valid rendering samples. Its draw counter is unavailable. The straight-drive probe also skips tutorial, manual combos and crash-photo capture. A device profile and a visual comparison of near/far traffic remain open.

## Scope

This is an in-development portfolio project. The architecture above describes source behavior. The review cases are proposed checks. The presence of an ad adapter or a mock reward flow does not establish live ad integration.
