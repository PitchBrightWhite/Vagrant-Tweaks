using System;
using System.Collections.Generic;
using Verse;

namespace VagrantTweaks
{
    /// <summary>Small helpers for soft dependencies: types of other mods known only at runtime.</summary>
    internal static class SoftDependencyUtil
    {
        /// <summary>The thing's first comp of a type found by name at runtime, or null.</summary>
        public static ThingComp CompOf(Thing thing, Type type)
        {
            if (type == null || !(thing is ThingWithComps twc)) return null;
            List<ThingComp> comps = twc.AllComps;
            if (comps == null) return null;
            for (int i = 0; i < comps.Count; i++)
                if (type.IsInstanceOfType(comps[i])) return comps[i];
            return null;
        }
    }
}
