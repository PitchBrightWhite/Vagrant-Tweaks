using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace VagrantTweaks.Caduceus
{
    /// <summary>
    /// The bearer's hidden Caduceus state (VT_CaduceusState): the shapes taken (the meter), the forms left in this
    /// cycle's draw pool, the strikes left before the form shifts, the last time Caduceus was used, the vial itself
    /// while it is out as a form (kept here so it stays the same thing: name, relic, style), and a running Furioso
    /// replica. On the pawn so it survives the swaps; saved under vagrantTweaks_ keys, and dropped with a warning-free
    /// load if the mod is removed (the hediff's def is gone, so the game skips it).
    /// </summary>
    public class Hediff_CaduceusState : Hediff, IThingHolder
    {
        public const int ExpiryTicks = 5000;       // two in-game hours without using Caduceus
        public const float FuriosoRange = 15f;     // targets and dashes (user, 2026-12-12; was 10)

        public List<int> pool = new List<int>();
        public int usesLeft;
        public int meter;
        public int lastUseTick = -1;
        public bool pendingShift;
        /// <summary>The form put away with strikes left (undrafted, downed, dropped), which the next shift from the vial
        /// takes back with those strikes, unless two hours passed since the last attack (user, 2026-12-14); -1: none.</summary>
        public int resumeForm = -1;
        private ThingOwner<Thing> vialHolder;

        // Furioso replica run; not saved (a save mid-run ends it, the bearer keeps the form).
        private Pawn furiosoTarget, lastTarget;
        private readonly HashSet<Pawn> struck = new HashSet<Pawn>();
        private readonly HashSet<Pawn> marked = new HashSet<Pawn>();   // pawns the player aimed it at: viable even if not hostile
        private readonly List<int> runForms = new List<int>();
        private int nextStepTick = -1;
        private Pawn setTarget;          // the set under way: the bearer dashes to it, then strikes it strikesLeft times
        private int strikeTick = -1;     // the next strike of the set (the first one: when the dash is over)
        private int strikesLeft;
        private int setIndex;            // sets begun so far in this run (0 before the first); the timing speeds up with it
        private bool finale;             // the closing scythe set is under way or done

        private static readonly AccessTools.FieldRef<Verb, LocalTargetInfo> currentTargetRef =
            AccessTools.FieldRefAccess<Verb, LocalTargetInfo>("currentTarget");

        public Hediff_CaduceusState()
        {
            vialHolder = new ThingOwner<Thing>(this, true);
        }

        public override bool Visible => false;

        public bool FuriosoRunning => nextStepTick >= 0;

        // Bearers in a Furioso replica run (not saved, like the run), so the stun, suppression and dodge hooks, which
        // run for every pawn, skip them all without a hediff lookup while nobody is in a run.
        private static readonly List<Hediff_CaduceusState> running = new List<Hediff_CaduceusState>();
        private static Game runningGame;

        /// <summary>The pawn is in a Furioso replica run. Cheap: no lookup at all while no run is under way.</summary>
        public static bool InFurioso(Pawn p)
        {
            if (running.Count == 0 || p == null) return false;
            for (int i = 0; i < running.Count; i++)
                if (running[i].pawn == p) return running[i].FuriosoRunning;
            return false;
        }

        /// <summary>Drops runs that ended without StopFurioso (the hediff removed, another game loaded); per frame.</summary>
        public static void PruneRunning()
        {
            if (running.Count == 0) return;
            if (runningGame != Current.Game)
            {
                running.Clear();
                return;
            }
            for (int i = running.Count - 1; i >= 0; i--)
            {
                Hediff_CaduceusState s = running[i];
                if (!s.FuriosoRunning || s.pawn == null || s.pawn.Destroyed || !s.pawn.health.hediffSet.hediffs.Contains(s))
                    running.RemoveAt(i);
            }
        }

        public float Affinity => AffinityOf(pawn);

        public static float AffinityOf(Pawn p)
        {
            if (p == null) return 0f;
            float sensitivity = p.GetStatValue(StatDefOf.PsychicSensitivity);
            Hediff ind = CaduceusDefs.Indulgence == null ? null : p.health?.hediffSet?.GetFirstHediffOfDef(CaduceusDefs.Indulgence);
            int stacks = ind == null ? 0 : Mathf.Clamp(Mathf.RoundToInt(ind.Severity), 0, 3);
            return CaduceusMath.Affinity(sensitivity, stacks);
        }

        /// <summary>The pawn's state, made if asked and missing.</summary>
        public static Hediff_CaduceusState For(Pawn p, bool create)
        {
            if (p?.health?.hediffSet == null || CaduceusDefs.State == null) return null;
            var state = p.health.hediffSet.GetFirstHediffOfDef(CaduceusDefs.State) as Hediff_CaduceusState;
            if (state == null && create && !p.Dead)
            {
                state = (Hediff_CaduceusState)HediffMaker.MakeHediff(CaduceusDefs.State, p);
                p.health.AddHediff(state);
            }
            return state;
        }

        /// <summary>Draws the next form, weighted by tier and affinity, from this cycle's pool (refilled once all nine
        /// were used up), also after Furioso replica is unlocked; never the form held when there is another
        /// (CaduceusMath.DrawChoices). The form stays in the pool until its strikes run out
        /// (CaduceusMath.CompleteForm).</summary>
        public int NextForm(int exclude)
        {
            if (pool.Count == 0) RefillPool();
            return CaduceusMath.PickForm(CaduceusMath.DrawChoices(pool, exclude), Affinity, Rand.Value);
        }

        public void RefillPool()
        {
            pool.Clear();
            for (int i = 0; i < CaduceusMath.FormCount; i++) pool.Add(i);
        }

        /// <summary>A melee attack was made with a form. Any attack keeps Caduceus in use (the expiry timer); only one
        /// that connected counts as a strike (user, 2026-12-14), and the form shifts once its strikes are used up.</summary>
        public void RegisterUse(bool connected)
        {
            lastUseTick = Find.TickManager.TicksGame;
            if (!connected) return;
            if (usesLeft > 0) usesLeft--;
            if (usesLeft <= 0) pendingShift = true;
        }

        /// <summary>The form to take back when shifting from the vial, if one was put away with strikes left and Caduceus
        /// was used in the last two hours; clears it either way.</summary>
        public int TakeResumeForm()
        {
            int form = resumeForm;
            resumeForm = -1;
            if (form < 0 || form >= CaduceusMath.FormCount || usesLeft <= 0) return -1;
            if (lastUseTick < 0 || Find.TickManager.TicksGame - lastUseTick > ExpiryTicks) return -1;
            return form;
        }

        /// <summary>Resets the meter and the pool (expiry).</summary>
        public void ResetCycle()
        {
            meter = 0;
            RefillPool();
            usesLeft = 0;
            resumeForm = -1;
            pendingShift = false;
            lastUseTick = -1;
        }

        // ───────────── The vial while a form is out ─────────────

        public void StoreVial(ThingWithComps vial) => vialHolder.TryAddOrTransfer(vial, false);

        public ThingWithComps TakeVial()
        {
            for (int i = 0; i < vialHolder.Count; i++)
            {
                if (vialHolder[i] is ThingWithComps t && CaduceusDefs.IsVial(t.def))
                {
                    vialHolder.Remove(t);
                    return t;
                }
            }
            return null;
        }

        public bool HoldsVial => vialHolder.Count > 0;

        public IThingHolder ParentHolder => pawn;

        public ThingOwner GetDirectlyHeldThings() => vialHolder;

        public void GetChildHolders(List<IThingHolder> outChildren) =>
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());

        // ───────────── Ticking ─────────────

        public override void Tick()
        {
            base.Tick();
            if (!CaduceusPatches.Available || pawn == null) return;
            if (pawn.Dead)
            {
                if (FuriosoRunning) StopFurioso();
                return;
            }
            try
            {
                if (FuriosoRunning)
                {
                    FuriosoTick();
                    return;
                }

                int held = CaduceusDefs.IndexOf(pawn.equipment?.Primary?.def);
                bool holdsForm = held >= 0 && held < CaduceusMath.FormCount;

                // A drafted bearer holding the vial takes a shape: drafted with it in hand (the draft hook does it at
                // once), or given it while drafted (user, 2026-12-12).
                if (CaduceusDefs.IsVial(pawn.equipment?.Primary?.def) && pawn.drafter != null && pawn.Drafted &&
                    pawn.Spawned && !pawn.Downed && !pawn.stances.FullBodyBusy)
                {
                    CaduceusSwap.ShiftToNext(pawn);
                    return;
                }

                // A form whose strikes ran out shifts at once, during the attack's cooldown too (user, 2026-12-13: waiting
                // for the cooldown to end let the old form seem to get a strike or two more). Removing equipment doesn't
                // touch the stance, so the cooldown runs on unchanged. Not mid-warmup or while stunned.
                if (pendingShift)
                {
                    if (!holdsForm) pendingShift = false;
                    else if (pawn.Spawned && !(pawn.stances.curStance is Stance_Warmup) && !pawn.stances.stunner.Stunned)
                        CaduceusSwap.ShiftToNext(pawn);
                }

                if (pawn.IsHashIntervalTick(60) && held >= 0 && pawn.Spawned && !pawn.Downed)
                    CaduceusSwap.TryAIFurioso(pawn, this);

                if (pawn.IsHashIntervalTick(250)) IntervalCheck(held, holdsForm);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Caduceus state tick failed: " + e, 0x56A61A1A);
            }
        }

        private void IntervalCheck(int held, bool holdsForm)
        {
            if (holdsForm && pawn.Downed)
            {
                CaduceusSwap.RevertToVial(pawn);
                holdsForm = false;
            }
            int now = Find.TickManager.TicksGame;
            bool expired = lastUseTick < 0 || now - lastUseTick > ExpiryTicks;
            bool drafted = pawn.drafter != null && pawn.Drafted;
            if (expired && !drafted)
            {
                if (holdsForm) CaduceusSwap.RevertToVial(pawn);
                if (meter > 0 || lastUseTick >= 0) ResetCycle();
                if (held < 0 && !HoldsVial && !CarriesCaduceus()) pawn.health.RemoveHediff(this);
            }
            else if (expired && meter > 0 && lastUseTick >= 0)
            {
                // Drafted: the meter and the pool reset, but the form held keeps the strikes it has left (user,
                // 2026-12-14); before, they dropped to 0 and the next hit that landed shifted it.
                int keepUses = usesLeft;
                bool keepPending = pendingShift;
                ResetCycle();
                usesLeft = keepUses;
                pendingShift = keepPending;
            }
        }

        private bool CarriesCaduceus()
        {
            ThingOwner inv = pawn.inventory?.innerContainer;
            if (inv == null) return false;
            for (int i = 0; i < inv.Count; i++)
                if (CaduceusDefs.IsCaduceus(inv[i].def)) return true;
            return false;
        }

        // ───────────── Furioso replica ─────────────

        public void StartFurioso(Pawn target)
        {
            struck.Clear();
            runForms.Clear();
            marked.Clear();
            if (target != null) marked.Add(target);
            furiosoTarget = target;
            lastTarget = null;
            setTarget = null;
            strikeTick = -1;
            strikesLeft = 0;
            setIndex = 0;
            finale = false;
            pawn.stances?.stunner?.StopStun();   // the bearer can't be stunned during the run (CaduceusPatches)
            CaduceusSuppression.Clear(pawn);     // nor suppressed (Combat Extended)
            // The meter drains by one per dash (BeginSet) instead of emptying here (user, 2026-12-13).
            RefillPool();
            pendingShift = false;
            usesLeft = 0;
            resumeForm = -1;
            lastUseTick = Find.TickManager.TicksGame;
            nextStepTick = Find.TickManager.TicksGame;
            if (runningGame != Current.Game) running.Clear();
            runningGame = Current.Game;
            if (!running.Contains(this)) running.Add(this);
        }

        private void StopFurioso()
        {
            nextStepTick = -1;
            running.Remove(this);
            furiosoTarget = null;
            lastTarget = null;
            setTarget = null;
            strikeTick = -1;
            CaduceusDash.End(pawn);
            struck.Clear();
            runForms.Clear();
            marked.Clear();
            strikesLeft = 0;
            setIndex = 0;
            bool completed = finale;   // the closing scythe set began: the run was done in full
            finale = false;
            // A full run drained the meter to 0. A run cut short for any reason (no target left, downed, dropped,
            // undrafted, a save) keeps the shapes its dashes didn't drain (user, 2026-12-14; it used to empty).
            if (completed) meter = 0;
            lastUseTick = Find.TickManager.TicksGame;
            pendingShift = false;
            if (pawn.Dead) return;

            // Only a full run ends on the scythe, with 5 strikes (user, 2026-12-12); one cut short leaves the bearer
            // the form in hand, with fresh strikes (user, 2026-12-14).
            int held = CaduceusDefs.IndexOf(pawn.equipment?.Primary?.def);
            bool holdsForm = held >= 0 && held < CaduceusMath.FormCount;
            int keep = -1, uses = 0;
            if (completed && CaduceusDefs.Forms[CaduceusMath.ScytheIndex] != null)
            {
                keep = CaduceusMath.ScytheIndex;
                uses = CaduceusMath.ScytheUsesAfterFurioso;
            }
            else if (holdsForm)
            {
                keep = held;
                uses = CaduceusMath.RollUses(CaduceusMath.TierOf(held), Affinity, Rand.Value);
            }

            // A player bearer undrafted during the run (the draft hook waits for it) gets the vial back now, and that
            // form with those strikes when drafted again (user, 2026-12-14: undrafting doesn't cycle the form).
            if (pawn.Faction == Faction.OfPlayer && pawn.drafter != null && !pawn.Drafted)
            {
                CaduceusSwap.RevertToVial(pawn);
                if (keep >= 0)
                {
                    resumeForm = keep;
                    usesLeft = uses;
                }
                return;
            }
            if (keep < 0) return;
            // A downed bearer gets the vial back from the state's interval check, which remembers the form.
            if (keep != held && pawn.Spawned && !pawn.Downed && CaduceusDefs.IsCaduceus(pawn.equipment?.Primary?.def))
                CaduceusSwap.SwapTo(pawn, CaduceusDefs.Forms[keep]);
            usesLeft = uses;
        }

        /// <summary>Each set: pick a target and dash to it with the next form, draining the meter by one (BeginSet);
        /// once the dash is over, strike it 3-6 times with the strike delay between strikes (StrikeStep); then wait
        /// the teleport delay before the next set (user, 2026-12-12). Both delays shrink set by set (CaduceusMath;
        /// user, 2026-12-13). The eight forms other than the scythe come in an affinity-weighted order, none twice,
        /// then a closing set with the scythe: 4-8 strikes, then the run ends (user, 2026-12-13). Strike counts follow
        /// affinity (CaduceusMath.FuriosoStrikes).</summary>
        private void FuriosoTick()
        {
            try
            {
                if (!pawn.Spawned || pawn.Downed || pawn.Dead || !CaduceusDefs.IsCaduceus(pawn.equipment?.Primary?.def))
                {
                    StopFurioso();
                    return;
                }
                int now = Find.TickManager.TicksGame;
                if (setTarget != null)
                {
                    while (setTarget != null && now >= strikeTick) StrikeStep(now);
                    return;
                }
                if (now >= nextStepTick) BeginSet();
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Furioso replica failed: " + e, 0x56A61A1C);
                StopFurioso();
            }
        }

        private void BeginSet()
        {
            List<int> choices = CaduceusMath.FuriosoChoices(runForms);
            if (finale || CaduceusDefs.Forms[CaduceusMath.ScytheIndex] == null && choices.Count == 0)
            {
                StopFurioso();
                return;
            }
            Pawn target = runForms.Count == 0 && Viable(furiosoTarget) && InRange(furiosoTarget)
                ? furiosoTarget
                : NextTarget();
            if (target == null)
            {
                StopFurioso();
                return;
            }

            // The eight other forms in an order weighted by affinity, none twice, then the scythe (user, 2026-12-13).
            int form;
            if (choices.Count == 0)
            {
                finale = true;
                form = CaduceusMath.ScytheIndex;
            }
            else
            {
                form = CaduceusMath.PickForm(choices, Affinity, Rand.Value);
                runForms.Add(form);
            }
            int strikes = CaduceusMath.FuriosoStrikes(CaduceusMath.TierOf(form), Affinity, Rand.Value, finale);
            int dash = DashTo(target);
            meter = CaduceusMath.DrainMeter(meter);
            CaduceusSwap.SwapTo(pawn, CaduceusDefs.Forms[form]);
            pawn.rotationTracker?.FaceTarget(target);
            setTarget = target;
            strikesLeft = strikes;
            setIndex++;
            int now = Find.TickManager.TicksGame;
            strikeTick = now + dash;
            while (setTarget != null && now >= strikeTick) StrikeStep(now);
        }

        /// <summary>Ticks to the next strike of the set under way (setIndex - 1 is its index), rolled each strike.</summary>
        private int StrikeDelayTicks => CaduceusMath.DelayTicks(
            CaduceusMath.FuriosoStrikeDelay(CaduceusMath.FuriosoStrikeDelayBase, Math.Max(0, setIndex - 1), Rand.Value));

        /// <summary>One strike of the set under way; ends the set after its last strike, or when the target is gone.
        /// With no strike delay, the next strike is due at once (the caller loops).</summary>
        private void StrikeStep(int now)
        {
            int delay = StrikeDelayTicks;
            if (strikesLeft > 0 && StandingOrAlive(setTarget) && !pawn.Dead && !pawn.Downed)
            {
                pawn.rotationTracker?.FaceTarget(setTarget);
                Strike(setTarget, delay);
                CaduceusSuppression.Suppress(pawn);   // the hostile pawns around (Combat Extended; user, 2026-12-13)
                strikesLeft--;
            }
            if (strikesLeft <= 0 || !StandingOrAlive(setTarget) || pawn.Dead || pawn.Downed)
            {
                EndSet(now);
                return;
            }
            strikeTick = now + delay;
        }

        private void EndSet(int now)
        {
            if (setTarget != null)
            {
                struck.Add(setTarget);
                lastTarget = setTarget;
            }
            setTarget = null;
            strikeTick = -1;
            strikesLeft = 0;
            lastUseTick = now;
            if (finale)
            {
                StopFurioso();   // the scythe's closing set is over: the bearer keeps it, with 5 strikes
                return;
            }
            nextStepTick = now + CaduceusMath.DelayTicks(
                CaduceusMath.FuriosoTeleportDelay(CaduceusMath.FuriosoTeleportDelayBase, Math.Max(0, setIndex - 1)));
        }

        /// <summary>A target Furioso replica may pick: standing (not downed or dead), on the map, and an enemy or a
        /// pawn the player aimed it at.</summary>
        private bool Viable(Pawn p) =>
            p != null && p != pawn && p.Spawned && !p.Dead && !p.Downed && p.Map == pawn.Map &&
            (p.HostileTo(pawn) || marked.Contains(p));

        private static bool StandingOrAlive(Pawn p) => p != null && p.Spawned && !p.Dead;

        private bool InRange(Pawn p) => p.Position.InHorDistOf(pawn.Position, FuriosoRange);

        /// <summary>A random viable target within 15 tiles not struck yet in this run; else a random viable one
        /// (user, 2026-12-12: picked at random).</summary>
        private Pawn NextTarget()
        {
            var fresh = new List<Pawn>();
            var any = new List<Pawn>();
            IReadOnlyList<Pawn> pawns = pawn.Map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (!Viable(p) || !InRange(p)) continue;
                any.Add(p);
                if (!struck.Contains(p)) fresh.Add(p);
            }
            if (fresh.Count > 0) return fresh.RandomElement();
            return any.Count > 0 ? any.RandomElement() : null;
        }

        /// <summary>Moves the bearer next to the target with a dash, and returns its length in ticks (0: no move). A
        /// new target: the free safe cell nearest the bearer (staying put if already adjacent). The same target
        /// again: a random free safe cell around it, other than the bearer's (user, 2026-12-12). The bearer is at
        /// the new cell at once; CaduceusDash draws it crossing the distance (user: no skip gate, it should look like
        /// the pawn goes from A to B very quickly).</summary>
        private int DashTo(Pawn target)
        {
            Map map = pawn.Map;
            bool same = target == lastTarget;
            if (!same && pawn.Position.AdjacentTo8WayOrInside(target.Position)) return 0;
            var cells = new List<IntVec3>();
            foreach (IntVec3 c in GenAdj.CellsAdjacent8Way(target))
            {
                if (!c.InBounds(map) || !c.Standable(map) || c.GetFirstPawn(map) != null) continue;
                if (PawnUtility.KnownDangerAt(c, map, pawn)) continue;
                cells.Add(c);
            }
            if (cells.Count == 0) return 0;
            IntVec3 best = IntVec3.Invalid;
            if (same) best = cells.RandomElement();
            else
            {
                float bestDist = float.MaxValue;
                foreach (IntVec3 c in cells)
                {
                    float d = c.DistanceToSquared(pawn.Position);
                    if (d < bestDist) { bestDist = d; best = c; }
                }
            }
            Vector3 from = pawn.DrawPos;
            IntVec3 start = pawn.Position;
            pawn.Position = best;
            pawn.Notify_Teleported(false, true);
            int ticks = CaduceusMath.DashTicks((best - start).LengthHorizontal);
            CaduceusDash.Begin(pawn, from, ticks);
            return ticks;
        }

        /// <summary>One strike that never misses: a melee verb of the held form, weighted like the game's own pick,
        /// applies its damage directly (skipping the hit and dodge rolls; armor and CE penetration still apply).</summary>
        private void Strike(Pawn target, int nextStrikeTicks)
        {
            ThingWithComps weapon = pawn.equipment?.Primary;
            if (weapon == null) return;
            List<VerbEntry> entries = pawn.meleeVerbs.GetUpdatedAvailableVerbsList(false);
            Verb verb = null;
            float total = 0f;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].verb.EquipmentSource != weapon) continue;
                float w = entries[i].GetSelectionWeight(target);
                if (w <= 0f) continue;
                total += w;
                if (Rand.Value * total < w) verb = entries[i].verb;
            }
            if (verb == null) return;
            // Where the target stands before the hit: a killing blow despawns it (the log's "null map" warnings).
            Map map = target.Map;
            IntVec3 cell = target.Position;
            CaduceusSwap.ApplyMeleeDamage(verb, target, currentTargetRef);
            MeleeCleavePatches.Cleave(verb, target);   // scythe: every adjacent enemy; greatsword, whip: two (user, 2026-12-13)
            if (map != null) weapon.def.meleeHitSound?.PlayOneShot(new TargetInfo(cell, map));
            // Every hit stuns the target (user, 2026-12-12), until a second past the next strike.
            if (target.Spawned && !target.Dead)
                target.stances?.stunner?.StunFor(CaduceusMath.FuriosoStunTicks(nextStrikeTicks), pawn, false);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref pool, "vagrantTweaks_caduceusPool", LookMode.Value);
            Scribe_Values.Look(ref usesLeft, "vagrantTweaks_caduceusUses");
            Scribe_Values.Look(ref meter, "vagrantTweaks_caduceusMeter");
            Scribe_Values.Look(ref lastUseTick, "vagrantTweaks_caduceusLastUse", -1);
            Scribe_Values.Look(ref pendingShift, "vagrantTweaks_caduceusPending");
            Scribe_Values.Look(ref resumeForm, "vagrantTweaks_caduceusResume", -1);
            Scribe_Deep.Look(ref vialHolder, "vagrantTweaks_caduceusVial", this);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (pool == null) pool = new List<int>();
                pool.RemoveAll(f => f < 0 || f >= CaduceusMath.FormCount);
                if (vialHolder == null) vialHolder = new ThingOwner<Thing>(this, true);
                meter = Mathf.Clamp(meter, 0, CaduceusMath.FormCount);
            }
        }
    }
}
