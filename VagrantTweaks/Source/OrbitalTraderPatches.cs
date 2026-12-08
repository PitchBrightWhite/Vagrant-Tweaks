using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Additions: orbital trade ships carry more at higher colony wealth. Orbital traders arrive through
    /// IncidentWorker_OrbitalTraderArrival, which adds the TradeShip to its map and then calls
    /// TradeShip.GenerateThings() (no other caller in the game); that runs ThingSetMakerDefOf.TraderStock over the
    /// trader's stock generators, all synchronously. Three multipliers, each max(1, slider x arrival map wealth /
    /// 1,000,000) (user's formula):
    /// - Silver: the silver stack.
    /// - Volume: every other stackable thing's stack count. Single items stay as generated (user's choice).
    /// - Variety: how many different things the generators roll (user's choice of all four): the def count of
    ///   StockGenerator_Category / _Tag, the pick count of StockGenerator_MiscItems (weapons, apparel, misc items),
    ///   the kind count of StockGenerator_Animals and the count of StockGenerator_Techprints. The prefix scales those
    ///   fields on the trader's generators and the finalizer puts the originals back, so the defs are only changed
    ///   for the duration of the call.
    /// Ships already in orbit keep their stock. VEE's cargo chunks and VGE2's trading container build stock through
    /// TraderStock directly, so they are not affected.
    /// </summary>
    public static class OrbitalTraderPatches
    {
        public static bool Available { get; private set; }

        private const double WealthPerStep = 1000000d;

        private static FieldInfo categoryDefCount, tagDefCount, animalKindCount, techprintChances;

        // Undo actions for the variety changes of the call in progress (GenerateThings runs on the main thread).
        private static readonly List<Action> restore = new List<Action>();

        public static void Init(Harmony harmony)
        {
            var target = AccessTools.Method(typeof(TradeShip), nameof(TradeShip.GenerateThings));
            if (target == null)
            {
                Log.Warning("[Vagrant Tweaks] TradeShip.GenerateThings not found; orbital trader wealth scaling is skipped.");
                return;
            }
            categoryDefCount = Resolve(typeof(StockGenerator_Category), "thingDefCountRange", typeof(IntRange));
            tagDefCount = Resolve(typeof(StockGenerator_Tag), "thingDefCountRange", typeof(IntRange));
            animalKindCount = Resolve(typeof(StockGenerator_Animals), "kindCountRange", typeof(IntRange));
            techprintChances = Resolve(typeof(StockGenerator_Techprints), "countChances", typeof(List<CountChance>));

            harmony.Patch(target,
                prefix: new HarmonyMethod(typeof(OrbitalTraderPatches), nameof(GenerateThings_Prefix)),
                postfix: new HarmonyMethod(typeof(OrbitalTraderPatches), nameof(GenerateThings_Postfix)),
                finalizer: new HarmonyMethod(typeof(OrbitalTraderPatches), nameof(GenerateThings_Finalizer)));
            Available = true;
        }

        private static FieldInfo Resolve(Type type, string name, Type fieldType)
        {
            FieldInfo f = AccessTools.Field(type, name);
            if (f != null && f.FieldType == fieldType) return f;
            Log.Warning("[Vagrant Tweaks] " + type.Name + "." + name + " not found; orbital trader variety skips that kind of stock.");
            return null;
        }

        /// <summary>The multiplier for a colony of this wealth with this slider.</summary>
        public static double Multiplier(FloatTweak slider, float wealth)
        {
            double factor = Mathf.Clamp(slider.Value, slider.Min, slider.Max);
            return Math.Max(1d, factor * Math.Max(0f, wealth) / WealthPerStep);
        }

        private static float WealthOf(TradeShip ship)
        {
            Map map = ship.Map;
            return map?.wealthWatcher == null ? -1f : map.wealthWatcher.WealthTotal;
        }

        private static void GenerateThings_Prefix(TradeShip __instance)
        {
            try
            {
                RestoreVariety();
                if (!Tweaks.OrbitalTraderScaling.Value || __instance.def?.stockGenerators == null) return;
                float wealth = WealthOf(__instance);
                if (wealth < 0f) return;
                double mult = Multiplier(Tweaks.OrbitalTraderVarietyFactor, wealth);
                if (mult <= 1d) return;

                foreach (StockGenerator gen in __instance.def.stockGenerators)
                {
                    if (gen is StockGenerator_Category) ScaleRange(gen, categoryDefCount, mult);
                    else if (gen is StockGenerator_Tag) ScaleRange(gen, tagDefCount, mult);
                    else if (gen is StockGenerator_Animals) ScaleRange(gen, animalKindCount, mult);
                    else if (gen is StockGenerator_MiscItems) ScaleCountRange(gen, mult);
                    else if (gen is StockGenerator_Techprints) ScaleChances(gen, mult);
                }
            }
            catch (Exception e)
            {
                RestoreVariety();
                Log.ErrorOnce("[Vagrant Tweaks] Orbital trader wealth scaling failed: " + e, 0x56A61A13);
            }
        }

        private static IntRange Scaled(IntRange r, double mult) =>
            new IntRange(Scaled(r.min, mult), Mathf.Max(Scaled(r.min, mult), Scaled(r.max, mult)));

        private static int Scaled(int n, double mult) =>
            n <= 0 ? n : (int)Math.Min(100000d, Math.Max(1d, Math.Round(n * mult)));

        private static void ScaleRange(StockGenerator gen, FieldInfo field, double mult)
        {
            if (field == null) return;
            var original = (IntRange)field.GetValue(gen);
            restore.Add(() => field.SetValue(gen, original));
            field.SetValue(gen, Scaled(original, mult));
        }

        private static void ScaleCountRange(StockGenerator gen, double mult)
        {
            IntRange original = gen.countRange;
            restore.Add(() => gen.countRange = original);
            gen.countRange = Scaled(original, mult);
        }

        private static void ScaleChances(StockGenerator gen, double mult)
        {
            if (techprintChances == null || !(techprintChances.GetValue(gen) is List<CountChance> original)) return;
            var scaled = new List<CountChance>(original.Count);
            foreach (CountChance c in original)
                scaled.Add(new CountChance { count = Scaled(c.count, mult), chance = c.chance });
            restore.Add(() => techprintChances.SetValue(gen, original));
            techprintChances.SetValue(gen, scaled);
        }

        private static void RestoreVariety()
        {
            for (int i = restore.Count - 1; i >= 0; i--)
            {
                try { restore[i](); }
                catch (Exception e) { Log.ErrorOnce("[Vagrant Tweaks] Orbital trader variety restore failed: " + e, 0x56A61A13); }
            }
            restore.Clear();
        }

        private static void GenerateThings_Postfix(TradeShip __instance)
        {
            try
            {
                if (!Tweaks.OrbitalTraderScaling.Value) return;
                float wealth = WealthOf(__instance);
                if (wealth < 0f) return;
                double silver = Multiplier(Tweaks.OrbitalTraderScalingFactor, wealth);
                double volume = Multiplier(Tweaks.OrbitalTraderVolumeFactor, wealth);
                if (silver <= 1d && volume <= 1d) return;

                ThingOwner things = __instance.GetDirectlyHeldThings();
                if (things == null) return;
                for (int i = 0; i < things.Count; i++)
                {
                    Thing t = things[i];
                    if (!IsStackable(t)) continue;
                    double mult = t.def == ThingDefOf.Silver ? silver : volume;
                    if (mult <= 1d) continue;
                    double scaled = Math.Round(t.stackCount * mult);
                    t.stackCount = (int)Math.Min(int.MaxValue / 2, Math.Max(1d, scaled));
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Orbital trader wealth scaling failed: " + e, 0x56A61A13);
            }
        }

        // Always runs, also when stock generation throws, so the trader defs never keep the scaled values.
        private static Exception GenerateThings_Finalizer(Exception __exception)
        {
            RestoreVariety();
            return __exception;
        }

        // Things the stock generators make as one stack (StockGeneratorUtility.TryMakeForStock); everything else is
        // made one per thing and stays as generated.
        private static bool IsStackable(Thing t)
        {
            if (t == null || t is Pawn || t is MinifiedThing) return false;
            ThingDef def = t.def;
            return def.stackLimit > 1 && !def.MadeFromStuff && !def.tradeNeverStack && !def.tradeNeverGenerateStacked;
        }
    }
}
