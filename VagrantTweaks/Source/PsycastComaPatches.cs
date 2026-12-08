using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Vanilla Psycasts Expanded: timeskip meditation and time reversal without the psychic coma.
    /// Both psycasts carry VanillaPsycastsExpanded.AbilityExtension_PsychicComa in their modExtensions. Its Cast calls
    /// ApplyComa, which adds the coma only when GetComaDuration(ability) is above 0, and GetDescription (the red
    /// "psychic coma duration" line in the tooltip) prints nothing when it is 0. So a postfix on GetComaDuration
    /// returning 0 for these two defs removes both. The extension itself stays in the def: VEF caches each ability's
    /// extension list per pawn (Ability.AbilityModExtensions), so removing it from the def would not reach psycasts
    /// pawns already know. The descriptions, which mention the coma, are swapped while the toggle is on.
    /// </summary>
    public static class PsycastComaPatches
    {
        public static bool Present { get; private set; }
        public static bool TimeskipAvailable { get; private set; }
        public static bool TimeReversalAvailable { get; private set; }

        private static FieldInfo abilityDefField;
        private static Def timeskipDef, timeReversalDef;
        private static string timeskipDescription, timeReversalDescription;

        // The original sentences that mention the coma, and their replacements. Only swapped when the def's
        // description contains the exact original text (another mod or a translation may have changed it).
        private const string TimeskipComaText =
            "Puts the caster into a self-inflicted coma as they earn a considerable amount of experience toward their " +
            "next Psycast level and regain full Psyfocus.";
        private const string TimeskipNoComaText =
            "The caster earns a considerable amount of experience toward their next Psycast level and regains full " +
            "Psyfocus.";
        private const string TimeReversalComaText = "Has a minimum age, removes age related penalties and puts the caster in a coma.";
        private const string TimeReversalNoComaText = "Has a minimum age and removes age related penalties.";

        public static void Init(Harmony harmony)
        {
            Type comaType = AccessTools.TypeByName("VanillaPsycastsExpanded.AbilityExtension_PsychicComa");
            Type abilityType = AccessTools.TypeByName("VEF.Abilities.Ability");
            Type abilityDefType = AccessTools.TypeByName("VEF.Abilities.AbilityDef");
            if (comaType == null || abilityType == null || abilityDefType == null) return;
            Present = true;

            MethodInfo duration = AccessTools.DeclaredMethod(comaType, "GetComaDuration");
            abilityDefField = AccessTools.Field(abilityType, "def");
            if (duration == null || abilityDefField == null)
            {
                Log.Warning("[Vagrant Tweaks] Vanilla Psycasts Expanded's psychic coma extension changed shape; the no-coma toggles are skipped.");
                return;
            }

            timeskipDef = FindDef(abilityDefType, Tweaks.TimeskipMeditationDef, comaType);
            timeReversalDef = FindDef(abilityDefType, Tweaks.TimeReversalDef, comaType);
            if (timeskipDef == null && timeReversalDef == null) return;
            timeskipDescription = timeskipDef?.description;
            timeReversalDescription = timeReversalDef?.description;

            harmony.Patch(duration, postfix: new HarmonyMethod(typeof(PsycastComaPatches), nameof(GetComaDuration_Postfix)));
            TimeskipAvailable = timeskipDef != null;
            TimeReversalAvailable = timeReversalDef != null;
        }

        // The def, only if it still has the coma extension (another mod may already have removed it).
        private static Def FindDef(Type abilityDefType, string defName, Type comaType)
        {
            Def def = GenDefDatabase.GetDefSilentFail(abilityDefType, defName, false);
            if (def?.modExtensions == null) return null;
            foreach (DefModExtension ext in def.modExtensions)
                if (comaType.IsInstanceOfType(ext)) return def;
            return null;
        }

        public static void ApplySettings()
        {
            if (timeskipDef != null)
                timeskipDef.description = Describe(timeskipDescription, Tweaks.TimeskipMeditationNoComa.Value,
                    TimeskipComaText, TimeskipNoComaText);
            if (timeReversalDef != null)
                timeReversalDef.description = Describe(timeReversalDescription, Tweaks.TimeReversalNoComa.Value,
                    TimeReversalComaText, TimeReversalNoComaText);
        }

        private static string Describe(string original, bool noComa, string comaText, string noComaText) =>
            noComa && original != null && original.Contains(comaText) ? original.Replace(comaText, noComaText) : original;

        private static void GetComaDuration_Postfix(object ability, ref int __result)
        {
            if (__result <= 0 || ability == null) return;
            try
            {
                var def = abilityDefField.GetValue(ability) as Def;
                if (def == null) return;
                if ((def == timeskipDef && Tweaks.TimeskipMeditationNoComa.Value) ||
                    (def == timeReversalDef && Tweaks.TimeReversalNoComa.Value))
                    __result = 0;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Psycast coma patch failed: " + e, 0x56A61A11);
            }
        }
    }
}
