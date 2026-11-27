using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Unity.Collections;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// VPE Skipdoor Pathing Redux: crash fix (always on).
    ///
    /// The mod replaces vanilla's pathfinding job with its own (SkipPathFinderJob), filled in by
    /// TranspilerHelpers.ParameterizeSkipJob. When the pawn may not use skipdoors (animals, wanderers, pawns in a mental
    /// state, factions excluded by its settings) it gives the job an empty skipdoor list and bitmap allocated with
    /// Allocator.Temp. The job runs later on a worker thread and reads both on every node it expands. Waylith frees Temp
    /// allocations when the frame's temp scope closes, so a job that outlives the frame reads freed memory and dies with
    /// AccessViolationException (seen as a burst of 167 at once).
    ///
    /// Fix: right before the job's skipdoorIndices / skipdoorMap fields are stored, an empty value is swapped for a shared
    /// persistent one: an empty list, and an all-clear bitmap the size of the map. Neither is ever written, so concurrent
    /// jobs can share them. The "pawn may use skipdoors" branch already passes the map component's persistent data and is
    /// left alone (its list is never empty, and its bitmap is map-sized).
    /// </summary>
    public static class SkipdoorPathingPatches
    {
        public static bool Present { get; private set; }
        public static bool Available { get; private set; }

        private static FieldInfo indicesField;
        private static FieldInfo mapField;
        private static int replaced;

        private static readonly AccessTools.FieldRef<PathFinder, Map> pathFinderMap =
            AccessTools.FieldRefAccess<PathFinder, Map>("map");

        private static readonly object sync = new object();
        private static NativeList<int> emptyIndices;
        private static readonly Dictionary<int, NativeBitArray> emptyMaps = new Dictionary<int, NativeBitArray>();

        public static void Init(Harmony harmony)
        {
            Type helpers = AccessTools.TypeByName("VPE_Skipdoor_Pathing.TranspilerHelpers");
            Type job = AccessTools.TypeByName("VPE_Skipdoor_Pathing.SkipPathFinderJob");
            if (helpers == null || job == null) return;
            Present = true;

            MethodInfo target = AccessTools.Method(helpers, "ParameterizeSkipJob");
            indicesField = AccessTools.Field(job, "skipdoorIndices");
            mapField = AccessTools.Field(job, "skipdoorMap");
            ParameterInfo[] ps = target?.GetParameters();
            if (target == null || ps.Length == 0 || ps[0].ParameterType != typeof(PathFinder)
                || indicesField?.FieldType != typeof(NativeList<int>) || mapField?.FieldType != typeof(NativeBitArray.ReadOnly))
            {
                Log.Warning("[Vagrant Tweaks] VPE Skipdoor Pathing Redux changed. Pathfinding crash fix skipped.");
                return;
            }

            emptyIndices = new NativeList<int>(0, Allocator.Persistent);
            replaced = 0;
            harmony.Patch(target, transpiler: new HarmonyMethod(typeof(SkipdoorPathingPatches), nameof(Transpiler)));
            if (replaced < 2)
            {
                Log.Warning("[Vagrant Tweaks] VPE Skipdoor Pathing Redux: expected skipdoor fields not found in ParameterizeSkipJob. " +
                            "Pathfinding crash fix may be incomplete.");
                return;
            }
            Available = true;
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo safeIndices = AccessTools.Method(typeof(SkipdoorPathingPatches), nameof(SafeIndices));
            MethodInfo safeMap = AccessTools.Method(typeof(SkipdoorPathingPatches), nameof(SafeMap));
            foreach (CodeInstruction ins in instructions)
            {
                if (ins.opcode == OpCodes.Stfld && ins.operand is FieldInfo f)
                {
                    if (f == indicesField)
                    {
                        // stack: ..., ref job, NativeList<int>  ->  ..., ref job, SafeIndices(list)
                        var call = new CodeInstruction(OpCodes.Call, safeIndices);
                        ins.MoveLabelsTo(call);
                        yield return call;
                        replaced++;
                    }
                    else if (f == mapField)
                    {
                        // stack: ..., ref job, ReadOnly  ->  ..., ref job, SafeMap(readOnly, pf)
                        var load = new CodeInstruction(OpCodes.Ldarg_0);
                        ins.MoveLabelsTo(load);
                        yield return load;
                        yield return new CodeInstruction(OpCodes.Call, safeMap);
                        replaced++;
                    }
                }
                yield return ins;
            }
        }

        public static NativeList<int> SafeIndices(NativeList<int> list)
        {
            try
            {
                if (list.IsCreated && list.Length > 0) return list;
                lock (sync)
                {
                    if (!emptyIndices.IsCreated) emptyIndices = new NativeList<int>(0, Allocator.Persistent);
                    return emptyIndices;
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Skipdoor pathing crash fix failed: " + e, 0x56A61A09);
                return list;
            }
        }

        public static NativeBitArray.ReadOnly SafeMap(NativeBitArray.ReadOnly bits, PathFinder pf)
        {
            try
            {
                if (bits.Length > 0) return bits;
                int cells = pathFinderMap(pf).cellIndices.NumGridCells;
                lock (sync)
                {
                    if (!emptyMaps.TryGetValue(cells, out NativeBitArray clear))
                    {
                        clear = new NativeBitArray(cells, Allocator.Persistent, NativeArrayOptions.ClearMemory);
                        emptyMaps[cells] = clear;
                    }
                    return clear.AsReadOnly();
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Skipdoor pathing crash fix failed: " + e, 0x56A61A09);
                return bits;
            }
        }
    }
}
