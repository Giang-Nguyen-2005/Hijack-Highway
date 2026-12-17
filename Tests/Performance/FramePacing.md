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

## Diagnosis and changes

- In a separate instrumented baseline, a WebGL getProgramParameter call took about 285 ms during a 333 ms browser animation interval around 16.5 seconds into the run. Active uniforms included metallic, smoothness and main light shadow parameters. This implicates a lit shader program check, without identifying a specific traffic prefab.
- On WebGL, submit a zero-area triangle with the URP Lit material at startup. This gives the renderer an opportunity to prepare that pass before it appears on the road. The cost may move to startup, which the driving test excludes.
- Procedural coins share one dynamic mesh and reusable vertex, normal and index lists. Pooling, magnet logic, pickup radius and custom coin prefab rendering are unchanged. The tradeoff is CPU work to transform vertices and coarser culling.
- In separate runs with `--draws`, WebGL draw calls averaged 202 before and 189 after (about 6.4% fewer). This proxy includes the four-second driving warmup and counts animation intervals with draws. Traffic varies by run. It is not the Unity batch counter.

## Editor check

At 1076×605, the final 30 s drive averaged 59.93 FPS, 350 draws and 230,078 allocated bytes/frame versus 59.99 FPS, 386 draws and 253,705 bytes/frame. GC count stayed at four. P99 increased from 18.53 to 21.59 ms and max from 30.21 to 42.34 ms. Unity Search again logged an indexing exception. Editor-wide allocations and varying traffic prevent attributing these differences to a single change.

The [patrol siren](../../Assets/_Project/Scripts/Gameplay/Environment/Patrol.cs) generates 44,100 mono samples. On native platforms its temporary array now holds 4,410 floats (17,640 bytes of payload versus 176,400) and reuses them across ten writes. The Editor run included chunked writes. WebGL measurements preceded the siren refactor. WebGL keeps a single full-buffer write for [audio compatibility](https://docs.unity3d.com/es/current/Manual/webgl-audio.html). No listening test or visual review was performed.

The follow-up browser runner adds an animation interval observer to the original harness. Use fresh profiles and the same machine. The two changes were measured together. Results do not establish a 60 FPS target, Android performance, or an improvement in startup time.

