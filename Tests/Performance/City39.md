# City rendering | forward blocks

[HighwayScenery](../../Assets/_Project/Scripts/Gameplay/Environment/HighwayScenery.cs) retains nine independent 20 m meshes. On straight roads up to two cached 60 m groups replace complete sets of three forward sections. Each uses the same opaque, single-pass palette material. The two trailing sections remain independent. Junctions switch back to individual blocks so the original turn and seam logic still controls the road. No change to view distance, materials, shader, texture resolution or prop density.

## What changed in the frame

For 1,801 frames, the same camera was evaluated against both the original section bounds and the active grouped bounds. Average visible street groups fell from 7.724 to 4.49 (about 42% fewer). Estimated street triangles rose from 11,774 to 12,004 (+1.95%). The first two Editor runs below were separate from this paired check.

The street counts use main-camera frustum tests on renderer bounds and submesh index counts. They estimate opaque street submissions, excluding vehicles, shadow pools, ambient effects and the bank. They do not measure GPU milliseconds. Batching costs two additional mesh buffers and occasional combine work. Larger bounds may submit geometry just outside the frustum.

## Editor runs

[Driving workload](README.md), Unity 6000.3.10f1, Windows D3D12, 1076×605, 30 seconds per drive. Baseline and optimized runs covered different distances with different traffic. Total draw counts from ProfilerRecorder are contextual. The full difference cannot be attributed to scenery. Unity Search logged an indexing exception. WebGL and phones were not measured.

| Version | Distance | Total draws | Street estimate | FPS | P95 ms | GC bytes/frame including Editor |
|---|---:|---:|---:|---:|---:|---:|
| Baseline | 781 | 291 | 7.80 | 60 | 17.71 | 244233 |
| Optimized | 743 | 266 | 4.54 | 60 | 17.58 | 259547 |

## Geometry check

In a disposable project copy put [VerifyCity39.cs](VerifyCity39.cs) directly in Assets so it compiles in the gameplay assembly. Run Unity with a graphics device and `-batchmode -quit -executeMethod VerifyCity39.Run`.

Across five districts, 370 groups and 3,166,896 vertex comparisons passed. The check covers positions within 0.001 world units, byte colors including shader modes, triangle order, one copy per block and return to independent renderers for junctions. The check flags shader mode 16 because that mode clips in block-local space. It does not verify pixels, animation playback or a full turn visually.

## Raw captures

```
[HH36] drive size=1076x605 frames=1800 sec=30.001 fps=60.00 p50=16.67 p95=17.71 p99=18.65 max=26.81 over50=0 dist=781 gc0=4 draws=291 batches=290 tris=77424 renderSamples=1797 gcBytes=244233 gcPeak=333375 allocatedMiB=728
[HH39] frames=1800 blocks=7.80 tris=12074
[HH36] drive size=1076x605 frames=1801 sec=30.017 fps=60.00 p50=16.67 p95=17.58 p99=18.25 max=26.16 over50=0 dist=743 gc0=4 draws=266 batches=265 tris=74858 renderSamples=1799 gcBytes=259547 gcPeak=333371 allocatedMiB=728
[HH39] frames=1801 blocks=4.54 tris=12302
[HH36] drive size=1076x605 frames=1801 sec=30.016 fps=60.00 p50=16.67 p95=17.69 p99=18.72 max=27.29 over50=0 dist=743 gc0=4 draws=270 batches=269 tris=74989 renderSamples=1798 gcBytes=242960 gcPeak=333949 allocatedMiB=728
[HH39] singles=7.724 singleTris=11774 frames=1801 blocks=4.49 tris=12004
[City39] PASS groups=370 vertices=3166896
```
