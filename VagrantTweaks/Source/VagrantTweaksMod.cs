using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace VagrantTweaks
{
    [StaticConstructorOnStartup]
    internal static class VagrantTweaksTex
    {
        public static readonly Texture2D ResetField = ContentFinder<Texture2D>.Get("VagrantTweaks/UI/ResetField");
    }

    public class VagrantTweaksMod : Mod
    {
        public static VagrantTweaksSettings Settings;

        private static readonly Dictionary<string, string> buffers = new Dictionary<string, string>();
        private static readonly HashSet<string> expanded = new HashSet<string>();
        private static float rightEdge;
        private Vector2 scroll;
        private float viewHeight = 1200f;

        private const float Indent = 18f;

        public VagrantTweaksMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<VagrantTweaksSettings>();
        }

        public override string SettingsCategory() => "Vagrant Tweaks";

        public override void WriteSettings()
        {
            base.WriteSettings();
            // Re-apply so edits take effect immediately, without a restart.
            VagrantTweaksStartup.ApplyAll();
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var outRect = new Rect(inRect.x, inRect.y, inRect.width, inRect.height);
            var viewRect = new Rect(0f, 0f, inRect.width - 20f, viewHeight);
            // Listing.Indent only shifts curX, so indented rows would overhang the scroll bar. Every row's
            // field/checkbox is pinned to this edge instead.
            rightEdge = viewRect.xMax - 8f;

            Widgets.BeginScrollView(outRect, ref scroll, viewRect);
            // maxOneColumn: without it, rows past viewRect's bottom wrap into an off-screen second column and
            // CurHeight resets, so viewHeight shrinks every frame until only the first few rows are visible.
            var l = new Listing_Standard { maxOneColumn = true };
            l.Begin(viewRect);

            DrawLimbus(l);
            l.Gap(24f);
            DrawGravshipChapter1(l);
            l.Gap(24f);
            DrawGravshipChapter2(l);
            l.Gap(24f);
            DrawStorage(l);
            l.Gap(24f);
            DrawVoidUniverse(l);
            l.Gap(24f);
            DrawSkipdoorPathing(l);
            l.Gap(24f);
            DrawVanillaExpandedFramework(l);
            l.Gap(24f);
            DrawPlayableApocriton(l);
            l.Gap(24f);
            DrawAdditions(l);

            viewHeight = l.CurHeight + 40f;
            l.End();
            Widgets.EndScrollView();
        }

        // ───────────────────────── Limbus Relic Weapons ─────────────────────────

        private static void DrawLimbus(Listing_Standard l)
        {
            H1(l, "Limbus Relic Weapons - Tweaks");
            if (!LimbusPatches.Present)
            {
                Note(l, "Limbus Relic Weapons is not active. These tweaks are skipped.");
                return;
            }

            if (Foldout(l, "laevateinn", "Laevateinn"))
            {
                l.Indent(Indent);
                Field(l, Tweaks.LaevateinnChargePerAttack);
                Field(l, Tweaks.LaevateinnUnsealWarmup);
                l.Outdent(Indent);
                DrawAttacks(l, Tweaks.LaevateinnAttacks);
            }

            if (Foldout(l, "dihui", "Dihui Star's Blade"))
            {
                l.Indent(Indent);
                Field(l, Tweaks.DihuiUnsheatheWarmup);
                l.Outdent(Indent);
                DrawAttacks(l, Tweaks.DihuiAttacks);
            }

            if (Foldout(l, "arayashiki", "Tiansha Star's Blade (Arayashiki)"))
            {
                l.Indent(Indent);
                Field(l, Tweaks.ArayashikiUnsheatheWarmup);
                l.Outdent(Indent);
                DrawAttacks(l, Tweaks.ArayashikiAttacks);
            }
        }

        /// <summary>A clickable weapon header with an expand/collapse arrow. Collapsed by default.</summary>
        private static bool Foldout(Listing_Standard l, string id, string title)
        {
            l.Gap(6f);
            Text.Font = GameFont.Medium;
            Rect row = l.GetRect(Text.LineHeight);
            row.xMax = rightEdge;
            bool open = expanded.Contains(id);

            if (Mouse.IsOver(row)) Widgets.DrawHighlight(row);
            float icon = 18f;
            var iconRect = new Rect(row.x, row.y + (row.height - icon) / 2f, icon, icon);
            GUI.DrawTexture(iconRect, open ? TexButton.Collapse : TexButton.Reveal);

            GUI.color = new Color(1f, 0.85f, 0.55f);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(iconRect.xMax + 6f, row.y, row.width - icon - 6f, row.height), title);
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            Text.Font = GameFont.Small;

            if (Widgets.ButtonInvisible(row))
            {
                if (open) expanded.Remove(id); else expanded.Add(id);
                open = !open;
            }
            l.Gap(2f);
            return open;
        }

        private static void DrawAttacks(Listing_Standard l, List<AttackGroup> groups)
        {
            l.Indent(Indent);
            H3(l, "Attacks");
            foreach (var group in groups)
            {
                l.Indent(Indent);
                H4(l, group.Title);
                foreach (var attack in group.Attacks)
                {
                    l.Indent(Indent);
                    if (group.Attacks.Count > 1 || attack.Title != group.Title)
                        Sub(l, attack.Title);
                    l.Indent(Indent);
                    foreach (var f in attack.Fields())
                        Field(l, f, f == attack.FireAmount || f == attack.FireChance ? FireColor : (Color?)null);
                    l.Outdent(Indent);
                    l.Outdent(Indent);
                }
                l.Outdent(Indent);
            }
            l.Outdent(Indent);
            l.Gap(6f);
        }

        // ───────────────────────── Vanilla Gravship Expanded ─────────────────────────

        // Matches both the local packageId and the Steam copy's "_steam" suffixed one.
        private static bool ModActive(string packageId) =>
            ModsConfig.IsActive(packageId) || ModsConfig.IsActive(packageId + "_steam");

        private static void DrawGravshipChapter1(Listing_Standard l)
        {
            H1(l, "Vanilla Gravship Expanded - Chapter 1 - Tweaks");
            if (!ModActive("vanillaexpanded.gravship"))
            {
                Note(l, "Vanilla Gravship Expanded - Chapter 1 is not active. These tweaks are skipped.");
                return;
            }
            if (VacRoofPatches.Available)
            {
                l.Indent(Indent);
                Toggle(l, Tweaks.ContinuousVacRoof);
                l.Outdent(Indent);
            }

            if (GravshipPatches.TurretPatchActive)
            {
                H2(l, "Subpersona cores");
                l.Indent(Indent);
                IntField(l, Tweaks.GunnerCoreMaxTurrets);
                if (GravshipPatches.LinkRangePatchActive) Field(l, Tweaks.GunnerCoreLinkRange);
                if (DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.OperatorCoreDef) != null)
                {
                    IntField(l, Tweaks.OperatorCoreMaxTurrets);
                    if (GravshipPatches.LinkRangePatchActive) Field(l, Tweaks.OperatorCoreLinkRange);
                }
                else
                    Note(l, "Operator subpersona core needs Biotech (not active).");
                l.Outdent(Indent);
            }

            if (PointDefensePatches.Available)
            {
                H2(l, "Point defense turret");
                l.Indent(Indent);
                Field(l, Tweaks.PointDefenseRange);
                l.Outdent(Indent);
            }

            if (ScannerPatches.Available)
            {
                H2(l, "Scanner cluster");
                l.Indent(Indent);
                Toggle(l, Tweaks.ScannerClusterIndoors);
                if (ScannerPatches.LoadFixActive)
                    Note(l, "Fix (always on): the scan target and its progress are kept when a save is loaded.");
                l.Outdent(Indent);
            }

            if (GravtechPatches.SlimFramesAvailable || GravtechPatches.AgrocellAvailable)
            {
                H2(l, "Floor buildings");
                l.Indent(Indent);
                if (GravtechPatches.SlimFramesAvailable) Toggle(l, Tweaks.GravtechSlimFrames);
                if (GravtechPatches.AgrocellAvailable) Toggle(l, Tweaks.AgrocellSoilPlants);
                l.Outdent(Indent);
            }

            if (DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.CompactBenchDefs[0]) != null)
            {
                H2(l, "Compact benches");
                l.Indent(Indent);
                Toggle(l, Tweaks.CompactBenchMirrors);
                if (Tweaks.CompactBenchMirrors.Value != CompactBenchMirrorPatches.Present)
                    Note(l, "Restart RimWorld to apply this change.");
                else if (CompactBenchMirrorPatches.Present && !CompactBenchMirrorPatches.Available)
                    Note(l, "The mirrored benches' build menu entries could not be added to this game version (see the log).");
                l.Outdent(Indent);
            }

            if (AstronautPatches.WorkAvailable || AstronautPatches.BeamAvailable)
            {
                H2(l, "Astronaut");
                l.Indent(Indent);
                if (AstronautPatches.WorkAvailable) Toggle(l, Tweaks.AstronautHaulAndClean);
                if (AstronautPatches.BeamAvailable) Toggle(l, Tweaks.AstronautBeam);
                l.Outdent(Indent);
            }

            if (GravshipPatches.GravhulkDef != null)
            {
                H2(l, "Gravhulk engine");
                l.Indent(Indent);
                Field(l, Tweaks.GravhulkFootprintRadius);
                IntField(l, Tweaks.GravhulkSubstructureSupport);
                l.Outdent(Indent);
            }
        }

        private static void DrawGravshipChapter2(Listing_Standard l)
        {
            H1(l, "Vanilla Gravship Expanded - Chapter 2 - Tweaks");
            if (!ModActive("vanillaexpanded.gravship2"))
            {
                Note(l, "Vanilla Gravship Expanded - Chapter 2 is not active. These tweaks are skipped.");
                return;
            }
            if (AirlockPatches.Available)
            {
                l.Indent(Indent);
                Toggle(l, Tweaks.AirlockVacBarrier);
                l.Outdent(Indent);
            }

            if (PointDefensePatches.WarcomputerAvailable)
            {
                H2(l, "Warcomputer");
                l.Indent(Indent);
                Field(l, Tweaks.PointDefenseWarcomputerRange);
                l.Outdent(Indent);
            }
        }

        // ───────────────────────── [sbz] Gravship Storage ─────────────────────────

        private static void DrawStorage(Listing_Standard l)
        {
            H1(l, "[sbz] Gravship Storage - Tweaks");
            if (!StoragePatches.Available)
            {
                Note(l, "[sbz] Gravship Storage is not active. These tweaks are skipped.");
                return;
            }
            l.Indent(Indent);
            Toggle(l, Tweaks.TierOneShelfBuff);
            l.Outdent(Indent);
        }

        // ───────────────────────── Dlc collaboration - Void universe ─────────────────────────

        private static void DrawVoidUniverse(Listing_Standard l)
        {
            H1(l, "Dlc collaboration Void universe - Tweaks");
            if (!VoidUniversePatches.Present)
            {
                Note(l, "Dlc collaboration - Void universe is not active. These tweaks are skipped.");
                return;
            }

            if (VoidUniversePatches.ThrusterAvailable)
            {
                H2(l, "Void thruster");
                l.Indent(Indent);
                IntField(l, Tweaks.VoidThrusterMaxPerShip);
                l.Outdent(Indent);
            }

            if (VoidUniversePatches.ExtenderAvailable || VoidUniversePatches.ExtenderNeedsVge)
            {
                H2(l, "Void grav field extender");
                l.Indent(Indent);
                if (VoidUniversePatches.ExtenderAvailable)
                    Toggle(l, Tweaks.GravExtendersInVoidRadius);
                else
                    Note(l, "Allowing grav field extenders in the extended radius needs Vanilla Gravship Expanded - Chapter 1 (not active).");
                l.Outdent(Indent);
            }
        }

        // ───────────────────────── VPE Skipdoor Pathing Redux ─────────────────────────

        private static void DrawSkipdoorPathing(Listing_Standard l)
        {
            H1(l, "VPE Skipdoor Pathing Redux - Tweaks");
            if (!SkipdoorPathingPatches.Present)
            {
                Note(l, "VPE Skipdoor Pathing Redux is not active. These tweaks are skipped.");
                return;
            }
            l.Indent(Indent);
            if (SkipdoorPathingPatches.Available)
                Note(l, "Fix (always on): pathfinding for pawns that can't use skipdoors no longer reads freed memory " +
                        "(AccessViolationException bursts in the log).");
            else
                Note(l, "The pathfinding crash fix could not be applied to this version of the mod (see the log).");
            l.Outdent(Indent);
        }

        // ───────────────────────── Vanilla Expanded Framework ─────────────────────────

        private static void DrawVanillaExpandedFramework(Listing_Standard l)
        {
            H1(l, "Vanilla Expanded Framework - Tweaks");
            if (!QuestChainPatches.Present)
            {
                Note(l, "Vanilla Expanded Framework is not active. These tweaks are skipped.");
                return;
            }
            H2(l, "Quest chains");
            l.Indent(Indent);
            if (QuestChainPatches.FixedChains.Count > 0)
                Note(l, "Fix (always on): quest chains without an icon get the shared quest chain icon, so the Quests tab " +
                        "stops logging \"null texture\" warnings. Fixed: " + string.Join(", ", QuestChainPatches.FixedChains) + ".");
            else
                Note(l, "Fix (always on): quest chains without an icon get the shared quest chain icon. None are missing one right now.");
            l.Outdent(Indent);
            if (DoorTeleporterPatches.Available)
            {
                H2(l, "Door teleporters");
                l.Indent(Indent);
                Note(l, "Fix (always on): while a skipdoor or other VEF portal exists, a selected pawn's buttons no longer " +
                        "flicker. The portal's animation left the game drawing into its own texture instead of the screen.");
                l.Outdent(Indent);
            }
        }

        // ───────────────────────── Playable Apocriton ─────────────────────────

        private static void DrawPlayableApocriton(Listing_Standard l)
        {
            H1(l, "Playable Apocriton - Tweaks");
            if (!ApocritonShieldPatches.Present)
            {
                Note(l, "Playable Apocriton is not active. These tweaks are skipped.");
                return;
            }
            H2(l, "Personal shield generator");
            l.Indent(Indent);
            if (ApocritonShieldPatches.Available)
                Note(l, "Fix (always on): the implant's shield works like a shield belt, including while charging or " +
                        "shut down, except that ranged weapons can be used with it. Its state is saved under its own keys, " +
                        "because VEF's abilities comp shares its save keys and could leave it stuck \"resetting\" after a " +
                        "load; a shield already stuck that way comes straight back up. Any extra built-in shield on the " +
                        "apocriton is disabled.");
            else
                Note(l, "The shield fix could not be applied to this version of the mod (see the log).");
            l.Outdent(Indent);
        }

        // ───────────────────────── Vagrant Tweaks - Additions ─────────────────────────

        private static void DrawAdditions(Listing_Standard l)
        {
            H1(l, "Vagrant Tweaks - Additions");
            H2(l, "Bioticor");
            l.Indent(Indent);
            if (!ModsConfig.BiotechActive)
            {
                Note(l, "Biotech is not active. The bioticor is skipped.");
            }
            else
            {
                Toggle(l, Tweaks.BioticorEnabled);
                if (Tweaks.BioticorEnabled.Value != BioticorPatches.Present)
                    Note(l, "Restart RimWorld to apply this change.");
                else if (BioticorPatches.Present && !BioticorPatches.Available)
                    Note(l, "The bioticor's skill and research fixes could not be applied to this game version (see the log).");
            }
            l.Outdent(Indent);

            H2(l, "Over-the-wall industrial cooler and wall-mounted industrial heater");
            l.Indent(Indent);
            Toggle(l, Tweaks.WallTempEnabled);
            if (Tweaks.WallTempEnabled.Value != WallTempPatches.Present)
                Note(l, "Restart RimWorld to apply this change.");
            else if (WallTempPatches.Present && !WallTempPatches.Available)
                Note(l, "The cooler's wall-mounting patches could not be applied to this game version (see the log).");
            l.Outdent(Indent);
        }

        // ───────────────────────── Widgets ─────────────────────────

        private static readonly Color FireColor = new Color(1f, 0.6f, 0.2f);

        private static void H1(Listing_Standard l, string text)
        {
            Text.Font = GameFont.Medium;
            l.Label(text);
            Text.Font = GameFont.Small;
            l.GapLine();
        }

        private static void H2(Listing_Standard l, string text)
        {
            l.Gap(10f);
            Text.Font = GameFont.Medium;
            GUI.color = new Color(1f, 0.85f, 0.55f);
            l.Label(text);
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
        }

        private static void H3(Listing_Standard l, string text)
        {
            GUI.color = new Color(0.75f, 0.85f, 1f);
            l.Label(text);
            GUI.color = Color.white;
        }

        private static void H4(Listing_Standard l, string text)
        {
            GUI.color = new Color(0.85f, 0.85f, 0.85f);
            l.Label(text);
            GUI.color = Color.white;
        }

        private static void Sub(Listing_Standard l, string text)
        {
            GUI.color = new Color(0.7f, 0.7f, 0.7f);
            l.Label(text);
            GUI.color = Color.white;
        }

        private static void Note(Listing_Standard l, string text)
        {
            GUI.color = Color.gray;
            Text.Font = GameFont.Tiny;
            l.Label(text);
            Text.Font = GameFont.Small;
            GUI.color = Color.white;
        }

        private static void Field(Listing_Standard l, FloatTweak t, Color? labelColor = null)
        {
            float v = Settings.Get(t);
            string buf = GetBuffer(t, v);
            string label = t.Label + DefaultSuffix(t.Default);
            bool reset = LabeledRow(l, label, t.Tooltip, Settings.IsChanged(t.Key), t.Default < 0f ? "auto" : t.Default.ToString("0.##"),
                out Rect field, labelColor);
            Widgets.TextFieldNumeric(field, ref v, ref buf, t.Min, t.Max);
            if (reset) { ResetField(t); return; }
            buffers[t.Key] = buf;
            Settings.Set(t, v);
        }

        private static void IntField(Listing_Standard l, FloatTweak t)
        {
            int v = Mathf.RoundToInt(Settings.Get(t));
            string buf = GetBuffer(t, v);
            string label = t.Label + " (default " + (int)t.Default + ")";
            bool reset = LabeledRow(l, label, t.Tooltip, Settings.IsChanged(t.Key), ((int)t.Default).ToString(),
                out Rect field);
            Widgets.TextFieldNumeric(field, ref v, ref buf, t.Min, t.Max);
            if (reset) { ResetField(t); return; }
            buffers[t.Key] = buf;
            Settings.Set(t, v);
        }

        private static void ResetField(FloatTweak t)
        {
            UI.UnfocusCurrentControl(); // otherwise a focused text box keeps showing the old text
            buffers.Remove(t.Key);
            Settings.Set(t, t.Default);
        }

        private static void Toggle(Listing_Standard l, BoolTweak t)
        {
            bool v = Settings.Get(t);
            Rect row = l.GetRect(Text.LineHeight);
            l.Gap(l.verticalSpacing);
            row.xMax = rightEdge;
            if (Mouse.IsOver(row)) Widgets.DrawHighlight(row);

            // [label .......... ][reset][box]  the box sits on the right edge like the number fields
            const float box = 24f;
            var boxRect = new Rect(row.xMax - box, row.y + (row.height - box) / 2f, box, box);
            Rect resetRect = ResetSlot(row, boxRect.x);
            var labelRect = new Rect(row.x, row.y, resetRect.x - row.x - 4f, row.height);

            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(labelRect, t.Label);
            Text.Anchor = TextAnchor.UpperLeft;
            if (t.Tooltip != null) TooltipHandler.TipRegion(row, t.Tooltip);

            Widgets.Checkbox(boxRect.position, ref v); // plays its own sound
            if (Widgets.ButtonInvisible(labelRect, doMouseoverSound: false))
            {
                v = !v;
                (v ? SoundDefOf.Checkbox_TurnedOn : SoundDefOf.Checkbox_TurnedOff).PlayOneShotOnCamera();
            }
            Settings.Set(t, v);

            if (Settings.IsChanged(t.Key) && ResetButton(resetRect, t.Default ? "on" : "off"))
                Settings.Set(t, t.Default);
        }

        private static string GetBuffer(FloatTweak t, float v)
        {
            if (!buffers.TryGetValue(t.Key, out string buf) || buf == null)
                buf = v.ToString();
            return buf;
        }

        /// <summary>One row: label on the left (wide enough for long labels), numeric field on the right.</summary>
        /// <returns>True when the reset icon was clicked this frame.</returns>
        private static bool LabeledRow(Listing_Standard l, string label, string tooltip, bool changed, string defaultText,
                                       out Rect field, Color? labelColor = null)
        {
            Rect row = l.GetRect(Text.LineHeight);
            l.Gap(l.verticalSpacing);
            row.xMax = rightEdge;
            float fieldWidth = Mathf.Min(140f, row.width * 0.3f);
            field = new Rect(row.xMax - fieldWidth, row.y, fieldWidth, row.height);
            Rect resetRect = ResetSlot(row, field.x);
            var labelRect = new Rect(row.x, row.y, resetRect.x - row.x - 4f, row.height);

            if (Mouse.IsOver(row)) Widgets.DrawHighlight(row);
            Text.Anchor = TextAnchor.MiddleLeft;
            if (labelColor.HasValue) GUI.color = labelColor.Value;
            Widgets.Label(labelRect, label);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            if (tooltip != null) TooltipHandler.TipRegion(row, tooltip);
            return changed && ResetButton(resetRect, defaultText);
        }

        private const float ResetIconSize = 18f;

        // The square just left of a row's input, reserved on every row so inputs stay lined up.
        private static Rect ResetSlot(Rect row, float inputX)
        {
            float slot = ResetIconSize + 6f;
            return new Rect(inputX - slot, row.y + (row.height - ResetIconSize) / 2f, ResetIconSize, ResetIconSize);
        }

        private static bool ResetButton(Rect rect, string defaultText) =>
            Widgets.ButtonImage(rect, VagrantTweaksTex.ResetField, new Color(1f, 0.85f, 0.55f), GenUI.MouseoverColor,
                true, "Reset to default (" + defaultText + ")");

        private static string DefaultSuffix(float d) =>
            d < 0f ? " (default auto)" : " (default " + d.ToString("0.##") + ")";
    }
}
