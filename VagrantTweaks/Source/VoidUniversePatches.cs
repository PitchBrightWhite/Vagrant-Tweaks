using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Dlc collaboration - Void universe (HaiLuan.VoidUniverse):
    ///  - Void thruster: maxSimultaneous on its CompProperties_GravshipThruster (read live when facilities link to
    ///    the engine), plus the "maximum of one VoidThruster" sentence in its description.
    ///  - Extenders in the extended radius: Void universe grows each grav engine's substructure radius by 1 per linked
    ///    void grav field extender (VoidUniverse.Patch_InsideFootprint.GetRadius) and draws it as an extra ring.
    ///    Buildings that extend substructure are placed by one of two shared range checks, both limited to the
    ///    engine's base footprint radius:
    ///      - VGE's PlaceWorker_InRangeOfGravSource (grav field extender, floor-mounted grav field extender);
    ///      - the game's PlaceWorker_InRangeOfGravEngine as transpiled by VGE (grav field amplifier, floor-mounted
    ///        grav field amplifier).
    ///    General rule, patched once on each check: when the building being placed has a substructure footprint and is
    ///    a gravship facility, engines count up to Void universe's radius (capped at the building's own link distance,
    ///    so it still connects). The placement ghost lines are redrawn to match. Requires VGE, which sets those link
    ///    distances to 500; without it the vanilla 18.9 link distance would leave far extenders unconnected.
    /// No compile-time dependency on either mod.
    /// </summary>
    public static class VoidUniversePatches
    {
        public static bool Present { get; private set; }
        public static bool ThrusterAvailable { get; private set; }
        public static bool ExtenderAvailable { get; private set; }

        /// <summary>Void universe is loaded but VGE's extender place worker isn't (VGE Chapter 1 not active).</summary>
        public static bool ExtenderNeedsVge { get; private set; }

        private static ThingDef thrusterDef;
        private static CompProperties_GravshipThruster thrusterProps;
        private static int originalThrusterMax;
        private static string originalThrusterDesc;
        private static int? lastThrusterMax;

        // Amplifiers VGE's grav source check (plus FANTA's addition to it) also measures against.
        private static ThingDef[] amplifierDefs = new ThingDef[0];
        private static Func<Thing, float> voidRadius;

        private const string ThrusterLimitText = "maximum of one VoidThruster";

        private static readonly AccessTools.FieldRef<ThingDef, string> descriptionCacheRef =
            AccessTools.FieldRefAccess<ThingDef, string>("descriptionDetailedCached");

        public static void Init(Harmony harmony)
        {
            var getRadius = AccessTools.Method("VoidUniverse.Patch_InsideFootprint:GetRadius", new[] { typeof(Thing) });
            thrusterDef = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.VoidThrusterDef);
            Present = getRadius != null || thrusterDef != null;
            if (!Present) return;

            InitThruster();
            InitExtenders(harmony, getRadius);
        }

        private static void InitThruster()
        {
            thrusterProps = thrusterDef?.GetCompProperties<CompProperties_GravshipThruster>();
            if (thrusterProps == null)
            {
                Log.Warning("[Vagrant Tweaks] Void thruster or its thruster comp is missing. Void thruster limit tweak skipped.");
                return;
            }
            originalThrusterMax = thrusterProps.maxSimultaneous;
            originalThrusterDesc = thrusterDef.description;
            ThrusterAvailable = true;
        }

        private static void InitExtenders(Harmony harmony, MethodInfo getRadius)
        {
            if (getRadius == null)
            {
                Log.Warning("[Vagrant Tweaks] Void universe's engine radius is missing. Extended radius tweak skipped.");
                return;
            }

            Type vgeWorker = AccessTools.TypeByName("VanillaGravshipExpanded.PlaceWorker_InRangeOfGravSource");
            if (vgeWorker == null)
            {
                ExtenderNeedsVge = true;
                return;
            }

            amplifierDefs = new[]
            {
                DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.GravFieldAmplifierDef),
                DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.FloorGravFieldAmplifierDef)
            }.Where(d => d != null).ToArray();
            voidRadius = (Func<Thing, float>)Delegate.CreateDelegate(typeof(Func<Thing, float>), getRadius);

            bool vge = PatchCheck(harmony, vgeWorker, nameof(DrawGhostGravSourcePrefix));
            bool vanilla = PatchCheck(harmony, typeof(PlaceWorker_InRangeOfGravEngine), nameof(DrawGhostGravEnginePrefix));
            ExtenderAvailable = vge || vanilla;
        }

        private static bool PatchCheck(Harmony harmony, Type worker, string ghostPrefix)
        {
            var allowsPlacing = AccessTools.DeclaredMethod(worker, "AllowsPlacing");
            var drawGhost = AccessTools.DeclaredMethod(worker, "DrawGhost");
            if (allowsPlacing == null || drawGhost == null)
            {
                Log.Warning("[Vagrant Tweaks] " + worker.Name + " changed. Extended radius tweak skipped for the buildings using it.");
                return false;
            }
            harmony.Patch(allowsPlacing, postfix: new HarmonyMethod(typeof(VoidUniversePatches), nameof(AllowsPlacingPostfix)));
            harmony.Patch(drawGhost, prefix: new HarmonyMethod(typeof(VoidUniversePatches), ghostPrefix));
            return true;
        }

        public static void ApplySettings()
        {
            if (!ThrusterAvailable) return;
            int max = Mathf.Clamp(Mathf.RoundToInt(Tweaks.VoidThrusterMaxPerShip.Value), 1, 100);
            if (lastThrusterMax == max) return;
            lastThrusterMax = max;

            thrusterProps.maxSimultaneous = max;
            thrusterDef.description = max == originalThrusterMax ? originalThrusterDesc : Redescribe(originalThrusterDesc, max);
            descriptionCacheRef(thrusterDef) = null;
        }

        // "...a maximum of one VoidThruster." -> "...a maximum of 2 void thrusters." Leaves other text (e.g. translations) alone.
        private static string Redescribe(string desc, int max)
        {
            if (desc.NullOrEmpty()) return desc;
            int i = desc.IndexOf(ThrusterLimitText, StringComparison.OrdinalIgnoreCase);
            if (i < 0) return desc;
            string limit = max == 1 ? "maximum of one void thruster" : "maximum of " + max + " void thrusters";
            return desc.Substring(0, i) + limit + desc.Substring(i + ThrusterLimitText.Length);
        }

        // ───────────────────────── Extender placement (general rule) ─────────────────────────

        /// <summary>
        /// The facility props of a building this rule applies to (it extends substructure and links to a grav engine),
        /// or null when the rule is off or doesn't apply.
        /// </summary>
        private static CompProperties_GravshipFacility RuleProps(BuildableDef def)
        {
            if (!ExtenderAvailable || !(def is ThingDef td) || !Tweaks.GravExtendersInVoidRadius.Value) return null;
            if (td.GetCompProperties<CompProperties_SubstructureFootprint>() == null) return null;
            return td.GetCompProperties<CompProperties_GravshipFacility>();
        }

        // VGE: a linkable building's footprint radius, or the facility's link distance if it has no footprint.
        private static float BaseRange(Thing t, CompProperties_Facility props) =>
            t.TryGetComp<CompSubstructureFootprint>()?.Props.radius ?? props.maxDistance;

        // Engines also reach as far as Void universe's extended radius, but never past the link distance.
        private static float Range(Thing t, CompProperties_Facility props)
        {
            float r = BaseRange(t, props);
            if (t is Building_GravEngine) r = Mathf.Max(r, Mathf.Min(voidRadius(t), props.maxDistance));
            return r;
        }

        private static void AllowsPlacingPostfix(ref AcceptanceReport __result, BuildableDef checkingDef, IntVec3 loc, Map map)
        {
            if (__result.Accepted || map == null) return;
            var props = RuleProps(checkingDef);
            if (props?.linkableBuildings == null) return;
            try
            {
                foreach (ThingDef linkable in props.linkableBuildings)
                    foreach (Thing engine in map.listerThings.ThingsOfDef(linkable))
                        if (engine is Building_GravEngine && loc.InHorDistOf(engine.Position, Range(engine, props)))
                        {
                            __result = AcceptanceReport.WasAccepted;
                            return;
                        }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Extended radius placement check failed: " + e, 0x56A61A07);
            }
        }

        // VGE's grav source check also draws lines to grav field amplifiers.
        private static bool DrawGhostGravSourcePrefix(ThingDef def, IntVec3 center) => DrawGhost(def, center, true);

        private static bool DrawGhostGravEnginePrefix(ThingDef def, IntVec3 center) => DrawGhost(def, center, false);

        // Same lines as the original check, but engines use the extended radius, so the line is green where placing is allowed.
        private static bool DrawGhost(ThingDef def, IntVec3 center, bool amplifierLines)
        {
            var props = RuleProps(def);
            if (props?.linkableBuildings == null) return true;
            try
            {
                Map map = Find.CurrentMap;
                if (map == null) return true;
                foreach (ThingDef linkable in props.linkableBuildings)
                    foreach (Thing t in map.listerThings.ThingsOfDef(linkable))
                        Line(center, t, Range(t, props));
                if (amplifierLines)
                    foreach (ThingDef amplifier in amplifierDefs)
                        foreach (Thing t in map.listerThings.ThingsOfDef(amplifier))
                            Line(center, t, BaseRange(t, props));
                return false;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Extended radius placement lines failed: " + e, 0x56A61A08);
                return true;
            }
        }

        private static void Line(IntVec3 center, Thing t, float range) =>
            GenDraw.DrawLineBetween(center.ToVector3Shifted(), t.TrueCenter(),
                center.InHorDistOf(t.Position, range) ? SimpleColor.Green : SimpleColor.Red, 0.2f);
    }
}
