using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// "Continuous vac roof": VGE draws its vac barrier roof one tile at a time (via VEF's custom roof graphic)
    /// with a texture that has a gradient border on all four sides, which turns every roof into a grid.
    /// This prefix on VEF's RoofDrawData.Print swaps in a texture variant that only borders the sides facing
    /// a cell that isn't the same vac roof (same colour), plus rounded inner corners, so the whole roofed area
    /// gets one continuous outline. Tiles fully inside the area draw nothing.
    ///
    /// Everything is resolved by reflection: no compile-time dependency on VEF or VGE.
    /// </summary>
    public static class VacRoofPatches
    {
        public static bool Available { get; private set; }

        private const string TexPath = "VagrantTweaks/VacRoof/VacRoof_";

        private static AccessTools.FieldRef<object, Material> materialRef;
        private static AccessTools.FieldRef<object, Vector2> drawSizeRef;
        private static AccessTools.FieldRef<object, Vector3> offsetRef;
        private static AccessTools.FieldRef<object, AltitudeLayer> layerRef;

        private static readonly AccessTools.FieldRef<MapDrawLayer, Map> layerMapRef =
            AccessTools.FieldRefAccess<MapDrawLayer, Map>("map");

        private static Func<Map, IntVec3, Color?> colorAt;

        // Vac barrier roof defs -> their default colour (used when a cell has no custom colour).
        private static readonly Dictionary<RoofDef, Color> vacRoofs = new Dictionary<RoofDef, Color>();
        private static readonly Dictionary<(Material, int), Material> variants = new Dictionary<(Material, int), Material>();

        private static bool lastApplied;

        public static void Init(Harmony harmony)
        {
            Type graphicType = AccessTools.TypeByName("VanillaGravshipExpanded.ColorableVacBarrierRoofGraphic");
            Type extensionType = AccessTools.TypeByName("VEF.Maps.RoofExtension");
            Type drawDataType = AccessTools.TypeByName("VEF.Maps.RoofExtension+CustomRoofGraphic+RoofDrawData");
            if (graphicType == null || extensionType == null || drawDataType == null) return;

            var print = AccessTools.Method(drawDataType, "Print", new[] { typeof(MapDrawLayer), typeof(IntVec3) });
            var graphicField = AccessTools.Field(extensionType, "customRoofGraphic");
            var defaultColorField = AccessTools.Field(graphicType, "customRoofGraphicColor");
            if (print == null || graphicField == null)
            {
                Log.Warning("[Vagrant Tweaks] VEF custom roof drawing changed. Continuous vac roof disabled.");
                return;
            }

            materialRef = AccessTools.FieldRefAccess<Material>(drawDataType, "material");
            drawSizeRef = AccessTools.FieldRefAccess<Vector2>(drawDataType, "drawSize");
            offsetRef = AccessTools.FieldRefAccess<Vector3>(drawDataType, "offset");
            layerRef = AccessTools.FieldRefAccess<AltitudeLayer>(drawDataType, "layer");

            // Per-cell colour lookup (VGE lets players recolour vac roofs). Optional: without it, colour is ignored.
            Type util = AccessTools.TypeByName("VanillaGravshipExpanded.VacBarrierRoofUtility");
            var colorMethod = util == null ? null : AccessTools.Method(util, "VacBarrierRoofColorAt", new[] { typeof(Map), typeof(IntVec3) });
            if (colorMethod != null && colorMethod.ReturnType == typeof(Color?))
                colorAt = (Func<Map, IntVec3, Color?>)Delegate.CreateDelegate(typeof(Func<Map, IntVec3, Color?>), colorMethod);

            foreach (RoofDef roof in DefDatabase<RoofDef>.AllDefsListForReading)
            {
                if (roof.modExtensions == null) continue;
                foreach (DefModExtension ext in roof.modExtensions)
                {
                    if (!extensionType.IsInstanceOfType(ext)) continue;
                    object graphic = graphicField.GetValue(ext);
                    if (graphic == null || !graphicType.IsInstanceOfType(graphic)) continue;
                    Color def = defaultColorField != null ? (Color)defaultColorField.GetValue(graphic) : Color.white;
                    vacRoofs[roof] = def;
                }
            }
            if (vacRoofs.Count == 0) return;

            harmony.Patch(print, prefix: new HarmonyMethod(typeof(VacRoofPatches), nameof(Print_Prefix)));
            Available = true;
            lastApplied = Tweaks.ContinuousVacRoof.Value;
        }

        /// <summary>Redraws roofs on every map when the toggle changes.</summary>
        public static void ApplySettings()
        {
            if (!Available) return;
            bool now = Tweaks.ContinuousVacRoof.Value;
            if (now == lastApplied) return;
            lastApplied = now;
            if (Current.ProgramState != ProgramState.Playing || Find.Maps == null) return;
            foreach (Map map in Find.Maps)
                map?.mapDrawer?.WholeMapChanged(MapMeshFlagDefOf.Roofs);
        }

        [ThreadStatic] private static Color32[] quadColors;

        // __0 = MapDrawLayer mapDrawLayer, __1 = IntVec3 cell
        public static bool Print_Prefix(object __instance, MapDrawLayer __0, IntVec3 __1)
        {
            if (!Tweaks.ContinuousVacRoof.Value) return true;
            try
            {
                Map map = __0 == null ? null : layerMapRef(__0);
                if (map == null) return true;
                IntVec3 cell = __1;
                RoofDef roof = map.roofGrid.RoofAt(cell);
                if (roof == null || !vacRoofs.TryGetValue(roof, out Color defColor)) return true;

                int mask = MaskFor(map, cell, roof, defColor);
                if (mask == 0) return false; // interior tile: nothing to draw

                Material mat = Variant(materialRef(__instance), mask);
                if (mat == null) return true;

                Vector3 center = cell.ToVector3ShiftedWithAltitude(layerRef(__instance)) + offsetRef(__instance);
                Graphic.TryGetTextureAtlasReplacementInfo(mat, (TextureAtlasGroup)0, false, true,
                    out Material outMat, out Vector2[] uvs, out Color32 vertexColor);
                // PrintPlane copies the colours into the mesh, so one array per thread serves every cell.
                Color32[] colors = quadColors ??= new Color32[4];
                colors[0] = colors[1] = colors[2] = colors[3] = vertexColor;
                Printer_Plane.PrintPlane(__0, center, drawSizeRef(__instance), outMat, 0f, false, uvs,
                    colors, 0.01f, 0f);
                return false;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Continuous vac roof failed, falling back to default drawing: " + e, 0x56A61A03);
                return true;
            }
        }

        // Bits: 1=N 2=E 4=S 8=W border; 16=NE 32=SE 64=SW 128=NW inner corner. Matches Source/Tools/GenVacRoofTextures.ps1.
        private static int MaskFor(Map map, IntVec3 c, RoofDef roof, Color defColor)
        {
            Color color = ColorAt(map, c, defColor);
            bool n = Joined(map, c + IntVec3.North, roof, color, defColor);
            bool e = Joined(map, c + IntVec3.East, roof, color, defColor);
            bool s = Joined(map, c + IntVec3.South, roof, color, defColor);
            bool w = Joined(map, c + IntVec3.West, roof, color, defColor);

            int mask = 0;
            if (!n) mask |= 1;
            if (!e) mask |= 2;
            if (!s) mask |= 4;
            if (!w) mask |= 8;
            if (n && e && !Joined(map, c + IntVec3.North + IntVec3.East, roof, color, defColor)) mask |= 16;
            if (s && e && !Joined(map, c + IntVec3.South + IntVec3.East, roof, color, defColor)) mask |= 32;
            if (s && w && !Joined(map, c + IntVec3.South + IntVec3.West, roof, color, defColor)) mask |= 64;
            if (n && w && !Joined(map, c + IntVec3.North + IntVec3.West, roof, color, defColor)) mask |= 128;
            return mask;
        }

        private static bool Joined(Map map, IntVec3 c, RoofDef roof, Color color, Color defColor)
        {
            if (!c.InBounds(map) || map.roofGrid.RoofAt(c) != roof) return false;
            return ColorAt(map, c, defColor).IndistinguishableFromFast(color);
        }

        private static Color ColorAt(Map map, IntVec3 c, Color defColor)
        {
            if (colorAt == null) return defColor;
            return colorAt(map, c) ?? defColor;
        }

        private static Material Variant(Material baseMat, int mask)
        {
            if (baseMat == null) return null;
            if (variants.TryGetValue((baseMat, mask), out Material m)) return m;
            m = MaterialPool.MatFrom(TexPath + mask, baseMat.shader, baseMat.color, baseMat.renderQueue);
            variants[(baseMat, mask)] = m;
            return m;
        }
    }
}
