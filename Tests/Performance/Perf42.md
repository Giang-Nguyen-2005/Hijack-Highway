# Package 42 | Draw calls, GC and memory targets

18 Dec 2026 · Unity 6000.3.10f1 · Windows · Core i5-12450HX · RTX 3050 Laptop · D3D12. No phone or WebGL measurements in this package.

## Targets

| Metric | Target for a mobile/WebGL runner | Before | After | Status |
|---|---|---:|---:|---|
| Draw calls, Mobile tier (WebGL, Android) | under 150, ideally about 100 | 149 | **97** | met |
| SetPass calls, Mobile tier | under 40 | 40 | 39 | met |
| GC allocated per gameplay frame, player build | near 0 | median 0–24 B, mean 81–115 B | median 24 B, mean 91–117 B | already met |
| GC collections in a 30 s drive, player build | 0 | 0 | 0 | already met |
| Frame time P95 | at the 60 FPS cap (16.7 ms) | 17.01–17.03 ms | 16.92–16.96 ms | at cap on this PC |
| Texture memory, player build | under 150 MB | 163.5 MiB | 163.5 MiB | not met, see below |

The game caps at 60 FPS, so P95 cannot fall below about 16.7 ms. On a phone, the useful target is P95 within the cap and no frames over 50 ms. Only a device run can show that.

## What changed

[BaseVehicle](../../Assets/_Project/Scripts/Gameplay/Vehicles/BaseVehicle.cs) already swapped the wheels of traffic more than 25 units ahead for one baked mesh. The body still used six Simple Lit submeshes, so each distant car cost eight draws. Now each distant car uses one draw.

[TrafficFarBaker](../../Assets/_Project/Scripts/Editor/TrafficFarBaker.cs) merges body and wheels of each civilian model into one submesh. The baker stores each flat material colour in a 13×1 palette texture. A second texture stores specular colour and smoothness. The shared material is still Simple Lit with the specular map path, so lighting, shadows, fog and depth passes are unchanged. Near cars, hijacked cars, wrecks and cars with a property block (wreck or gold paint) keep their original renderers. Rerun Hijack Highway > Bake distant traffic bodies after changing traffic models or their materials.

Check: [VerifyFar42](VerifyFar42.cs) renders all seven models with original and baked renderers. The mean absolute difference per channel on covered pixels was 0.011–0.134 out of 255. [Check42](Check42.cs) passed for all seven prefabs. It covers distance switching, hysteresis, property blocks, swapped materials, hijack, wreck and pool reset. A material swap while the car is already distant is not detected until the car comes near again. No current code swaps traffic body materials at runtime.

## Measurements

One 30-second drive per row with the [HH36 workload](README.md), [HighwayProbe42](HighwayProbe42.cs) and [HHAlloc42Editor](HHAlloc42Editor.cs). Editor rows used WebGL as the active build target, because the Mobile quality level is excluded on Standalone. The Windows player always uses the PC tier. Baseline rows used the same disposable copy with the baked assets removed. Traffic and distance vary between runs.

| Run | Draws | Batches | SetPass | Tris | P95 ms | P99 ms | GC0 | Distance |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Editor Mobile, before | 149 | 147 | 40 | 38,447 | 17.81 | 18.61 | 4 | 819 |
| Editor Mobile, after | 97 | 94 | 39 | 36,790 | 18.06 | 20.44 | 3 | 740 |
| Editor PC, before | 243 | 241 | 52 | 73,511 | 17.86 | 18.44 | 3 | 749 |
| Editor PC, after | 160 | 158 | 53 | 75,041 | 17.83 | 18.43 | 3 | 805 |
| Player PC 540×960, before | 255 / 250 | 253 / 248 | 53 / 53 | 78,274 / 75,869 | 17.03 / 17.01 | 18.84 / 17.20 | 0 / 0 | 670 / 746 |
| Player PC 540×960, after | 181 / 156 | 179 / 153 | 55 / 52 | 82,200 / 76,546 | 16.92 / 16.96 | 17.13 / 17.11 | 0 / 0 | 852 / 806 |

Draw calls fell by 35% on the Mobile tier and 34% on the PC tier in the Editor. No FPS gain is visible on this laptop because every run already holds the cap. The change reduces CPU submission and driver work. Benefit on phones and WebGL is expected but unmeasured.

The first baseline player drive stalled for 14.7 s. Earlier exploratory player runs of both versions stalled for 2.5–4.8 s. The probe does not identify a cause. Window focus or the OS may be involved. The stalls are not attributed to either version.

## GC is an Editor artifact

The ~200 KB/frame seen in earlier reports comes from the Editor. With the Profiler limited to the player loop and allocation call stacks enabled, the game allocated about 0.2 KB/frame during a drive. Allocations came from score text updates, TMP mesh resizes and pool growth when traffic first spawns. The development player measured a median of 24 B/frame and zero collections in each 30-second drive. No GC change was made.

## Texture memory

The player reports 163.5 MiB during a drive and 204.9 MiB in the lobby (PC tier). The 40 largest textures hold 105 MiB.

- 31 MiB are render targets: 2048 shadow map, SSAO, normals, depth and colour. The Mobile tier uses a 1024 shadow map and no SSAO, saving about 15 MiB. This is an estimate; WebGL texture memory was not measured.
- 22.5 MiB are 15 cut-in layers at 1024×342, stored as RGBA32. 342 is not a multiple of 4, so block compression falls back to uncompressed. [CutInPresenter](../../Assets/_Project/Scripts/UI/CutInPresenter.cs) preloads them on purpose to avoid a hitch at the first cut-in.
- 34 MiB are other RGBA32 textures. StreetPrint Paper and Stickers are 1254×1254. CrashExplosion, FeverAura and Shockwave flipbooks have compression set to None.

Update 24 Dec 2026: the cut-ins, StreetPrint sheets, PaperRing and HighwayV1 flipbooks are now compressed, see [Skyfang](Skyfang.md). The figures above are from before that change.

Reaching 150 MB requires compressing or resizing these images. That trades some sharpness for memory, so it was left for a visual decision. Recommended order: resize cut-in layers to 1024×344 and StreetPrint sheets to 1256×1256, enable normal-quality compression for WebGL and Android, then compare the comic UI and flipbooks on a device.

## Repeat

1. Make a disposable copy as in the [original setup](README.md). Patch the save file the same way. Put HighwayProbe42.cs in Assets as HighwayProbe.cs (instead of the HH36 probe) and HHAlloc42Editor.cs in Assets/_Project/Scripts/Editor.
2. Editor drive: set `$env:HH42_TIER='mobile'` or `'pc'`, then run Unity with `-buildTarget WebGL -executeMethod HHAlloc42Editor.Play`. `HHAlloc42Editor.Profile` adds the allocation breakdown and writes alloc42.txt next to the project. Profiler overhead affects its timings.
3. Player: run `-buildTarget Win64 -batchmode -quit -executeMethod HHAlloc42Editor.BuildWin`, then `Win42/HH42.exe -screen-fullscreen 0 -screen-width 540 -screen-height 960 -logFile run.log`. Set `$env:HH42_CENSUS='1'` for a renderer and texture census at 15 s. The census causes a hitch, so do not use it in timing runs.

[Raw samples](samples42.txt)
