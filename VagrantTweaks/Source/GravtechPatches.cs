using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Vanilla Gravship Expanded gravtech floor buildings (agrocell, gravship capacitor).
    ///  - Slim frames (toggle): swaps their textures for copies without the light grey surround and with a black outline
    ///    (Textures/VagrantTweaks/Gravtech, made by Source/Tools/GenSlimFrameTextures.py from VGE's originals).
    ///  - Agrocell soil plants (toggle): agrocells also accept plants sown on soil ("Ground" sow tag), and their
    ///    fertility matches VFE Farming's artificial ecosystem (350%). Same rules as the artificial ecosystem, which is
    ///    a plain plant grower with the "Ground" sow tag: the roof and adjacent-sow rules for trees are left alone.
    /// </summary>
    public static class GravtechPatches
    {
        public static bool SlimFramesAvailable { get; private set; }
        public static bool AgrocellAvailable { get; private set; }

        private const string TexFolder = "VagrantTweaks/Gravtech/";
        private const float EcosystemFertility = 3.5f; // VFE Farming's artificial ecosystem <fertility>, hard-coded

        private class FrameSwap
        {
            public ThingDef Def;
            public GraphicData Original, Slim;
        }

        private static readonly List<FrameSwap> frames = new List<FrameSwap>();
        private static ThingDef agrocellDef;
        private static float agrocellOriginalFertility;
        private static bool? framesApplied, plantsApplied;

        public static void Init(Harmony harmony)
        {
            AddFrame(Tweaks.AgrocellDef, "Agrocell");
            AddFrame(Tweaks.GravshipCapacitorDef, "GravshipCapacitor");
            SlimFramesAvailable = frames.Count > 0;

            agrocellDef = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.AgrocellDef);
            if (agrocellDef?.building == null) return;
            agrocellOriginalFertility = agrocellDef.fertility;
            var canSow = AccessTools.Method(typeof(PlantUtility), nameof(PlantUtility.CanSowOnGrower));
            if (canSow == null)
            {
                Log.Warning("[Vagrant Tweaks] PlantUtility.CanSowOnGrower not found. Agrocell soil plants skipped.");
                return;
            }
            harmony.Patch(canSow, postfix: new HarmonyMethod(typeof(GravtechPatches), nameof(CanSowOnGrower_Postfix)));
            AgrocellAvailable = true;
        }

        private static void AddFrame(string defName, string texName)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def?.graphicData == null) return;
            string path = TexFolder + texName;
            if (ContentFinder<UnityEngine.Texture2D>.Get(path + "_north", false) == null) return;
            var slim = new GraphicData();
            slim.CopyFrom(def.graphicData);
            slim.texPath = path;
            frames.Add(new FrameSwap { Def = def, Original = def.graphicData, Slim = slim });
        }

        public static void CanSowOnGrower_Postfix(ThingDef plantDef, object obj, ref bool __result)
        {
            if (__result || !Tweaks.AgrocellSoilPlants.Value || !(obj is Thing thing) || thing.def != agrocellDef) return;
            if (plantDef?.plant?.sowTags == null || !plantDef.plant.sowTags.Contains("Ground")) return;
            if (obj is IPlantToGrowSettable settable && !PollutionUtility.CanPlantAt(plantDef, settable)) return;
            __result = true;
        }

        public static void ApplySettings()
        {
            bool playing = Current.ProgramState == ProgramState.Playing && Find.Maps != null;

            bool slim = Tweaks.GravtechSlimFrames.Value;
            if (SlimFramesAvailable && framesApplied != slim)
            {
                framesApplied = slim;
                foreach (FrameSwap f in frames)
                {
                    f.Def.graphicData = slim ? f.Slim : f.Original;
                    f.Def.graphic = f.Def.graphicData.Graphic;
                    if (playing)
                        foreach (Map map in Find.Maps)
                            foreach (Thing t in map.listerThings.ThingsOfDef(f.Def))
                                t.Notify_ColorChanged();
                }
                if (playing)
                    foreach (Map map in Find.Maps)
                        map?.mapDrawer?.WholeMapChanged(MapMeshFlagDefOf.Things);
            }

            bool plants = Tweaks.AgrocellSoilPlants.Value;
            if (AgrocellAvailable && plantsApplied != plants)
            {
                plantsApplied = plants;
                agrocellDef.fertility = plants ? EcosystemFertility : agrocellOriginalFertility;
                if (!plants && playing)
                    foreach (Map map in Find.Maps)
                        foreach (Thing t in map.listerThings.ThingsOfDef(agrocellDef))
                        {
                            if (!(t is IPlantToGrowSettable grower)) continue;
                            ThingDef current = grower.GetPlantDefToGrow();
                            if (current != null && !PlantUtility.CanSowOnGrower(current, t))
                                grower.SetPlantDefToGrow(agrocellDef.building.defaultPlantToGrow);
                        }
            }
        }
    }
}
