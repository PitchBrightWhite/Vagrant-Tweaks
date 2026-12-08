using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Vanilla Recycling Expanded: alloypack splitter speed. The splitter's
    /// VanillaRecyclingExpanded.CompProperties_SuperSimpleProcessor has ticksToFinish (15000) per alloypack;
    /// CompSuperSimpleProcessor reads it live through Props (TicksPerAtomize: the tick check, "finishes in" and the
    /// next-output countdown), so dividing it by the multiplier is all that's needed. The compactor uses the same comp
    /// with its own props instance and is not touched. No Harmony patch.
    /// </summary>
    public static class AlloypackSplitterPatches
    {
        public static bool Present { get; private set; }
        public static bool Available { get; private set; }

        private static CompProperties props;
        private static FieldInfo ticksField;
        private static int originalTicks;

        public static void Init()
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.AlloypackSplitterDef);
            if (def == null) return;
            Present = true;

            foreach (CompProperties cp in def.comps)
                if (cp.GetType().FullName == "VanillaRecyclingExpanded.CompProperties_SuperSimpleProcessor")
                    props = cp;
            ticksField = props == null ? null : AccessTools.Field(props.GetType(), "ticksToFinish");
            if (ticksField == null || ticksField.FieldType != typeof(int))
            {
                Log.Warning("[Vagrant Tweaks] Vanilla Recycling Expanded's alloypack splitter changed shape; the speed multiplier is skipped.");
                return;
            }
            originalTicks = (int)ticksField.GetValue(props);
            if (originalTicks <= 0) return;
            Available = true;
        }

        public static void ApplySettings()
        {
            if (!Available) return;
            int multiplier = Mathf.Clamp(Mathf.RoundToInt(Tweaks.AlloypackSplitterSpeed.Value), 1, 10);
            ticksField.SetValue(props, Mathf.Max(1, Mathf.RoundToInt(originalTicks / (float)multiplier)));
        }
    }
}
