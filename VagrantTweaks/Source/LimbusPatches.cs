using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Limbus Relic Weapons (thekiborg.LimbusWeapons).
    ///  1. Seal fix: replaces ThingComp_Laevateinn.CompTickLong so a Laevateinn that reverts to a previous
    ///     seal stage while stored in a container (stockpile shelf, caravan, transporter, ...) is swapped
    ///     inside that container instead of being destroyed with nothing spawned in its place.
    ///  2. Pushes the configurable values from settings onto the weapon / ability Defs.
    /// </summary>
    public static class LimbusPatches
    {
        public static bool Present { get; private set; }

        private static Type compType;
        private static Type propsType;

        // ThingComp_Laevateinn
        private static AccessTools.FieldRef<object, float> progressRef;
        private static AccessTools.FieldRef<object, bool> skipTickRef;
        // CompProperties_Laevateinn
        private static AccessTools.FieldRef<object, float> progressPerAttackRef;
        private static AccessTools.FieldRef<object, float> progressDecayPerDayRef;
        private static AccessTools.FieldRef<object, float> severityToRevertRef;
        private static AccessTools.FieldRef<object, ThingDef> previousLaevateinnRef;

        // Same clamp as ThingComp_Laevateinn.Progress's setter.
        private const float MaxProgress = 4f;

        private static readonly HashSet<string> warned = new HashSet<string>();

        public static void Init(Harmony harmony)
        {
            compType = AccessTools.TypeByName("LimbusWeapons.ThingComp_Laevateinn");
            propsType = AccessTools.TypeByName("LimbusWeapons.CompProperties_Laevateinn");
            if (compType == null || propsType == null) return;

            progressRef = AccessTools.FieldRefAccess<float>(compType, "progress");
            skipTickRef = AccessTools.FieldRefAccess<bool>(compType, "skipTick");
            progressPerAttackRef = AccessTools.FieldRefAccess<float>(propsType, "progressPerAttack");
            progressDecayPerDayRef = AccessTools.FieldRefAccess<float>(propsType, "progressDecayPerDay");
            severityToRevertRef = AccessTools.FieldRefAccess<float>(propsType, "severityToRevert");
            previousLaevateinnRef = AccessTools.FieldRefAccess<ThingDef>(propsType, "previousLaevateinn");

            Present = true;

            var tick = AccessTools.Method(compType, "CompTickLong");
            if (tick == null)
            {
                Log.Warning("[Vagrant Tweaks] ThingComp_Laevateinn.CompTickLong not found. Laevateinn seal fix skipped.");
                return;
            }
            harmony.Patch(tick, prefix: new HarmonyMethod(typeof(LimbusPatches), nameof(CompTickLong_Prefix)));
        }

        // ───────────────────────── Seal fix ─────────────────────────

        public static bool CompTickLong_Prefix(ThingComp __instance)
        {
            try
            {
                SealTick(__instance);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Laevateinn seal tick failed: " + e, 0x56A61A01);
            }
            return false; // never run the original: it destroys the weapon when stored in a container
        }

        private static void SealTick(ThingComp comp)
        {
            if (skipTickRef(comp))
            {
                skipTickRef(comp) = false;
                return;
            }

            CompProperties props = comp.props;
            SetProgress(comp, progressRef(comp) - progressDecayPerDayRef(props) * (1f / 30f));

            ThingDef previous = previousLaevateinnRef(props);
            float progress = progressRef(comp);
            if (previous == null || !(progress < severityToRevertRef(props)))
                return;

            ThingWithComps parent = comp.parent;
            ThingOwner holdingOwner = parent.holdingOwner;
            // Neither spawned nor held: nowhere to put the replacement. Try again next long tick.
            if (holdingOwner == null && !parent.Spawned)
                return;

            Thing replacement = ThingMaker.MakeThing(previous);
            ThingComp newComp = FindLaevateinnComp(replacement);
            if (newComp != null) SetProgress(newComp, progress);

            // 1) Equipped by a pawn
            if (comp.ParentHolder is Pawn_EquipmentTracker equipment)
            {
                parent.Destroy();
                equipment.pawn.equipment.AddEquipment((ThingWithComps)replacement);
                return;
            }

            // 2) Lying on the map
            if (parent.Spawned)
            {
                IntVec3 pos = parent.Position;
                Map map = parent.Map;
                parent.Destroy();
                GenSpawn.Spawn(replacement, pos, map);
                return;
            }

            // 3) Inside a container (shelf, inventory, caravan, transporter, ...): swap in place
            IntVec3 heldPos = parent.PositionHeld;
            Map heldMap = parent.MapHeld;
            holdingOwner.Remove(parent);
            if (holdingOwner.TryAdd(replacement, canMergeWithExistingStacks: false))
            {
                parent.Destroy();
            }
            else if (heldMap != null)
            {
                parent.Destroy();
                GenSpawn.Spawn(replacement, heldPos, heldMap);
            }
            else
            {
                // No room and no map: put the original back untouched and retry later.
                holdingOwner.TryAdd(parent, canMergeWithExistingStacks: false);
                Log.WarningOnce("[Vagrant Tweaks] Laevateinn could not revert to its previous form (no room in its container and no map); will retry.", 0x56A61A02);
            }
        }

        private static void SetProgress(ThingComp comp, float value) =>
            progressRef(comp) = Mathf.Clamp(value, 0f, MaxProgress);

        /// <summary>Sets the seal progress of a Laevateinn thing (any stage); does nothing for other things.</summary>
        internal static void SetLaevateinnProgress(Thing thing, float value)
        {
            if (!Present) return;
            ThingComp comp = FindLaevateinnComp(thing);
            if (comp != null) SetProgress(comp, value);
        }

        private static ThingComp FindLaevateinnComp(Thing thing)
        {
            if (thing is ThingWithComps twc && twc.AllComps != null)
                foreach (ThingComp c in twc.AllComps)
                    if (compType.IsInstanceOfType(c)) return c;
            return null;
        }

        // ───────────────────────── Def values ─────────────────────────

        public static void ApplySettings()
        {
            // Laevateinn: charge build-up on every stage
            float perAttack = Tweaks.LaevateinnChargePerAttack.Value;
            foreach (string defName in Tweaks.LaevateinnStageDefs)
            {
                ThingDef def = GetThingDef(defName);
                if (def?.comps == null) continue;
                foreach (CompProperties cp in def.comps)
                    if (propsType.IsInstanceOfType(cp))
                        progressPerAttackRef(cp) = perAttack;
            }

            // Warmups
            foreach (string abilityName in Tweaks.LaevateinnUnsealAbilities)
                SetWarmup(abilityName, Tweaks.LaevateinnUnsealWarmup.Value);
            SetWarmup("LRW_UnsheatheDihui", Tweaks.DihuiUnsheatheWarmup.Value);
            SetWarmup("LRW_UnsheatheTiansha", Tweaks.ArayashikiUnsheatheWarmup.Value);

            // Per-attack values. Under Combat Extended, Limbus Relic Weapons' own CE patch makes these tools ToolCE
            // with its own damage, cooldown and penetration (and CE ignores the vanilla armor penetration), so they
            // are left alone (CombatExtendedPatches; this was a Harmony prefix in the retired Vagrant CE Patch).
            if (!CombatExtendedPatches.IsActive)
                foreach (AttackTweak attack in Tweaks.AllLimbusAttacks())
                    ApplyAttack(attack);
        }

        private static void ApplyAttack(AttackTweak a)
        {
            ThingDef def = GetThingDef(a.DefName);
            if (def == null) return;
            if (def.tools == null || a.ToolIndex >= def.tools.Count)
            {
                WarnOnce(a.DefName + "." + a.ToolIndex, "[Vagrant Tweaks] " + a.DefName + " has no attack #" + a.ToolIndex + ". Skipped.");
                return;
            }

            Tool tool = def.tools[a.ToolIndex];
            if (tool.label != a.ToolLabel)
                WarnOnce(a.DefName + ".label", "[Vagrant Tweaks] " + a.DefName + " attack #" + a.ToolIndex + " is '" + tool.label +
                    "', expected '" + a.ToolLabel + "'. Limbus Relic Weapons may have changed; applying anyway.");

            // Tools are shared by reference with live verbs, so editing in place takes effect immediately.
            tool.cooldownTime = a.Cooldown.Value;
            tool.power = a.Damage.Value;
            tool.armorPenetration = a.ArmorPen.Value < 0f ? -1f : a.ArmorPen.Value;

            if (a.HasFire)
                SetExtraFire(tool, a.FireAmount.Value, a.FireChance.Value);
        }

        private static void SetExtraFire(Tool tool, float amount, float chance)
        {
            if (tool.extraMeleeDamages == null) tool.extraMeleeDamages = new List<ExtraDamage>();
            ExtraDamage fire = tool.extraMeleeDamages.Find(e => e.def == DamageDefOf.Flame);

            if (amount <= 0f || chance <= 0f)
            {
                if (fire != null) tool.extraMeleeDamages.Remove(fire);
                return;
            }
            if (fire == null)
            {
                fire = new ExtraDamage { def = DamageDefOf.Flame };
                tool.extraMeleeDamages.Add(fire);
            }
            fire.amount = amount;
            fire.chance = Mathf.Clamp01(chance);
        }

        private static void SetWarmup(string abilityDefName, float seconds)
        {
            AbilityDef ability = DefDatabase<AbilityDef>.GetNamedSilentFail(abilityDefName);
            if (ability?.verbProperties == null)
            {
                WarnOnce(abilityDefName, "[Vagrant Tweaks] Ability " + abilityDefName + " not found. Warmup tweak skipped.");
                return;
            }
            ability.verbProperties.warmupTime = Mathf.Max(0f, seconds);
        }

        private static ThingDef GetThingDef(string defName)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null) WarnOnce(defName, "[Vagrant Tweaks] " + defName + " not found. Its tweaks are skipped.");
            return def;
        }

        private static void WarnOnce(string key, string msg)
        {
            if (warned.Add(key)) Log.Warning(msg);
        }
    }
}
