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
    ///  - Gravhulk, gravjumper and grav engine: substructure footprint radius, SubstructureSupport and
    ///    GravshipRange stats, written onto the Defs; the engine's own range needs no fuel (fuel patches below).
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
            // The section belongs to VGE: without it (Odyssey's grav engine alone) the engine tweaks stay off.
            if (autonomous == null && gravhulkDef == null) return;
            Present = true;

            InitEngines(harmony);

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

        // ─────────────── Grav engines (gravhulk, gravjumper, grav engine) ───────────────

        /// <summary>One engine def and its three settings.</summary>
        private sealed class EngineTweaks
        {
            public readonly string defName, label;
            public readonly FloatTweak radius, support, range;
            public ThingDef def;

            public EngineTweaks(string defName, string label, FloatTweak radius, FloatTweak support, FloatTweak range)
            {
                this.defName = defName; this.label = label;
                this.radius = radius; this.support = support; this.range = range;
            }
        }

        private static readonly EngineTweaks[] engines =
        {
            new EngineTweaks(Tweaks.GravhulkEngineDef, "Gravhulk engine",
                Tweaks.GravhulkFootprintRadius, Tweaks.GravhulkSubstructureSupport, Tweaks.GravhulkLaunchRange),
            new EngineTweaks(Tweaks.GravjumperEngineDef, "Gravjumper engine",
                Tweaks.GravjumperFootprintRadius, Tweaks.GravjumperSubstructureSupport, Tweaks.GravjumperLaunchRange),
            new EngineTweaks(Tweaks.GravEngineDef, "Grav engine",
                Tweaks.GravEngineFootprintRadius, Tweaks.GravEngineSubstructureSupport, Tweaks.GravEngineLaunchRange),
        };

        public static ThingDef GravjumperDef => engines[1].def;
        public static ThingDef GravEngineDef => engines[2].def;

        /// <summary>True once the patches that make the launch range need no fuel are in place.</summary>
        public static bool LaunchRangeAvailable { get; private set; }

        private static void InitEngines(Harmony harmony)
        {
            foreach (EngineTweaks e in engines)
                e.def = DefDatabase<ThingDef>.GetNamedSilentFail(e.defName);
            gravhulkDef = engines[0].def;
            if (gravhulkDef == null && GravjumperDef == null && GravEngineDef == null) return;
            if (StatDefOf.GravshipRange == null) return;

            // Launch range is the engine's GravshipRange stat (base 0, thrusters add to it), but a trip also needs
            // that much fuel, and VGE caps every fuel source at its thrusters' range. So the engine's own range
            // counts as free fuel: TotalFuel/MaxFuel get range × fuel per tile added, and while ConsumeFuel runs,
            // TotalFuel is scaled so the fuel ratio VGE and vanilla take from the tanks is (cost - free) / real fuel.
            var totalFuel = AccessTools.PropertyGetter(typeof(Building_GravEngine), nameof(Building_GravEngine.TotalFuel));
            var maxFuel = AccessTools.PropertyGetter(typeof(Building_GravEngine), nameof(Building_GravEngine.MaxFuel));
            var consumeFuel = AccessTools.Method(typeof(Building_GravEngine), nameof(Building_GravEngine.ConsumeFuel));
            if (totalFuel == null || maxFuel == null || consumeFuel == null)
            {
                Log.Warning("[Vagrant Tweaks] Grav engine fuel members are missing. Launch range tweaks skipped.");
                return;
            }
            // Last, so VGE's TotalFuel/MaxFuel postfixes (which add its pipe-net fuel) have already run.
            harmony.Patch(totalFuel, postfix: new HarmonyMethod(typeof(GravshipPatches), nameof(TotalFuel_Postfix)) { priority = Priority.Last });
            harmony.Patch(maxFuel, postfix: new HarmonyMethod(typeof(GravshipPatches), nameof(MaxFuel_Postfix)) { priority = Priority.Last });
            // First, so the scaling is in place before VGE's prefix reads TotalFuel.
            harmony.Patch(consumeFuel,
                prefix: new HarmonyMethod(typeof(GravshipPatches), nameof(ConsumeFuel_Prefix)) { priority = Priority.First },
                finalizer: new HarmonyMethod(typeof(GravshipPatches), nameof(ClearConsuming)));

            // VGE's per-tank cost list on the world map divides the cost by TotalFuel the same way; show the real cost.
            var costReport = AccessTools.Method("VanillaGravshipExpanded.CompPilotConsole_StartChoosingDestination_Lambda_Patch:GetCostsReplacement");
            if (costReport != null)
                harmony.Patch(costReport,
                    prefix: new HarmonyMethod(typeof(GravshipPatches), nameof(CostReport_Prefix)),
                    finalizer: new HarmonyMethod(typeof(GravshipPatches), nameof(ClearConsuming)));
            LaunchRangeAvailable = true;
        }

        /// <summary>The engine's own launch range (the setting), 0 for other engines.</summary>
        private static float FreeRange(Building_GravEngine engine)
        {
            ThingDef def = engine?.def;
            if (def == null) return 0f;
            foreach (EngineTweaks e in engines)
                if (e.def == def) return Mathf.Max(0f, Mathf.Round(e.range.Value));
            return 0f;
        }

        // Set while a launch takes its fuel (or VGE lists the per-tank cost): the engine and the trip's fuel cost.
        [ThreadStatic] private static Building_GravEngine consuming;
        [ThreadStatic] private static float consumingCost;

        public static void TotalFuel_Postfix(Building_GravEngine __instance, ref float __result)
        {
            try
            {
                float free = FreeRange(__instance);
                if (free <= 0f) return;
                float freeFuel = free * __instance.FuelPerTile;
                if (__instance == consuming)
                {
                    // Callers take cost / TotalFuel from every tank; make that (cost - free fuel) / real fuel.
                    float realCost = consumingCost - freeFuel;
                    __result = realCost <= 0f || __result <= 0f ? float.MaxValue : __result * consumingCost / realCost;
                }
                else __result += freeFuel;
            }
            catch (Exception ex) { Log.ErrorOnce("[Vagrant Tweaks] Grav engine launch range (fuel): " + ex, 0x56A61A12); }
        }

        public static void MaxFuel_Postfix(Building_GravEngine __instance, ref float __result)
        {
            try
            {
                float free = FreeRange(__instance);
                if (free > 0f) __result += free * __instance.FuelPerTile;
            }
            catch (Exception ex) { Log.ErrorOnce("[Vagrant Tweaks] Grav engine launch range (fuel): " + ex, 0x56A61A12); }
        }

        public static void ConsumeFuel_Prefix(Building_GravEngine __instance, RimWorld.Planet.PlanetTile tile)
        {
            consuming = null;
            try
            {
                if (FreeRange(__instance) <= 0f || __instance.Map == null) return;
                // Same call (and cache) vanilla and VGE use for the cost inside ConsumeFuel.
                if (GravshipUtility.TryGetPathFuelCost(__instance.Map.Tile, tile, out float cost, out int _))
                {
                    consuming = __instance;
                    consumingCost = cost;
                }
            }
            catch (Exception ex) { Log.ErrorOnce("[Vagrant Tweaks] Grav engine launch range (fuel): " + ex, 0x56A61A12); }
        }

        public static void CostReport_Prefix(CompPilotConsole console, float cost)
        {
            consuming = null;
            Building_GravEngine engine = console?.engine;
            if (engine == null || FreeRange(engine) <= 0f) return;
            consuming = engine;
            consumingCost = cost;
        }

        public static void ClearConsuming() => consuming = null;

        private static void ApplyEngines()
        {
            bool any = false;
            foreach (EngineTweaks e in engines)
            {
                ThingDef def = e.def;
                if (def == null) continue;
                any = true;

                // Placement radius: read live by the footprint comp, the substructure grid and VGE's place workers.
                float radius = Mathf.Clamp(e.radius.Value, 1f, GenRadial.MaxRadialPatternRadius - 0.5f);
                bool foundFootprint = false;
                if (def.comps != null)
                    foreach (CompProperties cp in def.comps)
                        if (cp is CompProperties_SubstructureFootprint footprint)
                        {
                            footprint.radius = radius;
                            foundFootprint = true;
                        }
                if (!foundFootprint)
                    Log.Warning("[Vagrant Tweaks] " + e.label + " has no substructure footprint comp. Radius tweak skipped.");

                // Capacity and launch range: neither stat is immutable, so the base values are read live.
                if (StatDefOf.SubstructureSupport != null)
                    StatUtility.SetStatValueInList(ref def.statBases, StatDefOf.SubstructureSupport,
                        Mathf.Max(1, Mathf.RoundToInt(e.support.Value)));
                if (LaunchRangeAvailable)
                    StatUtility.SetStatValueInList(ref def.statBases, StatDefOf.GravshipRange,
                        Mathf.Max(0, Mathf.RoundToInt(e.range.Value)));
            }

            // In a running game, make every grav engine recompute its connected substructure and redraw the grid.
            if (any && Current.ProgramState == ProgramState.Playing && Find.Maps != null)
                foreach (Map map in Find.Maps)
                    map?.substructureGrid?.MarkDirty();
        }

        public static void ApplySettings() => ApplyEngines();
    }
}
