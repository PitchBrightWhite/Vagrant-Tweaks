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
    /// Limbus Relic Weapons' bladetrail things (ThingClass_Bladetrail), shared by DihuiBladetrailPatches and the
    /// Combat Extended melee fix: a trail is made for its caster and added to Limbus' per-pawn list
    /// (GameComponentLimbusWeapons.SpawnedBladetrailsByPawn), the one the sheathe ability detonates.
    /// </summary>
    internal static class LimbusBladetrails
    {
        private static bool resolved, available;
        private static FieldInfo spawnedByPawnField;   // static Dictionary<Pawn, List<ThingClass_Bladetrail>>
        private static PropertyInfo trailPawnProp;
        private static Type trailListType;

        /// <summary>Limbus' bladetrail code was found as expected.</summary>
        public static bool Available
        {
            get
            {
                if (!resolved) Resolve();
                return available;
            }
        }

        private static void Resolve()
        {
            resolved = true;
            Type trail = AccessTools.TypeByName("LimbusWeapons.ThingClass_Bladetrail");
            Type component = AccessTools.TypeByName("LimbusWeapons.GameComponentLimbusWeapons");
            if (trail == null || component == null) return;
            spawnedByPawnField = AccessTools.Field(component, "SpawnedBladetrailsByPawn");
            trailPawnProp = AccessTools.Property(trail, "Pawn");
            available = spawnedByPawnField != null && spawnedByPawnField.IsStatic
                && typeof(IDictionary).IsAssignableFrom(spawnedByPawnField.FieldType) && trailPawnProp?.CanWrite == true;
            if (available) trailListType = typeof(List<>).MakeGenericType(trail);
        }

        /// <summary>Spawns a trail of this def at the hit thing's cell, owned by the caster, the way Limbus'
        /// Verb_MeleeAttackBladetrail.SpawnBladetrail does.</summary>
        public static void Spawn(ThingDef def, Pawn caster, Thing hit)
        {
            if (!Available || def == null || caster == null || hit?.MapHeld == null) return;
            Thing trail = ThingMaker.MakeThing(def);
            trailPawnProp.SetValue(trail, caster);
            trail.Rotation = Rot4.Random;
            var byPawn = (IDictionary)spawnedByPawnField.GetValue(null);
            if (!(byPawn[caster] is IList list))
            {
                list = (IList)Activator.CreateInstance(trailListType);
                byPawn[caster] = list;
            }
            list.Add(trail);
            GenSpawn.Spawn(trail, hit.Position, hit.MapHeld);
        }

        /// <summary>The caster has Limbus trails of its own on a map (in its per-pawn list).</summary>
        public static bool HasSpawned(Pawn caster)
        {
            if (!Available || caster == null) return false;
            var byPawn = (IDictionary)spawnedByPawnField.GetValue(null);
            if (!(byPawn[caster] is IList list)) return false;
            foreach (object t in list)
                if (t is Thing thing && thing.Spawned) return true;
            return false;
        }
    }
}
