using RimWorld;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Vanilla Gravship Expanded - Chapter 2: hellpod capacity. The hellpod (VGE_Warpod_Hellpod) is a transporter
    /// whose CompProperties_Transporter.massCapacity is 150. The game reads it live through Props
    /// (CompTransporter.MassCapacity: the load dialog, the "Mass: x / y kg" inspect line, the over-capacity launch
    /// check), and VGE2 only checks it is above 0 to tell the hellpod from the explosive warpods. So the props value is
    /// set to original x multiplier. No Harmony patch.
    /// </summary>
    public static class HellpodPatches
    {
        public static bool Available { get; private set; }

        private static CompProperties_Transporter props;
        private static float originalCapacity;

        public static void Init()
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.HellpodDef);
            if (def == null) return;
            props = def.GetCompProperties<CompProperties_Transporter>();
            if (props == null || props.massCapacity <= 0f)
            {
                Log.Warning("[Vagrant Tweaks] Vanilla Gravship Expanded - Chapter 2's hellpod changed shape; the capacity multiplier is skipped.");
                return;
            }
            originalCapacity = props.massCapacity;
            Available = true;
        }

        public static void ApplySettings()
        {
            if (!Available) return;
            float mult = Mathf.Clamp(Tweaks.HellpodCapacityMultiplier.Value, Tweaks.HellpodCapacityMultiplier.Min,
                Tweaks.HellpodCapacityMultiplier.Max);
            props.massCapacity = originalCapacity * mult;
        }
    }
}
