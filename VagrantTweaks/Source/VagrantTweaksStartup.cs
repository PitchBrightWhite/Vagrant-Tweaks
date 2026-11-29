using System;
using HarmonyLib;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Runs once all Defs are loaded. Each target mod is detected by reflection, so this assembly has
    /// no compile-time dependency on Limbus Relic Weapons or Vanilla Gravship Expanded and loads fine
    /// with either (or both) missing.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class VagrantTweaksStartup
    {
        public const string HarmonyId = "vagrant.vagranttweaks";
        private static bool initialized;

        static VagrantTweaksStartup()
        {
            var harmony = new Harmony(HarmonyId);

            Safe("Limbus Relic Weapons", () => LimbusPatches.Init(harmony));
            Safe("Vanilla Gravship Expanded", () => GravshipPatches.Init(harmony));
            Safe("Vanilla Gravship Expanded (vac roof)", () => VacRoofPatches.Init(harmony));
            Safe("Vanilla Gravship Expanded (scanner cluster)", () => ScannerPatches.Init(harmony));
            Safe("Vanilla Gravship Expanded 2 (airlocks)", () => AirlockPatches.Init(harmony));
            Safe("Vanilla Gravship Expanded (gravtech)", () => GravtechPatches.Init(harmony));
            Safe("Vanilla Gravship Expanded (point defense)", () => PointDefensePatches.Init(harmony));
            Safe("Vanilla Gravship Expanded (mirrored compact benches)", () => CompactBenchMirrorPatches.Init(harmony));
            Safe("Vanilla Gravship Expanded (astronaut)", () => AstronautPatches.Init(harmony));
            Safe("[sbz] Gravship Storage", () => StoragePatches.Init(harmony));
            Safe("Void universe", () => VoidUniversePatches.Init(harmony));
            Safe("VPE Skipdoor Pathing Redux", () => SkipdoorPathingPatches.Init(harmony));
            Safe("Vanilla Expanded Framework (quest chains)", () => QuestChainPatches.Init(harmony));
            Safe("Vanilla Expanded Framework (door teleporters)", () => DoorTeleporterPatches.Init(harmony));
            Safe("Playable Apocriton (shield)", () => ApocritonShieldPatches.Init(harmony));
            Safe("Additions (bioticor)", () => BioticorPatches.Init(harmony));
            Safe("Additions (wall cooler and heater)", () => WallTempPatches.Init(harmony));

            initialized = true;
            ApplyAll();
        }

        /// <summary>Pushes the current settings onto the loaded Defs. Safe to call repeatedly.</summary>
        public static void ApplyAll()
        {
            if (!initialized) return;
            if (LimbusPatches.Present) Safe("Limbus Relic Weapons", LimbusPatches.ApplySettings);
            if (GravshipPatches.Present) Safe("Vanilla Gravship Expanded", GravshipPatches.ApplySettings);
            if (VacRoofPatches.Available) Safe("Vanilla Gravship Expanded (vac roof)", VacRoofPatches.ApplySettings);
            if (GravtechPatches.SlimFramesAvailable || GravtechPatches.AgrocellAvailable)
                Safe("Vanilla Gravship Expanded (gravtech)", GravtechPatches.ApplySettings);
            if (PointDefensePatches.Available)
                Safe("Vanilla Gravship Expanded (point defense)", PointDefensePatches.ApplySettings);
            if (AstronautPatches.WorkAvailable || AstronautPatches.BeamAvailable) Safe("Vanilla Gravship Expanded (astronaut)", AstronautPatches.ApplySettings);
            if (StoragePatches.Available) Safe("[sbz] Gravship Storage", StoragePatches.ApplySettings);
            if (VoidUniversePatches.ThrusterAvailable) Safe("Void universe", VoidUniversePatches.ApplySettings);
        }

        internal static void Safe(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Log.Error("[Vagrant Tweaks] Failed while patching " + what + ": " + e);
            }
        }
    }
}
