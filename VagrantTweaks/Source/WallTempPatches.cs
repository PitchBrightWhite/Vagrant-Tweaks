using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Vagrant Tweaks - Additions: the over-the-wall industrial cooler and the wall-mounted industrial heater
    /// (1.7/Defs/WallTemp/WallTemp.xml). Standalone two-cell versions of Vanilla Temperature Expanded's industrial cooler
    /// and heater that leave the wall in place; nothing here needs VTE or VEF.
    ///  - The cooler (VT_OverWallIndustrialCooler) sits on top of two wall cells like VTE's wall-mounted cooler: a
    ///    non-edifice building with CompOverWallMount. The game would treat the wall as something to clear first, so
    ///    three patches (the same ones VEF uses for VTE's wall-mounted cooler, rewritten here) make it work:
    ///    GenConstruct.BlocksConstruction doesn't count the wall as blocking it, GenConstruct.CanConstruct waits until
    ///    both cells hold a finished wall, and when a wall under it is destroyed or deconstructed it goes too (prefix
    ///    on Building.Destroy; a wall replaced by another one keeps it).
    ///  - The heater (VT_WallMountedIndustrialHeater) stands on the two floor cells in front of a wall and is drawn
    ///    leaning onto it, like VTE's wall-mounted heater: a vanilla wall attachment (building.isAttachment), so the
    ///    game already removes it with its wall and powers it through the wall. Vanilla attachments are one cell; the
    ///    only spot that assumes so is the gravship, which places an attachment next to whichever wall it reaches
    ///    first and would land a two-cell one a cell off. A prefix on Gravship.AddThing uses its own position instead.
    /// </summary>
    public static class WallTempPatches
    {
        public const string CoolerDef = "VT_OverWallIndustrialCooler";
        public const string HeaterDef = "VT_WallMountedIndustrialHeater";

        /// <summary>The defs are loaded (the toggle was on at startup).</summary>
        public static bool Present { get; private set; }
        public static bool Available { get; private set; }

        private const int ErrorId = 0x56A61A0C;

        // Defs with CompOverWallMount, and wall attachments wider than one cell.
        private static readonly HashSet<ThingDef> mountDefs = new HashSet<ThingDef>();
        private static readonly HashSet<ThingDef> wideAttachmentDefs = new HashSet<ThingDef>();

        public static void Init(Harmony harmony)
        {
            Present = DefDatabase<ThingDef>.GetNamedSilentFail(CoolerDef) != null ||
                      DefDatabase<ThingDef>.GetNamedSilentFail(HeaterDef) != null;
            if (!Present) return;

            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.HasComp(typeof(CompOverWallMount))) mountDefs.Add(def);
                if (def.building != null && def.building.isAttachment && def.Size.x * def.Size.z > 1 &&
                    def.thingClass == typeof(Building_WallMountedIndustrialHeater))
                    wideAttachmentDefs.Add(def);
            }

            var blocks = AccessTools.Method(typeof(GenConstruct), nameof(GenConstruct.BlocksConstruction));
            var canConstruct = AccessTools.Method(typeof(GenConstruct), nameof(GenConstruct.CanConstruct),
                new[] { typeof(Thing), typeof(Pawn), typeof(bool), typeof(bool), typeof(JobDef) });
            var destroy = AccessTools.Method(typeof(Building), nameof(Building.Destroy), new[] { typeof(DestroyMode) });
            var addThing = AccessTools.Method(typeof(Gravship), "AddThing", new[] { typeof(Thing), typeof(IntVec3) });
            var originalPosition = AccessTools.Field(typeof(Gravship), nameof(Gravship.originalPosition));
            if (blocks == null || canConstruct == null || destroy == null ||
                (wideAttachmentDefs.Count > 0 && (addThing == null || originalPosition == null)))
            {
                Log.Warning("[Vagrant Tweaks] Over-the-wall cooler / wall-mounted heater: a game method changed " +
                            "shape; the buildings may not work properly.");
                return;
            }

            if (mountDefs.Count > 0)
            {
                harmony.Patch(blocks, postfix: new HarmonyMethod(typeof(WallTempPatches), nameof(BlocksConstruction_Postfix)));
                harmony.Patch(canConstruct, postfix: new HarmonyMethod(typeof(WallTempPatches), nameof(CanConstruct_Postfix)));
                harmony.Patch(destroy, prefix: new HarmonyMethod(typeof(WallTempPatches), nameof(Destroy_Prefix)));
            }
            if (wideAttachmentDefs.Count > 0)
                harmony.Patch(addThing, prefix: new HarmonyMethod(typeof(WallTempPatches), nameof(Gravship_AddThing_Prefix)));
            Available = true;
        }

        // IsWall's answer per ThingDef, indexed by def.index: 0 not asked yet, 1 wall, 2 not a wall. Filled on first ask
        // (in play, after every mod's def changes); byte writes are atomic, so a race only computes an answer twice.
        private static byte[] wallCache;

        /// <summary>
        /// A wall something can be mounted on, by VEF's rule (any wall, smoothed stone included) plus a full fill so
        /// half-height walls like embrasures don't count. Cached per def.
        /// </summary>
        internal static bool IsWall(ThingDef def)
        {
            if (def == null) return false;
            int i = def.index;
            byte[] cache = wallCache;
            if (cache == null || i >= cache.Length)
            {
                int count = DefDatabase<ThingDef>.DefCount;
                if (i >= count) return ComputeIsWall(def); // not in the database (a def made at runtime)
                wallCache = cache = new byte[count];
            }
            byte known = cache[i];
            if (known == 0) cache[i] = known = ComputeIsWall(def) ? (byte)1 : (byte)2;
            return known == 1;
        }

        private static bool ComputeIsWall(ThingDef def)
        {
            if (!def.IsEdifice() || def.Fillage != FillCategory.Full) return false;
            return def.IsSmoothed || def.defName.IndexOf("wall", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   (def.graphicData != null && (def.graphicData.linkFlags & LinkFlags.Wall) != 0) ||
                   (def.building != null && def.building.supportsWallAttachments);
        }

        /// <summary>A finished wall stands at the cell.</summary>
        internal static bool HasWall(IntVec3 c, Map map)
        {
            if (!c.InBounds(map)) return false;
            Building edifice = c.GetEdifice(map);
            return edifice != null && !(edifice is Frame) && IsWall(edifice.def);
        }

        internal static bool IsMount(BuildableDef def) => def is ThingDef td && mountDefs.Contains(td);

        internal static bool HasMountOrPlan(IntVec3 c, Map map, Thing ignore)
        {
            foreach (Thing t in c.GetThingList(map))
                if (t != ignore && IsMount(GenConstruct.BuiltDefOf(t.def)))
                    return true;
            return false;
        }

        // The wall under a mount's blueprint or frame doesn't block building it.
        public static void BlocksConstruction_Postfix(Thing constructible, Thing t, ref bool __result)
        {
            if (!__result) return;
            try
            {
                if (constructible?.def != null && t?.def != null &&
                    IsMount(GenConstruct.BuiltDefOf(constructible.def)) && IsWall(t.def))
                    __result = false;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Over-the-wall cooler construction check failed: " + e, ErrorId);
            }
        }

        // Only build a mount once every cell under it holds a finished wall.
        public static void CanConstruct_Postfix(Thing t, ref bool __result)
        {
            if (!__result) return;
            try
            {
                if (t?.def?.entityDefToBuild == null || !IsMount(t.def.entityDefToBuild) || !t.Spawned) return;
                foreach (IntVec3 c in t.OccupiedRect())
                    if (!HasWall(c, t.Map))
                    {
                        __result = false;
                        return;
                    }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Over-the-wall cooler construction check failed: " + e, ErrorId);
            }
        }

        // A destroyed or deconstructed wall takes the mount on it along (a wall replaced by another keeps it).
        public static void Destroy_Prefix(Building __instance, DestroyMode mode)
        {
            if (mode == DestroyMode.WillReplace || __instance == null || !__instance.Spawned) return;
            try
            {
                if (!IsWall(__instance.def)) return;
                List<Thing> mounts = __instance.Position.GetThingList(__instance.Map)
                    .Where(t => t != __instance && t.TryGetComp<CompOverWallMount>() != null).ToList();
                DestroyMode mountMode = mode == DestroyMode.KillFinalize || mode == DestroyMode.KillFinalizeLeavingsOnly
                    ? DestroyMode.KillFinalize
                    : mode == DestroyMode.Vanish ? DestroyMode.Vanish : DestroyMode.Deconstruct;
                foreach (Thing mount in mounts)
                    if (!mount.Destroyed)
                        mount.Destroy(mountMode);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Removing an over-the-wall cooler with its wall failed: " + e, ErrorId);
            }
        }

        // Gravship: a wide wall attachment keeps its own position (vanilla derives it from the wall it reached).
        public static void Gravship_AddThing_Prefix(Gravship __instance, Thing thing, ref IntVec3 offset)
        {
            try
            {
                if (thing?.def != null && wideAttachmentDefs.Contains(thing.def) && thing.Spawned)
                    offset = thing.Position - __instance.originalPosition;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Gravship placement of a wall-mounted heater failed: " + e, ErrorId);
            }
        }

        internal static void DrawRooms(Map map, IntVec3 hotCell, IntVec3 coldCell)
        {
            Room hot = hotCell.InBounds(map) ? hotCell.GetRoom(map) : null;
            Room cold = coldCell.IsValid && coldCell.InBounds(map) ? coldCell.GetRoom(map) : null;
            if (hot != null && hot == cold)
            {
                if (!hot.UsesOutdoorTemperature)
                    GenDraw.DrawFieldEdges(hot.Cells.ToList(), new Color(1f, 0.7f, 0f, 0.5f));
                return;
            }
            if (hot != null && !hot.UsesOutdoorTemperature)
                GenDraw.DrawFieldEdges(hot.Cells.ToList(), GenTemperature.ColorRoomHot);
            if (cold != null && !cold.UsesOutdoorTemperature)
                GenDraw.DrawFieldEdges(cold.Cells.ToList(), GenTemperature.ColorRoomCold);
        }

        /// <summary>A building (or its blueprint or frame) at the cell that air can't pass.</summary>
        internal static bool BlocksAir(IntVec3 c, Map map)
        {
            if (!c.InBounds(map) || c.Impassable(map)) return true;
            foreach (Thing t in c.GetThingList(map))
                if ((t is Frame || t is Blueprint) && t.def.entityDefToBuild?.passability == Traversability.Impassable)
                    return true;
            return false;
        }
    }

    /// <summary>Marks a building that sits on top of a wall (see WallTempPatches).</summary>
    public class CompOverWallMount : ThingComp
    {
    }

    /// <summary>
    /// Over-the-wall industrial cooler: VTE's Building_TwoCellCooler logic. For each of its two cells it moves heat
    /// from the cell in front (cold side) to the cell behind (hot side), like a vanilla cooler, at VTE's rate: the
    /// efficiency falls with the hot side's temperature, 1 - T/130 (VTE's industrial cooler reads only the hot side,
    /// where a vanilla cooler uses the difference between the sides).
    /// </summary>
    public class Building_OverWallIndustrialCooler : Building_TempControl
    {
        public override void TickRare()
        {
            if (!compPowerTrader.PowerOn) return;
            bool working = false;
            foreach (IntVec3 c in this.OccupiedRect())
                working |= PushCoolAir(c + IntVec3.South.RotatedBy(Rotation), c + IntVec3.North.RotatedBy(Rotation));
            CompProperties_Power props = compPowerTrader.Props;
            compPowerTrader.PowerOutput = working
                ? -props.PowerConsumption
                : -props.PowerConsumption * compTempControl.Props.lowPowerConsumptionFactor;
            compTempControl.operatingAtHighPower = working;
        }

        private bool PushCoolAir(IntVec3 cold, IntVec3 hot)
        {
            if (cold.Impassable(Map) || hot.Impassable(Map)) return false;
            float efficiency = Mathf.Max(0f, 1f - hot.GetTemperature(Map) / 130f);
            float energy = compTempControl.Props.energyPerSecond * efficiency * 4.1666665f;
            float change = GenTemperature.ControlTemperatureTempChange(cold, Map, energy, compTempControl.TargetTemperature);
            if (Mathf.Approximately(change, 0f)) return false;
            cold.GetRoom(Map).Temperature += change;
            GenTemperature.PushHeat(hot, Map, -energy * 1.25f);
            return true;
        }
    }

    /// <summary>
    /// Wall-mounted industrial heater: heats the two cells it stands on, with VTE's Building_TwoCellHeater logic (full
    /// output below 20 °C, falling to none at 1000 °C, so it heats far higher than a vanilla heater's 120 °C).
    /// </summary>
    public class Building_WallMountedIndustrialHeater : Building_TempControl
    {
        private const float MaxTemperature = 1000f;

        public override void TickRare()
        {
            if (!compPowerTrader.PowerOn) return;
            bool working = false;
            foreach (IntVec3 c in this.OccupiedRect())
                working |= PushHeat(c);
            CompProperties_Power props = compPowerTrader.Props;
            compPowerTrader.PowerOutput = working
                ? -props.PowerConsumption
                : -props.PowerConsumption * compTempControl.Props.lowPowerConsumptionFactor;
            compTempControl.operatingAtHighPower = working;
        }

        private bool PushHeat(IntVec3 cell)
        {
            float temperature = cell.GetTemperature(Map);
            float factor = temperature < 20f ? 1f
                : temperature > MaxTemperature ? 0f
                : Mathf.InverseLerp(MaxTemperature, 20f, temperature);
            float energy = compTempControl.Props.energyPerSecond * factor * 4.1666665f;
            float change = GenTemperature.ControlTemperatureTempChange(cell, Map, energy, compTempControl.TargetTemperature);
            if (Mathf.Approximately(change, 0f)) return false;
            cell.GetRoom(Map).Temperature += change;
            return true;
        }
    }

    /// <summary>Over-the-wall industrial cooler: on two wall cells, with open air on both sides, nothing else on top.</summary>
    public class PlaceWorker_OverWallIndustrialCooler : PlaceWorker
    {
        public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map,
            Thing thingToIgnore = null, Thing thing = null)
        {
            foreach (IntVec3 c in GenAdj.OccupiedRect(loc, rot, checkingDef.Size))
            {
                if (!WallTempPatches.HasWall(c, map)) return "MustPlaceOnWall".Translate();
                if (WallTempPatches.HasMountOrPlan(c, map, thingToIgnore ?? thing)) return "SomethingPlacedOnThisWall".Translate();
                if (WallTempPatches.BlocksAir(c + IntVec3.South.RotatedBy(rot), map) ||
                    WallTempPatches.BlocksAir(c + IntVec3.North.RotatedBy(rot), map))
                    return "MustPlaceCoolerWithFreeSpaces".Translate();
            }
            return true;
        }

        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            Map map = Find.CurrentMap;
            var cold = new List<IntVec3>();
            var hot = new List<IntVec3>();
            foreach (IntVec3 c in GenAdj.OccupiedRect(center, rot, def.Size))
            {
                cold.Add(c + IntVec3.South.RotatedBy(rot));
                hot.Add(c + IntVec3.North.RotatedBy(rot));
            }
            GenDraw.DrawFieldEdges(cold, GenTemperature.ColorSpotCold);
            GenDraw.DrawFieldEdges(hot, GenTemperature.ColorSpotHot);
            WallTempPatches.DrawRooms(map, hot[0], cold[0]);
        }
    }

    /// <summary>
    /// Wall-mounted industrial heater: vanilla's Placeworker_AttachedToWall rule for every cell it covers (vanilla's
    /// checks only the centre cell): a full wall that takes attachments behind each cell, no full-height building in
    /// it, and no other attachment on that side of the wall.
    /// </summary>
    public class PlaceWorker_WallMountedIndustrialHeater : PlaceWorker
    {
        public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map,
            Thing thingToIgnore = null, Thing thing = null)
        {
            foreach (IntVec3 c in GenAdj.OccupiedRect(loc, rot, checkingDef.Size))
            {
                if (!c.InBounds(map)) return false;
                foreach (Thing t in c.GetThingList(map))
                {
                    if (t == thingToIgnore || t == thing) continue;
                    ThingDef built = GenConstruct.BuiltDefOf(t.def) as ThingDef;
                    if (built?.building == null) continue;
                    if (built.Fillage == FillCategory.Full) return false;
                    if (built.building.isAttachment && t.Rotation == rot) return "SomethingPlacedOnThisWall".Translate();
                }
                IntVec3 wall = c + rot.FacingCell;
                if (!wall.InBounds(map)) return false;
                bool unsupported = false, supported = false;
                foreach (Thing t in wall.GetThingList(map))
                {
                    if (!(GenConstruct.BuiltDefOf(t.def) is ThingDef built) || built.building == null) continue;
                    if (!built.building.supportsWallAttachments) unsupported = true;
                    else if (built.Fillage == FillCategory.Full) supported = true;
                }
                if (!supported)
                    return unsupported ? "CannotSupportAttachment".Translate() : "MustPlaceOnWall".Translate();
            }
            return true;
        }

        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            List<IntVec3> cells = GenAdj.OccupiedRect(center, rot, def.Size).Cells.ToList();
            GenDraw.DrawFieldEdges(cells, GenTemperature.ColorSpotHot);
            WallTempPatches.DrawRooms(Find.CurrentMap, cells[0], IntVec3.Invalid);
        }
    }
}
