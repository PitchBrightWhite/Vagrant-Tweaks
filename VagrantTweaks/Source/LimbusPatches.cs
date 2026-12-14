using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace VagrantTweaks
{
    /// <summary>
    /// Limbus Relic Weapons (thekiborg.LimbusWeapons).
    ///  1. Seal fix: replaces ThingComp_Laevateinn.CompTickLong so a Laevateinn that reverts to a previous
    ///     seal stage while stored in a container (stockpile shelf, caravan, transporter, ...) is swapped
    ///     inside that container instead of being destroyed with nothing spawned in its place.
    ///     With "Final form stays unsealed" on, the final form (LRW_Laevateinn) skips the tick: no charge drain,
    ///     no revert; it changes back only through the re-seal job (LaevateinnHeatPatches).
    ///  2. Pushes the configurable values from settings onto the weapon / ability Defs.
    ///  3. Unseal sounds: a postfix on AbilityComp_LaevateinnTransform.Apply plays VT_LaevateinnUnseal_<stage>.
    /// </summary>
    public static class LimbusPatches
    {
        public static bool Present { get; private set; }
        public static bool UnsealSoundsAvailable { get; private set; }
        public static bool HitSoundsAvailable { get; private set; }

        private const string FinalDefName = "LRW_Laevateinn";
        private static AccessTools.FieldRef<object, ThingDef> nextLaevateinnRef;
        private static readonly Dictionary<string, string> unsealSounds = new Dictionary<string, string>
        {
            { "LRW_LaevateinnFirst", "VT_LaevateinnUnseal_First" },
            { "LRW_LaevateinnSecond", "VT_LaevateinnUnseal_Second" },
            { "LRW_Laevateinn", "VT_LaevateinnUnseal_Final" },
        };
        // Each stage's own meleeHitSound (the monosword's) and its Limbus one (user, 2026-12-14).
        private static readonly Dictionary<string, string> hitSoundNames = new Dictionary<string, string>
        {
            { "LRW_LaevateinnSealed", "VT_LaevateinnHit_Sealed" },
            { "LRW_LaevateinnFirst", "VT_LaevateinnHit_First" },
            { "LRW_LaevateinnSecond", "VT_LaevateinnHit_Second" },
            { "LRW_Laevateinn", "VT_LaevateinnHit_Final" },
        };
        private static readonly Dictionary<ThingDef, SoundDef> originalHitSounds = new Dictionary<ThingDef, SoundDef>();
        private static readonly Dictionary<ThingDef, SoundDef> limbusHitSounds = new Dictionary<ThingDef, SoundDef>();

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
            InitHitSounds();

            var tick = AccessTools.Method(compType, "CompTickLong");
            if (tick == null)
            {
                Log.Warning("[Vagrant Tweaks] ThingComp_Laevateinn.CompTickLong not found. Laevateinn seal fix skipped.");
                return;
            }
            harmony.Patch(tick, prefix: new HarmonyMethod(typeof(LimbusPatches), nameof(CompTickLong_Prefix)));

            InitUnsealSounds(harmony);
        }

        // ───────────────────────── Hit sounds ─────────────────────────

        // Vanilla and Combat Extended melee both play the weapon's meleeHitSound first, so swapping it is enough.
        private static void InitHitSounds()
        {
            foreach (KeyValuePair<string, string> kv in hitSoundNames)
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(kv.Key);
                SoundDef sound = DefDatabase<SoundDef>.GetNamedSilentFail(kv.Value);
                if (def == null || sound == null) continue;
                originalHitSounds[def] = def.meleeHitSound;
                limbusHitSounds[def] = sound;
            }
            HitSoundsAvailable = limbusHitSounds.Count > 0;
        }

        // ───────────────────────── Unseal sounds ─────────────────────────

        private static void InitUnsealSounds(Harmony harmony)
        {
            Type transform = AccessTools.TypeByName("LimbusWeapons.AbilityComp_LaevateinnTransform");
            Type transformProps = AccessTools.TypeByName("LimbusWeapons.CompProperties_LaevateinnTransform");
            var apply = transform == null ? null : AccessTools.DeclaredMethod(transform, "Apply",
                new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) });
            if (apply == null || transformProps == null || AccessTools.Field(transformProps, "nextLaevateinn") == null)
            {
                Log.Warning("[Vagrant Tweaks] Laevateinn's unseal ability changed shape. Unseal sounds skipped.");
                return;
            }
            nextLaevateinnRef = AccessTools.FieldRefAccess<ThingDef>(transformProps, "nextLaevateinn");
            harmony.Patch(apply, postfix: new HarmonyMethod(typeof(LimbusPatches), nameof(TransformApply_Postfix)));
            UnsealSoundsAvailable = true;
        }

        public static void TransformApply_Postfix(CompAbilityEffect __instance)
        {
            try
            {
                if (!Tweaks.LaevateinnUnsealSounds.Value) return;
                Pawn pawn = __instance.parent?.pawn;
                ThingDef next = nextLaevateinnRef(__instance.props);
                if (pawn?.Map == null || next == null || !unsealSounds.TryGetValue(next.defName, out string soundName)) return;
                DefDatabase<SoundDef>.GetNamedSilentFail(soundName)?.PlayOneShot(new TargetInfo(pawn.Position, pawn.Map));
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Laevateinn unseal sound failed: " + e, 0x56A61A20);
            }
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
            // The final form holds until it is re-sealed by hand (always on; user, 2026-12-14): no drain, no revert.
            if (comp.parent?.def?.defName == FinalDefName)
            {
                skipTickRef(comp) = false;
                return;
            }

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
                WeaponFormPatches.Begin(parent);
                parent.Destroy();
                equipment.pawn.equipment.AddEquipment((ThingWithComps)replacement);
                WeaponFormPatches.End(equipment.pawn, parent, replacement);
                return;
            }

            // 2) Lying on the map
            if (parent.Spawned)
            {
                IntVec3 pos = parent.Position;
                Map map = parent.Map;
                WeaponFormPatches.Begin(parent);
                parent.Destroy();
                GenSpawn.Spawn(replacement, pos, map);
                WeaponFormPatches.End(null, parent, replacement);
                return;
            }

            // 3) Inside a container (shelf, inventory, caravan, transporter, ...): swap in place
            IntVec3 heldPos = parent.PositionHeld;
            Map heldMap = parent.MapHeld;
            holdingOwner.Remove(parent);
            if (holdingOwner.TryAdd(replacement, canMergeWithExistingStacks: false))
            {
                WeaponFormPatches.Begin(parent);
                parent.Destroy();
                WeaponFormPatches.End((holdingOwner.Owner as Pawn_InventoryTracker)?.pawn, parent, replacement);
            }
            else if (heldMap != null)
            {
                WeaponFormPatches.Begin(parent);
                parent.Destroy();
                GenSpawn.Spawn(replacement, heldPos, heldMap);
                WeaponFormPatches.End(null, parent, replacement);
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

        private static ThingComp FindLaevateinnComp(Thing thing) => SoftDependencyUtil.CompOf(thing, compType);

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

            // Hit sounds (live: read on every hit)
            bool limbusHits = Tweaks.LaevateinnHitSounds.Value;
            foreach (KeyValuePair<ThingDef, SoundDef> kv in limbusHitSounds)
                kv.Key.meleeHitSound = limbusHits ? kv.Value : originalHitSounds[kv.Key];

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
