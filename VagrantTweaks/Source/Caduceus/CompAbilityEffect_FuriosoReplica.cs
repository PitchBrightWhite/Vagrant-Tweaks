using RimWorld;
using Verse;

namespace VagrantTweaks.Caduceus
{
    /// <summary>
    /// Furioso replica (VT_FuriosoReplica): ready once Caduceus has taken all nine shapes (the meter at 9). Casting it
    /// adds a stack of Indulgence in the prescripts and starts the run in the bearer's state hediff, which dashes from
    /// target to target over the next ticks (Hediff_CaduceusState). Non-player bearers start it themselves
    /// (CaduceusSwap.TryAIFurioso).
    /// </summary>
    public class CompAbilityEffect_FuriosoReplica : CompAbilityEffect
    {
        private Hediff_CaduceusState State => Hediff_CaduceusState.For(parent.pawn, false);

        private bool Ready
        {
            get
            {
                Hediff_CaduceusState state = State;
                return state != null && state.meter >= CaduceusMath.FormCount && !state.FuriosoRunning;
            }
        }

        public override bool CanCast => base.CanCast && Ready;

        public override bool GizmoDisabled(out string reason)
        {
            if (!Ready)
            {
                int meter = State?.meter ?? 0;
                reason = "Shapes taken: " + meter + " / " + CaduceusMath.FormCount + ". " + Gizmo_CaduceusMeter.MeterTooltip;
                return true;
            }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            // Any standing pawn (user, 2026-12-12): one that isn't an enemy becomes a viable target for this run.
            Pawn p = target.Pawn;
            if (p == null || p == parent.pawn || p.Dead || p.Downed)
            {
                if (throwMessages)
                    Messages.Message("Furioso replica needs a standing target.", p, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            if (!Ready || target.Pawn == null) return;
            CaduceusSwap.BeginFurioso(parent.pawn, target.Pawn);
        }
    }
}
