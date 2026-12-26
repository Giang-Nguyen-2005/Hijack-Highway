# Hijack Highway performance capture

17 Dec 2026 · Unity 6000.3.10f1 · Windows · Core i5-12450HX · GeForce RTX 3050 Laptop 6 GB · target 60 FPS

## Frame pacing

| Environment | Scene | FPS | Median ms | P95 ms | P99 ms | Worst ms | Frames over 50 ms |
|---|---|---:|---:|---:|---:|---:|---:|
| WebGL 1 | Lobby | 51.11 | 20 | 22 | 26 | 29 | 0 |
| WebGL 1 | Drive | 50.62 | 20 | 23 | 28 | 252 | 1 |
| WebGL 2 | Lobby | 50.67 | 21 | 22 | 24 | 26 | 0 |
| WebGL 2 | Drive | 50.69 | 20 | 22 | 27 | 198 | 1 |
| Editor | Lobby | 57.07 | 16.67 | 19.64 | 49.69 | 170.08 | 3 |
| Editor | Drive | 59.99 | 16.67 | 17.74 | 18.53 | 30.21 | 0 |

Both WebGL drives missed the 16.67 ms frame budget at the median and each had one hitch above 190 ms. Capture a browser performance trace around the hitch before attributing it to GC or rendering.

Chrome 159 headless used hardware ANGLE D3D11 at 720×1280 with a fresh profile per run. The local WebGL build used release settings with compression disabled. Editor Play Mode used D3D12 at 1076×605 landscape. Aspect ratio, rendering workload and runtime differ. These measurements cannot establish phone performance.

Editor driving averaged 386 draw calls, 385 batches and 77,219 triangles across 1,798 nonzero render samples. The frame allocation counter averaged 253,705 bytes with four generation-0 collection count increments. These values can include editor activity. Attribute allocations with Profiler call stacks before changing gameplay code. WebGL draw and allocation counters were unavailable. Ignore sentinel values and WebGL gc0 in [raw samples](samples.txt).

## Workload

After 6 seconds of startup, record 6 seconds in the lobby. Start the run directly, allow 4 seconds of warmup and record 30 seconds of straight driving. The probe seeds Unity random in Start, skips the tutorial via a separate save, refreshes temporary invulnerability and refills below 55% fuel. Timing can still change spawns. This excludes player-driven combos and crash photography. FPS uses elapsed wall time between Update calls. Percentiles use nearest rank and include stalls.

Chrome reported unsupported CoreCopy, StencilDitherMaskSeed and HDRDebugView shaders and unavailable orientation lock. Visual correctness was not checked. Unity Search raised an indexing exception in the Editor session. No causal link to frame spikes was established.

## Repeat on Windows

Use a fresh disposable copy only. The probe automates gameplay and exits the Editor. Never publish this build.

1. Copy Assets, Packages and ProjectSettings into an empty folder named Project. Place runner.cjs beside Project.
2. In the copy, put HighwayProbe.cs in Assets and HHBenchEditor.cs in Assets/_Project/Scripts/Editor. In Assets/_Project/Scripts/Systems/Save/JsonSaveService.cs replace save_data.json with a unique benchmark filename and change `public bool tutorialCompleted;` to `public bool tutorialCompleted = true;`.
3. From the parent directory run the following in PowerShell with Unity WebGL support, Chrome and Node installed. Wait for each process to exit. Use a fresh log name for each browser pass.

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.10f1\Editor\Unity.exe'
& $unity -projectPath "$PWD\Project" -buildTarget WebGL -batchmode -quit -executeMethod HHBenchEditor.Build -logFile "$PWD\build.log" | Out-Null
node runner.cjs Web36 chrome1
node runner.cjs Web36 chrome2
& $unity -projectPath "$PWD\Project" -buildTarget WebGL -executeMethod HHBenchEditor.Play -logFile "$PWD\play.log" | Out-Null
Select-String -Path chrome1.log,chrome2.log,play.log -SimpleMatch '[HH36]'
```

Check that drive distance increased and DONE was logged. The runner creates isolated hh36-chrome-* profile folders in the parent directory. Keep them outside the repository.


[Follow-up measurements and rendering changes](FramePacing.md)

[Package 42: draw calls, GC and memory targets](Perf42.md)

[Skyfang: shark skill cost, first-use hitch and download size](Skyfang.md)

[Phone: frame rate, hitches, heat and memory sent over Wi-Fi while someone plays](Phone.md)
