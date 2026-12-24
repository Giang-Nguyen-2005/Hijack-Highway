using System;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Systems.Save;

var cases = new (MissionMetric metric, int firstTarget, int firstReward, int maxTarget, int maxReward)[]
{
    (MissionMetric.Hijacks, 3, 55, 16, 130),
    (MissionMetric.NearMisses, 1, 60, 15, 135),
    (MissionMetric.Distance, 200, 70, 800, 170),
    (MissionMetric.PerfectCatches, 1, 60, 4, 110),
    (MissionMetric.BestChain, 2, 55, 5, 105),
    (MissionMetric.AirSeconds, 2, 450, 8, 500)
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

static void Require(bool condition, string reason)
{
    if (!condition) throw new InvalidOperationException(reason);
}

static void CheckProfile()
{
    int cash = 50, level = 1;
    Require(!ProfileRules.BuyLevel(ref cash, ref level, 2, 35, () => false), "write rejected");
    Require(cash == 50 && level == 1, "purchase rollback");
    Require(ProfileRules.BuyLevel(ref cash, ref level, 2, 35, () => true), "buy after retry");
    Require(cash == 15 && level == 2, "duplicate expense");
    int legacy = 3;
    Require(ProfileRules.RefundLegacyJump(ref cash, ref legacy), "missing refund");
    Require(!ProfileRules.RefundLegacyJump(ref cash, ref legacy) && cash == 2115 && legacy == 0,
        "repeat migration changed balance");
}

static void CheckRevive()
{
    var ledger = new RunLedger();
    int wallet = 50, runs = 0;
    int[] daily = new int[6], career = new int[6], totals = { 200, 2, 0, 1, 300, 0 };
    for (int pause = 0; pause < 2; pause++)
    {
        Require(ledger.AwardRecord(false, 200, 100) == 0, "bonus on pause");
        ledger.Apply(false, 10, totals, daily, career, ref wallet, ref runs);
    }
    Require(wallet == 60 && runs == 0 && daily[0] == 200, "double pause");
    int coins = 10 + ledger.AwardRecord(true, 200, 100);
    Require(coins == 40, "first record");
    ledger.Apply(true, coins, totals, daily, career, ref wallet, ref runs);
    ledger.Apply(true, coins * 2, totals, daily, career, ref wallet, ref runs);
    totals[0] = 190;
    ledger.Apply(false, 80, totals, daily, career, ref wallet, ref runs);
    totals[0] = 270;
    Require(ledger.AwardRecord(true, 270, 100) == 0, "second record");
    ledger.Apply(true, 85, totals, daily, career, ref wallet, ref runs);
    Require(wallet == 135 && runs == 1 && daily[0] == 270 && career[1] == 2, "revive delta");
}

CheckProfile();
CheckRevive();
var looks = new System.Collections.Generic.List<string> { "graffiti" };
Require(ProfileRules.GrantLooks(looks, 23, 27) == null && looks.Count == 1, "upgrades no longer give looks");
Require(ProfileRules.GrantLooks(looks, 24, 0) == "PIXEL ROGUE", "mission 24");
Require(ProfileRules.GrantLooks(looks, 25, 27) == null && looks.Count == 2, "duplicate grant");
looks.Clear();
looks.Add("rogue");
ProfileRules.GrantLooks(looks, 55, 27);
Require(looks.Count == 1, "old save with purchased look");
Require(ProfileRules.Retired("frost") && ProfileRules.Retired("pulse") && ProfileRules.Retired("gold"), "removed recolours");
Require(!ProfileRules.Retired("graffiti") && !ProfileRules.Retired("skyfang") && !ProfileRules.Retired(null), "looks still sold");
Console.WriteLine("Passed milestone ownership checks.");
Console.WriteLine("Passed profile and revive checks.");
