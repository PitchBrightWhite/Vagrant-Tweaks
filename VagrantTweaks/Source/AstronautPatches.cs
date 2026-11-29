using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Vanilla Gravship Expanded (vanillaexpanded.gravship), Biotech part: the astronaut mechanoid (VGE_Astronaut) also
    /// hauls and cleans. Its work types are race.mechEnabledWorkTypes, which the game reads live (colony mechs have
    /// every other work type disabled). Starting priorities: firefighting 1, its other work (construction) 2, hauling 3,
    /// cleaning 4, so each comes strictly before the next (the same priority number would let the closest job win).
    /// race.mechWorkTypePriorities covers new mechs; existing ones are set up live and, for saves made with the toggle
    /// off, after loading (Pawn_WorkSettings.ExposeData postfix).
    /// Beam: every astronaut carries VT_Gun_AstronautBeam (1.7/Defs/Astronaut/AstronautBeam.xml, needs Odyssey), an
    /// invisible built-in gun firing one beam repeater laser per shot. Given when an astronaut spawns (a Pawn.SpawnSetup
    /// postfix covers gestation, map loading and caravans arriving) and to every astronaut when the toggle turns on;
    /// destroyed in the same places when it is off. The astronaut's pawn kind has no weapon tags, so nothing else gets it.
    /// </summary>
    public static class AstronautPatches
    {
        public static bool WorkAvailable { get; private set; }
        public static bool BeamAvailable { get; private set; }

        private const int FirefightingPriority = 1;
        private const int OwnWorkPriority = 2;
        private const int HaulingPriority = 3;
        private const int CleaningPriority = 4;

        private static ThingDef def;
        private static WorkTypeDef hauling;
        private static WorkTypeDef firefighter;
        private static List<WorkTypeDef> originalTypes;
        private static List<MechWorkTypePriority> originalPriorities;
        private static List<WorkTypeDef> extendedTypes;
        private static List<MechWorkTypePriority> extendedPriorities;
        private static bool? lastApplied;
        private static ThingDef beamDef;
        private static bool? lastBeamApplied;

        private static readonly AccessTools.FieldRef<Pawn_WorkSettings, Pawn> WorkSettingsPawn =
            AccessTools.FieldRefAccess<Pawn_WorkSettings, Pawn>("pawn");

        public static void Init(Harmony harmony)
        {
            def = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.AstronautDef);
            if (def?.race == null) return;
            InitWork(harmony);
            InitBeam(harmony);
        }

        private static void InitWork(Harmony harmony)
        {
            if (def.race.mechEnabledWorkTypes == null) return;
            hauling = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Hauling");
            WorkTypeDef cleaning = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Cleaning");
            firefighter = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Firefighter");
            if (hauling == null || cleaning == null)
            {
                Log.Warning("[Vagrant Tweaks] Hauling or Cleaning work type not found. Astronaut tweak skipped.");
                return;
            }

            originalTypes = new List<WorkTypeDef>(def.race.mechEnabledWorkTypes);
            originalPriorities = def.race.mechWorkTypePriorities;

            extendedTypes = new List<WorkTypeDef>(originalTypes);
            extendedPriorities = new List<MechWorkTypePriority>();
            foreach (WorkTypeDef w in originalTypes)
                if (w != hauling && w != cleaning)
                    extendedPriorities.Add(new MechWorkTypePriority
                        { def = w, priority = w == firefighter ? FirefightingPriority : OwnWorkPriority });
            foreach (var (w, priority) in new[] { (hauling, HaulingPriority), (cleaning, CleaningPriority) })
            {
                if (!extendedTypes.Contains(w)) extendedTypes.Add(w);
                extendedPriorities.Add(new MechWorkTypePriority { def = w, priority = priority });
            }

            var exposeData = AccessTools.Method(typeof(Pawn_WorkSettings), nameof(Pawn_WorkSettings.ExposeData));
            if (exposeData == null)
            {
                Log.Warning("[Vagrant Tweaks] Pawn_WorkSettings.ExposeData not found. Astronaut tweak skipped.");
                return;
            }
            harmony.Patch(exposeData, postfix: new HarmonyMethod(typeof(AstronautPatches), nameof(ExposeData_Postfix)));
            WorkAvailable = true;
        }

        private static void InitBeam(Harmony harmony)
        {
            beamDef = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.AstronautBeamDef);
            if (beamDef == null) return; // Odyssey not active
            var spawnSetup = AccessTools.Method(typeof(Pawn), nameof(Pawn.SpawnSetup));
            if (spawnSetup == null)
            {
                Log.Warning("[Vagrant Tweaks] Pawn.SpawnSetup not found. Astronaut beam skipped.");
                return;
            }
            harmony.Patch(spawnSetup, postfix: new HarmonyMethod(typeof(AstronautPatches), nameof(SpawnSetup_Postfix)));
            BeamAvailable = true;
        }

        public static void ApplySettings()
        {
            if (WorkAvailable) ApplyWork();
            if (BeamAvailable) ApplyBeam();
        }

        private static void ApplyBeam()
        {
            bool on = Tweaks.AstronautBeam.Value;
            if (lastBeamApplied == on) return;
            lastBeamApplied = on;
            if (Current.ProgramState != ProgramState.Playing) return;
            foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive)
                if (pawn.def == def) SyncBeam(pawn, on);
        }

        /// <summary>Gives the astronaut its beam emitter when it has no weapon, or takes the emitter away.</summary>
        private static void SyncBeam(Pawn pawn, bool on)
        {
            Pawn_EquipmentTracker eq = pawn.equipment;
            if (eq == null || pawn.Dead) return;
            ThingWithComps primary = eq.Primary;
            if (on && primary == null)
                eq.AddEquipment((ThingWithComps)ThingMaker.MakeThing(beamDef));
            else if (!on && primary != null && primary.def == beamDef)
                eq.DestroyEquipment(primary);
        }

        public static void SpawnSetup_Postfix(Pawn __instance)
        {
            if (__instance.def != def || lastBeamApplied == null) return;
            try
            {
                SyncBeam(__instance, lastBeamApplied.Value);
            }
            catch (System.Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Astronaut beam emitter setup failed: " + e, 0x56A61A0F);
            }
        }

        private static void ApplyWork()
        {
            bool on = Tweaks.AstronautHaulAndClean.Value;
            if (lastApplied == on) return;
            lastApplied = on;

            // In place: anything holding the list keeps seeing the current one.
            def.race.mechEnabledWorkTypes.Clear();
            def.race.mechEnabledWorkTypes.AddRange(on ? extendedTypes : originalTypes);
            def.race.mechWorkTypePriorities = on ? extendedPriorities : originalPriorities;

            if (Current.ProgramState != ProgramState.Playing) return;
            foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive)
            {
                if (pawn.def != def || !pawn.IsColonyMech || pawn.workSettings == null || !pawn.workSettings.EverWork)
                    continue;
                // Clears the cached disabled work types; turning off also zeroes hauling and cleaning here.
                pawn.Notify_DisabledWorkTypesChanged();
                if (on) SetUp(pawn);
                else RestoreOwnWork(pawn);
            }
        }

        /// <summary>The priority this tweak gives a work type (0 if none).</summary>
        private static int OurPriority(WorkTypeDef w)
        {
            foreach (MechWorkTypePriority p in extendedPriorities)
                if (p.def == w) return p.priority;
            return 0;
        }

        /// <summary>Gives an astronaut the starting priorities, unless it already hauls with firefighting first
        /// (an earlier build of this tweak had firefighting level with construction).</summary>
        private static void SetUp(Pawn pawn)
        {
            Pawn_WorkSettings ws = pawn.workSettings;
            bool firefightingBehind = firefighter != null && !pawn.WorkTypeIsDisabled(firefighter) &&
                                      ws.GetPriority(firefighter) == OwnWorkPriority;
            if (ws.GetPriority(hauling) != 0 && !firefightingBehind) return;
            foreach (MechWorkTypePriority p in extendedPriorities)
                if (!pawn.WorkTypeIsDisabled(p.def))
                    ws.SetPriority(p.def, p.priority);
        }

        /// <summary>Puts its own work back to the original starting priority (3 unless the mod set one).</summary>
        private static void RestoreOwnWork(Pawn pawn)
        {
            Pawn_WorkSettings ws = pawn.workSettings;
            foreach (WorkTypeDef w in originalTypes)
            {
                if (pawn.WorkTypeIsDisabled(w) || ws.GetPriority(w) != OurPriority(w)) continue;
                int original = Pawn_WorkSettings.DefaultPriority;
                if (originalPriorities != null)
                    foreach (MechWorkTypePriority p in originalPriorities)
                        if (p.def == w) original = p.priority;
                ws.SetPriority(w, original);
            }
        }

        public static void ExposeData_Postfix(Pawn_WorkSettings __instance)
        {
            if (Scribe.mode != LoadSaveMode.PostLoadInit || lastApplied != true) return;
            try
            {
                Pawn pawn = WorkSettingsPawn(__instance);
                if (pawn?.def != def || !pawn.IsColonyMech || !__instance.EverWork) return;
                SetUp(pawn);
            }
            catch (System.Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Astronaut work setup failed: " + e, 0x56A61A0E);
            }
        }
    }
}
