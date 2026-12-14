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
            Safe("Limbus Relic Weapons (Laevateinn heat)", () => LaevateinnHeatPatches.Init(harmony));
            Safe("Limbus Relic Weapons (glowing blades)", () => LimbusGlowPatches.Init(harmony));
            Safe("Limbus Relic Weapons (Dihui bladetrails)", () => DihuiBladetrailPatches.Init(harmony));
            Safe("Combat Extended", () => CombatExtendedPatches.Init(harmony));
            Safe("Vanilla Gravship Expanded", () => GravshipPatches.Init(harmony));
            Safe("Vanilla Gravship Expanded (vac roof)", () => VacRoofPatches.Init(harmony));
            Safe("Vanilla Gravship Expanded (scanner cluster)", () => ScannerPatches.Init(harmony));
            Safe("Vanilla Gravship Expanded 2 (airlocks)", () => AirlockPatches.Init(harmony));
            Safe("Vanilla Gravship Expanded (gravtech)", () => GravtechPatches.Init(harmony));
            Safe("Vanilla Gravship Expanded (point defense)", () => PointDefensePatches.Init(harmony));
            Safe("Vanilla Gravship Expanded (mirrored compact benches)", () => CompactBenchMirrorPatches.Init(harmony));
            Safe("Vanilla Gravship Expanded (astronaut)", () => AstronautPatches.Init(harmony));
            Safe("Vanilla Gravship Expanded 2 (targeting console)", () => TargetingConsolePatches.Init(harmony));
            Safe("Vanilla Gravship Expanded 2 (hellpod)", HellpodPatches.Init);
            Safe("[sbz] Gravship Storage", () => StoragePatches.Init(harmony));
            Safe("Void universe", () => VoidUniversePatches.Init(harmony));
            Safe("VPE Skipdoor Pathing Redux", () => SkipdoorPathingPatches.Init(harmony));
            Safe("Vanilla Expanded Framework (quest chains)", () => QuestChainPatches.Init(harmony));
            Safe("Vanilla Expanded Framework (door teleporters)", () => DoorTeleporterPatches.Init(harmony));
            Safe("Playable Apocriton (shield)", () => ApocritonShieldPatches.Init(harmony));
            Safe("Additions (bioticor)", () => BioticorPatches.Init(harmony));
            Safe("Additions (wall cooler and heater)", () => WallTempPatches.Init(harmony));
            Safe("Additions (tunneler deep drills)", () => TunnelerPatches.Init(harmony));
            Safe("Additions (cryptosleep casket)", CryptosleepCasketPatches.Init);
            Safe("Additions (Caduceus)", () => CaduceusPatches.Init(harmony));
            Safe("Weapons that change form (relics, sidearms)", () => WeaponFormPatches.Init(harmony));
            Safe("Simple Sidearms (Limbus and Caduceus forms)", () => SimpleSidearmsPatches.Init(harmony));
            Safe("Hitting adjacent enemies (Caduceus' scythe, greatsword and whip)", () => MeleeCleavePatches.Init(harmony));
            Safe("Additions (orbital trader scaling)", () => OrbitalTraderPatches.Init(harmony));
            Safe("[sbz] Fridge", () => FridgePatches.Init(harmony));
            Safe("Vanilla Psycasts Expanded (psychic coma)", () => PsycastComaPatches.Init(harmony));
            Safe("Vanilla Recycling Expanded (alloypack splitter)", AlloypackSplitterPatches.Init);
            Safe("Vanilla Factions Expanded - Pirates (hazard helmet)", HazardHelmetPatches.Init);

            initialized = true;
            ApplyAll();
        }

        /// <summary>Pushes the current settings onto the loaded Defs. Safe to call repeatedly.</summary>
        public static void ApplyAll()
        {
            if (!initialized) return;
            if (LimbusPatches.Present) Safe("Limbus Relic Weapons", LimbusPatches.ApplySettings);
            if (LimbusGlowPatches.LaevateinnAvailable || LimbusGlowPatches.TianshaAvailable) Safe("Limbus Relic Weapons (glowing blades)", LimbusGlowPatches.ApplySettings);
            if (GravshipPatches.Present) Safe("Vanilla Gravship Expanded", GravshipPatches.ApplySettings);
            if (VacRoofPatches.Available) Safe("Vanilla Gravship Expanded (vac roof)", VacRoofPatches.ApplySettings);
            if (GravtechPatches.SlimFramesAvailable || GravtechPatches.AgrocellAvailable)
                Safe("Vanilla Gravship Expanded (gravtech)", GravtechPatches.ApplySettings);
            if (PointDefensePatches.Available)
                Safe("Vanilla Gravship Expanded (point defense)", PointDefensePatches.ApplySettings);
            if (AstronautPatches.WorkAvailable || AstronautPatches.BeamAvailable) Safe("Vanilla Gravship Expanded (astronaut)", AstronautPatches.ApplySettings);
            if (HellpodPatches.Available) Safe("Vanilla Gravship Expanded 2 (hellpod)", HellpodPatches.ApplySettings);
            if (StoragePatches.Available) Safe("[sbz] Gravship Storage", StoragePatches.ApplySettings);
            if (FridgePatches.Available) Safe("[sbz] Fridge", FridgePatches.ApplySettings);
            if (CryptosleepCasketPatches.Available) Safe("Additions (cryptosleep casket)", CryptosleepCasketPatches.ApplySettings);
            if (VoidUniversePatches.ThrusterAvailable) Safe("Void universe", VoidUniversePatches.ApplySettings);
            if (PsycastComaPatches.TimeskipAvailable || PsycastComaPatches.TimeReversalAvailable)
                Safe("Vanilla Psycasts Expanded (psychic coma)", PsycastComaPatches.ApplySettings);
            if (AlloypackSplitterPatches.Available) Safe("Vanilla Recycling Expanded (alloypack splitter)", AlloypackSplitterPatches.ApplySettings);
            if (HazardHelmetPatches.Available) Safe("Vanilla Factions Expanded - Pirates (hazard helmet)", HazardHelmetPatches.ApplySettings);
            if (CaduceusPatches.Available) Safe("Additions (Caduceus)", CaduceusPatches.ApplySettings);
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
