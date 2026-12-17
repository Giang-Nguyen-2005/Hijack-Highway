using System;

namespace HijackHighway.Gameplay.Managers
{
    // The order is part of progression: existing saves store a completion count.
    internal enum MissionMetric { Hijacks, NearMisses, Distance, PerfectCatches, BestChain, AirSeconds }

    /// A single contract persists through pauses and revives. No scene or save dependencies.
    internal sealed class RunMission
    {
        private const int CycleLength = 6;
        private const int MaxTier = 6;
        private readonly MissionMetric metric;
        internal int Target { get; }
        internal int Reward { get; }
        internal string Description { get; }
        internal int Progress { get; private set; }
        internal bool Complete => Progress >= Target;

        internal RunMission(int completed)
        {
            completed = Math.Max(0, completed);
            metric = (MissionMetric)(completed % CycleLength);
            int tier = Math.Min(MaxTier, 1 + completed / CycleLength);
            switch (metric)
            {
                case MissionMetric.Hijacks:
                    Target = 4 + tier * 2;
                    Reward = 40 + tier * 15;
                    Description = $"HIJACK {Target} CARS IN 1 RUN";
                    break;
                case MissionMetric.NearMisses:
                    Target = 3 + tier * 2;
                    Reward = 45 + tier * 15;
                    Description = $"SCORE {Target} NEAR MISSES";
                    break;
                case MissionMetric.Distance:
                    Target = 200 + tier * 100;
                    Reward = 50 + tier * 20;
                    Description = $"SURVIVE {Target}m";
                    break;
                case MissionMetric.PerfectCatches:
                    Target = 1 + tier / 2;
                    Reward = 50 + tier * 10;
                    Description = Target == 1 ? "LAND 1 PERFECT HIJACK" : $"LAND {Target} PERFECT HIJACKS";
                    break;
                case MissionMetric.BestChain:
                    Target = 2 + tier / 2;
                    Reward = 45 + tier * 10;
                    Description = $"REACH A {Target} CAR CHAIN";
                    break;
                case MissionMetric.AirSeconds:
                    Target = 2 + tier;
                    Reward = 40 + tier * 10;
                    Description = $"GET {Target}s AIR TIME";
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(completed));
            }
        }

        // True only for the report that crosses the threshold. Values are totals, not deltas.
        internal bool Report(MissionMetric reported, int total)
        {
            if (Complete || reported != metric) return false;
            Progress = Math.Max(Progress, total);
            return Complete;
        }
    }
}
