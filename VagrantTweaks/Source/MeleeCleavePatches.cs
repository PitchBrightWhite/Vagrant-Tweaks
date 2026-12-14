using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using VagrantTweaks.Caduceus;

namespace VagrantTweaks
{
    /// <summary>
    /// Caduceus forms whose melee attacks also hit other enemy pawns next to the bearer (user, 2026-12-13):
    ///  - the scythe: every attack, hit or miss, hits all of them;
    ///  - the greatsword and the whip (the user's "chain"): every attack that hits a pawn also hits two of them,
    ///    picked at random.
    /// Furioso replica's strikes with those forms do the same (they always hit). (Dihui was here too at first; the
    /// user then asked for it to hit only its target and leave bladetrails on the adjacent enemies instead:
    /// DihuiBladetrailPatches.Spread.)
    /// After an attack is made (Verb_MeleeAttack.TryCastShot, or Combat Extended's Verb_MeleeAttackCE.TryCastShot; both
    /// return true only when the attack landed; CaduceusPatches' postfix on them calls Cleave, so each melee attack in
    /// the game goes through one hook, not two), the same verb's damage is applied, with no hit roll, to the other
    /// spawned pawns hostile to the attacker, not downed, in the eight cells around it.
    /// The verb's own on-hit effects follow; these extra hits don't count as attacks (Caduceus'
    /// strikes, Laevateinn charge from the attack itself).
    /// </summary>
    public static class MeleeCleavePatches
    {
        private const int ErrorId = 0x56A61A24;

        private const int GreatswordIndex = 5, WhipIndex = 7;
        private const int TwoTargets = 2;

        private static ThingDef scythe, greatsword, whip;
        private static AccessTools.FieldRef<Verb, LocalTargetInfo> currentTargetRef;
        private static readonly List<Pawn> targets = new List<Pawn>();
        private static bool cleaving;

        public static void Init(Harmony harmony)
        {
            scythe = CaduceusDefs.Forms != null && CaduceusDefs.Forms.Length > CaduceusMath.ScytheIndex
                ? CaduceusDefs.Forms[CaduceusMath.ScytheIndex] : null;
            if (scythe == null) return;
            greatsword = CaduceusDefs.Forms[GreatswordIndex];
            whip = CaduceusDefs.Forms[WhipIndex];
            currentTargetRef = AccessTools.FieldRefAccess<Verb, LocalTargetInfo>("currentTarget");
        }

        /// <summary>Fills <paramref name="into"/> with the spawned pawns hostile to the caster, not dead or downed, in
        /// the eight cells around it, other than <paramref name="exclude"/>; at most <paramref name="max"/>, picked at
        /// random when there are more. Shared with Dihui's bladetrails on adjacent enemies.</summary>
        public static void AdjacentEnemies(Pawn caster, Thing exclude, int max, List<Pawn> into)
        {
            into.Clear();
            Map map = caster?.Map;
            if (map == null || max <= 0) return;
            foreach (IntVec3 c in GenAdjFast.AdjacentCells8Way(caster.Position))
            {
                if (!c.InBounds(map)) continue;
                List<Thing> things = c.GetThingList(map);
                for (int i = 0; i < things.Count; i++)
                    if (things[i] is Pawn p && p != exclude && p != caster && !p.Dead && !p.Downed
                        && p.HostileTo(caster) && !into.Contains(p))
                        into.Add(p);
            }
            if (into.Count > max)
            {
                into.Shuffle();
                into.RemoveRange(max, into.Count - max);
            }
        }

        // How many adjacent enemies an attack with this weapon also hits (int.MaxValue: all), or 0.
        private static int ExtraTargets(ThingDef weapon, Thing mainTarget, bool hit)
        {
            if (weapon == null) return 0;
            if (weapon == scythe) return int.MaxValue;
            if ((weapon == greatsword || weapon == whip) && hit && mainTarget is Pawn) return TwoTargets;
            return 0;
        }

        /// <summary>The verb's damage on the enemy pawns adjacent to its caster other than the main target: all of them
        /// for the scythe, two at random for the greatsword and the whip when the attack hit a pawn. Returns how many
        /// were hit.</summary>
        public static int Cleave(Verb verb, Thing mainTarget, bool hit = true)
        {
            Pawn caster = verb?.CasterPawn;
            if (cleaving || caster?.Map == null) return 0;
            int max = ExtraTargets(verb.EquipmentSource?.def, mainTarget, hit);
            if (max <= 0) return 0;
            int count = 0;
            cleaving = true;
            LocalTargetInfo saved = currentTargetRef(verb);
            try
            {
                AdjacentEnemies(caster, mainTarget, max, targets);
                foreach (Pawn p in targets)
                {
                    if (!p.Spawned || p.Dead) continue;
                    CaduceusSwap.ApplyMeleeDamage(verb, p, currentTargetRef);
                    count++;
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Hitting adjacent enemies failed: " + e, ErrorId);
            }
            finally
            {
                currentTargetRef(verb) = saved;
                targets.Clear();
                cleaving = false;
            }
            return count;
        }
    }
}
