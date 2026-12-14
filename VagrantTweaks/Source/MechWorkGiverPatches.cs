using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// JobGiver_Work.PawnCanUseWorkGiver rejects mechs on work givers flagged canBeDoneByMechs = false. The mechs this mod
    /// lets onto such work givers (the bioticor on research, the tunneler on deep drilling) share one prefix and
    /// finalizer here: for a registered mech on a work giver its rule allows, the flag is lifted for that one check and
    /// put back afterwards, even if the check throws or another mod's prefix skips the original.
    /// Each feature registers on its own once it is ready, so one failing to set up leaves the other working.
    /// </summary>
    public static class MechWorkGiverPatches
    {
        private struct Rule
        {
            public ThingDef mech;
            public Func<WorkGiver, bool> allows;
        }

        private static readonly List<Rule> rules = new List<Rule>();
        private static bool patched;

        /// <summary>Lets <paramref name="mech"/> use flagged work givers for which <paramref name="allows"/> is true.
        /// False if the game's method is missing (the caller then skips its feature).</summary>
        public static bool Register(Harmony harmony, ThingDef mech, Func<WorkGiver, bool> allows)
        {
            if (!patched)
            {
                var canUse = AccessTools.DeclaredMethod(typeof(JobGiver_Work), "PawnCanUseWorkGiver");
                if (canUse == null) return false;
                harmony.Patch(canUse,
                    prefix: new HarmonyMethod(typeof(MechWorkGiverPatches), nameof(PawnCanUseWorkGiver_Prefix)),
                    finalizer: new HarmonyMethod(typeof(MechWorkGiverPatches), nameof(PawnCanUseWorkGiver_Finalizer)));
                patched = true;
            }
            rules.Add(new Rule { mech = mech, allows = allows });
            return true;
        }

        public static void PawnCanUseWorkGiver_Prefix(Pawn pawn, WorkGiver giver, out bool __state)
        {
            __state = false;
            if (pawn == null || giver?.def == null || giver.def.canBeDoneByMechs) return;
            for (int i = 0; i < rules.Count; i++)
            {
                if (pawn.def != rules[i].mech || !rules[i].allows(giver)) continue;
                giver.def.canBeDoneByMechs = true;
                __state = true;
                return;
            }
        }

        public static void PawnCanUseWorkGiver_Finalizer(WorkGiver giver, bool __state)
        {
            if (__state) giver.def.canBeDoneByMechs = false;
        }
    }
}
