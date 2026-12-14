using System;
using System.Collections.Generic;

namespace VagrantTweaks.Caduceus
{
    /// <summary>
    /// Caduceus' numbers, with no RimWorld reference so tests/CaduceusTests can run them outside the game: tiers,
    /// affinity, form draw weights, uses per form, and the user's poses (weapon-poses.md, the pose tool, 2026-12-12).
    /// Form index order: 0 Hatchet, 1 Stiletto, 2 BastardSword, 3 Rapier, 4 Hammer, 5 Greatsword, 6 Lance, 7 Whip,
    /// 8 Scythe; 9 is the vial (poses and draw size only).
    /// </summary>
    public static class CaduceusMath
    {
        public const int FormCount = 9;
        public const int VialIndex = 9;
        public const int ScytheIndex = 8;

        /// <summary>Furioso replica's strikes per form, inclusive (user: 3-6, was 1-3).</summary>
        public const int FuriosoStrikesMin = 3;
        public const int FuriosoStrikesMax = 6;

        /// <summary>A form's strikes ran out: it leaves this cycle's pool and the meter goes up by one (at most 9).
        /// A form no longer in the pool counts nothing, so only forms used up count (user: drafting and undrafting
        /// doesn't charge the meter).</summary>
        public static int CompleteForm(List<int> pool, int form, int meter) =>
            pool.Remove(form) ? Math.Min(FormCount, meter + 1) : meter;

        /// <summary>The forms the next shift may draw from: this cycle's pool (all nine when it's empty), without the
        /// held form when there is another choice, so a shift never repeats a form. Also after Furioso replica is
        /// unlocked (user, 2026-12-13: shifting freely between all nine after the unlock didn't feel right, so the
        /// unique queue is back). The pool itself isn't changed.</summary>
        public static List<int> DrawChoices(IReadOnlyList<int> pool, int exclude)
        {
            var choices = new List<int>();
            if (pool == null || pool.Count == 0)
                for (int i = 0; i < FormCount; i++) choices.Add(i);
            else
                for (int i = 0; i < pool.Count; i++) choices.Add(pool[i]);
            if (exclude >= 0 && choices.Count > 1) choices.Remove(exclude);
            return choices;
        }

        // Furioso replica's timing (user, 2026-12-13; fixed, the two delay settings were removed the same day). Set i
        // (0 = the first): strikes 0.15 s apart, give or take up to 0.03 s, and 0.01 s faster per set; after set i,
        // 0.6 s to the next dash, less 0.03 s per set (a gentler ramp than the first try's 0.02 and 0.05). Never below 0.
        public const float FuriosoStrikeDelayBase = 0.15f;
        public const float FuriosoTeleportDelayBase = 0.6f;
        public const float StrikeDelayVariance = 0.03f;
        public const float StrikeSpeedUpPerSet = 0.01f;
        public const float TeleportSpeedUpPerSet = 0.03f;

        /// <summary>Seconds between two strikes of set setIndex, for a roll r in [0, 1]. A base of 0 (all strikes at
        /// once) stays 0.</summary>
        public static float FuriosoStrikeDelay(float baseDelay, int setIndex, double r)
        {
            if (baseDelay <= 0f) return 0f;
            float d = baseDelay + (float)(r * 2.0 - 1.0) * StrikeDelayVariance - StrikeSpeedUpPerSet * setIndex;
            return d < 0f ? 0f : d;
        }

        /// <summary>Seconds between the end of set setIndex and the next dash.</summary>
        public static float FuriosoTeleportDelay(float baseDelay, int setIndex)
        {
            float d = baseDelay - TeleportSpeedUpPerSet * setIndex;
            return d < 0f ? 0f : d;
        }

        /// <summary>Ticks for a delay in seconds: rounded, but a positive delay is at least one tick.</summary>
        public static int DelayTicks(float seconds) =>
            seconds <= 0f ? 0 : Math.Max(1, (int)Math.Round(seconds * 60f));

        /// <summary>Furioso replica ends with the scythe: one more dash and 4-8 strikes (user, 2026-12-13), then the
        /// bearer keeps it for ScytheUsesAfterFurioso strikes.</summary>
        public const int FinaleStrikesMin = 4;
        public const int FinaleStrikesMax = 8;

        /// <summary>The forms Furioso replica's next set may draw (user, 2026-12-13): every form but the scythe not drawn
        /// yet in this run. Empty once all eight are drawn: the scythe's closing set comes next. Picked with PickForm,
        /// so affinity weighs the order like a normal shift.</summary>
        public static List<int> FuriosoChoices(IReadOnlyList<int> drawn)
        {
            var choices = new List<int>();
            for (int i = 0; i < FormCount; i++)
                if (i != ScytheIndex && (drawn == null || !Contains(drawn, i))) choices.Add(i);
            return choices;
        }

        private static bool Contains(IReadOnlyList<int> list, int v)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == v) return true;
            return false;
        }

        /// <summary>Strikes in a Furioso replica set (user, 2026-12-13: still affected by affinity): the form's normal
        /// uses (UsesValue, 2-4) scaled to 3-6, or to 4-8 for the scythe's closing set, and rounded up when r is
        /// below the fraction, like RollUses.</summary>
        public static int FuriosoStrikes(int tier, float affinity, double r, bool finale)
        {
            int min = finale ? FinaleStrikesMin : FuriosoStrikesMin, max = finale ? FinaleStrikesMax : FuriosoStrikesMax;
            double t = (UsesValue(tier, affinity) - UsesMin) / (double)(UsesMax - UsesMin);
            double v = Math.Round(min + t * (max - min), 5);
            int n = (int)Math.Floor(v);
            if (r < v - n) n++;
            return Math.Max(min, Math.Min(max, n));
        }

        /// <summary>The meter drains by one per Furioso replica dash instead of emptying at once (user, 2026-12-13).</summary>
        public static int DrainMeter(int meter) => meter > 0 ? meter - 1 : 0;

        /// <summary>How long one Furioso replica hit stuns its target (user, 2026-12-12: every hit stuns): a second
        /// past the next strike, so a set keeps it stunned throughout.</summary>
        public static int FuriosoStunTicks(int strikeDelayTicks) => 60 + Math.Max(0, strikeDelayTicks);

        /// <summary>Game ticks (60 per second) for a time in seconds, rounded, at least 0.</summary>
        public static int SecondsToTicks(float seconds) => Math.Max(0, (int)Math.Round(seconds * 60f));

        // Furioso replica's dash: one tile per tick, 4 to 15 ticks (a quarter second at most; user: "very quickly").
        public const float DashTilesPerTick = 1f;
        public const int DashMinTicks = 4;
        public const int DashMaxTicks = 15;

        /// <summary>The dash's length in ticks for a distance in tiles; 0 when the bearer doesn't move.</summary>
        public static int DashTicks(float distance)
        {
            if (distance <= 0.01f) return 0;
            int t = (int)Math.Ceiling(distance / DashTilesPerTick);
            return Math.Max(DashMinTicks, Math.Min(DashMaxTicks, t));
        }

        /// <summary>The dash's eased progress (fast start, soft landing) for a time fraction t in [0, 1].</summary>
        public static float DashEase(float t)
        {
            t = Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        /// <summary>Tier 1 Hatchet, Stiletto, Bastard sword; tier 2 Rapier, Hammer, Greatsword; tier 3 Lance, Whip, Scythe.</summary>
        public static int TierOf(int form) => form / 3 + 1;

        /// <summary>clamp(0.55 - 0.30 x psychic sensitivity + 0.15 x Indulgence stacks, 0, 1).</summary>
        public static float Affinity(float psychicSensitivity, int indulgenceStacks) =>
            Clamp01(0.55f - 0.30f * psychicSensitivity + 0.15f * indulgenceStacks);

        /// <summary>Draw weight of a form of this tier: T1 6 -> 1, T2 3, T3 1 -> 6 as affinity goes 0 -> 1.</summary>
        public static float DrawWeight(int tier, float affinity)
        {
            float a = Clamp01(affinity);
            switch (tier)
            {
                case 1: return Lerp(6f, 1f, a);
                case 2: return 3f;
                default: return Lerp(1f, 6f, a);
            }
        }

        /// <summary>Strikes a form holds, at any affinity (user, 2026-12-12: floor 2, ceiling 4; was 1 and 3).</summary>
        public const int UsesMin = 2;
        public const int UsesMax = 4;

        /// <summary>The scythe Furioso replica leaves in its bearer's hands holds this many strikes (user, 2026-12-12).</summary>
        public const int ScytheUsesAfterFurioso = 5;

        /// <summary>Uses (strikes) a form of this tier holds: T1 4 -> 2, T2 3 -> 2, T3 2 -> 4 (the user's first
        /// numbers, 3 -> 1, 2 -> 1, 1 -> 3, moved up by one for the 2-4 range; my reading of "floor 2, ceiling 4").</summary>
        public static float UsesValue(int tier, float affinity)
        {
            float a = Clamp01(affinity);
            switch (tier)
            {
                case 1: return Lerp(4f, 2f, a);
                case 2: return Lerp(3f, 2f, a);
                default: return Lerp(2f, 4f, a);
            }
        }

        /// <summary>The integer uses: floor of the value, +1 when the roll r (0..1) is under its fraction.</summary>
        public static int RollUses(int tier, float affinity, double r)
        {
            double v = Math.Round(UsesValue(tier, affinity), 5);
            int uses = (int)Math.Floor(v);
            if (r < v - uses) uses++;
            return Math.Max(UsesMin, Math.Min(UsesMax, uses));
        }

        /// <summary>The scythe's draw weight is its tier's times this (user, 2026-12-13: "reduce the scythe's draw
        /// chance, affinities should still affect it"; the user picked halving its weight, knowing it still comes
        /// once per cycle of the unique queue, only later on average).</summary>
        public const float ScytheWeightFactor = 0.5f;

        /// <summary>A form's draw weight: its tier's, halved for the scythe.</summary>
        public static float FormWeight(int form, float affinity) =>
            DrawWeight(TierOf(form), affinity) * (form == ScytheIndex ? ScytheWeightFactor : 1f);

        /// <summary>A weighted pick from the pool (form indices); r in [0, 1).</summary>
        public static int PickForm(IReadOnlyList<int> pool, float affinity, double r)
        {
            if (pool == null || pool.Count == 0) throw new ArgumentException("empty form pool");
            double total = 0;
            for (int i = 0; i < pool.Count; i++) total += FormWeight(pool[i], affinity);
            double x = r * total;
            for (int i = 0; i < pool.Count; i++)
            {
                x -= FormWeight(pool[i], affinity);
                if (x < 0) return pool[i];
            }
            return pool[pool.Count - 1];
        }

        public readonly struct Pose
        {
            /// <summary>Texture centre in tiles from the pawn's draw position (x right, z up).</summary>
            public readonly float X, Z;
            /// <summary>Degrees clockwise on screen, applied after mirroring.</summary>
            public readonly float Angle;
            /// <summary>Left-right flip of the art.</summary>
            public readonly bool Mirror;

            public Pose(float x, float z, float angle, bool mirror)
            {
                X = x; Z = z; Angle = angle; Mirror = mirror;
            }
        }

        // The user's poses (2.00x scale, 300 SVG units per tile), per form: South, East, North.
        private static readonly Pose[,] Poses =
        {
            { new Pose(-0.191f, -0.114f, -135.0f, false), new Pose(0.207f, -0.137f, 131.0f, true), new Pose(0.208f, -0.038f, 129.0f, true) },   // Hatchet
            { new Pose(0.342f, 0.057f, 142.0f, true), new Pose(0.438f, -0.037f, 153.0f, true), new Pose(-0.435f, 0.157f, 39.0f, true) },         // Stiletto
            { new Pose(0.222f, -0.023f, -44.5f, false), new Pose(0.426f, 0.126f, 137.0f, true), new Pose(-0.136f, 0.040f, 45.0f, true) },        // Bastard sword
            { new Pose(0.361f, -0.015f, -38.0f, true), new Pose(0.403f, -0.052f, -38.0f, true), new Pose(0.361f, -0.015f, -38.0f, true) },       // Rapier
            { new Pose(-0.149f, -0.035f, -130.0f, false), new Pose(0.250f, -0.001f, 135.5f, true), new Pose(-0.156f, 0.069f, 50.0f, true) },     // Hammer
            { new Pose(0.533f, 0.192f, 137.5f, true), new Pose(0.738f, 0.298f, 144.0f, true), new Pose(-0.535f, 0.422f, 42.0f, true) },          // Greatsword
            { new Pose(-0.828f, -0.497f, 162.0f, false), new Pose(0.919f, 0.135f, 157.0f, true), new Pose(-0.887f, -0.490f, 162.0f, false) },    // Lance
            { new Pose(-0.098f, 0.559f, 32.0f, true), new Pose(0.123f, 0.510f, -18.5f, false), new Pose(-0.092f, 0.597f, 15.0f, true) },         // Whip
            { new Pose(0.318f, 0.235f, 39.0f, false), new Pose(0.319f, 0.239f, 39.0f, false), new Pose(0.441f, 0.206f, 53.0f, true) },           // Scythe
            { new Pose(0.357f, -0.538f, -137.0f, true), new Pose(-0.286f, -0.545f, 142.0f, false), new Pose(-0.268f, 0.292f, 57.0f, true) },     // Vial
        };

        private static readonly float[,] Sizes =
        {
            { 1.443f, 0.680f }, { 2.157f, 0.780f }, { 1.917f, 0.467f }, { 2.283f, 0.480f }, { 2.357f, 1.320f },
            { 2.967f, 1.050f }, { 3.357f, 0.890f }, { 5.110f, 2.667f }, { 3.600f, 2.133f }, { 2.157f, 0.780f },
        };

        /// <summary>The pose for a form (or the vial) and a facing, as RimWorld's Rot4.AsInt (0 N, 1 E, 2 S, 3 W).
        /// West is East mirrored: x and angle negated, mirror toggled.</summary>
        public static Pose PoseFor(int index, int rot)
        {
            switch (rot)
            {
                case 0: return Poses[index, 2];
                case 1: return Poses[index, 1];
                case 3:
                    Pose e = Poses[index, 1];
                    return new Pose(-e.X, e.Z, -e.Angle, !e.Mirror);
                default: return Poses[index, 0];
            }
        }

        /// <summary>The whole texture canvas in tiles (300 SVG units per tile).</summary>
        public static (float W, float H) DrawSize(int index) => (Sizes[index, 0], Sizes[index, 1]);

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
