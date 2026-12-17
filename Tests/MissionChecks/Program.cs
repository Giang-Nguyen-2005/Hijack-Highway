using System;
using HijackHighway.Gameplay.Managers;

var cases = new (MissionMetric metric, int firstTarget, int firstReward, int maxTarget, int maxReward)[]
{
    (MissionMetric.Hijacks, 6, 55, 16, 130),
    (MissionMetric.NearMisses, 5, 60, 15, 135),
    (MissionMetric.Distance, 300, 70, 800, 170),
    (MissionMetric.PerfectCatches, 1, 60, 4, 110),
    (MissionMetric.BestChain, 2, 55, 5, 105),
    (MissionMetric.AirSeconds, 3, 50, 8, 100)
};

int checkedContracts = 0;
foreach (int cycle in new[] { 0, 1, 2, 3, 4, 5, 6, 1000 })
{
    for (int slot = 0; slot < cases.Length; slot++)
    {
        var rule = cases[slot];
        int index = cycle * cases.Length + slot;
        var mission = new RunMission(index);
        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"Contract {index} ({rule.metric}): {reason}");
        }
        if (cycle == 0)
            Check(mission.Target == rule.firstTarget && mission.Reward == rule.firstReward, "starter balance");
        if (cycle >= 5)
            Check(mission.Target == rule.maxTarget && mission.Reward == rule.maxReward, "tier cap");

        var other = cases[(slot + 1) % cases.Length].metric;
        Check(!mission.Report(other, int.MaxValue) && mission.Progress == 0, "unrelated event");
        Check(!mission.Report(rule.metric, mission.Target - 1), "premature completion");
        Check(!mission.Report(rule.metric, 0) && mission.Progress == mission.Target - 1, "progress regressed");
        Check(mission.Report(rule.metric, mission.Target) && mission.Complete, "threshold missed");
        Check(!mission.Report(rule.metric, mission.Target + 1), "duplicate payout after revive");
        Check(new RunMission(index).Report(rule.metric, mission.Target + 1), "overshoot missed");
        checkedContracts++;
    }
}
Console.WriteLine($"Passed {checkedContracts} mission scenarios.");
