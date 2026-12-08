using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Vanilla Factions Expanded - Pirates: retextured hazard warcasket helmet (VFEP_WarcasketHelmet_Hazard).
    /// Warcaskets are drawn by the game's own apparel renderer (ApparelGraphicRecordGetter reads
    /// Apparel.WornGraphicPath, i.e. def.apparel.wornGraphicPath for an Overhead layer helmet, with no body type suffix;
    /// useWornGraphicMask gives CutoutComplex, whose Graphic_Multi loads path_{side}m masks), so swapping the path is
    /// enough. The item graphic (Graphic_Single, also the info card/gear tab icon) is VFE Pirates' south view, so it
    /// becomes the new south view. Textures: Textures/VagrantTweaks/HazardHelmet, made from Source/Art/HazardHelmet by
    /// Source/Tools/GenHazardHelmetTextures.py. Pawns already wearing one are redrawn when the toggle changes. No
    /// Harmony patch.
    /// </summary>
    public static class HazardHelmetPatches
    {
        public static bool Present { get; private set; }
        public static bool Available { get; private set; }

        private const string TexPath = "VagrantTweaks/HazardHelmet/HazardHelmet";

        private static ThingDef def;
        private static string originalWornPath;
        private static GraphicData originalGraphicData, newGraphicData;
        private static MethodInfo resolveIcon;
        private static bool? lastApplied;

        public static void Init()
        {
            def = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.HazardHelmetDef);
            if (def == null) return;
            Present = true;
            if (def.apparel == null || def.graphicData == null || def.apparel.wornGraphicPath.NullOrEmpty())
            {
                Log.Warning("[Vagrant Tweaks] VFE Pirates' hazard warcasket helmet changed shape; its retexture is skipped.");
                return;
            }
            if (ContentFinder<Texture2D>.Get(TexPath + "_south", false) == null)
            {
                Log.Warning("[Vagrant Tweaks] The hazard warcasket helmet textures are missing; its retexture is skipped.");
                return;
            }
            originalWornPath = def.apparel.wornGraphicPath;
            originalGraphicData = def.graphicData;
            newGraphicData = new GraphicData();
            newGraphicData.CopyFrom(def.graphicData);
            newGraphicData.texPath = TexPath + "_south";
            resolveIcon = AccessTools.Method(typeof(ThingDef), "ResolveIcon");
            Available = true;
        }

        public static void ApplySettings()
        {
            if (!Available) return;
            bool on = Tweaks.HazardHelmetRetexture.Value;
            if (lastApplied == on) return;
            bool first = lastApplied == null;
            lastApplied = on;
            if (first && !on) return;               // nothing changed yet

            def.apparel.wornGraphicPath = on ? TexPath : originalWornPath;
            def.graphicData = on ? newGraphicData : originalGraphicData;
            def.graphic = def.graphicData.Graphic;
            resolveIcon?.Invoke(def, null);

            if (Current.ProgramState != ProgramState.Playing) return;
            // Notify_ColorChanged clears the item's cached graphic and, while worn, marks the wearer's graphics
            // (pawn render tree, portrait, texture atlas) dirty.
            foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive)
            {
                var worn = pawn.apparel?.WornApparel;
                if (worn == null) continue;
                for (int i = 0; i < worn.Count; i++)
                    if (worn[i].def == def) worn[i].Notify_ColorChanged();
            }
            if (Find.Maps != null)
                foreach (Map map in Find.Maps)
                    foreach (Thing t in map.listerThings.ThingsOfDef(def))
                        t.Notify_ColorChanged();
        }
    }
}
