using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Vanilla Gravship Expanded gravship scanner cluster.
    ///  - Indoors (toggle): the base CompScanner refuses to run under a roof. For the cluster only, the roof check is skipped.
    ///  - Load fix (always on): the cluster never saves which module it is tuned to, so on load it falls back to its default
    ///    (orbital scanning). The active module's progress lives on the cluster itself and is wiped the next time a module is
    ///    picked. This saves the active module's key and, on load, re-selects that module and restores its progress.
    /// </summary>
    public static class ScannerPatches
    {
        public static bool Available { get; private set; }
        public static bool LoadFixActive { get; private set; }

        private const string ActiveModuleKey = "vagrantTweaks_activeModule";

        private static ThingDef clusterDef;
        private static PropertyInfo activeModuleProp;
        private static PropertyInfo componentsProp;
        private static MethodInfo moduleKeyGetter;

        private static readonly AccessTools.FieldRef<CompScanner, float> daysWorkingRef =
            AccessTools.FieldRefAccess<CompScanner, float>("daysWorkingSinceLastFinding");
        private static readonly AccessTools.FieldRef<CompScanner, float> lastScanTickRef =
            AccessTools.FieldRefAccess<CompScanner, float>("lastScanTick");

        public static void Init(Harmony harmony)
        {
            clusterDef = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.ScannerClusterDef);
            Type clusterType = AccessTools.TypeByName("VanillaGravshipExpanded.CompScannerCluster");
            if (clusterDef == null || clusterType == null) return;

            // Indoors
            var canUseNow = AccessTools.DeclaredPropertyGetter(typeof(CompScanner), nameof(CompScanner.CanUseNow));
            if (canUseNow != null)
            {
                harmony.Patch(canUseNow, prefix: new HarmonyMethod(typeof(ScannerPatches), nameof(CanUseNow_Prefix)));
                Available = true;
            }

            // Load fix
            Type moduleInterface = AccessTools.Inner(clusterType, "IScannerClusterModule");
            activeModuleProp = AccessTools.Property(clusterType, "ActiveModule");
            componentsProp = AccessTools.Property(clusterType, "Components");
            moduleKeyGetter = moduleInterface == null ? null : AccessTools.PropertyGetter(moduleInterface, "ScannerModuleKey");
            var exposeData = AccessTools.DeclaredMethod(clusterType, "PostExposeData");
            if (activeModuleProp == null || componentsProp == null || moduleKeyGetter == null || exposeData == null)
            {
                Log.Warning("[Vagrant Tweaks] Gravship scanner cluster changed. Scan-target load fix skipped.");
                return;
            }
            harmony.Patch(exposeData, postfix: new HarmonyMethod(typeof(ScannerPatches), nameof(PostExposeData_Postfix)));
            LoadFixActive = true;
        }

        // Same checks as CompScanner.CanUseNow, minus "CannotUseScannerRoofed".
        public static bool CanUseNow_Prefix(CompScanner __instance, ref AcceptanceReport __result)
        {
            ThingWithComps parent = __instance.parent;
            if (parent == null || parent.def != clusterDef || !Tweaks.ScannerClusterIndoors.Value) return true;

            if (!parent.Spawned) { __result = false; return false; }
            var power = parent.GetComp<CompPowerTrader>();
            if (power != null && !power.PowerOn) { __result = false; return false; }
            var forbiddable = parent.GetComp<CompForbiddable>();
            if (forbiddable != null && forbiddable.Forbidden) { __result = false; return false; }
            __result = parent.Faction == Faction.OfPlayer;
            return false;
        }

        public static void PostExposeData_Postfix(CompScanner __instance)
        {
            try
            {
                string key = null;
                if (Scribe.mode == LoadSaveMode.Saving)
                {
                    object active = activeModuleProp.GetValue(__instance);
                    if (active != null) key = (string)moduleKeyGetter.Invoke(active, null);
                }
                Scribe_Values.Look(ref key, ActiveModuleKey);

                if (Scribe.mode != LoadSaveMode.LoadingVars || key.NullOrEmpty()) return;

                // The base comp already loaded the active module's progress, but the cluster's own load then set the
                // default module active. Re-read the saved progress so it can be put back after switching.
                float days = 0f, lastTick = 0f;
                Scribe_Values.Look(ref days, "daysWorkingSinceLastFinding", 0f);
                Scribe_Values.Look(ref lastTick, "lastScanTick", 0f);

                object current = activeModuleProp.GetValue(__instance);
                if (current != null && (string)moduleKeyGetter.Invoke(current, null) == key) return;

                object target = null;
                if (componentsProp.GetValue(__instance) is IEnumerable modules)
                    foreach (object m in modules)
                        if ((string)moduleKeyGetter.Invoke(m, null) == key) { target = m; break; }
                if (target == null) return;

                activeModuleProp.SetValue(__instance, target);
                daysWorkingRef(__instance) = days;
                lastScanTickRef(__instance) = lastTick;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Scanner cluster scan-target load fix failed: " + e, 0x56A61A04);
            }
        }
    }
}
