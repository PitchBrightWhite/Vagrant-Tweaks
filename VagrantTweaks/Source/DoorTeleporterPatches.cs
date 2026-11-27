using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Vanilla Expanded Framework door teleporters (VPE skipdoors and other VEF portals): flickering buttons fix (always on).
    ///
    /// VEF.Buildings.DoorTeleporter.RecacheBackground redraws the portal's swirling background every tick with two
    /// Graphics.Blit calls into its own render textures. Blit makes its destination the active render texture (Unity and
    /// Waylith both do), and VEF never switches it back. Later that frame, the UI draws while a render texture is still
    /// active: Waylith's Graphics.DrawTexture (used for anything drawn with a material, such as greyed-out buttons and some
    /// ability icons) then draws into that texture instead of the screen ("DrawTexture ... Stub!" in the log when it can't).
    /// Frames with a game tick lose those buttons and frames without one show them, so a selected pawn's buttons flicker
    /// as long as a portal exists. (GUI.DrawTexture ignores the active render texture, so plain UI is unaffected.)
    ///
    /// Fix: a prefix remembers the active render texture and a finalizer puts it back after RecacheBackground.
    /// </summary>
    public static class DoorTeleporterPatches
    {
        public static bool Present { get; private set; }
        public static bool Available { get; private set; }

        public static void Init(Harmony harmony)
        {
            Type doorType = AccessTools.TypeByName("VEF.Buildings.DoorTeleporter");
            if (doorType == null) return;
            Present = true;

            MethodInfo recache = AccessTools.DeclaredMethod(doorType, "RecacheBackground");
            if (recache == null)
            {
                Log.Warning("[Vagrant Tweaks] VEF DoorTeleporter changed. Door teleporter render target fix skipped.");
                return;
            }
            harmony.Patch(recache,
                prefix: new HarmonyMethod(typeof(DoorTeleporterPatches), nameof(RecacheBackground_Prefix)),
                finalizer: new HarmonyMethod(typeof(DoorTeleporterPatches), nameof(RecacheBackground_Finalizer)));
            Available = true;
        }

        public static void RecacheBackground_Prefix(out RenderTexture __state)
        {
            __state = RenderTexture.active;
        }

        public static void RecacheBackground_Finalizer(RenderTexture __state)
        {
            if (RenderTexture.active != __state) RenderTexture.active = __state;
        }
    }
}
