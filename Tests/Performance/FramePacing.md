# Frame pacing and coin rendering

The original build hit a 270 ms frame when replayed after the two optimized runs. The longest frame in each optimized run was 47 ms. Average throughput remained around 50 FPS.

| WebGL drive, 720×1280 | FPS | P95 ms | P99 ms | Max ms | Frames above 50 ms | Distance |
|---|---:|---:|---:|---:|---:|---:|
| Original A | 50.62 | 23 | 28 | 252 | 1 | 765 |
| Original B | 50.69 | 22 | 27 | 198 | 1 | 785 |
| Optimized A | 50.56 | 23 | 28 | 47 | 0 | 737 |
| Optimized B | 50.70 | 23 | 28 | 47 | 0 | 785 |
| Original, same-session replay | 50.15 | 23 | 28 | 270 | 1 | 773 |

[Original test setup](README.md) · [Follow-up samples](samples37.txt) · [Implementation](../../Assets/_Project/Scripts/Gameplay/Environment/HighwayPropSpawner.cs)

## iPhone 11, native app, 25 December 2026

Recorded over Wi-Fi with the kit in [Phone.md](Phone.md): iPhone 11 (A13, iOS 26.2.1, 828×1792), test build of the same day, 14.5 minutes on battery, played by hand. Three runs of 11,249 m, 8,631 m and 875 m.

| While playing | Seconds | FPS | Slowest 2 s | GPU ms (highest) | CPU ms (highest) | Frames above 20 ms | Longest frame |
|---|---:|---:|---:|---:|---:|---:|---:|
| HIGH, scale 1.0 | 358 | 60.0 | 59.5 | 9.8 (10.6) | 4.1 (4.6) | 35 of 20,592 | 33.6 ms |
| MEDIUM, scale 0.85 | 318 | 60.0 | 59.6 | 8.4 (8.9) | 4.1 (4.4) | 24 of 18,276 | 27.1 ms |

- No frame in play took more than 34 ms. Hook, bounce, wings and police exits are in there. The shark skill was only used on MEDIUM (28 seconds, longest frame 27 ms).
- The ten frames above 45 ms are all outside play: app start 233 ms, back to the lobby 150 and 183 ms, opening things in the lobby 45 to 136 ms, the first intro panel 61 ms, one frame of 264 ms on the game over page.
- Heat stayed at level 1 of 3 (fair) from the first to the last minute. Battery went from 75% to 70% in 7.9 minutes. Memory grew from 372 to 441 MB, with 1.6 GB left for the app.
- LOW was only on for two seconds while the setting was cycled. A phone below 4 GB used to start on LOW, which caps the game at 30 FPS and drops the shadows. iPhones above 2.5 GB now start on MEDIUM. HIGH stays a choice, since newer iPhones have up to twice the pixels and were not measured.

## Diagnosis and changes

- In a separate instrumented baseline, a WebGL getProgramParameter call took about 285 ms during a 333 ms browser animation interval around 16.5 seconds into the run. Active uniforms included metallic, smoothness and main light shadow parameters. This implicates a lit shader program check, without identifying a specific traffic prefab.
- On WebGL, submit a zero-area triangle with the URP Lit material at startup. This gives the renderer an opportunity to prepare that pass before it appears on the road. The cost may move to startup, which the driving test excludes.
- Procedural coins share one dynamic mesh and reusable vertex, normal and index lists. Pooling, magnet logic, pickup radius and custom coin prefab rendering are unchanged. The tradeoff is CPU work to transform vertices and coarser culling.
- In separate runs with `--draws`, WebGL draw calls averaged 202 before and 189 after (about 6.4% fewer). This proxy includes the four-second driving warmup and counts animation intervals with draws. Traffic varies by run. It is not the Unity batch counter.

## Editor check

At 1076×605, the final 30 s drive averaged 59.93 FPS, 350 draws and 230,078 allocated bytes/frame versus 59.99 FPS, 386 draws and 253,705 bytes/frame. GC count stayed at four. P99 increased from 18.53 to 21.59 ms and max from 30.21 to 42.34 ms. Unity Search again logged an indexing exception. Editor-wide allocations and varying traffic prevent attributing these differences to a single change.

The [patrol siren](../../Assets/_Project/Scripts/Gameplay/Environment/Patrol.cs) generates 44,100 mono samples. On native platforms its temporary array now holds 4,410 floats (17,640 bytes of payload versus 176,400) and reuses them across ten writes. The Editor run included chunked writes. WebGL measurements preceded the siren refactor. WebGL keeps a single full-buffer write for [audio compatibility](https://docs.unity3d.com/es/current/Manual/webgl-audio.html). No listening test or visual review was performed.

The follow-up browser runner adds an animation interval observer to the original harness. Use fresh profiles and the same machine. The two changes were measured together. Results do not establish a 60 FPS target, Android performance, or an improvement in startup time.

