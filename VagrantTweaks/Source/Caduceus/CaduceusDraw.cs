using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace VagrantTweaks.Caduceus
{
    /// <summary>
    /// Draws Caduceus in the bearer's hands with the user's poses (CaduceusMath.PoseFor, from the pose tool), carried
    /// and while attacking alike (user: "keep my poses"): the texture centre at the pawn's draw position plus the pose
    /// offset, rotated clockwise by the pose angle, flipped when mirrored, at the art's full canvas size. West is East
    /// mirrored; facing north the pawn renderer's altitude keeps it behind the body.
    /// A prefix on PawnRenderUtility.DrawEquipmentAndApparelExtras draws it whenever the game would show the weapon,
    /// and marks it so a prefix on DrawEquipmentAiming skips the game's own draw of it (vanilla and Combat Extended's
    /// replacement draw call, which lives inside that method).
    /// </summary>
    [StaticConstructorOnStartup]
    public static class CaduceusDraw
    {
        private static readonly Material[] mats = new Material[CaduceusMath.FormCount + 1];

        [ThreadStatic] private static Thing suppressed;

        public static void Init(Harmony harmony)
        {
            for (int i = 0; i < CaduceusMath.FormCount; i++)
                mats[i] = MaterialPool.MatFrom("VagrantTweaks/Caduceus/" + CaduceusDefs.FormKeys[i], ShaderDatabase.Cutout);
            mats[CaduceusMath.VialIndex] = MaterialPool.MatFrom("VagrantTweaks/Caduceus/Vial", ShaderDatabase.Cutout);

            var extras = AccessTools.Method(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAndApparelExtras));
            var aiming = AccessTools.Method(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAiming));
            if (extras == null || aiming == null)
            {
                Log.Warning("[Vagrant Tweaks] RimWorld's weapon drawing changed shape; Caduceus is drawn the vanilla way.");
                return;
            }
            harmony.Patch(extras, prefix: new HarmonyMethod(typeof(CaduceusDraw), nameof(Extras_Prefix)) { priority = Priority.First },
                finalizer: new HarmonyMethod(typeof(CaduceusDraw), nameof(Extras_Finalizer)));
            harmony.Patch(aiming, prefix: new HarmonyMethod(typeof(CaduceusDraw), nameof(Aiming_Prefix)) { priority = Priority.First });
        }

        private static void Extras_Prefix(Pawn pawn, Vector3 drawPos, Rot4 facing, PawnRenderFlags flags)
        {
            suppressed = null;
            try
            {
                ThingWithComps eq = pawn?.equipment?.Primary;
                int index = CaduceusDefs.IndexOf(eq?.def);
                if (index < 0 || !WouldShowWeapon(pawn, flags)) return;
                suppressed = eq;
                Draw(index, drawPos, facing);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Caduceus drawing failed: " + e, 0x56A61A1B);
            }
        }

        private static Exception Extras_Finalizer(Exception __exception)
        {
            suppressed = null;
            return __exception;
        }

        private static bool Aiming_Prefix(Thing eq) => eq == null || eq != suppressed;

        /// <summary>The game's own test in DrawEquipmentAndApparelExtras: aiming at something, or carried openly.</summary>
        private static bool WouldShowWeapon(Pawn pawn, PawnRenderFlags flags)
        {
            Job job = pawn.CurJob;
            if (job == null || job.def == null || job.def.neverShowWeapon) return false;
            if (!flags.HasFlag(PawnRenderFlags.NeverAimWeapon) && pawn.stances?.curStance is Stance_Busy busy &&
                !busy.neverAimWeapon && busy.focusTarg.IsValid)
                return true;
            return PawnRenderUtility.CarryWeaponOpenly(pawn);
        }

        private static void Draw(int index, Vector3 drawPos, Rot4 facing)
        {
            CaduceusMath.Pose pose = CaduceusMath.PoseFor(index, facing.AsInt);
            (float w, float h) = CaduceusMath.DrawSize(index);
            var pos = new Vector3(drawPos.x + pose.X, drawPos.y, drawPos.z + pose.Z);
            Mesh mesh = pose.Mirror ? MeshPool.plane10Flip : MeshPool.plane10;
            Matrix4x4 matrix = Matrix4x4.TRS(pos, Quaternion.AngleAxis(pose.Angle, Vector3.up), new Vector3(w, 1f, h));
            GenDraw.DrawMeshNowOrLater(mesh, matrix, mats[index], false);
        }
    }
}
