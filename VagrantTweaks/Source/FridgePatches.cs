using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// [sbz] Fridge (sbz.NeatStorageFridge, built on Adaptive Storage Framework): the single 1x1 fridge (sbz_Fridge)
    /// holds 5 stacks instead of 2 (maxItemsInCell, plus the stack count in its description).
    /// Layout: the fridge art has two shelves, and Adaptive Storage's "Stack" layout puts a cell's items on one straight
    /// line (item n at n * stackOffset), so the original 2-stack offset steps from the top shelf to the bottom one. The
    /// large fridge only gets two shelves of 5 because it is two cells wide (one cell per shelf). For 5 stacks a postfix
    /// on ItemGraphicWorker.ItemOffsetAt, for the fridge's own worker only, puts stacks 1-3 side by side on the top shelf
    /// and 4-5 on the bottom one, each row centred, and the item scale goes from 0.8 to 0.6 so they fit.
    /// The shelves' height and depth (altitude) come from the original offsets: the top shelf is where the first stack
    /// was, the bottom one where the second was; the altitude keeps top-shelf items between the fridge's upper layer
    /// textures and bottom-shelf items under all of them, as before.
    /// The stack index is read back from Adaptive Storage's result (its altitude is index * stackOffset.y), so the
    /// patch needs none of its internal collections. Everything is snapshotted and restored when the toggle is off.
    /// </summary>
    public static class FridgePatches
    {
        public static bool Available { get; private set; }
        public static bool LayoutAvailable { get; private set; }

        private const int TopShelfStacks = 3;
        private const float ScaleFactor = 0.75f;       // 0.8 -> 0.6
        private const float SpacingFront = 0.17f;      // between stacks on a shelf, north/south (cells)
        private const float SpacingSide = 0.08f;       // east/west, where the shelf is seen from the side
        private const float AltitudeStep = 0.004f;     // keeps stacks on one shelf in a fixed draw order

        private static ThingDef def;
        private static int originalMaxItems;
        private static string originalDescription;
        private static bool? lastApplied;

        private static object itemGraphic;
        private static PropertyInfo workerProp;
        private static object worker;
        private static FieldInfo drawScaleField;
        private static Vector2 originalDrawScale;
        private static bool layoutOn;
        private static readonly float[] stackY = new float[4], topZ = new float[4], bottomZ = new float[4];

        private static readonly AccessTools.FieldRef<ThingDef, string> descriptionCacheRef =
            AccessTools.FieldRefAccess<ThingDef, string>("descriptionDetailedCached");

        public static void Init(Harmony harmony)
        {
            def = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.SbzFridgeDef);
            if (def?.building == null) return;
            originalMaxItems = def.building.maxItemsInCell;
            originalDescription = def.description;
            Available = true;

            try
            {
                InitLayout(harmony);
            }
            catch (Exception e)
            {
                Log.Warning("[Vagrant Tweaks] [sbz] Fridge layout patch failed, capacity still changes: " + e);
            }
        }

        private static void InitLayout(Harmony harmony)
        {
            Type graphicsDefType = AccessTools.TypeByName("AdaptiveStorage.GraphicsDef");
            Type itemGraphicType = AccessTools.TypeByName("AdaptiveStorage.ItemGraphic");
            Type workerType = AccessTools.TypeByName("AdaptiveStorage.ItemGraphicWorker");
            if (graphicsDefType == null || itemGraphicType == null || workerType == null) return;

            var targetDefsField = AccessTools.Field(graphicsDefType, "targetDefs");
            var itemGraphicsField = AccessTools.Field(graphicsDefType, "itemGraphics");
            drawScaleField = AccessTools.Field(itemGraphicType, "drawScale");
            var factorField = AccessTools.Field(itemGraphicType, "stackOffsetFactor");
            var stackOffsetForRot = AccessTools.Method(itemGraphicType, "StackOffsetForRot", new[] { typeof(Rot4) });
            workerProp = AccessTools.Property(itemGraphicType, "Worker");
            var itemOffsetAt = AccessTools.DeclaredMethod(workerType, "ItemOffsetAt");
            if (targetDefsField == null || itemGraphicsField == null || drawScaleField == null || factorField == null
                || stackOffsetForRot == null || workerProp == null || itemOffsetAt == null)
            {
                Log.Warning("[Vagrant Tweaks] Adaptive Storage layout format changed. Fridge capacity still changes, item layout doesn't.");
                return;
            }

            // The fridge's graphics def has a single cell; take its one item graphic.
            var cells = new List<object>();
            foreach (Def gd in GenDefDatabase.GetAllDefsInDatabaseForDef(graphicsDefType))
                if (targetDefsField.GetValue(gd) is IList targets && targets.Contains(def))
                    cells.AddRange(StoragePatches.Cells(itemGraphicsField.GetValue(gd)));
            if (cells.Count != 1)
            {
                Log.Warning("[Vagrant Tweaks] [sbz] Fridge layout not as expected (" + cells.Count + " item cells). Capacity still changes, item layout doesn't.");
                return;
            }
            itemGraphic = cells[0];
            originalDrawScale = (Vector2)drawScaleField.GetValue(itemGraphic);
            float factor = (float)factorField.GetValue(itemGraphic);

            // Shelf heights from the original 2-stack layout (Adaptive Storage's Stack formula: n*s - s/4.8, scaled).
            for (int r = 0; r < 4; r++)
            {
                var s = (Vector3)stackOffsetForRot.Invoke(itemGraphic, new object[] { new Rot4(r) });
                if (s.y == 0f || s.z == 0f)
                {
                    Log.Warning("[Vagrant Tweaks] [sbz] Fridge stack offsets changed. Capacity still changes, item layout doesn't.");
                    return;
                }
                stackY[r] = s.y;
                topZ[r] = -s.z / 4.8f * factor;
                bottomZ[r] = (s.z - s.z / 4.8f) * factor;
            }

            harmony.Patch(itemOffsetAt, postfix: new HarmonyMethod(typeof(FridgePatches), nameof(ItemOffsetAt_Postfix)));
            LayoutAvailable = true;
        }

        public static void ApplySettings()
        {
            if (!Available) return;
            bool on = Tweaks.SbzFridgeFiveStacks.Value;
            if (lastApplied == on) return;
            lastApplied = on;

            int perCell = on ? Math.Max(Tweaks.SbzFridgeStacks, originalMaxItems) : originalMaxItems;
            def.building.maxItemsInCell = perCell;
            def.description = on ? StoragePatches.Redescribe(originalDescription, perCell * def.size.Area) : originalDescription;
            descriptionCacheRef(def) = null;

            if (LayoutAvailable)
            {
                layoutOn = on && perCell > originalMaxItems;
                drawScaleField.SetValue(itemGraphic, layoutOn ? originalDrawScale * ScaleFactor : originalDrawScale);
            }

            // Redraw stored items on open maps (capacity of already-built fridges updates on reload).
            if (Current.ProgramState == ProgramState.Playing && Find.Maps != null)
                foreach (Map map in Find.Maps)
                    map?.mapDrawer?.WholeMapChanged(MapMeshFlagDefOf.Things);
        }

        public static void ItemOffsetAt_Postfix(object __instance, Rot4 parentRotation, Thing item, ref Vector3 __result)
        {
            if (!layoutOn || item == null) return;
            try
            {
                if (worker == null)
                {
                    worker = workerProp.GetValue(itemGraphic);
                    if (worker == null) return;
                }
                if (!ReferenceEquals(__instance, worker)) return;
                // Items the fridge doesn't accept get Adaptive Storage's loose circle layout (altitude 0, x/z offset).
                if (__result.y == 0f && (__result.x != 0f || __result.z != 0f)) return;

                int r = parentRotation.AsInt;
                int index = Math.Max(0, Mathf.RoundToInt(__result.y / stackY[r]));
                int count = Math.Max(index + 1, StacksAt(item));

                bool top = index < TopShelfStacks;
                int rowCount = top ? Math.Min(count, TopShelfStacks) : count - TopShelfStacks;
                int i = top ? index : index - TopShelfStacks;
                float spacing = parentRotation.IsHorizontal ? SpacingSide : SpacingFront;

                __result = new Vector3(
                    (i - (rowCount - 1) / 2f) * spacing,
                    (top ? 0f : stackY[r]) + i * AltitudeStep,
                    top ? topZ[r] : bottomZ[r]);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] [sbz] Fridge item layout failed: " + e, 0x56A61A10);
            }
        }

        // Stacks in the fridge's cell (a 1x1 storage building: every item in its cell is in it).
        private static int StacksAt(Thing item)
        {
            if (!item.Spawned) return 0;
            List<Thing> things = item.Map.thingGrid.ThingsListAtFast(item.Position);
            int n = 0;
            for (int k = 0; k < things.Count; k++)
                if (things[k].def.category == ThingCategory.Item) n++;
            return n;
        }
    }
}
