using System;
using OurWorld.Istanbul;

internal static class RulesCheck
{
    static int checks;
    static void Check(bool ok, string rule)
    {
        if (!ok) throw new Exception(rule);
        checks++;
    }

    public static void Main()
    {
        Check(StreetRules.DenizSpeed(-1) == 0, "idle");
        Check(StreetRules.DenizSpeed(2.25f) == 0.5f, "walk");
        Check(StreetRules.DenizSpeed(4.25f) == 1, "run");
        Check(StreetRules.DenizSpeed(7) == 1, "sprint");
        for (int t = 0; t < 96; t++)
        {
            float h = t * 0.25f;
            foreach (Role role in Enum.GetValues(typeof(Role)))
            {
                float dry = StreetRules.Demand(role, h, 0f);
                float wet = StreetRules.Demand(role, h, 1f);
                Check(wet >= 0 && wet <= dry && dry <= 1f, "demand range");
                Check(dry == StreetRules.Demand(role, h - 24, 0f), "clock wrapping");
            }
            for (int cap = 0; cap <= 6; cap++)
            {
                int n = StreetRules.TrafficLimit(cap, h);
                Check(n >= 0 && n <= cap, "traffic cap");
            }
        }
        Check(StreetRules.TrafficLimit(6, 8) == 6 && StreetRules.TrafficLimit(6, 2) == 2, "commute");
        Check(StreetRules.ApproachSpeed(12, 1, true, false, false) == 0, "red");
        Check(StreetRules.ApproachSpeed(12, 1, false, true, false) == 0, "occupied");
        Check(StreetRules.ApproachSpeed(12, 1, false, false, true) == 0, "reserved");
        Check(StreetRules.ApproachSpeed(12, 1, false, false, false) == 12, "free lane");
        Check(StreetRules.ApproachSpeed(12, 8.5f, true, false, false) == 7, "braking curve");
        Check(StreetRules.SlipDegrees(0, -12) == 0, "straight reverse");
        Check(StreetRules.SlipDegrees(-10, 10) == 45, "side slip");
        Check(StreetRules.BoostTarget(4000, 1, false) == 0, "shift");
        Check(StreetRules.BoostTarget(3600, 1, true) == 1, "spool");
        Check(StreetRules.BoostTarget(800, 1, true) == 0, "idle boost");
        for (int n = 2; n <= 4; n++)
            for (int last = -1; last < n; last++)
                for (int draw = 0; draw < (last < 0 ? n : n - 1); draw++)
                {
                    int index = StreetRules.OtherIndex(n, last, draw);
                    Check(index >= 0 && index < n && index != last, "footsteps");
                }
        HeatPolicy policy = default;
        for (int i = 0; i < 4; i++) Check(!policy.Sample(false, false, true), "transient");
        Check(policy.Sample(false, false, true) && policy.Level == 1, "degrade");
        Check(policy.Sample(false, true, false) && policy.Level == 2, "severe");
        for (int i = 0; i < 44; i++) Check(!policy.Sample(false, false, false), "hold");
        Check(policy.Sample(false, false, false) && policy.Level == 1, "restore");
        Console.WriteLine($"{checks} checks passed");
    }
}
