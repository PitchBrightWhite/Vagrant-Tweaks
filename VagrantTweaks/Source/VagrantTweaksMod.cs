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

            // The ids are saved (collapsed sections are remembered in the settings file): never rename one.
            // Additions first, then alphabetical (user's choice; "[sbz]" sorts under S).
            Section(l, "additions", "Vagrant Tweaks - Additions", DrawAdditions);
            Section(l, "voidUniverse", "Dlc collaboration Void universe - Tweaks", DrawVoidUniverse);
            Section(l, "integratedImplants", "Integrated Implants - Tweaks", DrawIntegratedImplants);
            Section(l, "gungnir", "Limbus Company: Gungnir - Tweaks", DrawGungnir);
            Section(l, "limbus", "Limbus Relic Weapons - Tweaks", DrawLimbus);
            Section(l, "apocriton", "Playable Apocriton - Tweaks", DrawPlayableApocriton);
            Section(l, "storage", "[sbz] Storage - Tweaks", DrawStorage);
            // One section for every Vanilla Expanded mod, with a subsection per mod. The old per-mod ids ("vef",
            // "gravship1", "gravship2") are retired, not renamed.
            Section(l, "vanillaExpanded", "Vanilla Expanded - Tweaks", DrawVanillaExpanded);
            Section(l, "skipdoorPathing", "VPE Skipdoor Pathing Redux - Tweaks", DrawSkipdoorPathing);

            viewHeight = l.CurHeight + 40f;
            l.End();
            Widgets.EndScrollView();
        }

        // ───────────────────────── Limbus Relic Weapons ─────────────────────────

        private static void DrawLimbus(Listing_Standard l)
        {
            if (!LimbusPatches.Present)
            {
                Note(l, "Limbus Relic Weapons is not active. These tweaks are skipped.");
                return;
            }

            if (SimpleSidearmsPatches.Present)
                Note(l, "Fix (always on, with Simple Sidearms): unsheathing, sheathing, unsealing, re-sealing or a seal " +
                        "reverting no longer leaves a missing sidearm and an unwanted new weapon; the pawn's sidearm memory " +
                        "follows the weapon's new form, and a memory still naming another form heals itself (no more " +
                        "swapping back and forth between two Laevateinns).");
            if (WeaponFormPatches.Available && ModsConfig.IdeologyActive)
                Note(l, "Fix (always on): a relic weapon stays the relic when it changes form (unseal, re-seal, sheathe, " +
                        "unsheathe) instead of counting as destroyed.");

            if (CombatExtendedPatches.IsActive)
                Note(l, "Combat Extended is active: the per-attack values below are not applied. The weapons keep the " +
                        "stats from Limbus Relic Weapons' own Combat Extended patch.");
            CombatExtendedNote(l, "Dihui's point and edge, every Laevateinn attack, the Moonlit Azure Blade and Tiansha " +
                "Star's Blade use CE's melee attack, so their armor penetration and ripostes work. Their on-hit effects are kept: " +
                "bladetrails, Laevateinn charge, the Moonlit slash, Muga.");
            CombatExtendedNote(l, "Tiansha Star's Blade gets CE attacks: unsheathed it keeps 100 damage, cuts through any " +
                "armor, can't be parried and adds Flame 15 on every hit; the sheathed scabbard gets proper penetration. The " +
                "sheathe slash, when deflected, uses 1 MPa instead of CE's 50 MPa fallback.");
            CombatExtendedNote(l, "armor penetration raised (against excellent-quality body armor): Laevateinn's sealed " +
                "form pierces recon armor, the first unsealed form marine armor, the second cataphract armor, the final form more " +
                "(edge 44 mm, point 61 mm). The Moonlit Azure Blade and Dihui unsheathed pierce recon armor.");
            CombatExtendedNote(l, "Laevateinn measured against the persona weapons: sealed, an excellent persona zeushammer " +
                "(70 damage, 2.19 s, 240 MPa); with the first seal removed, a normal persona zeushammer's blunt attack (added " +
                "back) and an excellent persona plasmasword's edge (61, 1.03 s, 34.8 mm); with the second, the same blunt and a " +
                "masterwork plasmasword's edge (74, 1.03 s, 39.2 mm); unsealed, above a legendary persona plasmasword even " +
                "without the burn (edge 85 every 0.83 s, point 43).");

            if (Foldout(l, "laevateinn", "Laevateinn"))
            {
                l.Indent(Indent);
                Field(l, Tweaks.LaevateinnChargePerAttack);
                Field(l, Tweaks.LaevateinnUnsealWarmup);
                Note(l, "Always on: the fully unsealed form stays unsealed until its wielder uses \"Re-seal Lævateinn\" " +
                    "(10 seconds); it no longer loses charge or reverts by itself.");
                if (LaevateinnHeatPatches.NoFireRainAvailable)
                    Note(l, "Always on: while the fully unsealed form is on the map, large fires don't bring rain.");
                if (LimbusPatches.UnsealSoundsAvailable) Toggle(l, Tweaks.LaevateinnUnsealSounds);
                if (LimbusPatches.HitSoundsAvailable) Toggle(l, Tweaks.LaevateinnHitSounds);
                if (LaevateinnHeatPatches.Available) Toggle(l, Tweaks.LaevateinnSpecialHeat);
                if (LimbusGlowPatches.LaevateinnAvailable) Toggle(l, Tweaks.LaevateinnGlowingBlade);
                l.Outdent(Indent);
                DrawAttacks(l, Tweaks.LaevateinnAttacks);
            }

            if (Foldout(l, "dihui", "Dihui Star's Blade"))
            {
                l.Indent(Indent);
                Field(l, Tweaks.DihuiUnsheatheWarmup);
                if (DihuiBladetrailPatches.Available) Toggle(l, Tweaks.DihuiBladetrailsFollowPawns);
                if (DihuiBladetrailPatches.Available) Toggle(l, Tweaks.DihuiHitsAdjacent);
                l.Outdent(Indent);
                DrawAttacks(l, Tweaks.DihuiAttacks);
            }

            if (Foldout(l, "arayashiki", "Tiansha Star's Blade (Arayashiki)"))
            {
                l.Indent(Indent);
                Field(l, Tweaks.ArayashikiUnsheatheWarmup);
                if (LimbusGlowPatches.TianshaAvailable) Toggle(l, Tweaks.TianshaGlowingBlade);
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

        // ───────────────────────── Vanilla Expanded ─────────────────────────

        // Matches both the local packageId and the Steam copy's "_steam" suffixed one.
        private static bool ModActive(string packageId) =>
            ModsConfig.IsActive(packageId) || ModsConfig.IsActive(packageId + "_steam");

        // Mod subsections in alphabetical order. Each mod's things are H3 subsections under its H2. The ids are saved
        // with the collapsed sections, so never rename one.
        private static void DrawVanillaExpanded(Listing_Standard l)
        {
            ModGroup(l, "ve.framework", "Vanilla Expanded Framework", DrawVanillaExpandedFramework);
            ModGroup(l, "ve.pirates", "Vanilla Factions Expanded - Pirates", DrawPirates);
            ModGroup(l, "ve.moreLabStuff", "Vanilla Genetics Expanded - More Lab Stuff", DrawMoreLabStuff);
            ModGroup(l, "ve.gravship1", "Vanilla Gravship Expanded - Chapter 1", DrawGravshipChapter1);
            ModGroup(l, "ve.gravship2", "Vanilla Gravship Expanded - Chapter 2", DrawGravshipChapter2);
            ModGroup(l, "ve.nutrientPaste", "Vanilla Nutrient Paste Expanded", DrawNutrientPaste);
            ModGroup(l, "ve.psycasts", "Vanilla Psycasts Expanded", DrawPsycasts);
            ModGroup(l, "ve.recycling", "Vanilla Recycling Expanded", DrawRecycling);
        }

        /// <summary>
        /// A mod's subsection inside a shared section: an H2-style header with an expand/collapse arrow. Expanded by
        /// default and remembered like the sections (user's choice), under its id in the same settings list.
        /// </summary>
        private static void ModGroup(Listing_Standard l, string id, string title, System.Action<Listing_Standard> body)
        {
            const float icon = 18f;
            l.Gap(10f);
            Text.Font = GameFont.Medium;
            Rect row = l.GetRect(Text.LineHeight);
            row.xMax = rightEdge;
            bool open = !Settings.IsCollapsed(id);

            if (Mouse.IsOver(row)) Widgets.DrawHighlight(row);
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
                open = !open;
                Settings.SetCollapsed(id, !open);
            }
            l.Gap(l.verticalSpacing);
            if (!open) return;
            l.Indent(Indent);
            body(l);
            l.Outdent(Indent);
        }

        private static void DrawGravshipChapter1(Listing_Standard l)
        {
            if (!ModActive("vanillaexpanded.gravship"))
            {
                Note(l, "Vanilla Gravship Expanded - Chapter 1 is not active. These tweaks are skipped.");
                return;
            }
            if (VacRoofPatches.Available)
                Toggle(l, Tweaks.ContinuousVacRoof);

            if (GravshipPatches.TurretPatchActive)
            {
                ThingHeader(l, "Subpersona cores");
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
                ThingHeader(l, "Point defense turret");
                l.Indent(Indent);
                Field(l, Tweaks.PointDefenseRange);
                l.Outdent(Indent);
            }

            if (ScannerPatches.Available)
            {
                ThingHeader(l, "Scanner cluster");
                l.Indent(Indent);
                Toggle(l, Tweaks.ScannerClusterIndoors);
                if (ScannerPatches.LoadFixActive)
                    Note(l, "Fix (always on): the scan target and its progress are kept when a save is loaded.");
                l.Outdent(Indent);
            }

            if (GravtechPatches.SlimFramesAvailable || GravtechPatches.AgrocellAvailable)
            {
                ThingHeader(l, "Floor buildings");
                l.Indent(Indent);
                if (GravtechPatches.SlimFramesAvailable) Toggle(l, Tweaks.GravtechSlimFrames);
                if (GravtechPatches.AgrocellAvailable) Toggle(l, Tweaks.AgrocellSoilPlants);
                l.Outdent(Indent);
            }

            if (DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.CompactBenchDefs[0]) != null)
            {
                ThingHeader(l, "Compact benches");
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
                ThingHeader(l, "Astronaut");
                l.Indent(Indent);
                if (AstronautPatches.WorkAvailable) Toggle(l, Tweaks.AstronautHaulAndClean);
                if (AstronautPatches.BeamAvailable)
                {
                    Toggle(l, Tweaks.AstronautBeam);
                    CombatExtendedNote(l, "the beam emitter is a CE gun firing CE's mech beam repeater laser: range 12, " +
                        "no ammo, the charge cycler's accuracy.");
                }
                l.Outdent(Indent);
            }

            if (CombatExtendedPatches.Applies && DefDatabase<ThingDef>.GetNamedSilentFail("VGE_Hunter") != null)
            {
                ThingHeader(l, "Hunter");
                l.Indent(Indent);
                CombatExtendedNote(l, "CE body shape Humanoid, as CE gives the scyther and lancer (CE's own patch leaves it undefined).");
                l.Outdent(Indent);
            }

            DrawEngine(l, GravshipPatches.GravjumperDef, "Gravjumper engine",
                Tweaks.GravjumperFootprintRadius, Tweaks.GravjumperSubstructureSupport, Tweaks.GravjumperLaunchRange);
            DrawEngine(l, GravshipPatches.GravEngineDef, "Grav engine",
                Tweaks.GravEngineFootprintRadius, Tweaks.GravEngineSubstructureSupport, Tweaks.GravEngineLaunchRange);
            DrawEngine(l, GravshipPatches.GravhulkDef, "Gravhulk engine",
                Tweaks.GravhulkFootprintRadius, Tweaks.GravhulkSubstructureSupport, Tweaks.GravhulkLaunchRange);
        }

        private static void DrawEngine(Listing_Standard l, ThingDef def, string title, FloatTweak radius, FloatTweak support, FloatTweak range)
        {
            if (def == null) return;
            ThingHeader(l, title);
            l.Indent(Indent);
            Field(l, radius);
            IntField(l, support);
            if (GravshipPatches.LaunchRangeAvailable) IntField(l, range);
            l.Outdent(Indent);
        }

        private static void DrawGravshipChapter2(Listing_Standard l)
        {
            if (!ModActive("vanillaexpanded.gravship2"))
            {
                Note(l, "Vanilla Gravship Expanded - Chapter 2 is not active. These tweaks are skipped.");
                return;
            }
            if (AirlockPatches.Available)
                Toggle(l, Tweaks.AirlockVacBarrier);

            if (HellpodPatches.Available)
            {
                ThingHeader(l, "Hellpod");
                l.Indent(Indent);
                Field(l, Tweaks.HellpodCapacityMultiplier);
                l.Outdent(Indent);
            }

            if (PointDefensePatches.WarcomputerAvailable)
            {
                ThingHeader(l, "Warcomputer");
                l.Indent(Indent);
                Field(l, Tweaks.PointDefenseWarcomputerRange);
                l.Outdent(Indent);
            }

            if (TargetingConsolePatches.Available)
            {
                ThingHeader(l, "Targeting console");
                l.Indent(Indent);
                Field(l, Tweaks.TargetingConsoleLinkRange);
                l.Outdent(Indent);
            }

            if (CombatExtendedPatches.Applies)
            {
                ThingHeader(l, "Creatures");
                l.Indent(Indent);
                CombatExtendedNote(l, "the exoworm, exopede, exoleech, moving exohive, exoworm knot and nullipede get a CE " +
                    "body shape, armor, melee attacks, dodge, crit and parry, and armor durability, scaled from CE's values for " +
                    "their closest vanilla creature. Works alongside Vanilla Gravship CE Patch (Unofficial).");
                l.Outdent(Indent);

                ThingHeader(l, "Defender turret");
                l.Indent(Indent);
                CombatExtendedNote(l, "the enemy defender turret is a CE turret firing ammo-free 5.56mm rounds, scaled from " +
                    "CE's mini-turret.");
                l.Outdent(Indent);
            }
        }

        // ───────────────────────── [sbz] Gravship Storage ─────────────────────────

        // One section for the [sbz] storage mods, with a subsection per mod.
        private static void DrawStorage(Listing_Standard l)
        {
            H2(l, "[sbz] Gravship Storage");
            l.Indent(Indent);
            if (StoragePatches.Available)
                Toggle(l, Tweaks.TierOneShelfBuff);
            else
                Note(l, "[sbz] Gravship Storage is not active. These tweaks are skipped.");
            l.Outdent(Indent);

            H2(l, "[sbz] Fridge");
            l.Indent(Indent);
            if (FridgePatches.Available)
            {
                Toggle(l, Tweaks.SbzFridgeFiveStacks);
                if (!FridgePatches.LayoutAvailable)
                    Note(l, "The fridge's item layout could not be changed for this version of Adaptive Storage (see the log); only the capacity changes.");
            }
            else
                Note(l, "[sbz] Fridge is not active. These tweaks are skipped.");
            l.Outdent(Indent);
        }

        // ───────────────────────── Dlc collaboration - Void universe ─────────────────────────

        private static void DrawVoidUniverse(Listing_Standard l)
        {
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
            if (!QuestChainPatches.Present)
            {
                Note(l, "Vanilla Expanded Framework is not active. These tweaks are skipped.");
                return;
            }
            ThingHeader(l, "Quest chains");
            l.Indent(Indent);
            if (QuestChainPatches.FixedChains.Count > 0)
                Note(l, "Fix (always on): quest chains without an icon get the shared quest chain icon, so the Quests tab " +
                        "stops logging \"null texture\" warnings. Fixed: " + string.Join(", ", QuestChainPatches.FixedChains) + ".");
            else
                Note(l, "Fix (always on): quest chains without an icon get the shared quest chain icon. None are missing one right now.");
            l.Outdent(Indent);
            if (DoorTeleporterPatches.Available)
            {
                ThingHeader(l, "Door teleporters");
                l.Indent(Indent);
                Note(l, "Fix (always on): while a skipdoor or other VEF portal exists, a selected pawn's buttons no longer " +
                        "flicker. The portal's animation left the game drawing into its own texture instead of the screen.");
                l.Outdent(Indent);
            }
        }

        // ───────────────────────── Vanilla Factions Expanded - Pirates ─────────────────────────

        private static void DrawPirates(Listing_Standard l)
        {
            if (!HazardHelmetPatches.Present)
            {
                Note(l, "Vanilla Factions Expanded - Pirates is not active. These tweaks are skipped.");
                return;
            }
            ThingHeader(l, "Hazard warcasket helmet");
            l.Indent(Indent);
            if (HazardHelmetPatches.Available)
                Toggle(l, Tweaks.HazardHelmetRetexture);
            else
                Note(l, "The retexture could not be applied to this version of the mod (see the log).");
            l.Outdent(Indent);
        }

        // ───────────────────────── Vanilla Nutrient Paste Expanded ─────────────────────────

        private static void DrawNutrientPaste(Listing_Standard l)
        {
            if (!ModActive("vanillaexpanded.vnutriente"))
            {
                Note(l, "Vanilla Nutrient Paste Expanded is not active. These tweaks are skipped.");
                return;
            }
            ThingHeader(l, "Nutrient paste grinder");
            l.Indent(Indent);
            Toggle(l, Tweaks.PasteGrinder1x2Enabled);
            bool present = DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.PasteGrinder1x2Def) != null;
            if (Tweaks.PasteGrinder1x2Enabled.Value != present)
                Note(l, "Restart RimWorld to apply this change.");
            l.Outdent(Indent);
        }

        // ───────────────────────── Vanilla Psycasts Expanded ─────────────────────────

        private static void DrawPsycasts(Listing_Standard l)
        {
            if (!ModActive("vanillaexpanded.vpsycastse"))
            {
                Note(l, "Vanilla Psycasts Expanded is not active. These tweaks are skipped.");
                return;
            }
            if (!PsycastComaPatches.TimeskipAvailable && !PsycastComaPatches.TimeReversalAvailable)
            {
                Note(l, "The psychic coma toggles could not be applied: the psycasts changed shape or another mod already removed their comas (see the log).");
                return;
            }
            ThingHeader(l, "Chronopath");
            l.Indent(Indent);
            if (PsycastComaPatches.TimeskipAvailable) Toggle(l, Tweaks.TimeskipMeditationNoComa);
            if (PsycastComaPatches.TimeReversalAvailable) Toggle(l, Tweaks.TimeReversalNoComa);
            l.Outdent(Indent);
        }

        // ───────────────────────── Vanilla Recycling Expanded ─────────────────────────

        private static void DrawRecycling(Listing_Standard l)
        {
            if (!ModActive("vanillaexpanded.recycling"))
            {
                Note(l, "Vanilla Recycling Expanded is not active. These tweaks are skipped.");
                return;
            }
            ThingHeader(l, "Alloypack splitter");
            l.Indent(Indent);
            if (AlloypackSplitterPatches.Available)
                IntSlider(l, Tweaks.AlloypackSplitterSpeed, "x");
            else
                Note(l, "The speed multiplier could not be applied to this version of the mod (see the log).");
            l.Outdent(Indent);
        }

        // ───────────────────────── Playable Apocriton ─────────────────────────

        private static void DrawPlayableApocriton(Listing_Standard l)
        {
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
            H2(l, "Bioticor");
            l.Indent(Indent);
            if (!ModsConfig.BiotechActive)
            {
                Note(l, "Biotech is not active. The bioticor is skipped.");
            }
            else
            {
                Toggle(l, Tweaks.BioticorEnabled);
                if (BioticorPatches.Present)
                    CombatExtendedNote(l, "CE armor 33 MPa blunt / 14 mm sharp and armor durability 1750 (halfway between " +
                        "CE's legionary and tunneler), body shape Humanoid, and the head attack, carry and melee stats CE gives " +
                        "Alpha Mechs' geneticor.");
                if (Tweaks.BioticorEnabled.Value != BioticorPatches.Present)
                    Note(l, "Restart RimWorld to apply this change.");
                else if (BioticorPatches.Present && !BioticorPatches.Available)
                    Note(l, "The bioticor's skill and research fixes could not be applied to this game version (see the log).");
            }
            l.Outdent(Indent);

            H2(l, "Caduceus");
            l.Indent(Indent);
            Toggle(l, Tweaks.CaduceusEnabled);
            if (CaduceusPatches.Present)
            {
                Toggle(l, Tweaks.CaduceusLimbusSounds);
                Toggle(l, Tweaks.CaduceusSwapSound);
            }
            if (CaduceusPatches.Present && SimpleSidearmsPatches.Present)
                Note(l, "Fix (always on, with Simple Sidearms): the bearer's sidearm memory follows Caduceus' shifts, so " +
                        "the vial is never a missing sidearm and a form never an unwanted weapon.");
            if (CaduceusPatches.Present && WeaponFormPatches.Available && ModsConfig.IdeologyActive)
                Note(l, "Fix (always on): a relic Caduceus stays the relic through its shifts instead of counting as destroyed.");
            if (CaduceusPatches.Present)
                CombatExtendedNote(l, "CE melee tools, Bulk 1 and the base weapons' crit, parry and dodge on every form; " +
                    "Indulgence in the prescripts also adds crit, parry and counter-parry chance per stack.");
            if (Tweaks.CaduceusEnabled.Value != CaduceusPatches.Present)
                Note(l, "Restart RimWorld to apply this change.");
            else if (CaduceusPatches.Present && !CaduceusPatches.Available)
                Note(l, "Caduceus' shifting could not be set up in this game version (see the log).");
            l.Outdent(Indent);

            H2(l, "Over-the-wall industrial cooler and wall-mounted industrial heater");
            l.Indent(Indent);
            Toggle(l, Tweaks.WallTempEnabled);
            if (Tweaks.WallTempEnabled.Value != WallTempPatches.Present)
                Note(l, "Restart RimWorld to apply this change.");
            else if (WallTempPatches.Present && !WallTempPatches.Available)
                Note(l, "The cooler's wall-mounting patches could not be applied to this game version (see the log).");
            l.Outdent(Indent);

            if (TunnelerPatches.Available)
            {
                H2(l, "Tunneler");
                l.Indent(Indent);
                Toggle(l, Tweaks.TunnelerDeepDrills);
                l.Outdent(Indent);
            }

            if (DefDatabase<ThingDef>.GetNamedSilentFail(Tweaks.CryptosleepCasketDef) != null)
            {
                H2(l, "Cryptosleep casket");
                l.Indent(Indent);
                if (CryptosleepCasketPatches.Available) Toggle(l, Tweaks.CasketNoInteractionSpot);
                if (ModsConfig.OdysseyActive)
                {
                    Toggle(l, Tweaks.FloorCryptosleepCasketEnabled);
                    if (Tweaks.FloorCryptosleepCasketEnabled.Value != CryptosleepCasketPatches.FloorPresent)
                        Note(l, "Restart RimWorld to apply this change.");
                }
                l.Outdent(Indent);
            }

            if (OrbitalTraderPatches.Available)
            {
                H2(l, "Orbital traders");
                l.Indent(Indent);
                Toggle(l, Tweaks.OrbitalTraderScaling);
                if (Tweaks.OrbitalTraderScaling.Value)
                {
                    FloatSlider(l, Tweaks.OrbitalTraderScalingFactor, 0.1f, "x");
                    FloatSlider(l, Tweaks.OrbitalTraderVolumeFactor, 0.1f, "x");
                    FloatSlider(l, Tweaks.OrbitalTraderVarietyFactor, 0.1f, "x");
                }
                l.Outdent(Indent);
            }
        }

        // ───────────────────────── Widgets ─────────────────────────

        private static readonly Color FireColor = new Color(1f, 0.6f, 0.2f);

        /// <summary>
        /// One target mod's section: a clickable header with an expand/collapse arrow, then its rows when open.
        /// Expanded by default (user's choice); collapsed ones are remembered in the settings file under their id.
        /// </summary>
        private static void Section(Listing_Standard l, string id, string title, System.Action<Listing_Standard> body)
        {
            const float icon = 18f;
            Text.Font = GameFont.Medium;
            // Sections are never indented, so the row starts at x 0. Long titles wrap instead of being clipped.
            float height = Mathf.Max(Text.LineHeight, Text.CalcHeight(title, rightEdge - icon - 6f));
            Rect row = l.GetRect(height);
            row.xMax = rightEdge;
            bool open = !Settings.IsCollapsed(id);

            if (Mouse.IsOver(row)) Widgets.DrawHighlight(row);
            var iconRect = new Rect(row.x, row.y + (Text.LineHeight - icon) / 2f, icon, icon);
            GUI.DrawTexture(iconRect, open ? TexButton.Collapse : TexButton.Reveal);
            Widgets.Label(new Rect(iconRect.xMax + 6f, row.y, row.width - icon - 6f, row.height), title);
            Text.Font = GameFont.Small;

            if (Widgets.ButtonInvisible(row))
            {
                open = !open;
                Settings.SetCollapsed(id, !open);
            }
            l.Gap(l.verticalSpacing);
            l.GapLine();

            if (open)
            {
                body(l);
                l.Gap(24f);
            }
            else
                l.Gap(6f);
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

        // A thing's subsection inside a mod's H2 subsection (the Vanilla Expanded section has three levels).
        private static void ThingHeader(Listing_Standard l, string text)
        {
            l.Gap(6f);
            H3(l, text);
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

        /// <summary>A note about one of Vagrant Tweaks' Combat Extended patches, shown only while they apply.</summary>
        private static void CombatExtendedNote(Listing_Standard l, string text)
        {
            if (CombatExtendedPatches.Applies) Note(l, "Combat Extended patch: " + text);
        }

        /// <summary>
        /// For a mod whose only entries here are Combat Extended patches: explains why nothing applies, or returns
        /// true when the notes should be drawn.
        /// </summary>
        private static bool CombatExtendedOnly(Listing_Standard l, string packageId, string modName)
        {
            if (!ModActive(packageId))
            {
                Note(l, modName + " is not active. These tweaks are skipped.");
                return false;
            }
            if (!CombatExtendedPatches.IsActive)
            {
                Note(l, "Combat Extended is not active. This mod only has Combat Extended patches here, so nothing is changed.");
                return false;
            }
            if (CombatExtendedPatches.OldPatchActive)
            {
                Note(l, "Vagrant CE Patch is still active and applies these patches instead. Remove it from the mod list.");
                return false;
            }
            return true;
        }

        private static void DrawGungnir(Listing_Standard l)
        {
            if (!CombatExtendedOnly(l, "shapto.gungnir", "Limbus Company: Gungnir")) return;
            CombatExtendedNote(l, "melee attacks rebalanced against CE's spear (each attack is CE's spear value times " +
                "Gungnir / vanilla spear), then given enough armor penetration to pierce excellent-quality cataphract armor " +
                "(speartip 37.6 mm, edge 36.4 mm, shaft 78 MPa), plus CE bulk, parry bonus and equipped crit, parry and dodge offsets.");
            if (CombatExtendedPatches.GungnirThrowAvailable)
                CombatExtendedNote(l, "the harpoon throw gets the same damage and armor penetration scaling.");
        }

        private static void DrawIntegratedImplants(Listing_Standard l)
        {
            if (!CombatExtendedOnly(l, "lts.I", "Integrated Implants")) return;
            if (ModActive("MSE2.Core"))
            {
                Note(l, "Medical System Expansion 2 is active, so the Combat Extended patch for these implants is skipped.");
                return;
            }
            CombatExtendedNote(l, "re-applies CE's own stats for the night vision module and the arm blade, bionic claw, " +
                "monowire, Zeus knuckles, plasma claw and laser arm blade implants. CE's patch stops before reaching them.");
        }

        private static void DrawMoreLabStuff(Listing_Standard l)
        {
            if (!CombatExtendedOnly(l, "VanillaExpanded.VGeneticsEMoreLabStuff", "Vanilla Genetics Expanded - More Lab Stuff")) return;
            CombatExtendedNote(l, "the mecha-skin animal implant's armor and the rending plasteel claws are rescaled with the " +
                "ratios CE's own Vanilla Genetics Expanded patch uses for mechanoid-tier implants.");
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

        /// <summary>A whole-number slider from t.Min to t.Max, with the value (plus suffix, e.g. "x") left of it.</summary>
        private static void IntSlider(Listing_Standard l, FloatTweak t, string suffix)
        {
            int v = Mathf.RoundToInt(Settings.Get(t));
            string label = t.Label + " (default " + (int)t.Default + suffix + ")";
            bool reset = LabeledRow(l, label, t.Tooltip, Settings.IsChanged(t.Key), (int)t.Default + suffix, out Rect field);
            const float valueWidth = 36f;
            var valueRect = new Rect(field.x, field.y, valueWidth, field.height);
            var sliderRect = new Rect(field.x + valueWidth, field.y, field.width - valueWidth, field.height);
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(valueRect, v + suffix);
            Text.Anchor = TextAnchor.UpperLeft;
            float nv = Widgets.HorizontalSlider(sliderRect, v, t.Min, t.Max, true, null, null, null, 1f);
            if (reset) { Settings.Set(t, t.Default); return; }
            Settings.Set(t, Mathf.Clamp(Mathf.RoundToInt(nv), (int)t.Min, (int)t.Max));
        }

        /// <summary>A slider for a decimal value, snapped to step; the value is shown left of it.</summary>
        private static void FloatSlider(Listing_Standard l, FloatTweak t, float step, string suffix = "")
        {
            float v = Mathf.Clamp(Settings.Get(t), t.Min, t.Max);
            string label = t.Label + " (default " + t.Default.ToString("0.##") + suffix + ")";
            bool reset = LabeledRow(l, label, t.Tooltip, Settings.IsChanged(t.Key), t.Default.ToString("0.##") + suffix, out Rect field);
            const float valueWidth = 44f;
            var valueRect = new Rect(field.x, field.y, valueWidth, field.height);
            var sliderRect = new Rect(field.x + valueWidth, field.y, field.width - valueWidth, field.height);
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(valueRect, v.ToString("0.0") + suffix);
            Text.Anchor = TextAnchor.UpperLeft;
            float nv = Widgets.HorizontalSlider(sliderRect, v, t.Min, t.Max, true, null, null, null, step);
            if (reset) { Settings.Set(t, t.Default); return; }
            Settings.Set(t, Mathf.Clamp(Mathf.Round(nv / step) * step, t.Min, t.Max));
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
