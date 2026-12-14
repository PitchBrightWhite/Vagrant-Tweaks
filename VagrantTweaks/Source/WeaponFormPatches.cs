using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Weapons that change form by destroying themselves and equipping a thing of another def: Limbus Relic Weapons'
    /// Laevateinn (four seal stages), Dihui and Tiansha (sheathed / unsheathed), and Caduceus (the vial and nine forms).
    /// Every such swap goes through Begin (before the old thing is destroyed or put away) and End (once the new one is
    /// in place), which (user, 2026-12-13):
    ///  - keeps an Ideology relic a relic: the old thing's "relic lost/destroyed" notice is skipped, and the relic
    ///    precept moves to the new thing (its StyleSourcePrecept, the precept's generated relic and its thing def);
    ///  - updates Simple Sidearms' memory (SimpleSidearmsPatches.Notify_Swapped).
    /// Limbus' own swaps (its abilities' Apply) are wrapped by a prefix and postfix here; this mod's swaps (Laevateinn's
    /// revert and re-seal, Caduceus) call Begin and End themselves.
    /// Families: the defs one weapon can turn into, found from the defs (a weapon's equippable ability whose comp
    /// names a switchTo or nextLaevateinn def, a Laevateinn's previousLaevateinn) plus Caduceus' vial and forms.
    /// SimpleSidearmsPatches uses them to heal stale sidearm memories.
    /// </summary>
    public static class WeaponFormPatches
    {
        private const int ErrorId = 0x56A61A23;

        private static readonly Dictionary<ThingDef, int> familyOf = new Dictionary<ThingDef, int>();
        private static readonly HashSet<Thing> swapping = new HashSet<Thing>();

        private static AccessTools.FieldRef<Precept_Relic, Thing> generatedRelicRef;
        private static AccessTools.FieldRef<Precept_ThingDef, ThingDef> preceptThingDefRef;
        private static bool relicFix;

        /// <summary>The relic fix is in place (the settings notes show while it is).</summary>
        public static bool Available => relicFix;

        private static readonly string[] LimbusSwapAbilities =
        {
            "LimbusWeapons.AbilityComp_LaevateinnTransform", "LimbusWeapons.AbilityComp_Arayashiki",
            "LimbusWeapons.AbilityComp_DihuiSheath",
        };
        private static readonly string[] FormFields = { "switchTo", "nextLaevateinn", "previousLaevateinn" };

        public static void Init(Harmony harmony)
        {
            BuildFamilies();

            MethodInfo lost = AccessTools.DeclaredMethod(typeof(Precept_Relic), nameof(Precept_Relic.Notify_ThingLost));
            if (lost != null && AccessTools.Field(typeof(Precept_Relic), "generatedRelic") != null
                && AccessTools.Field(typeof(Precept_ThingDef), "thingDef") != null)
            {
                generatedRelicRef = AccessTools.FieldRefAccess<Precept_Relic, Thing>("generatedRelic");
                preceptThingDefRef = AccessTools.FieldRefAccess<Precept_ThingDef, ThingDef>("thingDef");
                harmony.Patch(lost, prefix: new HarmonyMethod(typeof(WeaponFormPatches), nameof(Notify_ThingLost_Prefix)));
                relicFix = true;
            }
            else
                Log.Warning("[Vagrant Tweaks] Precept_Relic changed shape; relics that change form may still count as destroyed.");

            foreach (string typeName in LimbusSwapAbilities)
            {
                Type t = AccessTools.TypeByName(typeName);
                MethodInfo apply = t == null ? null : AccessTools.DeclaredMethod(t, "Apply",
                    new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) });
                if (apply == null) continue;   // Limbus not loaded, or it changed shape
                harmony.Patch(apply,
                    prefix: new HarmonyMethod(typeof(WeaponFormPatches), nameof(AbilityApply_Prefix)) { priority = Priority.First },
                    postfix: new HarmonyMethod(typeof(WeaponFormPatches), nameof(AbilityApply_Postfix)));
            }
        }

        // ───────────── Families ─────────────

        /// <summary>A number shared by all the defs one weapon can turn into, or -1.</summary>
        public static int FamilyOf(ThingDef def) => def != null && familyOf.TryGetValue(def, out int f) ? f : -1;

        public static bool SameFamily(ThingDef a, ThingDef b)
        {
            int f = FamilyOf(a);
            return f >= 0 && f == FamilyOf(b);
        }

        private static void BuildFamilies()
        {
            var links = new List<KeyValuePair<ThingDef, ThingDef>>();
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.comps == null) continue;
                foreach (CompProperties cp in def.comps)
                {
                    foreach (ThingDef other in FormDefsIn(cp)) links.Add(new KeyValuePair<ThingDef, ThingDef>(def, other));
                    if (cp is CompProperties_EquippableAbility ea && ea.abilityDef?.comps != null)
                        foreach (AbilityCompProperties acp in ea.abilityDef.comps)
                            foreach (ThingDef other in FormDefsIn(acp)) links.Add(new KeyValuePair<ThingDef, ThingDef>(def, other));
                }
            }
            // Caduceus: the vial and its nine forms.
            ThingDef vial = DefDatabase<ThingDef>.GetNamedSilentFail("VT_Caduceus");
            if (vial != null)
                foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
                    if (def.defName.StartsWith("VT_Caduceus_")) links.Add(new KeyValuePair<ThingDef, ThingDef>(vial, def));

            // Union the links into numbered families.
            var parent = new Dictionary<ThingDef, ThingDef>();
            ThingDef Find(ThingDef d)
            {
                if (!parent.TryGetValue(d, out ThingDef p)) { parent[d] = d; return d; }
                return p == d ? d : (parent[d] = Find(p));
            }
            foreach (var link in links)
            {
                ThingDef a = Find(link.Key), b = Find(link.Value);
                if (a != b) parent[a] = b;
            }
            var ids = new Dictionary<ThingDef, int>();
            foreach (ThingDef d in new List<ThingDef>(parent.Keys))
            {
                ThingDef root = Find(d);
                if (!ids.TryGetValue(root, out int id)) ids[root] = id = ids.Count;
                familyOf[d] = id;
            }
        }

        private static IEnumerable<ThingDef> FormDefsIn(object props)
        {
            if (props == null) yield break;
            Type t = props.GetType();
            foreach (string name in FormFields)
            {
                FieldInfo f = AccessTools.Field(t, name);
                if (f != null && f.FieldType == typeof(ThingDef) && f.GetValue(props) is ThingDef d && d.IsWeapon)
                    yield return d;
            }
        }

        // ───────────── Swaps ─────────────

        /// <summary>Call before the old form is destroyed or put away.</summary>
        public static void Begin(Thing old)
        {
            if (old != null) swapping.Add(old);
        }

        /// <summary>Call once the new form is in place. pawn: the one holding it (hands or inventory), if any.</summary>
        public static void End(Pawn pawn, Thing old, Thing made)
        {
            if (old == null) return;
            swapping.Remove(old);
            if (made == null || made == old) return;
            // A Laevateinn that just became (or stopped being) the final form: its heat starts or stops now.
            LaevateinnHeatPatches.InvalidateFinalPresent();
            try
            {
                TransferRelic(old, made);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Moving a relic to its weapon's new form failed: " + e, ErrorId);
            }
            if (pawn != null) SimpleSidearmsPatches.Notify_Swapped(pawn, old.def, old.Stuff, made.def, made.Stuff);
        }

        private static void TransferRelic(Thing old, Thing made)
        {
            if (!relicFix || !(old.StyleSourcePrecept is Precept_Relic relic)) return;
            if (!(made is ThingWithComps twc) || twc.compStyleable == null)
            {
                Log.WarningOnce("[Vagrant Tweaks] " + made.def.defName + " can't hold a relic (no CompStyleable); the relic stays on its old form.", 0x56A61A27);
                return;
            }
            twc.compStyleable.SourcePrecept = relic;
            twc.compStyleable.everSeenByPlayer = old.EverSeenByPlayer;
            if (generatedRelicRef(relic) == old) generatedRelicRef(relic) = made;
            preceptThingDefRef(relic) = made.def;
            relic.ClearTipCache();
        }

        private static bool Notify_ThingLost_Prefix(Thing thing) => !swapping.Contains(thing);

        // Limbus' abilities: Destroy the primary, then AddEquipment a new thing of the next form.
        public static void AbilityApply_Prefix(CompAbilityEffect __instance, out Thing __state)
        {
            __state = __instance?.parent?.pawn?.equipment?.Primary;
            Begin(__state);
        }

        public static void AbilityApply_Postfix(CompAbilityEffect __instance, Thing __state)
        {
            if (__state == null) return;
            Pawn pawn = __instance.parent?.pawn;
            Thing now = pawn?.equipment?.Primary;
            End(pawn, __state, now != __state ? now : null);
        }
    }
}
