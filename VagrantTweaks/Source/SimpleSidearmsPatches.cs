using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Simple Sidearms (Dreadarm's "Reworked", or the original): a pawn's sidearm memory (CompSidearmMemory) lists
    /// weapons by def and stuff. Limbus' weapons and Caduceus change form by destroying the weapon and equipping a new
    /// one of another def, so the memory kept the old def (an "unfindable" missing sidearm) and treated the new one as a
    /// weapon the pawn shouldn't have. Fix (always on, while Simple Sidearms is loaded; user, 2026-12-13): after every
    /// such swap, the old def becomes the new one in the memory: the remembered weapons list (one entry) and the
    /// forced, forced-while-drafted, default ranged and preferred melee choices.
    /// Every swap reaches Notify_Swapped through WeaponFormPatches.End (Limbus' abilities, Laevateinn's revert and
    /// re-seal, Caduceus' shifts and a form left in a pawn's inventory turning back into the vial).
    /// Self-healing (user, 2026-12-13: with two Laevateinns on a map a colonist got stuck switching weapons): a memory
    /// that still names another form of a weapon the pawn carries (a save from before this fix, or a swap made some
    /// other way) made Simple Sidearms fetch a second weapon of that form and swap back and forth. Before Simple
    /// Sidearms looks for missing weapons or picks one to hold, Reconcile rewrites such entries to the forms the pawn
    /// actually carries (WeaponFormPatches' families).
    /// </summary>
    public static class SimpleSidearmsPatches
    {
        public static bool Present { get; private set; }

        private static Type memoryType, pairType;
        private static FieldInfo rememberedField, pairThing, pairStuff;
        private static readonly FieldInfo[] choiceFields = new FieldInfo[4];

        private static readonly List<Thing> carried = new List<Thing>();
        private static readonly List<Thing> unmatched = new List<Thing>();
        private static readonly List<int> staleIdx = new List<int>();

        public static void Init(Harmony harmony)
        {
            memoryType = AccessTools.TypeByName("Dreadarm.SimpleSidearms.Rimworld.CompSidearmMemory")
                         ?? AccessTools.TypeByName("SimpleSidearms.rimworld.CompSidearmMemory");
            if (memoryType == null) return;
            rememberedField = AccessTools.Field(memoryType, "rememberedWeapons");
            Type listType = rememberedField?.FieldType;
            pairType = listType != null && listType.IsGenericType ? listType.GetGenericArguments()[0] : null;
            pairThing = pairType == null ? null : AccessTools.Field(pairType, "thing");
            pairStuff = pairType == null ? null : AccessTools.Field(pairType, "stuff");
            if (pairThing == null || pairStuff == null)
            {
                Log.Warning("[Vagrant Tweaks] Simple Sidearms' weapon memory changed shape. The Limbus and Caduceus sidearm fix is skipped.");
                return;
            }
            string[] choices = { "forcedWeaponEx", "forcedWeaponWhileDraftedEx", "defaultRangedWeaponEx", "preferredMeleeWeaponEx" };
            for (int i = 0; i < choices.Length; i++) choiceFields[i] = AccessTools.Field(memoryType, choices[i]);
            Present = true;

            // Heal stale memories before Simple Sidearms fetches missing weapons or picks one to hold.
            var reconcile = new HarmonyMethod(typeof(SimpleSidearmsPatches), nameof(Reconcile_Prefix));
            string ns = memoryType.Namespace;   // "Dreadarm.SimpleSidearms.Rimworld" or "SimpleSidearms.rimworld"
            string root = ns.Substring(0, ns.LastIndexOf('.'));
            PatchFirstArgPawn(harmony, ns + ".JobGiver_RetrieveWeapon", "TryGiveJobStatic", reconcile);
            PatchFirstArgPawn(harmony, ns + ".JobGiver_QuicklySwitchWeapons", "TryGiveJobStatic", reconcile);
            PatchFirstArgPawn(harmony, root + ".Utilities.WeaponAssingment", "equipBestWeaponFromInventoryByPreference", reconcile);
            PatchFirstArgPawn(harmony, root + ".utilities.WeaponAssingment", "equipBestWeaponFromInventoryByPreference", reconcile);
        }

        private static void PatchFirstArgPawn(Harmony harmony, string typeName, string method, HarmonyMethod prefix)
        {
            Type t = AccessTools.TypeByName(typeName);
            MethodInfo m = t == null ? null : AccessTools.DeclaredMethod(t, method);
            if (m == null) return;
            ParameterInfo[] ps = m.GetParameters();
            if (ps.Length > 0 && ps[0].ParameterType == typeof(Pawn)) harmony.Patch(m, prefix: prefix);
        }

        public static void Reconcile_Prefix(Pawn __0) => Reconcile(__0);

        /// <summary>For each weapon family the pawn carries a form of: remembered entries naming a form the pawn
        /// doesn't carry become the carried forms not remembered yet, and the forced / default / preferred choices
        /// naming a form not carried become the carried form (the one in hand first).</summary>
        public static void Reconcile(Pawn pawn)
        {
            if (!Present || pawn?.equipment == null) return;
            try
            {
                carried.Clear();
                if (pawn.equipment.Primary != null && WeaponFormPatches.FamilyOf(pawn.equipment.Primary.def) >= 0)
                    carried.Add(pawn.equipment.Primary);
                ThingOwner inv = pawn.inventory?.innerContainer;
                if (inv != null)
                    for (int i = 0; i < inv.Count; i++)
                        if (WeaponFormPatches.FamilyOf(inv[i].def) >= 0) carried.Add(inv[i]);
                if (carried.Count == 0) return;

                ThingComp memory = MemoryOf(pawn);
                if (memory == null || !(rememberedField.GetValue(memory) is IList remembered)) return;

                // Match remembered entries to carried things exactly first; what's left over is stale or unremembered.
                unmatched.Clear();
                unmatched.AddRange(carried);
                staleIdx.Clear();
                for (int i = 0; i < remembered.Count; i++)
                {
                    ThingDef d = (ThingDef)pairThing.GetValue(remembered[i]);
                    if (WeaponFormPatches.FamilyOf(d) < 0) continue;
                    int hit = IndexOfMatch(unmatched, remembered[i]);
                    if (hit >= 0) unmatched.RemoveAt(hit);
                    else staleIdx.Add(i);
                }
                foreach (int i in staleIdx)
                {
                    ThingDef d = (ThingDef)pairThing.GetValue(remembered[i]);
                    int hit = IndexOfFamily(unmatched, d);
                    if (hit < 0) continue;   // really missing (dropped or lost): Simple Sidearms' business
                    remembered[i] = Activator.CreateInstance(pairType, unmatched[hit].def, unmatched[hit].Stuff);
                    unmatched.RemoveAt(hit);
                }

                foreach (FieldInfo f in choiceFields)
                {
                    if (f == null) continue;
                    object choice = f.GetValue(memory);
                    if (choice == null) continue;
                    ThingDef d = (ThingDef)pairThing.GetValue(choice);
                    if (WeaponFormPatches.FamilyOf(d) < 0 || IndexOfMatch(carried, choice) >= 0) continue;
                    int form = IndexOfFamily(carried, d);
                    if (form >= 0) f.SetValue(memory, Activator.CreateInstance(pairType, carried[form].def, carried[form].Stuff));
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Healing Simple Sidearms' memory of a weapon that changed form failed: " + e, 0x56A61A22);
            }
            finally
            {
                carried.Clear();
                unmatched.Clear();
                staleIdx.Clear();
            }
        }

        // Loops instead of FindIndex lambdas: Reconcile runs on job searches, so it allocates nothing per call.
        private static int IndexOfMatch(List<Thing> things, object pair)
        {
            for (int k = 0; k < things.Count; k++)
                if (Matches(pair, things[k].def, things[k].Stuff)) return k;
            return -1;
        }

        private static int IndexOfFamily(List<Thing> things, ThingDef def)
        {
            for (int k = 0; k < things.Count; k++)
                if (WeaponFormPatches.SameFamily(things[k].def, def)) return k;
            return -1;
        }

        private static ThingComp MemoryOf(Pawn pawn) => SoftDependencyUtil.CompOf(pawn, memoryType);

        /// <summary>The pawn's weapon of oldDef/oldStuff was replaced by one of newDef/newStuff: rewrites the
        /// pawn's Simple Sidearms memory to match. Does nothing without Simple Sidearms.</summary>
        public static void Notify_Swapped(Pawn pawn, ThingDef oldDef, ThingDef oldStuff, ThingDef newDef, ThingDef newStuff)
        {
            if (!Present || pawn == null || oldDef == null || newDef == null || (oldDef == newDef && oldStuff == newStuff)) return;
            try
            {
                ThingComp memory = MemoryOf(pawn);
                if (memory == null) return;

                object newPair = Activator.CreateInstance(pairType, newDef, newStuff);
                if (rememberedField.GetValue(memory) is IList remembered)
                    for (int i = 0; i < remembered.Count; i++)
                        if (Matches(remembered[i], oldDef, oldStuff))
                        {
                            remembered[i] = newPair;
                            break;
                        }
                foreach (FieldInfo f in choiceFields)
                    if (f != null && Matches(f.GetValue(memory), oldDef, oldStuff))
                        f.SetValue(memory, newPair);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Updating Simple Sidearms' memory after a weapon changed form failed: " + e, 0x56A61A22);
            }
        }

        private static bool Matches(object boxedPair, ThingDef def, ThingDef stuff) =>
            boxedPair != null && pairThing.GetValue(boxedPair) == def && pairStuff.GetValue(boxedPair) == stuff;
    }
}
