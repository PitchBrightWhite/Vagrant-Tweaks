using RimWorld;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// The vanilla cryptosleep casket (CryptosleepCasket) without an interaction spot. Only def.hasInteractionCell is
    /// turned off, and the game reads it live. Entering (JobDriver_EnterCryptosleepCasket), carrying someone in
    /// (JobDriver_CarryToCryptosleepCasket), the float menu's reach check and ejecting (Building_Casket.EjectContents)
    /// all go through Thing.InteractionCell with PathEndMode.InteractionCell; without the flag,
    /// ThingUtility.InteractionCellWhenAt falls back to the first free, reachable cell next to the casket (any side),
    /// and GenPath paths onto that cell. Nothing reserves a cell, so other buildings can be placed next to it.
    /// The ship's cryptosleep casket (Ship_CryptosleepCasket) is left alone.
    ///
    /// The floor cryptosleep casket (VT_FloorCryptosleepCasket, Patches/FloorCryptosleepCasket.xml) inherits the
    /// casket, so it follows the same toggle. It also inherits the open-door overlay drawn while empty
    /// (CompProperties_EmptyStateGraphic, vanilla art over our floor art), which is removed from its def here.
    /// </summary>
    public static class CryptosleepCasketPatches
    {
        public static bool Available { get; private set; }

        private static ThingDef def;
        private static ThingDef floorDef;

        /// <summary>The floor casket def was added at load (its toggle was on at startup).</summary>
        public static bool FloorPresent => floorDef != null;

        public static void Init()
        {
            floorDef = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.FloorCryptosleepCasketDef);
            floorDef?.comps?.RemoveAll(c => c is CompProperties_EmptyStateGraphic);

            def = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.CryptosleepCasketDef);
            if (def == null || !def.hasInteractionCell) return;
            Available = true;
        }

        public static void ApplySettings()
        {
            if (!Available) return;
            def.hasInteractionCell = !Tweaks.CasketNoInteractionSpot.Value;
            if (floorDef != null) floorDef.hasInteractionCell = !Tweaks.CasketNoInteractionSpot.Value;
        }
    }
}
