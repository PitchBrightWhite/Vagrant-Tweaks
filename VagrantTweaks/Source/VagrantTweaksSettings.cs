using System.Collections.Generic;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Stores only the values the player has edited; anything missing falls back to the tweak's default.
    /// This keeps saved settings forward-compatible when tweaks are added or defaults change.
    /// </summary>
    public class VagrantTweaksSettings : ModSettings
    {
        private Dictionary<string, float> values = new Dictionary<string, float>();

        public float Get(FloatTweak t) => values.TryGetValue(t.Key, out float v) ? v : t.Default;

        public void Set(FloatTweak t, float v)
        {
            if (v == t.Default) values.Remove(t.Key);
            else values[t.Key] = v;
        }

        public bool Get(BoolTweak t) => values.TryGetValue(t.Key, out float v) ? v > 0.5f : t.Default;

        public void Set(BoolTweak t, bool v)
        {
            if (v == t.Default) values.Remove(t.Key);
            else values[t.Key] = v ? 1f : 0f;
        }

        /// <summary>True when the player has changed this tweak from its default.</summary>
        public bool IsChanged(string key) => values.ContainsKey(key);

        // Settings-window sections the player collapsed (UI state only). The ids are saved: never rename one.
        private List<string> collapsedSections = new List<string>();

        public bool IsCollapsed(string section) => collapsedSections.Contains(section);

        public void SetCollapsed(string section, bool collapsed)
        {
            if (!collapsed) collapsedSections.Remove(section);
            else if (!collapsedSections.Contains(section)) collapsedSections.Add(section);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref values, "values", LookMode.Value, LookMode.Value);
            if (values == null) values = new Dictionary<string, float>();
            Scribe_Collections.Look(ref collapsedSections, "collapsedSections", LookMode.Value);
            if (collapsedSections == null) collapsedSections = new List<string>();
        }
    }
}
