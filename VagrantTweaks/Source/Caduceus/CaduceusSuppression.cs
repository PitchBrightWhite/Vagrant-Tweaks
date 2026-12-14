using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace VagrantTweaks.Caduceus
{
    /// <summary>
    /// Combat Extended's suppression during Furioso replica (user, 2026-12-13); nothing without CE, which has no
    /// suppression otherwise.
    ///  - The bearer can't be suppressed: a CompSuppressable.AddSuppression prefix skips it, and the run's start clears
    ///    any suppression it already had.
    ///  - Every strike suppresses each hostile pawn within SuppressRadius tiles of the bearer by SuppressAmount (CE
    ///    doubles it and scales it by the pawn's suppressability). My numbers: about two strikes suppress a pawn of
    ///    average mood, a rifle bullet gives about 9.
    /// </summary>
    public static class CaduceusSuppression
    {
        public const float SuppressRadius = 8f;
        public const float SuppressAmount = 25f;

        private static Type compType;
        private static MethodInfo addSuppression;
        private static AccessTools.FieldRef<object, float> currentSuppression;
        private static FieldInfo isSuppressed, isCrouchWalking;

        public static bool Available { get; private set; }

        public static void Init(Harmony harmony)
        {
            compType = AccessTools.TypeByName("CombatExtended.CompSuppressable");
            if (compType == null) return;   // no Combat Extended
            addSuppression = AccessTools.Method(compType, "AddSuppression", new[] { typeof(float), typeof(IntVec3) });
            FieldInfo cur = AccessTools.Field(compType, "currentSuppression");
            isSuppressed = AccessTools.Field(compType, "isSuppressed");
            isCrouchWalking = AccessTools.Field(compType, "isCrouchWalking");
            if (addSuppression == null || cur == null || cur.FieldType != typeof(float) || isSuppressed == null)
            {
                Log.Warning("[Vagrant Tweaks] Combat Extended's suppression code changed shape; Furioso replica " +
                    "neither blocks nor causes suppression.");
                return;
            }
            currentSuppression = AccessTools.FieldRefAccess<object, float>(cur);
            harmony.Patch(addSuppression, prefix: new HarmonyMethod(typeof(CaduceusSuppression), nameof(AddSuppression_Prefix)));
            Available = true;
        }

        private static ThingComp CompOf(Pawn p) => SoftDependencyUtil.CompOf(p, compType);

        private static bool AddSuppression_Prefix(ThingComp __instance)
        {
            try
            {
                return !(__instance.parent is Pawn p && Hediff_CaduceusState.InFurioso(p));
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Furioso replica suppression immunity failed: " + e, 0x56A61A1F);
                return true;
            }
        }

        /// <summary>Clears the bearer's suppression when Furioso replica starts.</summary>
        public static void Clear(Pawn bearer)
        {
            if (!Available) return;
            ThingComp c = CompOf(bearer);
            if (c == null) return;
            currentSuppression(c) = 0f;
            isSuppressed.SetValue(c, false);
            isCrouchWalking?.SetValue(c, false);
        }

        /// <summary>One Furioso strike's suppression of the hostile pawns around the bearer.</summary>
        public static void Suppress(Pawn bearer)
        {
            if (!Available || bearer?.Map == null) return;
            var hit = new List<Pawn>();
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(bearer.Position, bearer.Map, SuppressRadius, true))
                if (t is Pawn p && p != bearer && !p.Dead && !p.Downed && p.HostileTo(bearer)) hit.Add(p);
            object[] args = { SuppressAmount, bearer.Position };
            for (int i = 0; i < hit.Count; i++)
            {
                ThingComp c = CompOf(hit[i]);
                if (c != null) addSuppression.Invoke(c, args);
            }
        }
    }
}
