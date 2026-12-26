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
        internal MissionMetric Metric => metric;
        internal bool FirstSet { get; }
        internal int Target { get; }
        internal int Reward { get; }
        internal string Description { get; }
        internal int Progress { get; private set; }
        internal bool Complete => Progress >= Target;

        internal RunMission(int completed)
        {
            completed = Math.Max(0, completed);
            FirstSet = completed < CycleLength;
            metric = (MissionMetric)(completed % CycleLength);
            int tier = Math.Min(MaxTier, 1 + completed / CycleLength);
            switch (metric)
            {
                case MissionMetric.Hijacks:
                    Target = tier == 1 ? 3 : 4 + tier * 2;
                    Reward = 40 + tier * 15;
                    Description = $"HIJACK {Target} CARS IN ONE RUN";
                    break;
                case MissionMetric.NearMisses:
                    Target = tier == 1 ? 1 : 3 + tier * 2;
                    Reward = 45 + tier * 15;
                    Description = Target == 1 ? "PULL OFF A NEAR MISS" : $"PULL OFF {Target} NEAR MISSES";
                    break;
                case MissionMetric.Distance:
                    Target = tier == 1 ? 200 : 200 + tier * 100;
                    Reward = 50 + tier * 20;
                    Description = $"DRIVE {Target} M IN ONE RUN";
                    break;
                case MissionMetric.PerfectCatches:
                    Target = 1 + tier / 2;
                    Reward = 50 + tier * 10;
                    Description = Target == 1 ? "LAND A PERFECT HIJACK" : $"LAND {Target} PERFECT HIJACKS";
                    break;
                case MissionMetric.BestChain:
                    Target = 2 + tier / 2;
                    Reward = 45 + tier * 10;
                    Description = $"CHAIN {Target} HIJACKS IN A ROW";
                    break;
                case MissionMetric.AirSeconds:
                    Target = tier == 1 ? 2 : 2 + tier;
                    Reward = 40 + tier * 10 + 400; // Sixth contract closes the set.
                    Description = $"SPEND {Target} SECONDS IN THE AIR";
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
