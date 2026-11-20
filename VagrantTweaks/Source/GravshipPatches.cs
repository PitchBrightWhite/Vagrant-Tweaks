using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Vanilla Gravship Expanded (vanillaexpanded.gravship).
    ///  - Subpersona cores: Building_AutonomousTargeting inherits MaxLinkedTurrets => 1 from
    ///    Building_TargetingTerminal. A postfix on that getter overrides it for the two core defs only.
    ///  - Gravhulk engine: substructure footprint radius and SubstructureSupport stat, written onto the Def.
    /// </summary>
    public static class GravshipPatches
    {
        public static bool Present { get; private set; }
        public static bool TurretPatchActive { get; private set; }
        public static bool LinkRangePatchActive { get; private set; }

        private static ThingDef gunnerDef;
        private static ThingDef operatorDef;
        private static ThingDef gravhulkDef;

        public static ThingDef GravhulkDef => gravhulkDef;

        public static void Init(Harmony harmony)
        {
            Type autonomous = AccessTools.TypeByName("VanillaGravshipExpanded.Building_AutonomousTargeting");
            gravhulkDef = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.GravhulkEngineDef);
            if (autonomous == null && gravhulkDef == null) return;
            Present = true;

            if (autonomous == null) return;

            // Resolves to Building_AutonomousTargeting's own override if one exists, otherwise to the inherited
            // Building_TargetingTerminal getter. The def check in the postfix keeps other terminals untouched.
            var getter = AccessTools.PropertyGetter(autonomous, "MaxLinkedTurrets");
            // Harmony can only patch the method on the type that declares it. When the getter is inherited,
            // PropertyGetter returns it reflected through the subclass, so re-resolve it on the declaring type.
            if (getter != null && getter.DeclaringType != autonomous)
                getter = AccessTools.DeclaredPropertyGetter(getter.DeclaringType, "MaxLinkedTurrets");
            if (getter == null)
            {
                Log.Warning("[Vagrant Tweaks] Vanilla Gravship Expanded found, but MaxLinkedTurrets is missing. Turret tweak skipped.");
                return;
            }

            gunnerDef = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.GunnerCoreDef);
            operatorDef = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.OperatorCoreDef);

            harmony.Patch(getter, postfix: new HarmonyMethod(typeof(GravshipPatches), nameof(MaxLinkedTurrets_Postfix)));
            TurretPatchActive = true;

            // Control radius: LinkRange => 36 on Building_TargetingTerminal, same inheritance situation as above.
            var rangeGetter = DeclaredGetter(autonomous, "LinkRange");
            if (rangeGetter == null)
                Log.Warning("[Vagrant Tweaks] Subpersona core LinkRange is missing. Control radius tweak skipped.");
            else
            {
                harmony.Patch(rangeGetter, postfix: new HarmonyMethod(typeof(GravshipPatches), nameof(LinkRange_Postfix)));
                LinkRangePatchActive = true;
            }
        }

        /// <summary>The property getter on the type that actually declares it (Harmony can only patch that one).</summary>
        private static System.Reflection.MethodInfo DeclaredGetter(Type type, string property)
        {
            var getter = AccessTools.PropertyGetter(type, property);
            if (getter != null && getter.DeclaringType != type)
                getter = AccessTools.DeclaredPropertyGetter(getter.DeclaringType, property);
            return getter;
        }

        public static void LinkRange_Postfix(Thing __instance, ref float __result)
        {
            ThingDef def = __instance?.def;
            if (def == null) return;
            if (def == gunnerDef)
                __result = Tweaks.GunnerCoreLinkRange.Value;
            else if (def == operatorDef)
                __result = Tweaks.OperatorCoreLinkRange.Value;
        }

        public static void MaxLinkedTurrets_Postfix(Thing __instance, ref int __result)
        {
            ThingDef def = __instance?.def;
            if (def == null) return;
            if (def == gunnerDef)
                __result = Mathf.Max(1, Mathf.RoundToInt(Tweaks.GunnerCoreMaxTurrets.Value));
            else if (def == operatorDef)
                __result = Mathf.Max(1, Mathf.RoundToInt(Tweaks.OperatorCoreMaxTurrets.Value));
        }

        // ───────────────────────── Gravhulk engine ─────────────────────────

        public static void ApplySettings()
        {
            if (gravhulkDef == null) return;

            // Placement radius: read live by the footprint comp, the substructure grid and VGE's place workers.
            float radius = Mathf.Clamp(Tweaks.GravhulkFootprintRadius.Value, 1f, GenRadial.MaxRadialPatternRadius - 0.5f);
            bool foundFootprint = false;
            if (gravhulkDef.comps != null)
                foreach (CompProperties cp in gravhulkDef.comps)
                    if (cp is CompProperties_SubstructureFootprint footprint)
                    {
                        footprint.radius = radius;
                        foundFootprint = true;
                    }
            if (!foundFootprint)
                Log.Warning("[Vagrant Tweaks] Gravhulk engine has no substructure footprint comp. Radius tweak skipped.");

            // Capacity: SubstructureSupport is not an immutable stat, so the base value is read live.
            if (StatDefOf.SubstructureSupport != null)
                StatUtility.SetStatValueInList(ref gravhulkDef.statBases, StatDefOf.SubstructureSupport,
                    Mathf.Max(1, Mathf.RoundToInt(Tweaks.GravhulkSubstructureSupport.Value)));

            // In a running game, make every grav engine recompute its connected substructure and redraw the grid.
            if (Current.ProgramState == ProgramState.Playing && Find.Maps != null)
                foreach (Map map in Find.Maps)
                    map?.substructureGrid?.MarkDirty();
        }
    }
}
