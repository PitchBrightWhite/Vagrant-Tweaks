using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Vanilla Gravship Expanded - Chapter 1: mirrored compact benches. 1.7/Patches/CompactBenchMirrors.xml adds a copy of
    /// each 2x1 compact bench (VT_&lt;bench&gt;_Mirrored) with its work spot in front of the other half and mirrored art. The
    /// copy inherits the original's XML, so recipes from VEF's RecipeInheritanceExtension, facility links and every other
    /// mod's patches carry over; the game's placement rules read the work spot from the def, so they need nothing. This
    /// class does the rest:
    ///  - the copies have no build button (canGenerateDefaultDesignator false), so a postfix on
    ///    Designator.RightClickFloatMenuOptions adds "&lt;bench&gt; (mirrored)" to the original's right-click menu, shown
    ///    once its research is done (the copy has the same research), and picking it selects the copy's designator;
    ///  - BuildCopyCommandUtility.FindAllowedDesignator finds nothing for a def without a build button, which would hide
    ///    the "Copy" button of a built mirrored bench, so a postfix returns the copy's designator;
    ///  - recipes: a postfix on ThingDef.AllRecipes makes each copy return its original's list, live. Mods add recipes to
    ///    benches in many ways and at different times (Combat Extended's ammo injector runs late in startup, adds to
    ///    benches it names, and can be toggled in its settings), so following the original covers all of them, in the
    ///    same order. The other direction, RecipeDef.AllRecipeUsers ("which benches make this", read when a pawn
    ///    resumes an unfinished item at a bench, for mech work and the info card), gets a postfix that lists each
    ///    original's copy after it;
    ///  - lists that name the originals get the copies too (general rule, so other mods are covered): work givers'
    ///    fixedBillGiverDefs (VGE's own cooking/crafting work givers list the benches by name) and facilities'
    ///    linkableBuildings.
    /// </summary>
    public static class CompactBenchMirrorPatches
    {
        /// <summary>The copies are loaded (the toggle was on at startup and VGE is active).</summary>
        public static bool Present { get; private set; }
        public static bool Available { get; private set; }

        private const int ErrorId = 0x56A61A0D;

        private static readonly Dictionary<ThingDef, ThingDef> mirrorOf = new Dictionary<ThingDef, ThingDef>();
        private static readonly Dictionary<ThingDef, ThingDef> originalOf = new Dictionary<ThingDef, ThingDef>();
        private static readonly HashSet<ThingDef> mirrors = new HashSet<ThingDef>();
        private static readonly Dictionary<ThingDef, Designator_Build> designators = new Dictionary<ThingDef, Designator_Build>();

        public static void Init(Harmony harmony)
        {
            foreach (string name in Tweaks.CompactBenchDefs)
            {
                ThingDef original = DefDatabase<ThingDef>.GetNamedSilentFail(name);
                ThingDef mirror = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.MirroredCompactBenchDef(name));
                if (original == null || mirror == null) continue;
                mirrorOf[original] = mirror;
                originalOf[mirror] = original;
                mirrors.Add(mirror);
            }
            if (mirrorOf.Count == 0) return;
            Present = true;

            LinkLikeOriginals();

            var allRecipes = AccessTools.DeclaredPropertyGetter(typeof(ThingDef), nameof(ThingDef.AllRecipes));
            var allRecipeUsers = AccessTools.DeclaredPropertyGetter(typeof(RecipeDef), nameof(RecipeDef.AllRecipeUsers));
            var rightClick = AccessTools.DeclaredPropertyGetter(typeof(Designator), nameof(Designator.RightClickFloatMenuOptions));
            var findDesignator = AccessTools.Method(typeof(BuildCopyCommandUtility), nameof(BuildCopyCommandUtility.FindAllowedDesignator));
            if (allRecipes == null || allRecipeUsers == null || rightClick == null || findDesignator == null)
            {
                Log.Warning("[Vagrant Tweaks] Mirrored compact benches: game methods not found; the mirrored benches can't " +
                            "be picked from the build menu and may lack recipes.");
                return;
            }
            harmony.Patch(allRecipes, postfix: new HarmonyMethod(typeof(CompactBenchMirrorPatches), nameof(AllRecipes_Postfix)));
            harmony.Patch(allRecipeUsers, postfix: new HarmonyMethod(typeof(CompactBenchMirrorPatches), nameof(AllRecipeUsers_Postfix)));
            harmony.Patch(rightClick, postfix: new HarmonyMethod(typeof(CompactBenchMirrorPatches), nameof(RightClick_Postfix)));
            harmony.Patch(findDesignator, postfix: new HarmonyMethod(typeof(CompactBenchMirrorPatches), nameof(FindAllowedDesignator_Postfix)));
            Available = true;
        }

        private static void LinkLikeOriginals()
        {
            foreach (WorkGiverDef wg in DefDatabase<WorkGiverDef>.AllDefsListForReading)
                AddMirrors(wg.fixedBillGiverDefs);

            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                var facility = def.GetCompProperties<CompProperties_Facility>();
                if (facility?.linkableBuildings == null) continue;
                foreach (var pair in mirrorOf)
                {
                    if (!facility.linkableBuildings.Contains(pair.Key) || facility.linkableBuildings.Contains(pair.Value))
                        continue;
                    facility.linkableBuildings.Add(pair.Value);
                    var affected = pair.Value.GetCompProperties<CompProperties_AffectedByFacilities>();
                    if (affected?.linkableFacilities != null && !affected.linkableFacilities.Contains(def))
                        affected.linkableFacilities.Add(def);
                }
            }
        }

        // Adds each listed original's mirror to the list, if it isn't there yet.
        private static void AddMirrors(List<ThingDef> list)
        {
            if (list == null) return;
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i] != null && mirrorOf.TryGetValue(list[i], out ThingDef mirror) && !list.Contains(mirror))
                    list.Add(mirror);
        }

        private static Designator_Build DesignatorFor(ThingDef mirror)
        {
            if (!designators.TryGetValue(mirror, out Designator_Build des))
            {
                des = new Designator_Build(mirror);
                designators[mirror] = des;
            }
            return des;
        }

        // Runs on every AllRecipes read (bill menus, work checks), so it is kept to one dictionary lookup.
        private static void AllRecipes_Postfix(ThingDef __instance, ref List<RecipeDef> __result)
        {
            if (originalOf.TryGetValue(__instance, out ThingDef original))
                __result = original.AllRecipes;
        }

        private static void AllRecipeUsers_Postfix(ref IEnumerable<ThingDef> __result)
        {
            __result = WithMirrorUsers(__result);
        }

        // The users as the game lists them, then the copy of each original among them that wasn't already listed.
        private static IEnumerable<ThingDef> WithMirrorUsers(IEnumerable<ThingDef> users)
        {
            List<ThingDef> seen = null;
            List<ThingDef> extra = null;
            foreach (ThingDef user in users)
            {
                yield return user;
                (seen ??= new List<ThingDef>()).Add(user);
                if (user != null && mirrorOf.TryGetValue(user, out ThingDef mirror))
                    (extra ??= new List<ThingDef>()).Add(mirror);
            }
            if (extra == null) yield break;
            foreach (ThingDef mirror in extra)
                if (!seen.Contains(mirror))
                    yield return mirror;
        }

        private static void RightClick_Postfix(Designator __instance, ref IEnumerable<FloatMenuOption> __result)
        {
            try
            {
                if (__instance is Designator_Build build && build.PlacingDef is ThingDef def &&
                    mirrorOf.TryGetValue(def, out ThingDef mirror))
                    __result = WithMirrorOption(__result, mirror);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Mirrored compact bench menu failed: " + e, ErrorId);
            }
        }

        private static IEnumerable<FloatMenuOption> WithMirrorOption(IEnumerable<FloatMenuOption> options, ThingDef mirror)
        {
            foreach (FloatMenuOption option in options)
                yield return option;
            Designator_Build des = DesignatorFor(mirror);
            if (!des.Visible) yield break;
            yield return new FloatMenuOption(mirror.LabelCap, () => Find.DesignatorManager.Select(des), mirror.uiIcon, Color.white);
        }

        private static void FindAllowedDesignator_Postfix(BuildableDef buildable, bool mustBeVisible, ref Designator_Build __result)
        {
            try
            {
                if (__result != null || !(buildable is ThingDef def) || !mirrors.Contains(def)) return;
                Designator_Build des = DesignatorFor(def);
                if (!mustBeVisible || des.Visible) __result = des;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Mirrored compact bench copy button failed: " + e, ErrorId);
            }
        }
    }
}
