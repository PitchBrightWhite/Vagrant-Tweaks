using System.Xml;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// XML patch operation that branches on a Vagrant Tweaks toggle, like PatchOperationFindMod branches on a mod:
    /// <c>&lt;tweak&gt;</c> is a BoolTweak key, <c>&lt;match&gt;</c> runs when it is on and <c>&lt;nomatch&gt;</c> when it is
    /// off. Patches run after the mod classes are created, so the saved settings are already loaded; a change in the
    /// settings window only takes effect on the next start.
    /// </summary>
    public class PatchOperationTweakEnabled : PatchOperation
    {
#pragma warning disable CS0649 // set from the patch XML
        private string tweak;
        private PatchOperation match;
        private PatchOperation nomatch;
#pragma warning restore CS0649

        protected override bool ApplyWorker(XmlDocument xml)
        {
            BoolTweak t = Tweaks.FindBool(tweak);
            if (t == null)
            {
                Log.Error("[Vagrant Tweaks] Patch refers to an unknown setting: " + tweak);
                return false;
            }
            bool on = VagrantTweaksMod.Settings != null ? VagrantTweaksMod.Settings.Get(t) : t.Default;
            PatchOperation next = on ? match : nomatch;
            return next == null || next.Apply(xml);
        }

        public override string ToString() => base.ToString() + "(" + tweak + ")";
    }
}
