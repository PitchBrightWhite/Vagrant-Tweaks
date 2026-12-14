using System.Collections.Generic;
using System;
using VagrantTweaks.Caduceus;

internal static class Program
{
    private static int failures;

    private static void Check(bool ok, string what)
    {
        if (ok) return;
        failures++;
        Console.WriteLine("FAIL: " + what);
    }

    private static void Near(float actual, float expected, string what) =>
        Check(Math.Abs(actual - expected) < 1e-4f, $"{what}: expected {expected}, got {actual}");

    private static void Eq<T>(T actual, T expected, string what) =>
        Check(Equals(actual, expected), $"{what}: expected {expected}, got {actual}");

    private static int Main()
    {
        // Affinity = clamp01(0.55 - 0.30 x sensitivity + 0.15 x stacks).
        Near(CaduceusMath.Affinity(0f, 0), 0.55f, "affinity deaf");
        Near(CaduceusMath.Affinity(1f, 0), 0.25f, "affinity normal");
        Near(CaduceusMath.Affinity(1f, 3), 0.70f, "affinity normal + 3 stacks");
        Near(CaduceusMath.Affinity(2f, 0), 0f, "affinity hypersensitive clamps to 0");
        Near(CaduceusMath.Affinity(0f, 3), 1f, "affinity deaf + 3 stacks clamps to 1");

        // Draw weights: T1 6 -> 1, T2 3, T3 1 -> 6.
        Near(CaduceusMath.DrawWeight(1, 0f), 6f, "weight T1 at 0");
        Near(CaduceusMath.DrawWeight(1, 1f), 1f, "weight T1 at 1");
        Near(CaduceusMath.DrawWeight(2, 0.5f), 3f, "weight T2");
        Near(CaduceusMath.DrawWeight(3, 0f), 1f, "weight T3 at 0");
        Near(CaduceusMath.DrawWeight(3, 1f), 6f, "weight T3 at 1");

        // Uses (user, 2026-12-12: floor 2, ceiling 4 at every affinity): T1 4 -> 2, T2 3 -> 2, T3 2 -> 4;
        // floor + chance of the fraction.
        Eq(CaduceusMath.RollUses(1, 0f, 0.99), 4, "uses T1 at 0");
        Eq(CaduceusMath.RollUses(1, 1f, 0.0), 2, "uses T1 at 1");
        Eq(CaduceusMath.RollUses(2, 0f, 0.5), 3, "uses T2 at 0");
        Eq(CaduceusMath.RollUses(2, 1f, 0.5), 2, "uses T2 at 1");
        Eq(CaduceusMath.RollUses(3, 1f, 0.5), 4, "uses T3 at 1");
        Eq(CaduceusMath.RollUses(3, 0f, 0.5), 2, "uses T3 at 0");
        Eq(CaduceusMath.RollUses(3, 0.25f, 0.4), 3, "uses T3 at 0.25, roll under the fraction");
        Eq(CaduceusMath.RollUses(3, 0.25f, 0.6), 2, "uses T3 at 0.25, roll over the fraction");
        for (int tier = 1; tier <= 3; tier++)
            for (float aff = 0f; aff <= 1f; aff += 0.05f)
                foreach (double r in new[] { 0.0, 0.5, 0.999 })
                {
                    int u = CaduceusMath.RollUses(tier, aff, r);
                    Check(u >= 2 && u <= 4, $"uses T{tier} at {aff} roll {r} within 2-4: {u}");
                }
        Eq(CaduceusMath.UsesMin, 2, "uses floor");
        Eq(CaduceusMath.UsesMax, 4, "uses ceiling");
        Eq(CaduceusMath.ScytheUsesAfterFurioso, 5, "scythe after Furioso holds 5 strikes");
        Eq(CaduceusMath.FuriosoStunTicks(6), 66, "a Furioso hit stuns one second past the next strike");
        Eq(CaduceusMath.FuriosoStunTicks(0), 60, "no strike delay: one second");

        // Tiers.
        Eq(CaduceusMath.TierOf(0), 1, "hatchet tier"); Eq(CaduceusMath.TierOf(4), 2, "hammer tier");
        Eq(CaduceusMath.TierOf(8), 3, "scythe tier");

        // Weighted pick: Hatchet (6) vs Scythe (1) at affinity 0.
        // Hatchet weight 6, scythe 1 x 0.5 at affinity 0: total 6.5.
        Eq(CaduceusMath.PickForm(new[] { 0, 8 }, 0f, 0.80), 0, "pick hatchet");
        Eq(CaduceusMath.PickForm(new[] { 0, 8 }, 0f, 0.90), 0, "scythe's weight halved: 0.90 still the hatchet");
        Eq(CaduceusMath.PickForm(new[] { 0, 8 }, 0f, 0.95), 8, "pick scythe");
        Near(CaduceusMath.FormWeight(8, 1f), 3f, "scythe weight at affinity 1 (T3 6, halved)");
        Near(CaduceusMath.FormWeight(7, 1f), 6f, "whip weight at affinity 1 (T3, not halved)");
        Eq(CaduceusMath.PickForm(new[] { 5 }, 0.3f, 0.999), 5, "pick only one left");

        // The meter counts forms whose strikes ran out (user, 2026-12-12): a draft shift counts nothing.
        var pool = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7, 8 };
        Eq(CaduceusMath.CompleteForm(pool, 4, 0), 1, "depleted form +1");
        Eq(pool.Contains(4), false, "depleted form leaves the pool");
        Eq(CaduceusMath.CompleteForm(pool, 4, 1), 1, "form not in the pool counts nothing");
        Eq(CaduceusMath.CompleteForm(new List<int> { 2 }, 2, 9), 9, "meter stays at 9");
        Eq(CaduceusMath.FuriosoStrikesMin, 3, "furioso min strikes");
        Eq(CaduceusMath.FuriosoStrikesMax, 6, "furioso max strikes");

        // Shift choices: the pool minus the held form, before and after Furioso replica is unlocked (user, 2026-12-13:
        // random shifting after the unlock is reverted); an empty pool means a fresh cycle.
        var part = new List<int> { 1, 4, 7 };
        Eq(string.Join(",", CaduceusMath.DrawChoices(part, 4)), "1,7", "pool minus held");
        Eq(string.Join(",", CaduceusMath.DrawChoices(part, 5)), "1,4,7", "held not in pool");
        Eq(string.Join(",", CaduceusMath.DrawChoices(new List<int> { 4 }, 4)), "4", "last form left stays");
        Eq(string.Join(",", CaduceusMath.DrawChoices(new List<int>(), 4)), "0,1,2,3,5,6,7,8", "empty pool: all but held");

        // Furioso replica timing (user, 2026-12-13): strikes 0.15 s +-0.03, 0.01 s faster each teleport; teleports
        // 0.6 s, 0.03 s faster each one (the second round made the ramp gentler: it was 0.02 and 0.05). Fixed, no
        // settings.
        Near(CaduceusMath.FuriosoStrikeDelayBase, 0.15f, "strike delay starts at 0.15 s");
        Near(CaduceusMath.FuriosoTeleportDelayBase, 0.6f, "teleport delay starts at 0.6 s");
        Near(CaduceusMath.FuriosoStrikeDelay(0.15f, 0, 0.5), 0.15f, "first set, middle roll");
        Near(CaduceusMath.FuriosoStrikeDelay(0.15f, 0, 0.0), 0.12f, "first set, low roll");
        Near(CaduceusMath.FuriosoStrikeDelay(0.15f, 0, 1.0), 0.18f, "first set, high roll");
        Near(CaduceusMath.FuriosoStrikeDelay(0.15f, 3, 0.5), 0.12f, "fourth set: 3 x 0.01 faster");
        Near(CaduceusMath.FuriosoStrikeDelay(0.15f, 20, 0.0), 0f, "never below 0");
        Near(CaduceusMath.FuriosoStrikeDelay(0f, 0, 1.0), 0f, "0 stays all at once");
        Near(CaduceusMath.FuriosoTeleportDelay(0.6f, 0), 0.6f, "after the first set");
        Near(CaduceusMath.FuriosoTeleportDelay(0.6f, 4), 0.48f, "after the fifth set: 4 x 0.03 faster");
        Near(CaduceusMath.FuriosoTeleportDelay(0.6f, 25), 0f, "never below 0");
        Eq(CaduceusMath.DelayTicks(0.09f), 5, "0.09 s = 5 ticks");
        Eq(CaduceusMath.DelayTicks(0.004f), 1, "a positive delay is at least a tick");
        Eq(CaduceusMath.DelayTicks(0f), 0, "0 s = 0 ticks");
        Eq(CaduceusMath.FinaleStrikesMin, 4, "scythe finale min strikes");
        Eq(CaduceusMath.FinaleStrikesMax, 8, "scythe finale max strikes");
        // Furioso replica's draw (user, 2026-12-13): the eight forms other than the scythe, weighted by affinity, none
        // twice; the scythe closes the run. Strikes follow the same tier/affinity rule as normal uses, scaled to 3-6
        // per form and 4-8 for the scythe.
        Eq(string.Join(",", CaduceusMath.FuriosoChoices(new List<int>())), "0,1,2,3,4,5,6,7", "first pick: all but the scythe");
        Eq(string.Join(",", CaduceusMath.FuriosoChoices(new List<int> { 0, 7, 3 })), "1,2,4,5,6", "drawn forms are left out");
        Eq(CaduceusMath.FuriosoChoices(new List<int> { 0, 1, 2, 3, 4, 5, 6, 7 }).Count, 0, "all eight drawn: the scythe is next");
        Eq(CaduceusMath.FuriosoStrikes(1, 0f, 0.0, false), 6, "tier 1 at affinity 0: 4 uses -> 6 strikes");
        Eq(CaduceusMath.FuriosoStrikes(1, 1f, 0.0, false), 3, "tier 1 at affinity 1: 2 uses -> 3 strikes");
        Eq(CaduceusMath.FuriosoStrikes(3, 1f, 0.0, false), 6, "tier 3 at affinity 1: 6 strikes");
        Eq(CaduceusMath.FuriosoStrikes(3, 0.5f, 0.0, false), 5, "tier 3 at 0.5: 3 uses -> 4.5, rounded up on a low roll");
        Eq(CaduceusMath.FuriosoStrikes(3, 0.5f, 0.99, false), 4, "tier 3 at 0.5: rounded down on a high roll");
        Eq(CaduceusMath.FuriosoStrikes(3, 0f, 0.0, true), 4, "scythe finale at affinity 0: 4");
        Eq(CaduceusMath.FuriosoStrikes(3, 1f, 0.0, true), 8, "scythe finale at affinity 1: 8");
        Eq(CaduceusMath.FuriosoStrikes(3, 0.5f, 0.0, true), 6, "scythe finale at 0.5: 6");
        Eq(CaduceusMath.DrainMeter(9), 8, "a teleport drains one");
        Eq(CaduceusMath.DrainMeter(0), 0, "never below 0");
        Eq(part.Count, 3, "pool untouched");

        // Furioso replica: delay in ticks, dash length.
        Eq(CaduceusMath.SecondsToTicks(0.2f), 12, "0.2 s = 12 ticks");
        Eq(CaduceusMath.SecondsToTicks(0f), 0, "0 s = 0 ticks");
        Eq(CaduceusMath.DashTicks(0f), 0, "no move, no dash");
        Eq(CaduceusMath.DashTicks(1f), 4, "short dash: minimum");
        Eq(CaduceusMath.DashTicks(10f), 10, "10 tiles: 10 ticks");
        Eq(CaduceusMath.DashTicks(30f), 15, "long dash: maximum");
        Near(CaduceusMath.DashEase(0f), 0f, "ease start");
        Near(CaduceusMath.DashEase(1f), 1f, "ease end");
        Check(CaduceusMath.DashEase(0.5f) > 0.5f, "ease out: past halfway at half time");

        // Poses (rot: 0 N, 1 E, 2 S, 3 W). West = East mirrored.
        var s = CaduceusMath.PoseFor(0, 2);
        Near(s.X, -0.191f, "hatchet S x"); Near(s.Z, -0.114f, "hatchet S z"); Near(s.Angle, -135f, "hatchet S angle");
        Eq(s.Mirror, false, "hatchet S mirror");
        var w = CaduceusMath.PoseFor(0, 3);
        Near(w.X, -0.207f, "hatchet W x"); Near(w.Z, -0.137f, "hatchet W z"); Near(w.Angle, -131f, "hatchet W angle");
        Eq(w.Mirror, false, "hatchet W mirror");
        var wh = CaduceusMath.PoseFor(7, 1);
        Near(wh.X, 0.123f, "whip E x"); Near(wh.Angle, -18.5f, "whip E angle"); Eq(wh.Mirror, false, "whip E mirror");
        var v = CaduceusMath.PoseFor(CaduceusMath.VialIndex, 0);
        Near(v.X, -0.268f, "vial N x"); Near(v.Angle, 57f, "vial N angle"); Eq(v.Mirror, true, "vial N mirror");
        var l = CaduceusMath.PoseFor(6, 0);
        Near(l.Z, -0.490f, "lance N z"); Eq(l.Mirror, false, "lance N mirror");
        Near(CaduceusMath.DrawSize(8).W, 3.600f, "scythe width");
        Near(CaduceusMath.DrawSize(7).H, 2.667f, "whip height");
        Near(CaduceusMath.DrawSize(CaduceusMath.VialIndex).W, 2.157f, "vial width");

        if (failures > 0)
        {
            Console.WriteLine($"{failures} Caduceus math check(s) failed");
            return 1;
        }
        Console.WriteLine("All Caduceus math checks passed");
        return 0;
    }
}
