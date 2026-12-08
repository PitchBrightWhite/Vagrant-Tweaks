using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace VagrantTweaks
{
    /// <summary>
    /// Limbus Relic Weapons: the fully unsealed Laevateinn (LRW_Laevateinn).
    ///  1. Special heat effects (toggle): every 250 ticks, for each final-form Laevateinn lying spawned on a map and
    ///     each one wielded by a spawned pawn, push 600 heat/s worth of energy into its room with no temperature
    ///     limit (user's numbers; an industrial heater is 63/s and stops at its target), and set one random
    ///     flammable target within 7 tiles on fire (a cell, via FireUtility.TryStartFireIn, or a pawn, via
    ///     TryAttachFire). The wielder, their cell and what they wear and carry are never picked (user's choice).
    ///     A blade in a spawned pawn's inventory keeps all of this, and also sets that pawn on fire every interval
    ///     (user's request); the carrier is not spared from the random fire either.
    ///     Driven by a Map.MapPostTick postfix, so nothing is saved.
    ///  2. Re-seal (always, instant; user's choice): a button on a player pawn wielding the final form that swaps it
    ///     for LRW_LaevateinnSealed with charge 0, the same Destroy + AddEquipment the mod's own unseal ability uses.
    /// </summary>
    public static class LaevateinnHeatPatches
    {
        public static bool Available { get; private set; }

        private const string FinalDefName = "LRW_Laevateinn";
        private const string SealedDefName = "LRW_LaevateinnSealed";
        private const int Interval = 250;                 // a rare tick, ~4 s
        private const float HeatPerSecond = 600f;
        private const float HeatPerInterval = HeatPerSecond * Interval / 60f;
        private const float FireRadius = 7f;

        private static ThingDef finalDef, sealedDef;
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
        }

        // ───────────────────────── Heat and fires ─────────────────────────

        private static void MapPostTick_Postfix(Map __instance)
        {
            if (Find.TickManager.TicksGame % Interval != 0 || !Tweaks.LaevateinnSpecialHeat.Value) return;
            try
            {
                Map map = __instance;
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
                    if (carrier.CanEverAttachFire() && !carrier.HasAttachment(ThingDefOf.Fire))
                        carrier.TryAttachFire(Rand.Range(0.2f, 0.4f), null);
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

            int total = cellCandidates.Count + pawnCandidates.Count;
            if (total == 0) return;
            int pick = Rand.Range(0, total);
            if (pick < cellCandidates.Count)
                FireUtility.TryStartFireIn(cellCandidates[pick], map, Rand.Range(0.25f, 0.5f), wielder);
            else
                pawnCandidates[pick - cellCandidates.Count].TryAttachFire(Rand.Range(0.15f, 0.25f), wielder);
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
                defaultDesc = "Apply every seal again: the blade turns back into the fully sealed Lævateinn and its unseal " +
                              "progress is reset to 0.",
                icon = sealedDef.uiIcon,
                action = () => Reseal(pawn),
            };
        }

        private static void Reseal(Pawn pawn)
        {
            ThingWithComps primary = pawn?.equipment?.Primary;
            if (primary == null || primary.def != finalDef) return;
            var sealedBlade = (ThingWithComps)ThingMaker.MakeThing(sealedDef);
            LimbusPatches.SetLaevateinnProgress(sealedBlade, 0f);
            primary.Destroy();
            pawn.equipment.AddEquipment(sealedBlade);
            if (pawn.Spawned) sealedDef.soundInteract?.PlayOneShot(new TargetInfo(pawn.Position, pawn.Map));
        }
    }
}
