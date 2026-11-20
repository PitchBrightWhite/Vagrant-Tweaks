using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Vanilla Gravship Expanded point defense turret: interception range.
    /// CompPointDefence reads CompProperties_PointDefence.interceptionRadius live, and the turret's gun verb range
    /// (shared by reference with every built turret) draws the range ring, so both are set on the defs and existing
    /// turrets follow immediately. Only the player's turret is touched; the enemy one (Chapter 2) has its own defs.
    ///
    /// Warcomputer (Chapter 2): VGE2 postfixes CompPointDefence.InterceptionRadius and returns a flat 19.9 for player
    /// turrets while an active warcomputer is on the map. A later postfix replaces that with the warcomputer setting,
    /// using VGE2's own IsWarcomputerPresent check so the conditions stay identical.
    /// </summary>
    public static class PointDefensePatches
    {
        public static bool Available { get; private set; }
        public static bool WarcomputerAvailable { get; private set; }

        private static Func<Map, bool> isWarcomputerPresent;

        private static CompProperties props;
        private static FieldInfo radiusField;
        private static VerbProperties gunVerb;

        public static void Init(Harmony harmony)
        {
            ThingDef turret = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.PointDefenseTurretDef);
            if (turret?.comps == null) return;
            foreach (CompProperties cp in turret.comps)
                if (cp.GetType().FullName == "VanillaGravshipExpanded.CompProperties_PointDefence")
                    props = cp;
            radiusField = props == null ? null : AccessTools.Field(props.GetType(), "interceptionRadius");
            if (radiusField == null)
            {
                Log.Warning("[Vagrant Tweaks] Point defense turret changed. Interception range tweak skipped.");
                return;
            }
            var verbs = turret.building?.turretGunDef?.Verbs;
            if (verbs != null && verbs.Count > 0) gunVerb = verbs[0];
            Available = true;

            // Warcomputer bonus (only when Chapter 2 is loaded).
            MethodInfo present = AccessTools.Method(
                AccessTools.TypeByName("VanillaGravshipExpanded2.WarcomputerHelper"), "IsWarcomputerPresent", new[] { typeof(Map) });
            MethodInfo getter = AccessTools.DeclaredPropertyGetter(
                AccessTools.TypeByName("VanillaGravshipExpanded.CompPointDefence"), "InterceptionRadius");
            if (present == null || getter == null) return;
            isWarcomputerPresent = (Func<Map, bool>)Delegate.CreateDelegate(typeof(Func<Map, bool>), present);
            harmony.Patch(getter, postfix: new HarmonyMethod(typeof(PointDefensePatches), nameof(InterceptionRadius_Postfix))
            {
                priority = Priority.Last // after VGE2's own postfix
            });
            WarcomputerAvailable = true;
        }

        // Same condition as VGE2's patch: player-owned turret on a map with an active warcomputer.
        public static void InterceptionRadius_Postfix(ThingComp __instance, ref float __result)
        {
            ThingWithComps parent = __instance?.parent;
            if (parent == null || parent.Faction != Faction.OfPlayer || !isWarcomputerPresent(parent.Map)) return;
            __result = Mathf.Clamp(Tweaks.PointDefenseWarcomputerRange.Value, 1f, GenRadial.MaxRadialPatternRadius - 0.5f);
        }

        public static void ApplySettings()
        {
            if (!Available) return;
            // Range rings can't be drawn past GenRadial's limit.
            float range = Mathf.Clamp(Tweaks.PointDefenseRange.Value, 1f, GenRadial.MaxRadialPatternRadius - 0.5f);
            radiusField.SetValue(props, range);
            if (gunVerb != null) gunVerb.range = range;
        }
    }
}
