using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace VagrantTweaks.Caduceus
{
    public class CompProperties_Caduceus : CompProperties
    {
        /// <summary>0-8 a form (CaduceusMath order), 9 the vial.</summary>
        public int formIndex = -1;

        public CompProperties_Caduceus()
        {
            compClass = typeof(CompCaduceus);
        }

        /// <summary>"Bearer affinity" in the info card's stats (Weapon_Melee), on the vial and every form (user,
        /// 2026-12-12): the holder's affinity, how it is worked out, and what it does to this shape. The first paragraph
        /// is the user's text (2026-12-13).</summary>
        public const string AffinityDescription =
            "The user's affinity for Caduceus. The greater their faith the stronger the weapons they find themselves using.";

        public override IEnumerable<StatDrawEntry> SpecialDisplayStats(StatRequest req)
        {
            foreach (StatDrawEntry e in base.SpecialDisplayStats(req)) yield return e;
            Pawn bearer = (req.Thing?.ParentHolder as Pawn_EquipmentTracker)?.pawn;
            yield return new StatDrawEntry(StatCategoryDefOf.Weapon_Melee, "Bearer affinity",
                bearer == null ? "-" : Pct(Hediff_CaduceusState.AffinityOf(bearer)), AffinityReport(bearer), 5000);
        }

        private string AffinityReport(Pawn bearer)
        {
            string text = AffinityDescription + "\n\n" +
                "Affinity = 55% - 30% x psychic sensitivity + 15% per stack of Indulgence in the prescripts, " +
                "from 0% to 100%.";
            if (bearer == null) return text + "\n\nNobody is holding it.";
            float sensitivity = bearer.GetStatValue(StatDefOf.PsychicSensitivity);
            Hediff ind = CaduceusDefs.Indulgence == null ? null : bearer.health?.hediffSet?.GetFirstHediffOfDef(CaduceusDefs.Indulgence);
            int stacks = ind == null ? 0 : Mathf.Clamp(Mathf.RoundToInt(ind.Severity), 0, 3);
            float a = CaduceusMath.Affinity(sensitivity, stacks);
            text += "\n\n" + bearer.LabelShortCap + ": psychic sensitivity " + Pct(sensitivity) + ", Indulgence " +
                stacks + ", affinity " + Pct(a) + ".\n\nAt this affinity a shift draws tier 1, 2 and 3 shapes with " +
                "weights " + CaduceusMath.DrawWeight(1, a).ToString("0.#") + ", " + CaduceusMath.DrawWeight(2, a).ToString("0.#") +
                " and " + CaduceusMath.DrawWeight(3, a).ToString("0.#") + " (the scythe half that).";
            if (formIndex >= 0 && formIndex < CaduceusMath.FormCount)
            {
                int tier = CaduceusMath.TierOf(formIndex);
                text += " This shape is tier " + tier + " and holds about " +
                    CaduceusMath.UsesValue(tier, a).ToString("0.#") + " strikes before it shifts.";
            }
            return text;
        }

        private static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";
    }

    /// <summary>
    /// On the vial and every form. Remembers who holds it, makes sure the bearer has the state hediff, and hands any
    /// form found outside a bearer's hands (spawned, or loaded from a save in a container) to CaduceusSwap, which
    /// turns it back into the vial.
    /// </summary>
    public class CompCaduceus : ThingComp
    {
        /// <summary>The pawn that last equipped it (a form's vial is kept in this pawn's state hediff).</summary>
        public Pawn bearer;

        public CompProperties_Caduceus Props => (CompProperties_Caduceus)props;

        public bool IsForm => Props.formIndex >= 0 && Props.formIndex < CaduceusMath.FormCount;

        public override void Notify_Equipped(Pawn pawn)
        {
            base.Notify_Equipped(pawn);
            bearer = pawn;
            if (CaduceusPatches.Available) Hediff_CaduceusState.For(pawn, true);
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (IsForm) CaduceusSwap.QueueLooseForm(parent);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_References.Look(ref bearer, "vagrantTweaks_caduceusBearer");
            if (Scribe.mode == LoadSaveMode.PostLoadInit && IsForm) CaduceusSwap.QueueLooseForm(parent);
        }
    }
}
