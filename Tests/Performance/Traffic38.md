# Distant traffic wheel batching

Unity 6000.3.10f1 Editor, D3D12, RTX 3050 Laptop, 1076×605. One 30-second drive per version with the [same harness](README.md). Traffic and distance vary. Both sessions logged an indexing exception from UnityEditor.Search. No device or WebGL measurements for this change.

| Drive | Draw calls | Batches | FPS | P99 ms | Editor allocated bytes/frame |
|---|---:|---:|---:|---:|---:|
| Original | 378 | 376 | 59.99 | 19.69 | 218440 |
| Wheel LOD | 282 | 280 | 60.00 | 18.79 | 222650 |

Average draw calls fell by 25.4% in this pair. No demonstrated FPS or memory gain. Seven serialized mesh assets add 782,026 bytes before packaging.

Cars more than 25 world units ahead use fixed wheels in one shared mesh per model with separate tyre and rim submeshes. Below 20 units the original wheels resume rotation. Rebuild after changing civilian wheel meshes or transforms via Hijack Highway > Bake distant traffic wheels.

To repeat the lifecycle check place Check38.cs under Assets/_Project/Scripts/Editor in a disposable copy and run Unity with -batchmode -quit -executeMethod Check38.Run. All seven prefabs passed near/far switching, hysteresis, hijack, stopped wreck and pool reset checks. This checks renderer state, not visual quality.

Raw samples in order

```
[HH36] drive size=1076x605 frames=1800 sec=30.006 fps=59.99 p50=16.64 p95=18.25 p99=19.69 max=34.62 over50=0 dist=816 gc0=4 draws=378 batches=376 tris=78596 renderSamples=1793 gcBytes=218440 gcPeak=333371 allocatedMiB=723
[HH36] drive size=1076x605 frames=1800 sec=30.002 fps=60.00 p50=16.68 p95=17.99 p99=18.79 max=29.70 over50=0 dist=810 gc0=3 draws=282 batches=280 tris=76311 renderSamples=1797 gcBytes=222650 gcPeak=312557 allocatedMiB=728
```
