using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Playable Apocriton: personal shield generator fix (always on).
    ///
    /// The apocriton race has a built-in shield, PlayableApocriton.CompPA_ApocritonShield (a vanilla CompShield subclass
    /// with blocksRangedWeapons = false), that only works while the personal shield generator implant is installed. In the
    /// user's save it was full (energy 3 = 300%) but stuck "resetting" with ticksToReset near int.MaxValue (~2.14 billion
    /// ticks, counting down one per tick), so it neither absorbed nor drew and ranged damage went straight through.
    ///
    /// Cause: a save-key clash. All of a thing's comps save into the same XML node, and on load Scribe_Values reads the
    /// first element with the key. VEF adds CompAbilities (a VEF.CompShieldBubble subclass, not a vanilla CompShield) to
    /// every humanlike race, the apocriton included, and it saves "energy" and "ticksToReset" too, keeping its own timer
    /// parked at int.MaxValue. Scribe also leaves out a value equal to its default, and an active shield's timer (-1) is
    /// the default, so a save made while the apocriton's shield was up held only VEF's "ticksToReset"; on load the shield
    /// read VEF's int.MaxValue and stuck. (Confirmed in the user's log: once un-stuck it absorbed hits, broke and reset
    /// like a belt.) The fix:
    ///  - The working shield also saves its timer and energy under its own keys (vagrantTweaks_shieldTicksToReset /
    ///    vagrantTweaks_shieldEnergy, always written) and restores them on load, so the clash can't reach it. Saves stay
    ///    loadable without this mod (the extra keys are ignored).
    ///  - Safety net for saves made before that: a reset timer longer than a day can only be this bug, so the shield is
    ///    brought straight back up (timer -1, keeping its energy); one between the shield's own reset time and a day is
    ///    cut back to that time (vanilla 3200 ticks if the shield's own value is absurd too). A broken shield still
    ///    waits its normal downtime.
    ///  - Only one shield works on an apocriton: Playable Apocriton's own (the first CompPA_ApocritonShield, else the
    ///    first CompShield). Any other built-in vanilla CompShield is held inert: never ticks, stays "resetting" with no
    ///    energy (so neither vanilla's nor CE's absorb code uses it, and it isn't drawn), and shows no gizmo.
    ///  - The working shield follows shield belt logic. CompShield's code is shared by belts and built-in shields, with
    ///    one built-in-only rule: a shield on a pawn is Disabled while that pawn is charging or in self-shutdown (the
    ///    apocriton does both at mech chargers and when its energy runs out). A belt stays up through both, so for the
    ///    working shield that rule is undone (ShieldState postfix: Active or Resetting from its timer, as for a belt).
    ///    The only other built-in-only rule, "show the bubble while a selected colony mech", never applies: the
    ///    apocriton's flesh type isn't Mechanoid, so it isn't a colony mech. Shield properties are the belt's defaults
    ///    (reset 3200 ticks, energy on reset 0.2, 0.033 energy per damage) except the bigger bubble.
    /// Ranged weapons (the one intended difference from a belt): a pawn's own comps are never asked whether a verb may
    /// fire (vanilla only asks worn apparel), and the comp has blocksRangedWeapons = false, so the shield never blocks
    /// shooting. Playable Apocriton's own "shield blocks shooting" option is separate and left alone (off by default).
    /// </summary>
    public static class ApocritonShieldPatches
    {
        public static bool Present { get; private set; }
        public static bool Available { get; private set; }

        private const int VanillaResetTicks = 3200;   // CompProperties_Shield.startingTicksToReset default
        private const int MaxSaneResetTicks = 60000;  // one in-game day

        private static ThingDef apocritonDef;
        private static Type apocritonShieldType;

        private static readonly AccessTools.FieldRef<CompShield, int> ticksToResetRef =
            AccessTools.FieldRefAccess<CompShield, int>("ticksToReset");
        private static readonly AccessTools.FieldRef<CompShield, float> energyRef =
            AccessTools.FieldRefAccess<CompShield, float>("energy");

        public static void Init(Harmony harmony)
        {
            apocritonDef = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.ApocritonDef);
            apocritonShieldType = AccessTools.TypeByName("PlayableApocriton.CompPA_ApocritonShield");
            if (apocritonDef == null) return;
            Present = true;
            if (apocritonShieldType == null)
            {
                Log.Warning("[Vagrant Tweaks] Playable Apocriton's shield comp not found. Apocriton shield fix skipped.");
                return;
            }

            var tick = AccessTools.DeclaredMethod(typeof(CompShield), nameof(CompShield.CompTick));
            var absorb = AccessTools.DeclaredMethod(typeof(CompShield), nameof(CompShield.PostPreApplyDamage));
            var gizmos = AccessTools.DeclaredMethod(typeof(CompShield), nameof(CompShield.CompGetGizmosExtra));
            var state = AccessTools.DeclaredPropertyGetter(typeof(CompShield), nameof(CompShield.ShieldState));
            var expose = AccessTools.DeclaredMethod(typeof(CompShield), nameof(CompShield.PostExposeData));
            if (tick == null || absorb == null || gizmos == null || state == null || expose == null)
            {
                Log.Warning("[Vagrant Tweaks] Vanilla CompShield changed. Apocriton shield fix skipped.");
                return;
            }
            // Priority.First: runs before CE's PostPreApplyDamage prefix, which replaces vanilla's absorb code.
            harmony.Patch(tick, prefix: new HarmonyMethod(typeof(ApocritonShieldPatches), nameof(CompTick_Prefix)) { priority = Priority.First });
            harmony.Patch(absorb, prefix: new HarmonyMethod(typeof(ApocritonShieldPatches), nameof(PostPreApplyDamage_Prefix)) { priority = Priority.First });
            harmony.Patch(gizmos, postfix: new HarmonyMethod(typeof(ApocritonShieldPatches), nameof(CompGetGizmosExtra_Postfix)));
            harmony.Patch(state, postfix: new HarmonyMethod(typeof(ApocritonShieldPatches), nameof(ShieldState_Postfix)));
            harmony.Patch(expose, postfix: new HarmonyMethod(typeof(ApocritonShieldPatches), nameof(PostExposeData_Postfix)));
            Available = true;
        }

        // Defaults no real value can have, so Scribe always writes both keys, and a missing key (older save) is visible.
        private const int NoSavedTicks = int.MinValue;
        private const float NoSavedEnergy = -1f;

        /// <summary>
        /// Saves the working shield's timer and energy under keys of its own and restores them on load, after vanilla's
        /// PostExposeData (which may have read VEF's CompAbilities values under the shared "energy"/"ticksToReset" keys).
        /// </summary>
        public static void PostExposeData_Postfix(CompShield __instance)
        {
            try
            {
                if (Scribe.mode != LoadSaveMode.Saving && Scribe.mode != LoadSaveMode.LoadingVars) return;
                if (IsWorkingShield(__instance) != true) return;
                int ticks = ticksToResetRef(__instance);
                float energy = energyRef(__instance);
                Scribe_Values.Look(ref ticks, "vagrantTweaks_shieldTicksToReset", NoSavedTicks);
                Scribe_Values.Look(ref energy, "vagrantTweaks_shieldEnergy", NoSavedEnergy);
                if (Scribe.mode != LoadSaveMode.LoadingVars) return;
                if (ticks != NoSavedTicks) ticksToResetRef(__instance) = ticks;
                if (energy >= 0f) energyRef(__instance) = energy;
                Sanitize(__instance);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Apocriton shield fix failed: " + e, 0x56A61A0A);
            }
        }

        /// <summary>Null when the shield isn't on an apocriton; otherwise whether it is the one working shield.</summary>
        private static bool? IsWorkingShield(CompShield shield)
        {
            if (!(shield.parent is Pawn pawn) || pawn.def != apocritonDef) return null;
            CompShield first = null;
            List<ThingComp> comps = pawn.AllComps;
            for (int i = 0; i < comps.Count; i++)
            {
                if (!(comps[i] is CompShield s)) continue;
                if (apocritonShieldType.IsInstanceOfType(s)) return s == shield;
                if (first == null) first = s;
            }
            return first == shield;
        }

        private static int ResetCap(CompShield shield)
        {
            int own = shield.Props?.startingTicksToReset ?? VanillaResetTicks;
            return own > 0 && own <= MaxSaneResetTicks ? own : VanillaResetTicks;
        }

        /// <summary>Holds an extra shield "resetting" with no energy: no absorbing (vanilla or CE), no drawing.</summary>
        private static void HoldInert(CompShield shield)
        {
            if (ticksToResetRef(shield) <= 0) ticksToResetRef(shield) = 1;
            energyRef(shield) = 0f;
        }

        private static void Sanitize(CompShield shield)
        {
            int ticks = ticksToResetRef(shield);
            if (ticks > MaxSaneResetTicks) ticksToResetRef(shield) = -1; // stuck, not broken: back up now, energy kept
            else
            {
                int cap = ResetCap(shield);
                if (ticks > cap) ticksToResetRef(shield) = cap;
            }
        }

        public static bool CompTick_Prefix(CompShield __instance)
        {
            try
            {
                bool? working = IsWorkingShield(__instance);
                if (working == null) return true;
                if (working == false)
                {
                    HoldInert(__instance);
                    return false; // never ticks, so it never counts down to a reset
                }
                Sanitize(__instance);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Apocriton shield fix failed: " + e, 0x56A61A0A);
            }
            return true;
        }

        public static bool PostPreApplyDamage_Prefix(CompShield __instance, ref bool absorbed)
        {
            try
            {
                bool? working = IsWorkingShield(__instance);
                if (working == null) return true;
                if (working == false)
                {
                    // CE's own prefix still runs after this one; held inert, it sees a resetting shield and absorbs nothing.
                    HoldInert(__instance);
                    absorbed = false;
                    return false;
                }
                Sanitize(__instance);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Apocriton shield fix failed: " + e, 0x56A61A0A);
            }
            return true;
        }

        // Shield belt logic: vanilla disables a built-in shield while its pawn charges or self-shuts-down; a belt doesn't.
        // Only runs past the first check when vanilla said Disabled, which is rare, so it costs nothing in combat.
        public static void ShieldState_Postfix(CompShield __instance, ref ShieldState __result)
        {
            if (__result != ShieldState.Disabled) return;
            try
            {
                if (IsWorkingShield(__instance) != true) return;
                CompCanBeDormant dormant = __instance.parent.GetComp<CompCanBeDormant>();
                if (dormant != null && !dormant.Awake) return;
                __result = ticksToResetRef(__instance) <= 0 ? ShieldState.Active : ShieldState.Resetting;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Apocriton shield fix failed: " + e, 0x56A61A0A);
            }
        }

        public static IEnumerable<Gizmo> CompGetGizmosExtra_Postfix(IEnumerable<Gizmo> __result, CompShield __instance)
        {
            bool hide = false;
            try
            {
                hide = IsWorkingShield(__instance) == false;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Apocriton shield fix failed: " + e, 0x56A61A0A);
            }
            if (hide) yield break;
            foreach (Gizmo g in __result) yield return g;
        }
    }
}
