using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Vanilla Gravship Expanded - Chapter 2: the 3x1 targeting console's link range.
    /// VanillaGravshipExpanded2.Building_TargetingConsole overrides LinkRange => 55 (its base,
    /// VanillaGravshipExpanded.Building_TargetingTerminal, has 36). Only its link button reads it
    /// (GetLinkerGizmos(LinkRange): the range ring and which artillery can be picked). A postfix on the console's own
    /// getter replaces it for VGE_TargetingConsole only, so other consoles using the class are left alone.
    /// </summary>
    public static class TargetingConsolePatches
    {
        public static bool Available { get; private set; }

        private static ThingDef consoleDef;

        public static void Init(Harmony harmony)
        {
            Type console = AccessTools.TypeByName("VanillaGravshipExpanded2.Building_TargetingConsole");
            consoleDef = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.TargetingConsoleDef);
            if (console == null || consoleDef == null) return;

            MethodInfo getter = AccessTools.PropertyGetter(console, "LinkRange");
            if (getter != null && getter.DeclaringType != console)
                getter = AccessTools.DeclaredPropertyGetter(getter.DeclaringType, "LinkRange");
            if (getter == null)
            {
                Log.Warning("[Vagrant Tweaks] Targeting console LinkRange is missing. Link range tweak skipped.");
                return;
            }
            harmony.Patch(getter, postfix: new HarmonyMethod(typeof(TargetingConsolePatches), nameof(LinkRange_Postfix)));
            Available = true;
        }

        public static void LinkRange_Postfix(Thing __instance, ref float __result)
        {
            if (__instance?.def == consoleDef)
                __result = Mathf.Clamp(Tweaks.TargetingConsoleLinkRange.Value, 1f, 79f);
        }
    }
}
