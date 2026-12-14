using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace VagrantTweaks.Caduceus
{
    /// <summary>
    /// Ranged dodge: each stack of Indulgence in the prescripts adds 10% (user, 2026-12-13), with or without Vanilla
    /// Expanded Framework and Combat Extended, and no compile-time reference to either.
    ///  - The chance is VEF's VEF_RangedDodgeChance stat when VEF is loaded (Indulgence's stages get +10% per stack
    ///    here, not in the XML, so the def loads without VEF), so every source of it counts (VQE Ancients' blur runner
    ///    too). Without VEF it is 10% per Indulgence stack.
    ///  - Vanilla projectiles: VEF rolls its stat itself (a transpiler on Projectile.ImpactSomething). Without VEF this
    ///    class does the same (user, 2026-12-13: "the same as in VEF"): the aimed-at pawn dodges at that chance (the
    ///    projectile then hits nothing), and a stray pawn in the cell is hit at (1 - chance) of its normal chance.
    ///  - Combat Extended's projectiles (ProjectileCE) never ask VEF: a ProjectileCE.TryCollideWith prefix rolls the
    ///    chance for any pawn, once per projectile and pawn; on a dodge the projectile flies on as if the pawn weren't
    ///    there. With VEF the chance is the cached stat, so a pawn without dodge costs one cached stat read.
    /// </summary>
    public static class CaduceusRangedDodge
    {
        public const float DodgePerStack = 0.1f;
        private const int ErrorIdCE = 0x56A61A1E;
        private const int ErrorIdVanilla = 0x56A61A28;

        private static StatDef vefStat;
        private static MethodInfo canCollideWith;
        // Per CE projectile: the pawns it already rolled for, and whether each dodged.
        private static readonly ConditionalWeakTable<Thing, Dictionary<Pawn, bool>> rolled =
            new ConditionalWeakTable<Thing, Dictionary<Pawn, bool>>();

        // Vanilla projectiles without VEF.
        private static AccessTools.FieldRef<Projectile, LocalTargetInfo> usedTargetRef;
        private static Func<Projectile, Thing, bool> canHit;
        private static Action<Projectile, Thing, bool> impact;
        private static MethodInfo bodySizeGetter, clamp;
        private static int strayPatched;

        public static void Init(Harmony harmony)
        {
            vefStat = DefDatabase<StatDef>.GetNamedSilentFail("VEF_RangedDodgeChance");
            HediffDef ind = CaduceusDefs.Indulgence;
            if (vefStat != null && ind?.stages != null)
                for (int i = 0; i < ind.stages.Count; i++)
                {
                    HediffStage st = ind.stages[i];
                    if (st.statOffsets == null) st.statOffsets = new List<StatModifier>();
                    st.statOffsets.Add(new StatModifier { stat = vefStat, value = DodgePerStack * (i + 1) });
                }

            if (vefStat == null) InitVanilla(harmony);   // with VEF, VEF rolls vanilla projectiles itself
            InitCombatExtended(harmony);
        }

        /// <summary>The pawn's ranged dodge chance: VEF's stat (cached by the game), else 10% per Indulgence stack.</summary>
        public static float DodgeChance(Pawn p)
        {
            if (p == null) return 0f;
            if (vefStat != null) return p.GetStatValue(vefStat);
            if (CaduceusDefs.Indulgence == null) return 0f;
            Hediff h = p.health?.hediffSet?.GetFirstHediffOfDef(CaduceusDefs.Indulgence);
            return h == null ? 0f : DodgePerStack * Math.Max(1, Math.Min(3, (int)Math.Round(h.Severity)));
        }

        private static void Dodged(Pawn p)
        {
            if (p.Spawned) MoteMaker.ThrowText(p.DrawPos, p.Map, "TextMote_Dodge".Translate(), 1.9f);
        }

        // ───────────── Vanilla projectiles (no VEF) ─────────────

        private static void InitVanilla(Harmony harmony)
        {
            MethodInfo impactSomething = AccessTools.DeclaredMethod(typeof(Projectile), "ImpactSomething");
            MethodInfo canHitM = AccessTools.DeclaredMethod(typeof(Projectile), "CanHit", new[] { typeof(Thing) });
            MethodInfo impactM = AccessTools.DeclaredMethod(typeof(Projectile), "Impact", new[] { typeof(Thing), typeof(bool) });
            bodySizeGetter = AccessTools.PropertyGetter(typeof(Pawn), nameof(Pawn.BodySize));
            clamp = AccessTools.Method(typeof(Mathf), nameof(Mathf.Clamp), new[] { typeof(float), typeof(float), typeof(float) });
            if (impactSomething == null || canHitM == null || impactM == null || bodySizeGetter == null || clamp == null ||
                AccessTools.Field(typeof(Projectile), "usedTarget") == null)
            {
                Log.Warning("[Vagrant Tweaks] RimWorld's projectile code changed shape; Indulgence in the prescripts' " +
                    "ranged dodge only works with Vanilla Expanded Framework or Combat Extended.");
                return;
            }
            usedTargetRef = AccessTools.FieldRefAccess<Projectile, LocalTargetInfo>("usedTarget");
            canHit = AccessTools.MethodDelegate<Func<Projectile, Thing, bool>>(canHitM);
            impact = AccessTools.MethodDelegate<Action<Projectile, Thing, bool>>(impactM);
            harmony.Patch(impactSomething,
                prefix: new HarmonyMethod(typeof(CaduceusRangedDodge), nameof(ImpactSomething_Prefix)),
                transpiler: new HarmonyMethod(typeof(CaduceusRangedDodge), nameof(ImpactSomething_Transpiler)));
            if (strayPatched == 0)
                Log.Warning("[Vagrant Tweaks] Projectile.ImpactSomething changed; Indulgence in the prescripts only " +
                    "dodges projectiles aimed at its bearer.");
        }

        // The aimed-at pawn: VEF's check, at the same point (once the projectile would hit its target).
        private static bool ImpactSomething_Prefix(Projectile __instance)
        {
            try
            {
                if (!(usedTargetRef(__instance).Thing is Pawn p)) return true;
                // An overhead projectile breaks through a roof first: leave that to the game.
                if (__instance.def.projectile.flyOverhead && __instance.Map.roofGrid.RoofAt(__instance.Position) != null)
                    return true;
                float chance = DodgeChance(p);
                if (chance <= 0f || !canHit(__instance, p) || !Rand.Chance(chance)) return true;
                Dodged(p);
                impact(__instance, null, false);
                return false;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Indulgence ranged dodge failed: " + e, ErrorIdVanilla);
                return true;
            }
        }

        // A stray pawn in the cell: its hit chance (0.5 * clamped body size) is multiplied by (1 - dodge chance).
        // Pattern: ldloc pawn; callvirt get_BodySize; ...; call Mathf.Clamp; mul -> then StrayFactor(num, pawn).
        public static IEnumerable<CodeInstruction> ImpactSomething_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            for (int i = 1; i < code.Count; i++)
            {
                if (!code[i].Calls(bodySizeGetter) || !code[i - 1].IsLdloc()) continue;
                CodeInstruction loadPawn = code[i - 1];
                for (int j = i + 1; j < code.Count - 1 && j < i + 8; j++)
                {
                    if (!code[j].Calls(clamp) || code[j + 1].opcode != OpCodes.Mul) continue;
                    code.Insert(j + 2, new CodeInstruction(loadPawn.opcode, loadPawn.operand));
                    code.Insert(j + 3, new CodeInstruction(OpCodes.Call,
                        AccessTools.Method(typeof(CaduceusRangedDodge), nameof(StrayFactor))));
                    strayPatched++;
                    break;
                }
                if (strayPatched > 0) break;
            }
            return code;
        }

        public static float StrayFactor(float hitChance, Pawn pawn)
        {
            try
            {
                float dodge = DodgeChance(pawn);
                return dodge <= 0f ? hitChance : hitChance * Mathf.Max(0f, 1f - dodge);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Indulgence ranged dodge failed: " + e, ErrorIdVanilla);
                return hitChance;
            }
        }

        // ───────────── Combat Extended projectiles ─────────────

        private static void InitCombatExtended(Harmony harmony)
        {
            Type projectileCE = AccessTools.TypeByName("CombatExtended.ProjectileCE");
            if (projectileCE == null) return;   // no Combat Extended
            MethodInfo tryCollide = AccessTools.Method(projectileCE, "TryCollideWith", new[] { typeof(Thing) });
            canCollideWith = AccessTools.Method(projectileCE, "CanCollideWith",
                new[] { typeof(Thing), typeof(float).MakeByRefType() });
            if (tryCollide == null || canCollideWith == null)
            {
                Log.Warning("[Vagrant Tweaks] Combat Extended's projectile code changed shape; ranged dodge only works " +
                    "on vanilla projectiles.");
                return;
            }
            harmony.Patch(tryCollide, prefix: new HarmonyMethod(typeof(CaduceusRangedDodge), nameof(TryCollideWith_Prefix)));
        }

        private static bool TryCollideWith_Prefix(Thing __instance, Thing thing, ref bool __result)
        {
            try
            {
                if (!(thing is Pawn p) || p.Dead) return true;
                if (DodgeChance(p) <= 0f) return true;
                Dictionary<Pawn, bool> seen = rolled.GetOrCreateValue(__instance);
                if (!seen.TryGetValue(p, out bool dodged))
                {
                    // Roll only once it would really hit the pawn.
                    object[] args = { thing, 0f };
                    if (!(bool)canCollideWith.Invoke(__instance, args)) return true;
                    dodged = Rand.Chance(DodgeChance(p));
                    seen[p] = dodged;
                    if (dodged) Dodged(p);
                }
                if (!dodged) return true;
                __result = false;
                return false;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Ranged dodge (Combat Extended) failed: " + e, ErrorIdCE);
                return true;
            }
        }
    }
}
