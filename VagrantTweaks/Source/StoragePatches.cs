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
    /// [sbz] Gravship Storage (built on Adaptive Storage Framework): "Tier 1 shelves unit size buff".
    /// Raises maxItemsInCell on the four single-tier gravship shelves to 6, rewrites the stack count in their description,
    /// and re-spaces Adaptive Storage's item layout so 6 stacks fit in the same span the original layout used for its
    /// own stack count (first stack stays put, the rest are packed closer), so nothing overflows the shelf.
    /// Everything is snapshotted at startup and restored when the toggle is turned off. No compile-time dependency.
    /// </summary>
    public static class StoragePatches
    {
        public static bool Available { get; private set; }

        private class ShelfState
        {
            public ThingDef Def;
            public int OriginalMaxItems;
            public string OriginalDescription;
            public readonly List<LayoutState> Layouts = new List<LayoutState>();
        }

        // One Adaptive Storage ItemGraphic (one shelf cell) and its original offsets.
        private class LayoutState
        {
            public object Graphic;
            public Vector3 StackOffset, DrawOffset;
            public readonly Vector3?[] StackOffsetRot = new Vector3?[4];
            public readonly Vector3?[] DrawOffsetRot = new Vector3?[4];
            public float Factor;
        }

        private static readonly List<ShelfState> shelves = new List<ShelfState>();
        private static bool? lastApplied;

        private static readonly string[] RotSuffix = { "North", "East", "South", "West" }; // Rot4.AsInt order
        private static FieldInfo stackOffsetField, drawOffsetField, stackFactorField, stackBehaviourField;
        private static readonly FieldInfo[] stackOffsetRotFields = new FieldInfo[4];
        private static readonly FieldInfo[] drawOffsetRotFields = new FieldInfo[4];

        private static readonly AccessTools.FieldRef<ThingDef, string> descriptionCacheRef =
            AccessTools.FieldRefAccess<ThingDef, string>("descriptionDetailedCached");

        // Adaptive Storage's "Stack" layout puts item n at n*s - s/1.375 (x) and n*s - s/4.8 (z), times stackOffsetFactor.
        private const float StackDivX = 1.375f, StackDivZ = 4.8f;

        public static void Init(Harmony harmony)
        {
            Type graphicsDefType = AccessTools.TypeByName("AdaptiveStorage.GraphicsDef");
            Type itemGraphicType = AccessTools.TypeByName("AdaptiveStorage.ItemGraphic");

            foreach (string defName in Tweaks.TierOneShelfDefs)
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                if (def?.building == null) continue;
                shelves.Add(new ShelfState
                {
                    Def = def,
                    OriginalMaxItems = def.building.maxItemsInCell,
                    OriginalDescription = def.description
                });
            }
            if (shelves.Count == 0) return;
            Available = true;

            if (graphicsDefType == null || itemGraphicType == null) return; // capacity still works, layout untouched
            stackOffsetField = AccessTools.Field(itemGraphicType, "stackOffset");
            drawOffsetField = AccessTools.Field(itemGraphicType, "drawOffset");
            stackFactorField = AccessTools.Field(itemGraphicType, "stackOffsetFactor");
            stackBehaviourField = AccessTools.Field(itemGraphicType, "stackBehaviour");
            for (int r = 0; r < 4; r++)
            {
                stackOffsetRotFields[r] = AccessTools.Field(itemGraphicType, "stackOffset" + RotSuffix[r]);
                drawOffsetRotFields[r] = AccessTools.Field(itemGraphicType, "drawOffset" + RotSuffix[r]);
            }
            var targetDefsField = AccessTools.Field(graphicsDefType, "targetDefs");
            var itemGraphicsField = AccessTools.Field(graphicsDefType, "itemGraphics");
            if (stackOffsetField == null || drawOffsetField == null || stackFactorField == null || stackBehaviourField == null
                || targetDefsField == null || itemGraphicsField == null || Array.IndexOf(stackOffsetRotFields, null) >= 0
                || Array.IndexOf(drawOffsetRotFields, null) >= 0)
            {
                Log.Warning("[Vagrant Tweaks] Adaptive Storage layout format changed. Shelf capacity still changes, item layout doesn't.");
                return;
            }

            foreach (Def gd in GenDefDatabase.GetAllDefsInDatabaseForDef(graphicsDefType))
            {
                if (!(targetDefsField.GetValue(gd) is IList targets)) continue;
                foreach (ShelfState shelf in shelves)
                {
                    if (!targets.Contains(shelf.Def)) continue;
                    foreach (object cell in Cells(itemGraphicsField.GetValue(gd)))
                        if (stackBehaviourField.GetValue(cell)?.ToString() == "Stack")
                            shelf.Layouts.Add(Snapshot(cell));
                }
            }
        }

        // CellTable<ItemGraphic>.columns[x].rows[z]
        internal static IEnumerable<object> Cells(object table)
        {
            if (table == null) yield break;
            if (!(AccessTools.Field(table.GetType(), "columns")?.GetValue(table) is IEnumerable columns)) yield break;
            foreach (object column in columns)
            {
                if (column == null) continue;
                if (!(AccessTools.Field(column.GetType(), "rows")?.GetValue(column) is IEnumerable rows)) continue;
                foreach (object cell in rows)
                    if (cell != null) yield return cell;
            }
        }

        private static LayoutState Snapshot(object g)
        {
            var s = new LayoutState
            {
                Graphic = g,
                StackOffset = (Vector3)stackOffsetField.GetValue(g),
                DrawOffset = (Vector3)drawOffsetField.GetValue(g),
                Factor = (float)stackFactorField.GetValue(g)
            };
            for (int r = 0; r < 4; r++)
            {
                s.StackOffsetRot[r] = (Vector3?)stackOffsetRotFields[r].GetValue(g);
                s.DrawOffsetRot[r] = (Vector3?)drawOffsetRotFields[r].GetValue(g);
            }
            return s;
        }

        public static void ApplySettings()
        {
            if (!Available) return;
            bool on = Tweaks.TierOneShelfBuff.Value;
            if (lastApplied == on) return;
            lastApplied = on;

            foreach (ShelfState shelf in shelves)
            {
                int perCell = on ? Math.Max(Tweaks.TierOneShelfItemsPerTile, shelf.OriginalMaxItems) : shelf.OriginalMaxItems;
                shelf.Def.building.maxItemsInCell = perCell;
                shelf.Def.description = on ? Redescribe(shelf.OriginalDescription, perCell * shelf.Def.size.Area)
                                           : shelf.OriginalDescription;
                descriptionCacheRef(shelf.Def) = null;

                foreach (LayoutState layout in shelf.Layouts)
                {
                    if (on && perCell > shelf.OriginalMaxItems && shelf.OriginalMaxItems >= 1)
                        Compress(layout, shelf.OriginalMaxItems, perCell);
                    else
                        Restore(layout);
                }
            }

            // Redraw stored items on open maps (capacity of already-built shelves updates on reload).
            if (Current.ProgramState == ProgramState.Playing && Find.Maps != null)
                foreach (Map map in Find.Maps)
                    map?.mapDrawer?.WholeMapChanged(MapMeshFlagDefOf.Things);
        }

        // "...can hold up to 3 stacks..." -> "...can hold up to 6 stacks...". Leaves other text (e.g. translations) alone.
        internal static string Redescribe(string desc, int total)
        {
            if (desc.NullOrEmpty()) return desc;
            int word = desc.IndexOf(" stack", StringComparison.OrdinalIgnoreCase);
            if (word <= 0) return desc;
            int end = word, start = word;
            while (start > 0 && char.IsDigit(desc[start - 1])) start--;
            if (start == end) return desc;
            return desc.Substring(0, start) + total + desc.Substring(end);
        }

        // Keep the first stack where it was and squeeze `count` stacks into the span the original `oldCount` used.
        private static void Compress(LayoutState s, int oldCount, int count)
        {
            float ratio = oldCount <= 1 ? 0f : (oldCount - 1f) / (count - 1f);
            for (int r = 0; r < 4; r++)
            {
                Vector3 stack = s.StackOffsetRot[r] ?? s.StackOffset;
                Vector3 draw = s.DrawOffsetRot[r] ?? s.DrawOffset;
                var newStack = new Vector3(stack.x * ratio, stack.y, stack.z * ratio);
                draw.x -= s.Factor * (stack.x - newStack.x) / StackDivX;
                draw.z -= s.Factor * (stack.z - newStack.z) / StackDivZ;
                stackOffsetRotFields[r].SetValue(s.Graphic, (Vector3?)newStack);
                drawOffsetRotFields[r].SetValue(s.Graphic, (Vector3?)draw);
            }
        }

        private static void Restore(LayoutState s)
        {
            stackOffsetField.SetValue(s.Graphic, s.StackOffset);
            drawOffsetField.SetValue(s.Graphic, s.DrawOffset);
            for (int r = 0; r < 4; r++)
            {
                stackOffsetRotFields[r].SetValue(s.Graphic, s.StackOffsetRot[r]);
                drawOffsetRotFields[r].SetValue(s.Graphic, s.DrawOffsetRot[r]);
            }
        }
    }
}
