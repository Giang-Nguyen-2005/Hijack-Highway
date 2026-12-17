# NPC obstacle scan

Unity 6000.3.10f1 Editor, D3D12, RTX 3050 Laptop, 1076×605. [30-second driving workload](README.md) on a disposable copy with the same vehicle and traffic scripts as the working tree. Each session used its own save. Timing and spawns vary.

## Scope

TrafficAvoidance now reads eligible positions once per scheduled obstacle scan. A reusable list and six 20 m sections cover the 95 m driver window and 19 m wreck lookahead. Driver order is preserved. Each car checks its section and the next. The worst case remains quadratic if all traffic occupies a single section. Oncoming collision logic remains separate because it can change vehicle state during its scan.

TrafficSpawner reuses position reads, reserves space for 32 entries in its live collections and uses TryGetComponent for optional tags and paint. The collections can still grow. No probe runs in production.

## Measurements

A temporary Stopwatch.GetTimestamp pair surrounded AvoidObstacles after its timer guard, including the index build. Times exclude skipped ticks and are in microseconds. A second optimized run added a defensive section bound and recorded the longest scan. FPS and GC counters cover the entire Editor frame.

| Drive | Scans | Mean cars | Median µs | P95 µs | FPS | GC0 | Frames >50 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| Original | 224 | 10.64 | 9.80 | 14.00 | 60.00 | 4 | 0 |
| Indexed | 223 | 10.87 | 5.70 | 10.10 | 59.71 | 3 | 2 |
| Indexed repeat | 223 | 9.95 | 5.50 | 8.80 | 59.99 | 3 | 0 |

The first optimized drive had two frames over 50 ms. Unity Search also reported an indexing exception during testing. The measurements do not establish a cause for those frames, an overall FPS improvement, or a reduction in player GC. Android and WebGL were not profiled.

## Decision checks

A separate .NET 10 harness compared the previous and final scan bodies using 10,000 seeded layouts of 48 vehicles, including section boundaries, wrecks and ineligible cars. Brake, yield and lane-change request counts matched per vehicle. The harness stubbed Unity objects, road hazards and lane availability. After warmup the final loop allocated zero managed bytes over 10,000 synthetic scans according to GC.GetAllocatedBytesForCurrentThread. This result applies only to the isolated loop.

## Editor samples

```
[HH36] drive size=1076x605 frames=1800 sec=30.000 fps=60.00 p50=16.67 p95=17.81 p99=18.92 max=26.50 over50=0 dist=769 gc0=4 draws=282 batches=280 tris=76460 renderSamples=1796 gcBytes=236798 gcPeak=1115203 allocatedMiB=727
[HH40] n=224 cars=10.64 avg_us=13.29 median_us=9.80 p95_us=14.00
[HH36] drive size=1076x605 frames=1792 sec=30.012 fps=59.71 p50=16.68 p95=17.91 p99=19.79 max=110.63 over50=2 dist=739 gc0=3 draws=281 batches=280 tris=75875 renderSamples=1783 gcBytes=231350 gcPeak=809316 allocatedMiB=757
[HH40] n=223 cars=10.87 avg_us=10.34 median_us=5.70 p95_us=10.10
[HH36] drive size=1076x605 frames=1800 sec=30.007 fps=59.99 p50=16.66 p95=18.02 p99=18.95 max=27.68 over50=0 dist=736 gc0=3 draws=268 batches=266 tris=74234 renderSamples=1796 gcBytes=220564 gcPeak=315265 allocatedMiB=728
[HH40] n=223 cars=9.95 avg_us=9.95 median_us=5.50 p95_us=8.80 max_us=856.20
```
