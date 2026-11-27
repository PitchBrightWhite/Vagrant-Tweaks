using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Vagrant Tweaks - Additions: the Bioticor mechanoid (1.7/Defs/Bioticor/Bioticor.xml). The defs do most of it
    /// (work types, skill level 12 in race.mechFixedSkillLevel); this covers what XML can't:
    ///  - Skill 12 in Medicine and Intellectual stats. Mechs have no skill tracker, so StatWorker applies a stat's
    ///    flat noSkillFactor / noSkillOffset (1 / 0 for every medical and research stat, about skill 8) instead of
    ///    its skill needs. A transpiler routes both reads through NoSkillFactor / NoSkillOffset, which for the
    ///    Bioticor return the skill needs' value at its fixed skill level, when every skill the stat uses is Medicine
    ///    or Intellectual and each need is a vanilla SkillNeed (BaseBonus, Direct, Curve). Covers the value and its
    ///    explanation (tend quality/speed, surgery success, operation speed, research speed, ...).
    ///  - Research-type jobs. No vanilla mech does them, and their code assumes the pawn has skills. The research
    ///    bench, scanners (JobDriver_OperateScanner), xenogerms (JobDriver_CreateXenogerm), studying
    ///    (JobDriver_StudyInteract, CompStudiable.Study) and hacking (JobDriver_Hack, CompHackable) call
    ///    pawn.skills.Learn and read pawn.skills.GetSkill(skill).Level with no null check, which throws for a pawn
    ///    without skills. A transpiler on those types (and their closures/iterators) makes both null-safe: Learn is
    ///    skipped and the level read gives the Bioticor's fixed skill level (no change for pawns with skills).
    ///    HackUtility.IsCapableOfHacking refuses any pawn without skills; a postfix lets the Bioticor through on the
    ///    same remaining rules (not subhuman, Intellectual work allowed, can manipulate). Vanilla also flags every
    ///    research work giver but hacking canBeDoneByMechs = false (and VGE flags its scanner cluster's), which
    ///    JobGiver_Work.PawnCanUseWorkGiver checks; for the Bioticor on an allowed work giver that flag is set true
    ///    for the duration of the check (prefix, restored by a finalizer). Allowed work givers: research bench,
    ///    scanners (vanilla and VGE's scanner cluster), xenogerms, studying, hacking, and VGE's gravdata collection
    ///    at the gravtech console (VanillaGravshipExpanded.JobDriver_CollectGravdata gets the same transpiler; its
    ///    VGE_GravshipResearch stat is Intellectual-based, so the skill-12 stat fix covers it). Research-type work
    ///    givers from other mods weren't checked, so the Bioticor skips them (postfix on the same method).
    ///    Known gap: with several pawns selected, the right-click "hack" order on an Odyssey hackable with a skill
    ///    prerequisite leaves the Bioticor out (vanilla's skills?. check); its work giver and single-pawn orders work.
    /// Doctoring (including Anomaly's surgical inspection, a surgery bill), hauling and cleaning are already done by
    /// vanilla mechs (paramedic, lifter, cleansweeper), and Vanilla Genetics Expanded's genetics jobs never touch
    /// skills (Alpha Mechs' geneticor did them as is).
    /// </summary>
    public static class BioticorPatches
    {
        /// <summary>The Bioticor's defs are loaded (its toggle is on and Biotech is active).</summary>
        public static bool Present { get; private set; }
        public static bool Available { get; private set; }

        private static ThingDef bioticor;

        private static readonly AccessTools.FieldRef<SkillNeed_BaseBonus, float> baseValueRef =
            AccessTools.FieldRefAccess<SkillNeed_BaseBonus, float>("baseValue");
        private static readonly AccessTools.FieldRef<SkillNeed_BaseBonus, float> bonusPerLevelRef =
            AccessTools.FieldRefAccess<SkillNeed_BaseBonus, float>("bonusPerLevel");

        // Per stat: the value at the Bioticor's skill level, or null when the stat keeps its no-skill value.
        private static readonly Dictionary<StatDef, float?> factorCache = new Dictionary<StatDef, float?>();
        private static readonly Dictionary<StatDef, float?> offsetCache = new Dictionary<StatDef, float?>();

        private static FieldInfo noSkillFactorField;
        private static FieldInfo noSkillOffsetField;
        private static MethodInfo learnMethod;
        private static MethodInfo getSkillMethod;
        private static MethodInfo levelGetter;
        private static int statReads;
        private static int skillCalls;

        // Code that assumes the pawn has skills, on the jobs the Bioticor may take (nested closures/iterators included).
        private static readonly List<Type> SkillUsers = new List<Type>
        {
            typeof(JobDriver_Research), typeof(JobDriver_OperateScanner), typeof(JobDriver_CreateXenogerm),
            typeof(JobDriver_StudyInteract), typeof(JobDriver_Hack), typeof(CompStudiable), typeof(CompHackable),
        };

        // Research-type work givers the Bioticor may use: research bench, scanners, xenogerms, studying, hacking.
        private static readonly HashSet<Type> AllowedResearchGivers = new HashSet<Type>
        {
            typeof(WorkGiver_Researcher), typeof(WorkGiver_OperateScanner), typeof(WorkGiver_CreateXenogerm),
            typeof(WorkGiver_StudyInteract), typeof(WorkGiver_Hack),
        };

        // Vanilla Gravship Expanded's gravdata collection at the gravtech console (soft dependency).
        private const string VgeGravdataGiver = "VanillaGravshipExpanded.WorkGiver_CollectGravdata";
        private const string VgeGravdataDriver = "VanillaGravshipExpanded.JobDriver_CollectGravdata";

        public static void Init(Harmony harmony)
        {
            bioticor = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.BioticorDef);
            if (bioticor == null) return;
            Present = true;

            Type vgeGiver = AccessTools.TypeByName(VgeGravdataGiver);
            Type vgeDriver = AccessTools.TypeByName(VgeGravdataDriver);
            if (vgeGiver != null && vgeDriver != null)
            {
                AllowedResearchGivers.Add(vgeGiver);
                SkillUsers.Add(vgeDriver);
            }

            noSkillFactorField = AccessTools.Field(typeof(StatDef), nameof(StatDef.noSkillFactor));
            noSkillOffsetField = AccessTools.Field(typeof(StatDef), nameof(StatDef.noSkillOffset));
            learnMethod = AccessTools.Method(typeof(Pawn_SkillTracker), nameof(Pawn_SkillTracker.Learn),
                new[] { typeof(SkillDef), typeof(float), typeof(bool), typeof(bool) });
            var getValue = AccessTools.DeclaredMethod(typeof(StatWorker), nameof(StatWorker.GetValueUnfinalized));
            var explain = AccessTools.DeclaredMethod(typeof(StatWorker), nameof(StatWorker.GetExplanationUnfinalized));
            getSkillMethod = AccessTools.Method(typeof(Pawn_SkillTracker), nameof(Pawn_SkillTracker.GetSkill), new[] { typeof(SkillDef) });
            levelGetter = AccessTools.PropertyGetter(typeof(SkillRecord), nameof(SkillRecord.Level));
            var canUse = AccessTools.DeclaredMethod(typeof(JobGiver_Work), "PawnCanUseWorkGiver");
            var canHack = AccessTools.DeclaredMethod(typeof(HackUtility), nameof(HackUtility.IsCapableOfHacking));
            List<MethodInfo> skillUsers = learnMethod == null || getSkillMethod == null
                ? new List<MethodInfo>()
                : MethodsCalling(SkillUsers.ToArray(), learnMethod, getSkillMethod);
            if (noSkillFactorField == null || noSkillOffsetField == null || learnMethod == null || getSkillMethod == null ||
                levelGetter == null || getValue == null || explain == null || canUse == null || canHack == null ||
                skillUsers.Count == 0)
            {
                Log.Warning("[Vagrant Tweaks] The game's stat, work or research code changed. Bioticor skill and research fixes skipped.");
                return;
            }

            var statTranspiler = new HarmonyMethod(typeof(BioticorPatches), nameof(Stat_Transpiler));
            harmony.Patch(getValue, transpiler: statTranspiler);
            if (statReads < 2)
            {
                harmony.Unpatch(getValue, HarmonyPatchType.Transpiler, harmony.Id);
                Log.Warning("[Vagrant Tweaks] StatWorker changed. Bioticor skill and research fixes skipped.");
                return;
            }
            harmony.Patch(explain, transpiler: statTranspiler);
            var skillTranspiler = new HarmonyMethod(typeof(BioticorPatches), nameof(Skills_Transpiler));
            foreach (MethodInfo m in skillUsers) harmony.Patch(m, transpiler: skillTranspiler);
            if (skillCalls == 0)
                Log.Warning("[Vagrant Tweaks] The research-type jobs changed. Bioticors may fail at them.");
            harmony.Patch(canUse,
                prefix: new HarmonyMethod(typeof(BioticorPatches), nameof(PawnCanUseWorkGiver_Prefix)),
                postfix: new HarmonyMethod(typeof(BioticorPatches), nameof(PawnCanUseWorkGiver_Postfix)),
                finalizer: new HarmonyMethod(typeof(BioticorPatches), nameof(PawnCanUseWorkGiver_Finalizer)));
            harmony.Patch(canHack, postfix: new HarmonyMethod(typeof(BioticorPatches), nameof(IsCapableOfHacking_Postfix)));
            Available = true;
        }

        /// <summary>Methods declared in these types or their nested types (closures, iterators) whose body calls a target.</summary>
        private static List<MethodInfo> MethodsCalling(Type[] roots, params MethodInfo[] targets)
        {
            var found = new List<MethodInfo>();
            var types = new List<Type>(roots);
            for (int i = 0; i < types.Count; i++)
                types.AddRange(types[i].GetNestedTypes(AccessTools.all));
            foreach (Type t in types)
            {
                foreach (MethodInfo m in AccessTools.GetDeclaredMethods(t))
                {
                    if (m.IsAbstract || m.ContainsGenericParameters) continue;
                    try
                    {
                        if (PatchProcessor.ReadMethodBody(m).Any(op => op.Value is MethodInfo called && targets.Contains(called)))
                            found.Add(m);
                    }
                    catch (Exception) { /* no readable body */ }
                }
            }
            return found;
        }

        // ── Stats ──

        public static IEnumerable<CodeInstruction> Stat_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (CodeInstruction ins in instructions)
            {
                bool factor = ins.LoadsField(noSkillFactorField);
                if (factor || ins.LoadsField(noSkillOffsetField))
                {
                    // [StatDef] -> ldarg.1 (StatRequest req) -> call NoSkillX(StatDef, StatRequest) -> [float]
                    var req = new CodeInstruction(OpCodes.Ldarg_1);
                    ins.MoveLabelsTo(req);
                    ins.MoveBlocksTo(req);
                    yield return req;
                    yield return new CodeInstruction(OpCodes.Call,
                        AccessTools.Method(typeof(BioticorPatches), factor ? nameof(NoSkillFactor) : nameof(NoSkillOffset)));
                    statReads++;
                    continue;
                }
                yield return ins;
            }
        }

        public static float NoSkillFactor(StatDef stat, StatRequest req)
        {
            if (req.Thing is Pawn pawn && pawn.def == bioticor)
            {
                float? v = AtSkillLevel(stat, stat.skillNeedFactors, factorCache, product: true);
                if (v.HasValue) return v.Value;
            }
            return stat.noSkillFactor;
        }

        public static float NoSkillOffset(StatDef stat, StatRequest req)
        {
            if (req.Thing is Pawn pawn && pawn.def == bioticor)
            {
                float? v = AtSkillLevel(stat, stat.skillNeedOffsets, offsetCache, product: false);
                if (v.HasValue) return v.Value;
            }
            return stat.noSkillOffset;
        }

        private static float? AtSkillLevel(StatDef stat, List<SkillNeed> needs, Dictionary<StatDef, float?> cache, bool product)
        {
            lock (cache)
            {
                if (cache.TryGetValue(stat, out float? cached)) return cached;
                float? v = null;
                try
                {
                    v = Compute(needs, bioticor.race.mechFixedSkillLevel, product);
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("[Vagrant Tweaks] Bioticor skill fix failed for " + stat + ": " + e, 0x56A61A0B);
                }
                cache[stat] = v;
                return v;
            }
        }

        private static float? Compute(List<SkillNeed> needs, int level, bool product)
        {
            if (needs.NullOrEmpty()) return null;
            float result = product ? 1f : 0f;
            foreach (SkillNeed need in needs)
            {
                if (need.skill != SkillDefOf.Medicine && need.skill != SkillDefOf.Intellectual) return null;
                float? v = ValueAtLevel(need, level);
                if (!v.HasValue) return null;
                result = product ? result * v.Value : result + v.Value;
            }
            return result;
        }

        /// <summary>What the need's ValueFor returns for a pawn at this skill level; null for other SkillNeed types.</summary>
        private static float? ValueAtLevel(SkillNeed need, int level)
        {
            Type t = need.GetType();
            if (t == typeof(SkillNeed_BaseBonus))
            {
                var b = (SkillNeed_BaseBonus)need;
                return baseValueRef(b) + bonusPerLevelRef(b) * level;
            }
            if (t == typeof(SkillNeed_Direct))
            {
                List<float> values = ((SkillNeed_Direct)need).valuesPerLevel;
                if (values.NullOrEmpty()) return 1f;
                return values[Math.Min(level, values.Count - 1)];
            }
            if (t == typeof(SkillNeed_Curve))
                return ((SkillNeed_Curve)need).curve.Evaluate(level);
            return null;
        }

        // ── Research-type jobs ──

        /// <summary>
        /// tracker.Learn(...) becomes SafeLearn(tracker, ...), and tracker.GetSkill(def).Level becomes
        /// SafeSkillLevel(tracker, def). Same stack in and out, so nothing around the calls changes.
        /// </summary>
        public static IEnumerable<CodeInstruction> Skills_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = instructions.ToList();
            for (int i = 0; i < code.Count; i++)
            {
                CodeInstruction ins = code[i];
                if (ins.Calls(learnMethod))
                {
                    ins.opcode = OpCodes.Call;
                    ins.operand = AccessTools.Method(typeof(BioticorPatches), nameof(SafeLearn));
                    skillCalls++;
                }
                else if (ins.Calls(getSkillMethod) && i + 1 < code.Count && code[i + 1].Calls(levelGetter) &&
                         code[i + 1].labels.Count == 0 && code[i + 1].blocks.Count == 0)
                {
                    ins.opcode = OpCodes.Call;
                    ins.operand = AccessTools.Method(typeof(BioticorPatches), nameof(SafeSkillLevel));
                    code.RemoveAt(i + 1);
                    skillCalls++;
                }
            }
            return code;
        }

        /// <summary>Same stack as Pawn_SkillTracker.Learn (the tracker becomes the first argument), skipped when null.</summary>
        public static void SafeLearn(Pawn_SkillTracker skills, SkillDef sDef, float xp, bool direct, bool ignoreLearnRate)
        {
            skills?.Learn(sDef, xp, direct, ignoreLearnRate);
        }

        /// <summary>
        /// skills.GetSkill(def).Level, or the Bioticor's fixed skill level when the pawn has no skills (only the
        /// Bioticor gets past the work giver and hacking checks into this code without them).
        /// </summary>
        public static int SafeSkillLevel(Pawn_SkillTracker skills, SkillDef def)
        {
            return skills != null ? skills.GetSkill(def).Level : bioticor.race.mechFixedSkillLevel;
        }

        private static bool IsAllowedResearchGiver(WorkGiver giver) =>
            giver.def.workType == WorkTypeDefOf.Research && AllowedResearchGivers.Contains(giver.GetType());

        // Vanilla rejects mechs on work givers flagged canBeDoneByMechs = false, which is every vanilla research work
        // giver but hacking. For the Bioticor on an allowed one the flag is lifted for this one check.
        public static void PawnCanUseWorkGiver_Prefix(Pawn pawn, WorkGiver giver, out bool __state)
        {
            __state = false;
            if (pawn?.def != bioticor || giver?.def == null || giver.def.canBeDoneByMechs || !IsAllowedResearchGiver(giver))
                return;
            giver.def.canBeDoneByMechs = true;
            __state = true;
        }

        public static void PawnCanUseWorkGiver_Finalizer(WorkGiver giver, bool __state)
        {
            if (__state) giver.def.canBeDoneByMechs = false;
        }

        public static void PawnCanUseWorkGiver_Postfix(Pawn pawn, WorkGiver giver, ref bool __result)
        {
            if (!__result || pawn.def != bioticor) return;
            if (giver.def.workType == WorkTypeDefOf.Research && !IsAllowedResearchGiver(giver))
                __result = false;
        }

        // Vanilla refuses any pawn without skills; the Bioticor passes on the remaining rules (none read skills).
        public static void IsCapableOfHacking_Postfix(Pawn pawn, ref bool __result)
        {
            if (__result || pawn == null || pawn.def != bioticor || pawn.skills != null) return;
            try
            {
                __result = !pawn.IsSubhuman && !StatDefOf.HackingSpeed.Worker.IsDisabledFor(pawn) &&
                           !pawn.WorkTagIsDisabled(WorkTags.Intellectual) &&
                           pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Bioticor hacking check failed: " + e, 0x56A61A0B);
            }
        }
    }
}
