using HarmonyLib;
using RimWorld;
using Verse;

namespace VagrantTweaks.Caduceus
{
    /// <summary>
    /// Melee dodge chance is 200% while the pawn is in Furioso replica (user, 2026-12-13), so every melee attack is
    /// dodged. Set after the stat's post-process curve (a postfix on StatWorker.FinalizeValue): as a stat part it came
    /// before the curve, which flattened it to about 70% under Combat Extended (user's test, 2026-12-14). The part,
    /// added to MeleeDodgeChance's parts by CaduceusPatches.Init, now only writes the line on the info card.
    /// </summary>
    public class StatPart_FuriosoDodge : StatPart
    {
        public const float FuriosoDodge = 2f;

        private static StatDef dodgeStat;
        private static AccessTools.FieldRef<StatWorker, StatDef> statRef;

        /// <summary>Adds the info card line and the FinalizeValue postfix; false if the game changed shape.</summary>
        public static bool Init(Harmony harmony)
        {
            dodgeStat = StatDefOf.MeleeDodgeChance;
            var finalize = AccessTools.DeclaredMethod(typeof(StatWorker), nameof(StatWorker.FinalizeValue));
            if (dodgeStat == null || finalize == null || AccessTools.Field(typeof(StatWorker), "stat") == null) return false;
            statRef = AccessTools.FieldRefAccess<StatWorker, StatDef>("stat");
            harmony.Patch(finalize, postfix: new HarmonyMethod(typeof(StatPart_FuriosoDodge), nameof(FinalizeValue_Postfix)));
            if (dodgeStat.parts == null) dodgeStat.parts = new System.Collections.Generic.List<StatPart>();
            dodgeStat.parts.Add(new StatPart_FuriosoDodge { parentStat = dodgeStat });
            return true;
        }

        // Runs for every stat: the cheap checks first (no run under way is one list count).
        private static void FinalizeValue_Postfix(StatWorker __instance, StatRequest req, ref float val, bool applyPostProcess)
        {
            if (!applyPostProcess || !(req.Thing is Pawn p) || !Hediff_CaduceusState.InFurioso(p)) return;
            if (statRef(__instance) == dodgeStat) val = FuriosoDodge;
        }

        public override void TransformValue(StatRequest req, ref float val) { }

        public override string ExplanationPart(StatRequest req) =>
            req.Thing is Pawn p && Hediff_CaduceusState.InFurioso(p)
                ? "Furioso replica: final value set to " + FuriosoDodge.ToStringPercent()
                : null;
    }
}
