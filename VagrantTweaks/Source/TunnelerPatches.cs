using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Biotech's tunneler (Mech_Tunneler) also operates deep drills. Its only work type is Mining, which holds two work
    /// givers: mining (WorkGiver_Miner) and deep drilling (WorkGiver_DeepDrill, def "Drill"). The drill one is flagged
    /// canBeDoneByMechs = false, and JobGiver_Work.PawnCanUseWorkGiver rejects mechs on flagged work givers; that is
    /// the only thing stopping it. For a tunneler on a deep drill work giver (any WorkGiver_DeepDrill, subclasses from
    /// other mods included) the flag is lifted for that one check, as the bioticor does for research.
    /// The rest already handles mechs: JobDriver_OperateDeepDrill learns skills null-safely, and DeepDrillingSpeed and
    /// MiningYield have the same no-skill values as MiningSpeed (factor 1), so it drills at its mining speed.
    /// Known gap: the info card's "work activities" list for the tunneler still shows mining only (it lists work givers
    /// without the flag).
    /// </summary>
    public static class TunnelerPatches
    {
        public static bool Available { get; private set; }

        private static ThingDef tunneler;

        public static void Init(Harmony harmony)
        {
            tunneler = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.TunnelerDef);
            if (tunneler?.race == null) return; // Biotech not active

            var canUse = AccessTools.DeclaredMethod(typeof(JobGiver_Work), "PawnCanUseWorkGiver");
            if (canUse == null)
            {
                Log.Warning("[Vagrant Tweaks] JobGiver_Work.PawnCanUseWorkGiver not found. Tunneler deep drill tweak skipped.");
                return;
            }
            harmony.Patch(canUse,
                prefix: new HarmonyMethod(typeof(TunnelerPatches), nameof(PawnCanUseWorkGiver_Prefix)),
                finalizer: new HarmonyMethod(typeof(TunnelerPatches), nameof(PawnCanUseWorkGiver_Finalizer)));
            Available = true;
        }

        public static void PawnCanUseWorkGiver_Prefix(Pawn pawn, WorkGiver giver, out bool __state)
        {
            __state = false;
            if (pawn?.def != tunneler || giver?.def == null || giver.def.canBeDoneByMechs || !(giver is WorkGiver_DeepDrill))
                return;
            if (!VagrantTweaksMod.Settings.Get(Tweaks.TunnelerDeepDrills)) return;
            giver.def.canBeDoneByMechs = true;
            __state = true;
        }

        public static Exception PawnCanUseWorkGiver_Finalizer(WorkGiver giver, bool __state, Exception __exception)
        {
            if (__state) giver.def.canBeDoneByMechs = false;
            return __exception;
        }
    }
}
