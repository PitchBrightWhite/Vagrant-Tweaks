using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace VagrantTweaks
{
    /// <summary>
    /// Limbus Relic Weapons: the fully unsealed Laevateinn (LRW_Laevateinn).
    ///  1. Special heat effects (toggle): every 125 ticks (~2 s), for each final-form Laevateinn lying spawned on a map and
    ///     each one wielded by a spawned pawn, push 600 heat/s worth of energy into its room with no temperature
    ///     limit (user's numbers; an industrial heater is 63/s and stops at its target), and set one random
    ///     flammable target within 7 tiles on fire (user, 2026-12-13: twice as often, every 2 s, was every 4 s) (a cell, via FireUtility.TryStartFireIn, or a pawn, via
    ///     TryAttachFire). The wielder, their cell and what they wear and carry are never picked (user's choice).
    ///     A blade in a spawned pawn's inventory keeps all of this, and also sets that pawn on fire every 250 ticks
    ///     (user's request); the carrier is not spared from the random fire either.
    ///     Driven by a Map.MapPostTick postfix, so nothing is saved. Every fire it lights starts at the largest size
    ///     (Fire.MaxFireSize, 1.75; user, 2026-12-13, they were 0.15-0.5).
    ///  1b. No fire rain (toggle): while a final-form Laevateinn is on a map (lying there, wielded or carried by a
    ///     spawned pawn), FireWatcher.LargeFireDangerPresent reads false there, so big fires no longer make rain 15x
    ///     likelier or end the current weather early (WeatherDecider, its only reader). Checked every 250 ticks.
    ///  2. Re-seal (always; user's choice): a button on a player pawn wielding the final form that orders a 5-second
    ///     job (VT_ResealLaevateinn, JobDriver_ResealLaevateinn; user, 2026-12-13, it was instant), which then swaps it
    ///     for LRW_LaevateinnSealed with charge 0, the same Destroy + AddEquipment the mod's own unseal ability uses.
    /// </summary>
    public static class LaevateinnHeatPatches
    {
        public static bool Available { get; private set; }

        private const string FinalDefName = "LRW_Laevateinn";
        private const string SealedDefName = "LRW_LaevateinnSealed";
        private const int Interval = 250;                 // a rare tick, ~4 s: the fire rain check, the carrier's own fire
        private const int EffectInterval = 125;           // ~2 s: heat and the random fire (user, 2026-12-13: one fire
                                                          // every 2 s, instead of two every 4 s)
        private const float HeatPerSecond = 600f;
        private const float HeatPerInterval = HeatPerSecond * EffectInterval / 60f;
        private const float FireRadius = 7f;
        private const int FiresPerInterval = 1;            // per blade and EffectInterval

        private const float FireSize = Fire.MaxFireSize;   // the largest fire (user, 2026-12-13)

        private static ThingDef finalDef, sealedDef;
        private static AccessTools.FieldRef<FireWatcher, Map> fireWatcherMap;
        private static readonly Dictionary<Map, int> finalPresentUntil = new Dictionary<Map, int>();
        private static readonly Dictionary<Map, bool> finalPresent = new Dictionary<Map, bool>();
        private static readonly List<IntVec3> cellCandidates = new List<IntVec3>();
        private static readonly List<Pawn> pawnCandidates = new List<Pawn>();
        private static readonly List<Thing> sources = new List<Thing>();
        private static readonly List<Pawn> carriers = new List<Pawn>();

        public static void Init(Harmony harmony)
        {
            if (!LimbusPatches.Present) return;
            finalDef = DefDatabase<ThingDef>.GetNamedSilentFail(FinalDefName);
            sealedDef = DefDatabase<ThingDef>.GetNamedSilentFail(SealedDefName);
            var tick = AccessTools.Method(typeof(Map), nameof(Map.MapPostTick));
            var gizmos = AccessTools.Method(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.GetGizmos));
            if (finalDef == null || sealedDef == null || tick == null || gizmos == null)
            {
                Log.Warning("[Vagrant Tweaks] Laevateinn's final or sealed form not found; its special heat effects and re-seal are skipped.");
                return;
            }
            harmony.Patch(tick, postfix: new HarmonyMethod(typeof(LaevateinnHeatPatches), nameof(MapPostTick_Postfix)));
            harmony.Patch(gizmos, postfix: new HarmonyMethod(typeof(LaevateinnHeatPatches), nameof(GetGizmos_Postfix)));
            Available = true;

            var danger = AccessTools.PropertyGetter(typeof(FireWatcher), nameof(FireWatcher.LargeFireDangerPresent));
            if (danger == null || AccessTools.Field(typeof(FireWatcher), "map") == null)
            {
                Log.Warning("[Vagrant Tweaks] FireWatcher changed shape; Laevateinn's no fire rain is skipped.");
                return;
            }
            fireWatcherMap = AccessTools.FieldRefAccess<FireWatcher, Map>("map");
            harmony.Patch(danger, postfix: new HarmonyMethod(typeof(LaevateinnHeatPatches), nameof(LargeFireDangerPresent_Postfix)));
            NoFireRainAvailable = true;
        }

        public static bool NoFireRainAvailable { get; private set; }

        // ───────────────────────── No fire rain ─────────────────────────

        private static void LargeFireDangerPresent_Postfix(FireWatcher __instance, ref bool __result)
        {
            if (!__result) return;
            try
            {
                Map map = fireWatcherMap(__instance);
                if (map != null && FinalPresent(map)) __result = false;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Laevateinn's no fire rain failed: " + e, 0x56A61A21);
            }
        }

        /// <summary>Forgets the cached answers of FinalPresent, so a weapon that just became the final form starts
        /// its heat and fires at once instead of up to an interval later.</summary>
        public static void InvalidateFinalPresent()
        {
            finalPresentUntil.Clear();
            finalPresent.Clear();
        }

        /// <summary>A final-form Laevateinn lying on the map or held by a spawned pawn (hands or inventory);
        /// cached for one interval per map.</summary>
        private static bool FinalPresent(Map map)
        {
            int now = Find.TickManager.TicksGame;
            if (finalPresentUntil.TryGetValue(map, out int until) && now < until && now >= until - Interval)
                return finalPresent[map];
            bool found = map.listerThings.ThingsOfDef(finalDef).Count > 0;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count && !found; i++)
            {
                Pawn p = pawns[i];
                if (p.equipment?.Primary?.def == finalDef) found = true;
                ThingOwner inv = p.inventory?.innerContainer;
                if (inv == null) continue;
                for (int j = 0; j < inv.Count && !found; j++)
                    if (inv[j].def == finalDef) found = true;
            }
            if (finalPresentUntil.Count > 32) { finalPresentUntil.Clear(); finalPresent.Clear(); }
            finalPresentUntil[map] = now + Interval;
            finalPresent[map] = found;
            return found;
        }

        // ───────────────────────── Heat and fires ─────────────────────────

        private static void MapPostTick_Postfix(Map __instance)
        {
            if (Find.TickManager.TicksGame % EffectInterval != 0 || !Tweaks.LaevateinnSpecialHeat.Value) return;
            try
            {
                Map map = __instance;
                // Most maps hold no final form: the cached check (rescanned every Interval) skips the scan below.
                if (!FinalPresent(map)) return;
                sources.Clear();
                carriers.Clear();
                sources.AddRange(map.listerThings.ThingsOfDef(finalDef));
                IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p.equipment?.Primary?.def == finalDef) sources.Add(p);
                    ThingOwner inv = p.inventory?.innerContainer;
                    if (inv == null) continue;
                    for (int j = 0; j < inv.Count; j++)
                        if (inv[j].def == finalDef) carriers.Add(p);
                }

                for (int i = 0; i < sources.Count; i++)
                {
                    Thing source = sources[i];
                    if (!source.Spawned || source.Map != map) continue;
                    Pawn wielder = source as Pawn;
                    GenTemperature.PushHeat(source.Position, map, HeatPerInterval);
                    StartRandomFire(source.Position, map, wielder);
                }

                // In an inventory: same heat and fires, nobody spared, and the carrier itself catches fire.
                for (int i = 0; i < carriers.Count; i++)
                {
                    Pawn carrier = carriers[i];
                    if (!carrier.Spawned || carrier.Map != map) continue;
                    GenTemperature.PushHeat(carrier.Position, map, HeatPerInterval);
                    StartRandomFire(carrier.Position, map, null);
                    if (Find.TickManager.TicksGame % Interval == 0 && carrier.CanEverAttachFire() && !carrier.HasAttachment(ThingDefOf.Fire))
                        carrier.TryAttachFire(FireSize, null);
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Laevateinn special heat effects failed: " + e, 0x56A61A14);
            }
            finally
            {
                sources.Clear();
                carriers.Clear();
            }
        }

        private static void StartRandomFire(IntVec3 center, Map map, Pawn wielder)
        {
            cellCandidates.Clear();
            pawnCandidates.Clear();
            foreach (IntVec3 c in GenRadial.RadialCellsAround(center, FireRadius, true))
            {
                if (!c.InBounds(map)) continue;
                List<Thing> things = c.GetThingList(map);
                for (int i = 0; i < things.Count; i++)
                    if (things[i] is Pawn p && p != wielder && p.CanEverAttachFire() && !p.HasAttachment(ThingDefOf.Fire))
                        pawnCandidates.Add(p);
                // The wielder's own cell is skipped: a fire there would spread onto them.
                if (wielder != null && c == wielder.Position) continue;
                if (FireUtility.ChanceToStartFireIn(c, map) > 0f) cellCandidates.Add(c);
            }

            for (int n = 0; n < FiresPerInterval; n++)
            {
                int total = cellCandidates.Count + pawnCandidates.Count;
                if (total == 0) break;
                int pick = Rand.Range(0, total);
                if (pick < cellCandidates.Count)
                {
                    FireUtility.TryStartFireIn(cellCandidates[pick], map, FireSize, wielder);
                    cellCandidates.RemoveAt(pick);
                }
                else
                {
                    pawnCandidates[pick - cellCandidates.Count].TryAttachFire(FireSize, wielder);
                    pawnCandidates.RemoveAt(pick - cellCandidates.Count);
                }
            }
            cellCandidates.Clear();
            pawnCandidates.Clear();
        }

        // ───────────────────────── Re-seal ─────────────────────────

        private static IEnumerable<Gizmo> GetGizmos_Postfix(IEnumerable<Gizmo> __result, Pawn_EquipmentTracker __instance)
        {
            foreach (Gizmo g in __result) yield return g;

            Pawn pawn = __instance?.pawn;
            if (pawn == null || pawn.Faction != Faction.OfPlayer || pawn.Dead) yield break;
            ThingWithComps primary = __instance.Primary;
            if (primary == null || primary.def != finalDef) yield break;

            yield return new Command_Action
            {
                defaultLabel = "Re-seal Lævateinn",
                defaultDesc = "Apply every seal again, over 10 seconds: the blade turns back into the fully sealed " +
                              "Lævateinn and its unseal progress is reset to 0.",
                icon = sealedDef.uiIcon,
                action = () => StartReseal(pawn),
            };
        }

        private static void StartReseal(Pawn pawn)
        {
            JobDef def = DefDatabase<JobDef>.GetNamedSilentFail("VT_ResealLaevateinn");
            if (def == null)
            {
                Reseal(pawn);   // the job def is missing: re-seal at once, as before
                return;
            }
            if (pawn.CurJobDef == def) return;
            pawn.jobs?.TryTakeOrderedJob(JobMaker.MakeJob(def, pawn), JobTag.Misc);
        }

        /// <summary>True while the pawn wields the fully unsealed Lævateinn.</summary>
        internal static bool WieldsFinal(Pawn pawn) => finalDef != null && pawn?.equipment?.Primary?.def == finalDef;

        internal static void Reseal(Pawn pawn)
        {
            ThingWithComps primary = pawn?.equipment?.Primary;
            if (primary == null || primary.def != finalDef) return;
            var sealedBlade = (ThingWithComps)ThingMaker.MakeThing(sealedDef);
            LimbusPatches.SetLaevateinnProgress(sealedBlade, 0f);
            WeaponFormPatches.Begin(primary);
            primary.Destroy();
            pawn.equipment.AddEquipment(sealedBlade);
            WeaponFormPatches.End(pawn, primary, sealedBlade);
            // Dihui's sheathe sound (user, 2026-12-14); the sealed blade's own interact sound is the same clip.
            SoundDef sheath = DefDatabase<SoundDef>.GetNamedSilentFail("LRW_Sheathing") ?? sealedDef.soundInteract;
            if (pawn.Spawned) sheath?.PlayOneShot(new TargetInfo(pawn.Position, pawn.Map));
        }
    }

    /// <summary>Re-sealing Lævateinn: 10 seconds in place with a progress bar, then LaevateinnHeatPatches.Reseal. Ends
    /// early if the pawn no longer wields the final form.</summary>
    public class JobDriver_ResealLaevateinn : JobDriver
    {
        public const int DurationTicks = 600;   // 10 seconds (user, 2026-12-14; was 5)

        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => !LaevateinnHeatPatches.WieldsFinal(pawn));
            Toil wait = Toils_General.Wait(DurationTicks);
            wait.WithProgressBarToilDelay(TargetIndex.A);
            wait.handlingFacing = true;
            // Starts like Dihui's sheathe ability: its warmup sound, then the sheathe sound when done (user, 2026-12-14).
            wait.AddPreInitAction(() =>
            {
                if (pawn.Spawned)
                    DefDatabase<SoundDef>.GetNamedSilentFail("CombatCommand_Warmup")?.PlayOneShot(new TargetInfo(pawn.Position, pawn.Map));
            });
            yield return wait;
            yield return Toils_General.Do(() => LaevateinnHeatPatches.Reseal(pawn));
        }
    }
}
