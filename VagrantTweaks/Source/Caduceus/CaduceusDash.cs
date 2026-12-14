using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace VagrantTweaks.Caduceus
{
    /// <summary>
    /// Furioso replica's dash (user, 2026-12-12: the bearer should look like it goes from A to B very quickly, not
    /// vanish and reappear). The bearer is moved to its new cell at once (Hediff_CaduceusState.DashTo); for the next
    /// few ticks a Pawn_DrawTracker.DrawPos postfix draws it sliding there from where it was drawn, eased so it
    /// starts fast and lands softly. Its strikes land when the dash ends. Only the drawing changes: the pawn is at its
    /// new cell for everything else. Not saved (a dash lasts a quarter second at most).
    /// </summary>
    public static class CaduceusDash
    {
        private class Dash
        {
            public Vector3 from;
            public int startTick, ticks, lastFrame = -1;
            public float shown;   // how far the drawing has got, in ticks (smooth between ticks, never ahead of them)
        }

        private static readonly Dictionary<Pawn, Dash> active = new Dictionary<Pawn, Dash>();
        private static AccessTools.FieldRef<Pawn_DrawTracker, Pawn> trackerPawn;

        public static void Init(Harmony harmony)
        {
            MethodInfo drawPos = AccessTools.PropertyGetter(typeof(Pawn_DrawTracker), nameof(Pawn_DrawTracker.DrawPos));
            if (drawPos == null || AccessTools.Field(typeof(Pawn_DrawTracker), "pawn") == null)
            {
                Log.Warning("[Vagrant Tweaks] RimWorld's pawn drawing changed shape; Furioso replica's bearer skips instead of dashing.");
                return;
            }
            trackerPawn = AccessTools.FieldRefAccess<Pawn_DrawTracker, Pawn>("pawn");
            harmony.Patch(drawPos, postfix: new HarmonyMethod(typeof(CaduceusDash), nameof(DrawPos_Postfix)));
        }

        /// <summary>Draws the pawn sliding from 'from' to its (new) position over the next 'ticks' ticks.</summary>
        public static void Begin(Pawn p, Vector3 from, int ticks)
        {
            if (p == null) return;
            if (ticks <= 0 || trackerPawn == null)
            {
                active.Remove(p);
                return;
            }
            active[p] = new Dash { from = from, startTick = GenTicks.TicksGame, ticks = ticks };
        }

        public static void End(Pawn p)
        {
            if (p != null) active.Remove(p);
        }

        /// <summary>Every frame (Game.UpdatePlay postfix): forgets dashes that are over or whose pawn is gone (a pawn
        /// off screen isn't drawn, so the drawing hook can't clear it; a new game starts with none).</summary>
        public static void Prune()
        {
            if (active.Count == 0) return;
            int now = GenTicks.TicksGame;
            List<Pawn> done = null;
            foreach (KeyValuePair<Pawn, Dash> kv in active)
            {
                int elapsed = now - kv.Value.startTick;
                if (!kv.Key.Spawned || elapsed >= kv.Value.ticks || elapsed < 0) (done ??= new List<Pawn>()).Add(kv.Key);
            }
            if (done != null) foreach (Pawn p in done) active.Remove(p);
        }

        private static void DrawPos_Postfix(Pawn_DrawTracker __instance, ref Vector3 __result)
        {
            if (active.Count == 0) return;
            try
            {
                Pawn p = trackerPawn(__instance);
                if (p == null || !active.TryGetValue(p, out Dash d)) return;
                int elapsed = GenTicks.TicksGame - d.startTick;
                if (elapsed >= d.ticks || elapsed < 0 || !p.Spawned)
                {
                    active.Remove(p);
                    return;
                }
                if (d.lastFrame != RealTime.frameCount)
                {
                    d.lastFrame = RealTime.frameCount;
                    d.shown += RealTime.deltaTime * 60f * Find.TickManager.TickRateMultiplier;
                    d.shown = Mathf.Clamp(d.shown, elapsed, elapsed + 1);
                }
                float k = CaduceusMath.DashEase(d.shown / d.ticks);
                __result = new Vector3(Mathf.Lerp(d.from.x, __result.x, k), __result.y, Mathf.Lerp(d.from.z, __result.z, k));
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Furioso replica's dash drawing failed: " + e, 0x56A61A1D);
            }
        }
    }
}
