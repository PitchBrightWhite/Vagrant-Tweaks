using System.Collections.Generic;
using RimWorld;
using Verse;

namespace VagrantTweaks.Caduceus
{
    /// <summary>Caduceus' defs (1.7/Patches/Caduceus.xml), resolved by name once at startup.</summary>
    public static class CaduceusDefs
    {
        /// <summary>defName suffixes, in CaduceusMath's form index order.</summary>
        public static readonly string[] FormKeys =
            { "Hatchet", "Stiletto", "BastardSword", "Rapier", "Hammer", "Greatsword", "Lance", "Whip", "Scythe" };

        /// <summary>Names shown in the meter's tooltip ("Shape: Rapier").</summary>
        public static readonly string[] FormNames =
            { "Hatchet", "Stiletto", "Bastard sword", "Rapier", "Hammer", "Greatsword", "Lance", "Whip", "Scythe" };

        public static ThingDef Vial;
        public static readonly ThingDef[] Forms = new ThingDef[CaduceusMath.FormCount];
        public static HediffDef State, Indulgence;
        public static AbilityDef Furioso;
        public static SoundDef ShiftSound;

        private static readonly Dictionary<ThingDef, int> index = new Dictionary<ThingDef, int>();

        /// <summary>Finds every def; false (with a warning) if any is missing.</summary>
        public static bool Resolve()
        {
            Vial = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.CaduceusDef);
            State = DefDatabase<HediffDef>.GetNamedSilentFail("VT_CaduceusState");
            Indulgence = DefDatabase<HediffDef>.GetNamedSilentFail("VT_IndulgenceInThePrescripts");
            Furioso = DefDatabase<AbilityDef>.GetNamedSilentFail("VT_FuriosoReplica");
            ShiftSound = DefDatabase<SoundDef>.GetNamedSilentFail("VT_CaduceusShift");   // optional
            bool ok = Vial != null && State != null && Indulgence != null && Furioso != null;
            index.Clear();
            if (Vial != null) index[Vial] = CaduceusMath.VialIndex;
            for (int i = 0; i < Forms.Length; i++)
            {
                Forms[i] = DefDatabase<ThingDef>.GetNamedSilentFail("VT_Caduceus_" + FormKeys[i]);
                if (Forms[i] == null) ok = false;
                else index[Forms[i]] = i;
            }
            if (!ok) Log.Warning("[Vagrant Tweaks] Some of Caduceus' defs are missing; Caduceus' shifting is skipped.");
            return ok;
        }

        /// <summary>0-8 for a form, 9 (CaduceusMath.VialIndex) for the vial, -1 for anything else.</summary>
        public static int IndexOf(ThingDef def) => def != null && index.TryGetValue(def, out int i) ? i : -1;

        public static bool IsForm(ThingDef def)
        {
            int i = IndexOf(def);
            return i >= 0 && i < CaduceusMath.FormCount;
        }

        public static bool IsVial(ThingDef def) => def != null && def == Vial;

        public static bool IsCaduceus(ThingDef def) => IndexOf(def) >= 0;
    }
}
