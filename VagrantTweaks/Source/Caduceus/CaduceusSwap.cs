using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.Sound;

namespace VagrantTweaks.Caduceus
{
    /// <summary>
    /// Swapping Caduceus between the vial and its forms in the bearer's hands. The swap never drops anything and
    /// doesn't end the current job: a form is made and equipped in place; the vial goes into the bearer's state hediff
    /// while a form is out (so it stays the same thing), and comes back when the form returns to the vial. A form found
    /// anywhere else (dropped, stripped, moved to an inventory by another mod) is turned back into the vial by
    /// <see cref="ProcessLooseForms"/>.
    /// </summary>
    public static class CaduceusSwap
    {
        /// <summary>True while a swap moves the equipment, so the drop/remove hooks leave it alone.</summary>
        public static bool Swapping;

        private static readonly List<ThingWithComps> looseForms = new List<ThingWithComps>();
        private static readonly Dictionary<Type, MethodInfo> applyDamage = new Dictionary<Type, MethodInfo>();
        private static AccessTools.FieldRef<Pawn_MeleeVerbs, Verb> curMeleeVerb;

        public static void Init()
        {
            curMeleeVerb = AccessTools.FieldRefAccess<Pawn_MeleeVerbs, Verb>("curMeleeVerb");
        }

        /// <summary>Takes the next shape: a weighted draw from the pool and its strikes rolled. The meter goes up only
        /// when the form held had used up its strikes (that form then leaves the pool); shifting from the vial (a draft)
        /// counts nothing (user, 2026-12-12). From the vial, a form put away with strikes left in the last two hours
        /// comes back instead, with those strikes (user, 2026-12-14: undrafting and drafting again doesn't cycle it).</summary>
        public static void ShiftToNext(Pawn p)
        {
            Hediff_CaduceusState state = Hediff_CaduceusState.For(p, true);
            if (state == null) return;
            int held = CaduceusDefs.IndexOf(p.equipment?.Primary?.def);
            bool holdsForm = held >= 0 && held < CaduceusMath.FormCount;
            if (holdsForm && (state.pendingShift || state.usesLeft <= 0))
                state.meter = CaduceusMath.CompleteForm(state.pool, held, state.meter);
            int form = holdsForm ? -1 : state.TakeResumeForm();
            if (form < 0)
            {
                form = state.NextForm(holdsForm ? held : -1);
                state.usesLeft = CaduceusMath.RollUses(CaduceusMath.TierOf(form), state.Affinity, Rand.Value);
                state.lastUseTick = Find.TickManager.TicksGame;   // a new form isn't expired at once
            }
            state.pendingShift = false;
            SwapTo(p, CaduceusDefs.Forms[form]);
        }

        /// <summary>Puts this Caduceus def in the pawn's hands in place of the Caduceus it holds.</summary>
        public static bool SwapTo(Pawn p, ThingDef def)
        {
            ThingWithComps old = p?.equipment?.Primary;
            if (old == null || def == null || !CaduceusDefs.IsCaduceus(old.def)) return false;
            if (old.def == def) return true;
            Hediff_CaduceusState state = Hediff_CaduceusState.For(p, true);
            if (state == null) return false;
            Swapping = true;
            WeaponFormPatches.Begin(old);
            ThingWithComps made = null;
            try
            {
                if (CaduceusDefs.IsVial(old.def))
                {
                    p.equipment.Remove(old);
                    state.StoreVial(old);
                }
                else
                    p.equipment.DestroyEquipment(old);

                made = CaduceusDefs.IsVial(def) ? state.TakeVial() : null;
                if (made == null) made = (ThingWithComps)ThingMaker.MakeThing(def);
                p.equipment.AddEquipment(made);
                ResetMeleeVerb(p);
                // The swap sound setting: Limbus' shape-changing sound, or no sound at all when off, whatever the
                // Limbus sounds setting (user, 2026-12-12).
                if (p.Spawned && Tweaks.CaduceusSwapSound.Value)
                    CaduceusDefs.ShiftSound?.PlayOneShot(new TargetInfo(p.Position, p.Map));
            }
            finally
            {
                Swapping = false;
                WeaponFormPatches.End(p, old, made);
            }
            return true;
        }

        /// <summary>Back to the vial (the same one), if the pawn holds a form. A form with strikes left is remembered,
        /// with them, for the next shift from the vial (Hediff_CaduceusState.TakeResumeForm).</summary>
        public static void RevertToVial(Pawn p)
        {
            if (!CaduceusDefs.IsForm(p?.equipment?.Primary?.def)) return;
            Hediff_CaduceusState state = Hediff_CaduceusState.For(p, false);
            int held = CaduceusDefs.IndexOf(p.equipment.Primary.def);
            // A form whose strikes ran out (its shift not made yet) still counts.
            bool spent = state != null && (state.pendingShift || state.usesLeft <= 0);
            if (state != null && state.pendingShift)
                state.meter = CaduceusMath.CompleteForm(state.pool, held, state.meter);
            SwapTo(p, CaduceusDefs.Vial);
            if (state != null)
            {
                state.pendingShift = false;
                state.resumeForm = spent ? -1 : held;
                if (spent) state.usesLeft = 0;
            }
        }

        private static void ResetMeleeVerb(Pawn p)
        {
            if (curMeleeVerb != null && p.meleeVerbs != null) curMeleeVerb(p.meleeVerbs) = null;
        }

        // ───────────── Loose forms ─────────────

        public static void QueueLooseForm(ThingWithComps form)
        {
            if (form != null && !looseForms.Contains(form)) looseForms.Add(form);
        }

        /// <summary>
        /// Every frame (Game.UpdatePlay postfix): turns each queued form that is no longer in a pawn's hands into the
        /// vial, in the same place (on the ground or in the same container). The vial is the bearer's own when it is
        /// still in their state hediff, else a new one.
        /// </summary>
        public static void ProcessLooseForms()
        {
            if (looseForms.Count == 0) return;
            var forms = new List<ThingWithComps>(looseForms);
            looseForms.Clear();
            foreach (ThingWithComps form in forms)
            {
                try
                {
                    FixLooseForm(form);
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("[Vagrant Tweaks] Caduceus could not turn a loose form back into the vial: " + e, 0x56A61A1A);
                }
            }
        }

        private static void FixLooseForm(ThingWithComps form)
        {
            if (form.Destroyed || form.ParentHolder is Pawn_EquipmentTracker) return;
            Pawn bearer = form.GetComp<CompCaduceus>()?.bearer;
            ThingWithComps vial = null;
            Hediff_CaduceusState state = bearer == null ? null : Hediff_CaduceusState.For(bearer, false);
            if (state != null && !CaduceusDefs.IsForm(bearer.equipment?.Primary?.def)) vial = state.TakeVial();
            if (vial == null) vial = (ThingWithComps)ThingMaker.MakeThing(CaduceusDefs.Vial);

            if (form.Spawned)
            {
                Map map = form.Map;
                IntVec3 cell = form.Position;
                bool forbidden = form.IsForbidden(Faction.OfPlayer);
                WeaponFormPatches.Begin(form);
                form.Destroy();
                GenPlace.TryPlaceThing(vial, cell, map, ThingPlaceMode.Near);
                WeaponFormPatches.End(null, form, vial);
                if (vial.Spawned) vial.SetForbidden(forbidden, false);
            }
            else if (form.holdingOwner != null)
            {
                ThingOwner owner = form.holdingOwner;
                owner.Remove(form);
                WeaponFormPatches.Begin(form);
                form.Destroy();
                bool added = owner.TryAdd(vial);
                if (!added && state != null) state.StoreVial(vial);
                WeaponFormPatches.End((owner.Owner as Pawn_InventoryTracker)?.pawn, form, vial);
            }
            else
            {
                WeaponFormPatches.Begin(form);
                form.Destroy();
                if (state != null) state.StoreVial(vial);
                else vial.Destroy();
                WeaponFormPatches.End(null, form, state != null ? vial : null);
            }
        }

        // ───────────── Furioso replica ─────────────

        /// <summary>Starts Furioso replica (player cast or AI), and adds a stack of Indulgence in the prescripts.</summary>
        public static void BeginFurioso(Pawn p, Pawn target)
        {
            Hediff_CaduceusState state = Hediff_CaduceusState.For(p, true);
            if (state == null || state.FuriosoRunning) return;
            AddIndulgenceStack(p);
            state.StartFurioso(target);
        }

        /// <summary>Non-player bearers use Furioso replica on a random standing hostile within 15 tiles once the
        /// meter is full (user: raiders can use it; targets picked at random).</summary>
        public static void TryAIFurioso(Pawn p, Hediff_CaduceusState state)
        {
            if (state.meter < CaduceusMath.FormCount || state.FuriosoRunning) return;
            if (p.Faction == Faction.OfPlayer || p.WorkTagIsDisabled(WorkTags.Violent) || p.stances.FullBodyBusy) return;
            var targets = new List<Pawn>();
            IReadOnlyList<Pawn> pawns = p.Map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn t = pawns[i];
                if (t == p || t.Dead || t.Downed || !t.HostileTo(p) || !t.Position.InHorDistOf(p.Position, Hediff_CaduceusState.FuriosoRange)) continue;
                targets.Add(t);
            }
            if (targets.Count > 0) BeginFurioso(p, targets.RandomElement());
        }

        public static void AddIndulgenceStack(Pawn p)
        {
            if (CaduceusDefs.Indulgence == null || p.health == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(CaduceusDefs.Indulgence);
            if (h == null)
            {
                h = HediffMaker.MakeHediff(CaduceusDefs.Indulgence, p);
                h.Severity = 1f;
                p.health.AddHediff(h);
                return;
            }
            h.Severity = Math.Min(3f, h.Severity + 1f);
            h.TryGetComp<HediffComp_Disappears>()?.ResetElapsedTicks();
        }

        /// <summary>Applies a melee verb's damage directly (no hit or dodge roll): vanilla's protected
        /// Verb_MeleeAttack.ApplyMeleeDamageToTarget, or Combat Extended's override.</summary>
        public static void ApplyMeleeDamage(Verb verb, Pawn target, AccessTools.FieldRef<Verb, LocalTargetInfo> currentTarget)
        {
            Type type = verb.GetType();
            if (!applyDamage.TryGetValue(type, out MethodInfo m))
            {
                m = AccessTools.Method(type, "ApplyMeleeDamageToTarget", new[] { typeof(LocalTargetInfo) });
                applyDamage[type] = m;
            }
            if (m == null) return;
            var info = new LocalTargetInfo(target);
            currentTarget(verb) = info;
            m.Invoke(verb, new object[] { info });
        }
    }
}
