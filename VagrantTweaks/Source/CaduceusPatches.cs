using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using VagrantTweaks.Caduceus;

namespace VagrantTweaks
{
    /// <summary>
    /// Vagrant Tweaks - Additions: Caduceus, Rien's vial (1.7/Patches/Caduceus.xml, Source/Caduceus/). The vial shifts
    /// into nine forms while its bearer fights:
    ///  - Drafting a bearer holding the vial shifts it into a form; undrafting a bearer holding a form brings the vial
    ///    back (Pawn_DraftController.Drafted setter postfix). Drafting again within two hours of the last attack brings
    ///    the same form back with the strikes it had left (user, 2026-12-14; CaduceusSwap.ShiftToNext).
    ///  - Undrafted and non-player bearers shift at their first melee attack (Pawn_MeleeVerbs.TryMeleeAttack prefix,
    ///    which also drops the vial's verb so the attack is made with the form).
    ///  - Each melee attack made with a form that connects counts as one of its strikes, however many pawns it hits; a
    ///    miss, dodge or parry doesn't (user, 2026-12-14). Verb_MeleeAttack.TryCastShot, and Combat Extended's
    ///    Verb_MeleeAttackCE.TryCastShot, which doesn't call it; both return true only on a hit. The state hediff shifts
    ///    the form at once when they run out.
    ///  - A form never leaves a bearer's hands: dropping or moving it to a container turns it back into the vial first
    ///    (Pawn_EquipmentTracker.TryDropEquipment, TryTransferEquipmentToContainer, DropAllEquipment prefixes); any
    ///    other route is caught after the fact (Notify_EquipmentRemoved postfix, and CompCaduceus for spawned or
    ///    loaded forms) and fixed every frame (Game.UpdatePlay postfix).
    ///  - The charge meter is added to the bearer's gizmos (Pawn_EquipmentTracker.GetGizmos postfix).
    ///  - The poses are drawn by a PawnRenderUtility.DrawEquipmentAiming prefix (CaduceusDraw), and Furioso
    ///    replica's dashes by a Pawn_DrawTracker.DrawPos postfix (CaduceusDash).
    ///  - A bearer in Furioso replica can't be stunned (StunHandler.StunFor prefix; user, 2026-12-12), and its melee
    ///    dodge chance is 200%, after the stat's curve (StatPart_FuriosoDodge; user, 2026-12-13).
    ///  - With Combat Extended, the bearer can't be suppressed during Furioso replica and each strike suppresses the
    ///    hostile pawns around (CaduceusSuppression; user, 2026-12-13).
    ///  - In god mode, a "DEV: Fill Caduceus" button fills the meter (user, 2026-12-13).
    ///  - The Swap sound setting also silences the monosword equip sound (the defs' soundInteract, ApplySettings).
    ///  - The Limbus sounds setting swaps the forms' hit sounds (meleeHitSound, ApplySettings).
    ///  - Indulgence in the prescripts adds ranged dodge chance (CaduceusRangedDodge).
    /// </summary>
    public static class CaduceusPatches
    {
        /// <summary>Caduceus' defs were loaded (the toggle was on at startup).</summary>
        public static bool Present { get; private set; }
        /// <summary>Every hook it needs was found and patched.</summary>
        public static bool Available { get; private set; }

        private static readonly System.Collections.Generic.Dictionary<ThingDef, SoundDef> equipSounds =
            new System.Collections.Generic.Dictionary<ThingDef, SoundDef>();
        // Each form's own meleeHitSound (the monosword's) and its Limbus one (VT_CaduceusHit_<form>, none for the rapier).
        private static readonly System.Collections.Generic.Dictionary<ThingDef, SoundDef> hitSounds =
            new System.Collections.Generic.Dictionary<ThingDef, SoundDef>();
        private static readonly System.Collections.Generic.Dictionary<ThingDef, SoundDef> limbusHitSounds =
            new System.Collections.Generic.Dictionary<ThingDef, SoundDef>();

        public static void Init(Harmony harmony)
        {
            if (DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.CaduceusDef) == null) return;
            Present = true;
            if (!CaduceusDefs.Resolve()) return;

            MethodInfo drafted = AccessTools.PropertySetter(typeof(Pawn_DraftController), nameof(Pawn_DraftController.Drafted));
            MethodInfo meleeAttack = AccessTools.Method(typeof(Pawn_MeleeVerbs), nameof(Pawn_MeleeVerbs.TryMeleeAttack));
            MethodInfo castShot = AccessTools.DeclaredMethod(typeof(Verb_MeleeAttack), "TryCastShot");
            MethodInfo drop = AccessTools.Method(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.TryDropEquipment));
            MethodInfo transfer = AccessTools.Method(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.TryTransferEquipmentToContainer));
            MethodInfo dropAll = AccessTools.Method(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.DropAllEquipment));
            MethodInfo removed = AccessTools.Method(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.Notify_EquipmentRemoved));
            MethodInfo gizmos = AccessTools.Method(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.GetGizmos));
            MethodInfo update = AccessTools.Method(typeof(Game), nameof(Game.UpdatePlay));
            MethodInfo stun = AccessTools.Method(typeof(StunHandler), nameof(StunHandler.StunFor));
            if (drafted == null || meleeAttack == null || castShot == null || drop == null || transfer == null ||
                dropAll == null || removed == null || gizmos == null || update == null)
            {
                Log.Warning("[Vagrant Tweaks] RimWorld's drafting, melee or equipment code changed shape; Caduceus' shifting is skipped.");
                return;
            }

            CaduceusSwap.Init();
            harmony.Patch(drafted, prefix: new HarmonyMethod(typeof(CaduceusPatches), nameof(Drafted_Prefix)),
                postfix: new HarmonyMethod(typeof(CaduceusPatches), nameof(Drafted_Postfix)));
            harmony.Patch(meleeAttack, prefix: new HarmonyMethod(typeof(CaduceusPatches), nameof(TryMeleeAttack_Prefix)));
            var castPrefix = new HarmonyMethod(typeof(CaduceusPatches), nameof(TryCastShot_Prefix));
            var castPostfix = new HarmonyMethod(typeof(CaduceusPatches), nameof(TryCastShot_Postfix));
            harmony.Patch(castShot, prefix: castPrefix, postfix: castPostfix);
            Type ceVerb = AccessTools.TypeByName("CombatExtended.Verb_MeleeAttackCE");
            MethodInfo ceCast = ceVerb == null ? null : AccessTools.DeclaredMethod(ceVerb, "TryCastShot");
            if (ceCast != null) harmony.Patch(ceCast, prefix: castPrefix, postfix: castPostfix);
            harmony.Patch(drop, prefix: new HarmonyMethod(typeof(CaduceusPatches), nameof(DropOrTransfer_Prefix)));
            harmony.Patch(transfer, prefix: new HarmonyMethod(typeof(CaduceusPatches), nameof(DropOrTransfer_Prefix)));
            harmony.Patch(dropAll, prefix: new HarmonyMethod(typeof(CaduceusPatches), nameof(DropAll_Prefix)));
            harmony.Patch(removed, postfix: new HarmonyMethod(typeof(CaduceusPatches), nameof(EquipmentRemoved_Postfix)));
            harmony.Patch(gizmos, postfix: new HarmonyMethod(typeof(CaduceusPatches), nameof(GetGizmos_Postfix)));
            harmony.Patch(update, postfix: new HarmonyMethod(typeof(CaduceusPatches), nameof(UpdatePlay_Postfix)));
            CaduceusDraw.Init(harmony);
            CaduceusDash.Init(harmony);
            if (stun != null) harmony.Patch(stun, prefix: new HarmonyMethod(typeof(CaduceusPatches), nameof(StunFor_Prefix)));
            else Log.Warning("[Vagrant Tweaks] RimWorld's stun code changed shape; Furioso replica's bearer can be stunned.");
            equipSounds.Clear();
            if (CaduceusDefs.Vial != null) equipSounds[CaduceusDefs.Vial] = CaduceusDefs.Vial.soundInteract;
            foreach (ThingDef f in CaduceusDefs.Forms) if (f != null) equipSounds[f] = f.soundInteract;
            hitSounds.Clear();
            limbusHitSounds.Clear();
            for (int i = 0; i < CaduceusDefs.Forms.Length; i++)
            {
                ThingDef f = CaduceusDefs.Forms[i];
                if (f == null) continue;
                hitSounds[f] = f.meleeHitSound;
                SoundDef limbus = DefDatabase<SoundDef>.GetNamedSilentFail("VT_CaduceusHit_" + CaduceusDefs.FormKeys[i]);
                if (limbus != null) limbusHitSounds[f] = limbus;
            }
            CaduceusRangedDodge.Init(harmony);
            CaduceusSuppression.Init(harmony);
            if (!StatPart_FuriosoDodge.Init(harmony))
                Log.Warning("[Vagrant Tweaks] The stat code changed shape; Furioso replica's melee dodge is skipped.");
            Available = true;
        }

        /// <summary>Swap sound on: no monosword equip sound when Caduceus is picked up (user, 2026-12-12); off: the
        /// defs' own (Interact_MonoSword). Limbus sounds on: each form hits with its Limbus sounds (user, 2026-12-13;
        /// vanilla and CE melee and Furioso replica all read meleeHitSound); off: the monosword's. Live.</summary>
        public static void ApplySettings()
        {
            bool silence = Tweaks.CaduceusSwapSound.Value;
            foreach (var kv in equipSounds) kv.Key.soundInteract = silence ? null : kv.Value;
            bool limbus = Tweaks.CaduceusLimbusSounds.Value;
            foreach (var kv in hitSounds)
                kv.Key.meleeHitSound = limbus && limbusHitSounds.TryGetValue(kv.Key, out SoundDef l) ? l : kv.Value;
        }

        private static Pawn PawnOf(Pawn_EquipmentTracker tracker) => tracker?.pawn;

        private static bool StunFor_Prefix(StunHandler __instance)
        {
            try
            {
                return !(__instance.parent is Pawn p && Hediff_CaduceusState.InFurioso(p));
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Furioso replica's stun immunity failed: " + e, 0x56A61A1C);
                return true;
            }
        }

        private static void Drafted_Prefix(Pawn_DraftController __instance, out bool __state) => __state = __instance.Drafted;

        private static void Drafted_Postfix(Pawn_DraftController __instance, bool value, bool __state)
        {
            if (value == __state) return;
            try
            {
                Pawn p = __instance.pawn;
                ThingDef held = p?.equipment?.Primary?.def;
                if (value && CaduceusDefs.IsVial(held) && p.Spawned) CaduceusSwap.ShiftToNext(p);
                else if (!value && CaduceusDefs.IsForm(held) && !(Hediff_CaduceusState.For(p, false)?.FuriosoRunning ?? false))
                    CaduceusSwap.RevertToVial(p);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Caduceus draft shift failed: " + e, 0x56A61A1A);
            }
        }

        private static void TryMeleeAttack_Prefix(Pawn_MeleeVerbs __instance, ref Verb verbToUse)
        {
            try
            {
                Pawn p = __instance.Pawn;
                if (p == null || !p.Spawned || p.stances.FullBodyBusy) return;
                ThingDef held = p.equipment?.Primary?.def;
                if (!CaduceusDefs.IsCaduceus(held)) return;   // every other pawn's attack: no hediff lookup
                Hediff_CaduceusState state = Hediff_CaduceusState.For(p, false);
                if (state != null && state.FuriosoRunning) return;   // Furioso replica picks the forms itself
                // The vial shifts first; a form whose strikes are used up shifts now if the state hasn't yet.
                bool shift = CaduceusDefs.IsVial(held) || (CaduceusDefs.IsForm(held) && (state?.pendingShift ?? false));
                if (!shift) return;
                CaduceusSwap.ShiftToNext(p);
                verbToUse = null;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Caduceus attack shift failed: " + e, 0x56A61A1A);
            }
        }

        // __state: the target, when an attack with a form is really made (TryCastShot returns early, without attacking,
        // when the caster is busy or not spawned); null otherwise, so every other melee attack costs one dictionary lookup.
        private static void TryCastShot_Prefix(Verb __instance, out Thing __state)
        {
            __state = null;
            if (!CaduceusDefs.IsForm(__instance.EquipmentSource?.def)) return;
            Pawn p = __instance.CasterPawn;
            if (p != null && p.Spawned && !p.stances.FullBodyBusy) __state = __instance.CurrentTarget.Thing ?? p;
        }

        private static void TryCastShot_Postfix(Verb __instance, Thing __state, bool __result)
        {
            if (__state == null) return;
            // The scythe, greatsword and whip also hit enemies next to the bearer; first, since counting the strike
            // below may shift the form away.
            int extraHits = MeleeCleavePatches.Cleave(__instance, __state, __result);
            try
            {
                // One strike if the attack connected with anything: its target, or (the scythe, whose sweep hits the
                // pawns around even when the target dodges) a pawn next to the bearer. Attacks made between Furioso
                // replica's sets don't count toward a form's strikes.
                Hediff_CaduceusState state = Hediff_CaduceusState.For(__instance.CasterPawn, true);
                if (state != null && !state.FuriosoRunning) state.RegisterUse(__result || extraHits > 0);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Caduceus strike count failed: " + e, 0x56A61A1A);
            }
        }

        private static void DropOrTransfer_Prefix(Pawn_EquipmentTracker __instance, ref ThingWithComps eq)
        {
            if (CaduceusSwap.Swapping || eq == null || !CaduceusDefs.IsForm(eq.def) || __instance.Primary != eq) return;
            try
            {
                CaduceusSwap.RevertToVial(PawnOf(__instance));
                if (CaduceusDefs.IsVial(__instance.Primary?.def)) eq = __instance.Primary;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Caduceus could not turn a dropped form back into the vial: " + e, 0x56A61A1A);
            }
        }

        private static void DropAll_Prefix(Pawn_EquipmentTracker __instance)
        {
            if (CaduceusSwap.Swapping || !CaduceusDefs.IsForm(__instance.Primary?.def)) return;
            try
            {
                CaduceusSwap.RevertToVial(PawnOf(__instance));
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Caduceus could not turn a dropped form back into the vial: " + e, 0x56A61A1A);
            }
        }

        private static void EquipmentRemoved_Postfix(ThingWithComps eq)
        {
            if (!CaduceusSwap.Swapping && eq != null && CaduceusDefs.IsForm(eq.def)) CaduceusSwap.QueueLooseForm(eq);
        }

        private static System.Collections.Generic.IEnumerable<Gizmo> GetGizmos_Postfix(
            System.Collections.Generic.IEnumerable<Gizmo> __result, Pawn_EquipmentTracker __instance)
        {
            foreach (Gizmo g in __result) yield return g;
            Pawn p = PawnOf(__instance);
            if (p == null || p.Faction != Faction.OfPlayer || !CaduceusDefs.IsCaduceus(p.equipment?.Primary?.def)) yield break;
            Hediff_CaduceusState state = Hediff_CaduceusState.For(p, false);
            if (p.Drafted || (state != null && state.meter > 0)) yield return new Gizmo_CaduceusMeter(p);
            // God mode: fill the meter at once (user, 2026-12-13).
            if (DebugSettings.godMode)
                yield return new Command_Action
                {
                    defaultLabel = "DEV: Fill Caduceus",
                    defaultDesc = "Sets Caduceus' meter to 9 / 9, so Furioso replica is ready.",
                    icon = BaseContent.BadTex,   // the red X other dev buttons show (user, 2026-12-13)
                    action = () =>
                    {
                        Hediff_CaduceusState s = Hediff_CaduceusState.For(p, true);
                        if (s != null) s.meter = CaduceusMath.FormCount;
                    }
                };
        }

        private static void UpdatePlay_Postfix()
        {
            CaduceusSwap.ProcessLooseForms();
            CaduceusDash.Prune();
            Hediff_CaduceusState.PruneRunning();
        }
    }
}
