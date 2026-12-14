using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace VagrantTweaks
{
    /// <summary>
    /// Limbus Relic Weapons: Dihui Star's Blade's bladetrails (user, 2026-12-13; "Bladetrails follow pawns" setting).
    /// Limbus leaves a bladetrail thing (small, medium or big, at random) on the cell of whatever a rend attack hits,
    /// and sheathing the blade damages everything standing in each of its trails. With the setting on:
    ///  - a hit on a pawn leaves no trail on the ground; the pawn gets a "bladetrail" hediff instead
    ///    (Hediff_DihuiBladetrail, one entry per hit), drawn on it wherever it goes, harmless until the wielder sheathes
    ///    Dihui: then every trail on a pawn pops for the sheathe ability's bladetrail damage and penetration, with
    ///    Limbus' destroy effect. A trail also pops when its time runs out (Limbus' hoursExist, 5 hours) and when its
    ///    host dies (then it hits everything in the corpse's cell, as a ground trail would) (user, 2026-12-13: they
    ///    used to fade);
    ///  - a hit on anything else (a building) leaves the big trail.
    /// Hooks: a prefix on Verb_MeleeAttackBladetrail.SpawnBladetrail (vanilla), CombatExtendedPatches' own copy (CE), a
    /// prefix on AbilityComp_DihuiSheath.Apply (the pop) and a Pawn.DrawAt postfix (the drawing).
    /// </summary>
    [StaticConstructorOnStartup]   // holds Materials (made on first draw, on the main thread); silences the startup warning
    public static class DihuiBladetrailPatches
    {
        public static bool Available { get; private set; }
        private const int ErrorId = 0x56A61A25;
        private const float DrawSize = 1.6f;
        // At most 5 trails drawn per pawn (user, 2026-12-14; 10 at first): each one past the 5th draws the oldest one
        // again, larger, in turn (the 6th the oldest, the 7th the second oldest, ...). +30% per layer, up to 2x.
        private const int MaxDrawn = 5;
        private const float GrowthPerLayer = 0.3f;
        private const float MaxGrowth = 2f;
        private const string TexFolder = "LimbusWeapons/VFX/Bladetrail/";
        private static readonly string[] TexNames = { "trail_a", "trail_b", "trail_c", "trail_d", "trail_e" };

        internal static HediffDef hediffDef;
        internal static int trailTicks = 5 * GenDate.TicksPerHour;
        internal static EffecterDef popEffecter;
        private static ThingDef big;
        private static Type sheathPropsType;
        private static FieldInfo unsheatingField, damageField, penField, effecterRendField, soundRendField;
        private static Material[] mats;

        // Every pawn carrying trails (one hediff per pawn), so drawing a pawn is one lookup. Cleared when another game
        // is loaded (hediffs of the old one are never removed).
        private static readonly Dictionary<Pawn, Hediff_DihuiBladetrail> hosts = new Dictionary<Pawn, Hediff_DihuiBladetrail>();
        private static Game hostsGame;

        internal static void Register(Hediff_DihuiBladetrail h)
        {
            if (h?.pawn == null) return;
            if (hostsGame != Current.Game)
            {
                hosts.Clear();
                hostsGame = Current.Game;
            }
            hosts[h.pawn] = h;
        }

        internal static void Unregister(Hediff_DihuiBladetrail h)
        {
            if (h?.pawn != null && hosts.TryGetValue(h.pawn, out Hediff_DihuiBladetrail had) && had == h)
                hosts.Remove(h.pawn);
        }

        public static void Init(Harmony harmony)
        {
            Type verb = AccessTools.TypeByName("LimbusWeapons.Verb_MeleeAttackBladetrail");
            sheathPropsType = AccessTools.TypeByName("LimbusWeapons.CompProperties_DihuiSheath");
            Type sheath = AccessTools.TypeByName("LimbusWeapons.AbilityComp_DihuiSheath");
            if (verb == null || sheath == null || sheathPropsType == null) return;

            hediffDef = DefDatabase<HediffDef>.GetNamedSilentFail("VT_DihuiBladetrail");
            big = DefDatabase<ThingDef>.GetNamedSilentFail("LRW_BladetrailBig");
            unsheatingField = AccessTools.Field(sheathPropsType, "unsheating");
            damageField = AccessTools.Field(sheathPropsType, "bladetrailDamage");
            penField = AccessTools.Field(sheathPropsType, "bladetrailPen");
            effecterRendField = AccessTools.Field(sheathPropsType, "effecterRend");
            soundRendField = AccessTools.Field(sheathPropsType, "soundRend");
            MethodInfo spawn = AccessTools.DeclaredMethod(verb, "SpawnBladetrail", new[] { typeof(Thing) });
            MethodInfo apply = AccessTools.DeclaredMethod(sheath, "Apply", new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) });
            MethodInfo drawAt = AccessTools.DeclaredMethod(typeof(Pawn), "DrawAt");
            if (hediffDef == null || big == null || !LimbusBladetrails.Available || unsheatingField == null || damageField == null || penField == null || spawn == null || apply == null || drawAt == null)
            {
                Log.Warning("[Vagrant Tweaks] Dihui's bladetrail code changed shape. Bladetrails following pawns is skipped.");
                return;
            }
            ReadTrailSettings();
            ReadSheatheValues();
            spawnMethod = spawn;
            dihuiUnsheathed = DefDatabase<ThingDef>.GetNamedSilentFail("LRW_DihuiUnsheathed");

            harmony.Patch(spawn, prefix: new HarmonyMethod(typeof(DihuiBladetrailPatches), nameof(SpawnBladetrail_Prefix)));
            harmony.Patch(apply, prefix: new HarmonyMethod(typeof(DihuiBladetrailPatches), nameof(SheathApply_Prefix)));
            harmony.Patch(drawAt, postfix: new HarmonyMethod(typeof(DihuiBladetrailPatches), nameof(DrawAt_Postfix)));
            Available = true;
        }

        // Limbus' ModExtension.bladetrail: hoursExist and effecterOnDestroy (the same on every size).
        private static void ReadTrailSettings()
        {
            if (big.modExtensions == null) return;
            foreach (DefModExtension ext in big.modExtensions)
            {
                if (ext.GetType().FullName != "LimbusWeapons.ModExtension") continue;
                object settings = AccessTools.Field(ext.GetType(), "bladetrail")?.GetValue(ext);
                if (settings == null) return;
                if (AccessTools.Field(settings.GetType(), "hoursExist")?.GetValue(settings) is int hours && hours > 0)
                    trailTicks = hours * GenDate.TicksPerHour;
                popEffecter = AccessTools.Field(settings.GetType(), "effecterOnDestroy")?.GetValue(settings) as EffecterDef;
            }
        }

        // ───────────── Placing ─────────────

        /// <summary>With the setting on: a hediff trail on a pawn, the big trail on anything else. False when the
        /// setting is off (Limbus' own trail is left to spawn).</summary>
        public static bool TryPlace(Pawn caster, Thing hit)
        {
            if (!Available || !Tweaks.DihuiBladetrailsFollowPawns.Value || caster == null || hit == null) return false;
            try
            {
                if (hit is Pawn target)
                {
                    if (!target.Dead && target.health != null) AddTrail(target, caster);
                }
                else if (hit.MapHeld != null)
                    SpawnBigTrail(caster, hit);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Dihui bladetrail failed: " + e, ErrorId);
            }
            return true;
        }

        private static void AddTrail(Pawn target, Pawn caster)
        {
            var h = target.health.hediffSet.GetFirstHediffOfDef(hediffDef) as Hediff_DihuiBladetrail;
            if (h == null)
            {
                h = (Hediff_DihuiBladetrail)HediffMaker.MakeHediff(hediffDef, target);
                h.trails.Add(Hediff_DihuiBladetrail.NewTrail(caster));
                target.health.AddHediff(h);
            }
            else
                h.trails.Add(Hediff_DihuiBladetrail.NewTrail(caster));
        }

        // Limbus' SpawnBladetrail with the big trail: same per-pawn list the sheathe ability detonates.
        private static void SpawnBigTrail(Pawn caster, Thing hit) => LimbusBladetrails.Spawn(big, caster, hit);

        // Vanilla: Limbus' own SpawnBladetrail(target), called on a hit. Also spreads to the adjacent enemies, calling
        // the original again for each of them when Limbus' own trails are used.
        public static bool SpawnBladetrail_Prefix(Verb __instance, Thing target)
        {
            Pawn caster = __instance.CasterPawn;
            bool placed = TryPlace(caster, target);
            Spread(caster, target, p => spawnMethod.Invoke(__instance, new object[] { p }));
            return !placed;
        }

        // ───────────── Spreading (user, 2026-12-13) ─────────────

        private static bool spreading;
        private static readonly List<Pawn> spreadTargets = new List<Pawn>();
        private static MethodInfo spawnMethod;
        private static ThingDef dihuiUnsheathed;

        /// <summary>"Unsheathed: bladetrails on adjacent enemies": when the unsheathed Dihui leaves a trail on what it
        /// hit, every other spawned, not downed pawn hostile to the wielder in the 8 cells around the wielder gets one
        /// too (no damage: the trail pops when Dihui is sheathed). Each gets this mod's pawn trail, or, with "Bladetrails
        /// follow pawns" off, Limbus' own trail through <paramref name="limbusSpawn"/>.</summary>
        public const int MaxAdjacentTrails = 3;   // user, 2026-12-13: was every adjacent enemy

        public static void Spread(Pawn caster, Thing mainTarget, Action<Thing> limbusSpawn)
        {
            if (spreading || !Available || !Tweaks.DihuiHitsAdjacent.Value || caster?.Map == null
                || dihuiUnsheathed == null || caster.equipment?.Primary?.def != dihuiUnsheathed) return;
            spreading = true;
            try
            {
                MeleeCleavePatches.AdjacentEnemies(caster, mainTarget, MaxAdjacentTrails, spreadTargets);
                foreach (Pawn p in spreadTargets)
                    if (!TryPlace(caster, p)) limbusSpawn(p);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Dihui bladetrails on adjacent enemies failed: " + e, ErrorId);
            }
            finally
            {
                spreadTargets.Clear();
                spreading = false;
            }
        }

        // ───────────── Popping ─────────────

        public static void SheathApply_Prefix(CompAbilityEffect __instance)
        {
            try
            {
                object props = __instance.props;
                if (props == null || !sheathPropsType.IsInstanceOfType(props) || (bool)unsheatingField.GetValue(props)) return;
                Pawn caster = __instance.parent?.pawn;
                if (caster?.Map == null || hosts.Count == 0) return;

                float damage = (float)damageField.GetValue(props);
                float pen = (float)penField.GetValue(props);
                ThingDef weapon = caster.equipment?.Primary?.def;
                bool limbusTrails = LimbusHasTrails(caster);
                int popped = 0;
                foreach (Hediff_DihuiBladetrail h in new List<Hediff_DihuiBladetrail>(hosts.Values))
                {
                    Pawn victim = h.pawn;
                    if (victim == null || !victim.Spawned || victim.Map != caster.Map) continue;
                    // Taken off first: a pop can kill the host, which pops the rest (Notify_PawnDied).
                    var mine = h.trails.FindAll(t => t.caster == caster);
                    if (mine.Count == 0) continue;
                    h.trails.RemoveAll(t => t.caster == caster);
                    foreach (Hediff_DihuiBladetrail.Trail t in mine)
                    {
                        Pop(victim, t.caster, damage, pen, weapon);
                        popped++;
                    }
                    RemoveIfEmpty(h);
                }
                // Limbus plays the rend only when it had ground trails to detonate.
                if (popped > 0 && !limbusTrails)
                {
                    (soundRendField?.GetValue(props) as SoundDef)?.PlayOneShot(new TargetInfo(caster.Position, caster.Map));
                    (effecterRendField?.GetValue(props) as EffecterDef)?.SpawnMaintained(caster, caster.Map);
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Dihui bladetrail pop failed: " + e, ErrorId);
            }
        }

        /// <summary>One trail popping on its host: the flurry, then the bladetrail cut on the host, or, when the host is
        /// dead, on everything in its corpse's cell but the trail's wielder (Limbus' ground trails hit their cells).</summary>
        internal static void Pop(Pawn host, Pawn caster, float damage, float pen, ThingDef weapon)
        {
            Map map = host.MapHeld;
            if (map == null) return;
            IntVec3 cell = host.PositionHeld;
            if (host.Spawned) popEffecter?.SpawnMaintained(host, map);
            else popEffecter?.SpawnMaintained(cell, map);
            DamageDef def = cutDef ?? (cutDef = DefDatabase<DamageDef>.GetNamedSilentFail("LRW_BladetrailCut"));
            if (def == null) return;
            if (!host.Dead)
            {
                host.TakeDamage(new DamageInfo(def, damage, pen, weapon: weapon, category: DamageInfo.SourceCategory.ThingOrUnknown));
                return;
            }
            foreach (Thing t in cell.GetThingList(map).ToArray())
                if (t != caster && !t.Destroyed)
                    t.TakeDamage(new DamageInfo(def, damage, pen, weapon: weapon, category: DamageInfo.SourceCategory.ThingOrUnknown));
        }

        /// <summary>Pops a host's trails on their own (time out, host death): the sheathe ability's damage and
        /// penetration (read from Dihui's sheathe ability), the rend sound once.</summary>
        internal static void PopOnOwn(Pawn host, List<Hediff_DihuiBladetrail.Trail> trails)
        {
            if (trails.Count == 0 || host.MapHeld == null) return;
            Map map = host.MapHeld;
            IntVec3 cell = host.PositionHeld;
            foreach (Hediff_DihuiBladetrail.Trail t in trails)
                Pop(host, t.caster, ownDamage, ownPen, dihuiUnsheathed);
            ownSound?.PlayOneShot(new TargetInfo(cell, map));
        }

        internal static void RemoveIfEmpty(Hediff_DihuiBladetrail h)
        {
            if (h.trails.Count == 0 && h.pawn?.health != null && h.pawn.health.hediffSet.hediffs.Contains(h))
                h.pawn.health.RemoveHediff(h);
        }

        private static DamageDef cutDef;
        private static float ownDamage = 12f, ownPen = 0.9f;   // Limbus' sheathe values, read in Init
        private static SoundDef ownSound;

        private static void ReadSheatheValues()
        {
            foreach (AbilityDef def in DefDatabase<AbilityDef>.AllDefsListForReading)
            {
                if (def.comps == null) continue;
                foreach (AbilityCompProperties props in def.comps)
                {
                    if (!sheathPropsType.IsInstanceOfType(props) || (bool)unsheatingField.GetValue(props)) continue;
                    ownDamage = (float)damageField.GetValue(props);
                    ownPen = (float)penField.GetValue(props);
                    ownSound = soundRendField?.GetValue(props) as SoundDef;
                    return;
                }
            }
        }

        private static bool LimbusHasTrails(Pawn caster) => LimbusBladetrails.HasSpawned(caster);

        // ───────────── Drawing ─────────────

        public static void DrawAt_Postfix(Pawn __instance, Vector3 drawLoc)
        {
            if (hosts.Count == 0 || !hosts.TryGetValue(__instance, out Hediff_DihuiBladetrail h)) return;
            try
            {
                if (mats == null)
                {
                    mats = new Material[TexNames.Length];
                    for (int m = 0; m < mats.Length; m++)
                        mats[m] = MaterialPool.MatFrom(TexFolder + TexNames[m], ShaderDatabase.TransparentPostLight);
                }
                Vector3 pos = drawLoc;
                pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                List<Hediff_DihuiBladetrail.Trail> trails = h.trails;   // oldest first
                int n = trails.Count, drawn = Math.Min(n, MaxDrawn);
                for (int i = 0; i < drawn; i++)
                {
                    Hediff_DihuiBladetrail.Trail t = trails[i];
                    float size = DrawSize * Math.Min(MaxGrowth, 1f + GrowthPerLayer * ((n - 1 - i) / MaxDrawn));
                    Matrix4x4 matrix = Matrix4x4.TRS(pos, Quaternion.AngleAxis(t.angle, Vector3.up), new Vector3(size, 1f, size));
                    GenDraw.DrawMeshNowOrLater(MeshPool.plane10, matrix, mats[t.variant % mats.Length], false);
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Dihui bladetrail drawing failed: " + e, ErrorId + 1);
            }
        }
    }

    /// <summary>Dihui's bladetrails on a pawn (see DihuiBladetrailPatches): one entry per hit, harmless until its
    /// wielder sheathes; each fades after Limbus' bladetrail lifetime.</summary>
    public class Hediff_DihuiBladetrail : HediffWithComps
    {
        public class Trail : IExposable
        {
            public Pawn caster;
            public int endTick;
            public int variant;
            public float angle;

            public void ExposeData()
            {
                Scribe_References.Look(ref caster, "caster");
                Scribe_Values.Look(ref endTick, "endTick");
                Scribe_Values.Look(ref variant, "variant");
                Scribe_Values.Look(ref angle, "angle");
            }
        }

        public List<Trail> trails = new List<Trail>();

        internal static Trail NewTrail(Pawn caster) => new Trail
        {
            caster = caster,
            endTick = Find.TickManager.TicksGame + DihuiBladetrailPatches.trailTicks,
            variant = Rand.Range(0, 5),
            angle = Rand.Range(0f, 360f),
        };

        public override bool ShouldRemove => trails.Count == 0;

        public override string LabelInBrackets => trails.Count > 1 ? "x" + trails.Count : null;

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            DihuiBladetrailPatches.Register(this);
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            DihuiBladetrailPatches.Unregister(this);
        }

        // A trail whose time ran out pops (user, 2026-12-13: they used to fade).
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta)) return;
            int now = Find.TickManager.TicksGame;
            List<Trail> due = null;
            for (int i = trails.Count - 1; i >= 0; i--)
            {
                if (trails[i].endTick > now) continue;
                (due ??= new List<Trail>()).Insert(0, trails[i]);
                trails.RemoveAt(i);   // first: a pop can kill the host, which pops the rest
            }
            if (due == null) return;
            DihuiBladetrailPatches.PopOnOwn(pawn, due);
        }

        // Every trail pops when its host dies (user, 2026-12-13), on the corpse's cell.
        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit = null)
        {
            base.Notify_PawnDied(dinfo, culprit);
            if (trails.Count == 0) return;
            var all = new List<Trail>(trails);
            trails.Clear();
            DihuiBladetrailPatches.PopOnOwn(pawn, all);
            DihuiBladetrailPatches.RemoveIfEmpty(this);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref trails, "vagrantTweaks_bladetrails", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (trails == null) trails = new List<Trail>();
                trails.RemoveAll(t => t == null);
                DihuiBladetrailPatches.Register(this);
            }
        }
    }
}
