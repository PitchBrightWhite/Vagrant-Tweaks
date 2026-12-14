using System.Collections.Generic;
using System.Reflection;

namespace VagrantTweaks
{
    /// <summary>One editable number in the settings menu.</summary>
    public class FloatTweak
    {
        public readonly string Key;
        public readonly string Label;
        public readonly float Default;
        public readonly float Min;
        public readonly float Max;
        public readonly string Tooltip;

        public FloatTweak(string key, string label, float def, float min, float max, string tooltip = null)
        {
            Key = key;
            Label = label;
            Default = def;
            Min = min;
            Max = max;
            Tooltip = tooltip;
        }

        public float Value => VagrantTweaksMod.Settings.Get(this);
    }

    /// <summary>One on/off toggle in the settings menu.</summary>
    public class BoolTweak
    {
        public readonly string Key;
        public readonly string Label;
        public readonly bool Default;
        public readonly string Tooltip;

        public BoolTweak(string key, string label, bool def, string tooltip = null)
        {
            Key = key;
            Label = label;
            Default = def;
            Tooltip = tooltip;
        }

        public bool Value => VagrantTweaksMod.Settings.Get(this);
    }

    /// <summary>One melee attack (a Tool entry on a weapon ThingDef).</summary>
    public class AttackTweak
    {
        public readonly string DefName;
        public readonly int ToolIndex;
        public readonly string ToolLabel;
        public readonly string Title;

        public readonly FloatTweak Cooldown;
        public readonly FloatTweak Damage;
        public readonly FloatTweak ArmorPen;
        public readonly FloatTweak FireAmount;   // null when the attack has no extra fire damage
        public readonly FloatTweak FireChance;   // null when the attack has no extra fire damage

        public bool HasFire => FireAmount != null;

        public AttackTweak(string defName, int toolIndex, string toolLabel, string title,
                           float cooldown, float damage, float armorPen,
                           float? fireAmount = null, float? fireChance = null)
        {
            DefName = defName;
            ToolIndex = toolIndex;
            ToolLabel = toolLabel;
            Title = title;

            string k = defName + "." + toolIndex + ".";
            Cooldown = new FloatTweak(k + "cooldown", "Cooldown (s)", cooldown, 0.1f, 30f);
            Damage = new FloatTweak(k + "damage", "Damage", damage, 0f, 1000f);
            ArmorPen = new FloatTweak(k + "armorPen", "Armor penetration", armorPen, -1f, 10f,
                "1 = 100%. Set to -1 to let the game calculate it from damage (vanilla behaviour).");
            if (fireAmount.HasValue)
            {
                FireAmount = new FloatTweak(k + "fireAmount", "Extra fire damage", fireAmount.Value, 0f, 1000f,
                    "Set to 0 to remove the extra fire damage.");
                FireChance = new FloatTweak(k + "fireChance", "Extra fire damage proc chance", fireChance ?? 1f, 0f, 1f,
                    "0 to 1 (1 = 100%).");
            }
        }

        public IEnumerable<FloatTweak> Fields()
        {
            yield return Cooldown;
            yield return Damage;
            yield return ArmorPen;
            if (HasFire)
            {
                yield return FireAmount;
                yield return FireChance;
            }
        }
    }

    public class AttackGroup
    {
        public readonly string Title;
        public readonly List<AttackTweak> Attacks;

        public AttackGroup(string title, params AttackTweak[] attacks)
        {
            Title = title;
            Attacks = new List<AttackTweak>(attacks);
        }
    }

    /// <summary>Every tweak and its default. Defaults = the values from the hand-edited local copies of each mod.</summary>
    public static class Tweaks
    {
        // ───────────────────────── Limbus Relic Weapons ─────────────────────────

        public static readonly string[] LaevateinnStageDefs =
        {
            "LRW_LaevateinnSealed", "LRW_LaevateinnFirst", "LRW_LaevateinnSecond", "LRW_Laevateinn"
        };

        public static readonly string[] LaevateinnUnsealAbilities =
        {
            "LRW_UnsealFirstSeal", "LRW_UnsealSecondSeal", "LRW_UnsealLaevateinn"
        };

        public static readonly FloatTweak LaevateinnChargePerAttack = new FloatTweak(
            "laevateinn.progressPerAttack", "Charge build-up per attack (all stages)", 0.2f, 0f, 4f,
            "Seal progress gained per hit. 1.0 = one full seal. Original mod: 0.1.");

        public static readonly FloatTweak LaevateinnUnsealWarmup = new FloatTweak(
            "laevateinn.unsealWarmup", "Unseal ability warmup (s)", 0f, 0f, 10f,
            "Applies to all three unseal abilities. Original mod: 0.3.");

        // Retired keys (the user, 2026-12-14: always on, no setting): "laevateinn.noFireRain" and
        // "laevateinn.finalStaysUnsealed". Never reuse them.

        // Read live by LimbusPatches when an unseal ability finishes.
        public static readonly BoolTweak LaevateinnUnsealSounds = new BoolTweak(
            "laevateinn.unsealSounds", "Unseal sounds", true,
            "Removing a seal plays a sound from Limbus Company (Middlefather's battle sounds), on top of the original " +
            "warmup sound: rl1 for the first seal, 0_4-1 for the second, middlefather_4_1 for the final unseal.\n\n" +
            "Not in the original mod. Applies immediately.");

        // Live (LimbusPatches.ApplySettings swaps each stage's meleeHitSound; user, 2026-12-14).
        public static readonly BoolTweak LaevateinnHitSounds = new BoolTweak(
            "laevateinn.hitSounds", "Hit sounds", true,
            "Each Lævateinn stage's hits play Limbus Company sounds (Middlefather's battle sounds), one of three picked " +
            "at random: sealed middlefather_0_1, 0_3 and 1_1; first seal removed 0_7-1, 0_7-2 and 1_2-1; second seal " +
            "removed 0_9-1, 0_9-2 and 0_8; fully unsealed f_1, f_1-2 and f_1-1.\n\n" +
            "Original mod: the monosword's hit sound. Applies immediately.");

        // Read live by LaevateinnHeatPatches (every 125 ticks).
        public static readonly BoolTweak LaevateinnSpecialHeat = new BoolTweak(
            "laevateinn.specialHeatEffects", "Special heat effects", true,
            "The fully unsealed Lævateinn, lying on the map, in a pawn's hands or in a pawn's inventory:\n" +
            "- heats the room it is in by 600 heat per second (an industrial heater gives 63), with no temperature " +
            "limit, so a closed room keeps getting hotter;\n" +
            "- every ~2 seconds sets one random flammable cell or pawn within 7 tiles on fire, at the largest fire size. The wielder, the cell " +
            "they stand in and what they wear or carry are spared.\n" +
            "- in a pawn's inventory it does the same, and also sets the pawn carrying it on fire.\n\n" +
            "Not in the original mod. Applies immediately. The \"Re-seal Lævateinn\" button on its wielder is always there.");

        // Read live by LimbusGlowPatches (when drawing).
        public static readonly BoolTweak LaevateinnGlowingBlade = new BoolTweak(
            "laevateinn.glowingBlade", "Glowing blade", true,
            "The blade of each unsealed Lævateinn stage (first seal, second seal, fully unsealed) glows dark red, stronger the fewer seals are left, in a " +
            "drafted pawn's hands and lying on the ground. Only a look: it doesn't light up the area. Not shown while " +
            "it is carried sheathed on the back, or on Adaptive Storage shelves that draw their items themselves.\n\n" +
            "Not in the original mod. Applies immediately.");

        public static readonly List<AttackGroup> LaevateinnAttacks = new List<AttackGroup>
        {
            new AttackGroup("Sealed",
                new AttackTweak("LRW_LaevateinnSealed", 0, "sealed edge", "Sealed edge", 2.2f, 20f, 0.5f)),
            new AttackGroup("Unsealed 1",
                new AttackTweak("LRW_LaevateinnFirst", 0, "sealed edge", "Sealed edge", 2f, 20f, 0.5f),
                new AttackTweak("LRW_LaevateinnFirst", 1, "unsealed edge", "Unsealed edge", 2f, 24f, 0.6f, 10f, 0.3f)),
            new AttackGroup("Unsealed 2",
                new AttackTweak("LRW_LaevateinnSecond", 0, "sealed edge", "Sealed edge", 1.8f, 20f, 0.5f),
                new AttackTweak("LRW_LaevateinnSecond", 1, "unsealed edge", "Unsealed edge", 1.8f, 24f, 0.8f, 15f, 0.3f)),
            new AttackGroup("Fully Unsealed",
                new AttackTweak("LRW_Laevateinn", 0, "red hot edge", "Red hot edge", 1.5f, 24f, 1f, 22f, 1f)),
        };

        public static readonly FloatTweak DihuiUnsheatheWarmup = new FloatTweak(
            "dihui.unsheatheWarmup", "Unsheathe ability warmup (s)", 0.3f, 0f, 10f,
            "Original mod: 0.3.");

        // Read live by DihuiBladetrailPatches.
        public static readonly BoolTweak DihuiBladetrailsFollowPawns = new BoolTweak(
            "dihui.bladetrailsFollowPawns", "Bladetrails follow pawns", true,
            "A hit on a pawn leaves no bladetrail on the ground: the pawn carries it instead (a \"bladetrail\" health " +
            "entry, drawn on them), harmless until the wielder sheathes Dihui, when every trail on a pawn pops for the " +
            "sheathe's bladetrail damage, wherever they went. A trail also pops when its time runs out (5 hours, as on the " +
            "ground) and when the pawn dies (then it hits what lies in the corpse's cell). " +
            "A hit on a building always leaves the big bladetrail.\n\n" +
            "Original mod: every hit leaves a small, medium or big trail on the target's cell, which only hurts what " +
            "stands in it when the blade is sheathed. Applies to new hits.");

        // Read live by DihuiBladetrailPatches.Spread. (Key kept from the first version, which also hit them.)
        public static readonly BoolTweak DihuiHitsAdjacent = new BoolTweak(
            "dihui.hitsAdjacentEnemies", "Unsheathed: bladetrails on adjacent enemies", true,
            "When the unsheathed Dihui Star's Blade leaves a bladetrail on what it hit, up to 3 enemy pawns standing next " +
            "to the wielder (picked at random, not downed ones) get a bladetrail too. They take no damage until Dihui is sheathed and " +
            "the trails pop; the attack itself still hits only its target.\n\n" +
            "Not in the original mod. Applies immediately.");

        public static readonly List<AttackGroup> DihuiAttacks = new List<AttackGroup>
        {
            new AttackGroup("Unsheathed",
                new AttackTweak("LRW_DihuiUnsheathed", 0, "edge", "Edge", 1.2f, 12f, 0.9f)),
            new AttackGroup("Sheathed",
                new AttackTweak("LRW_DihuiSheathed", 0, "scabbard", "Scabbard", 1.4f, 6f, -1f)),
        };

        // Read live by LimbusGlowPatches (when drawing).
        public static readonly BoolTweak TianshaGlowingBlade = new BoolTweak(
            "arayashiki.glowingBlade", "Glowing blade", true,
            "The unsheathed Tiansha Star's Blade glows white with a bright pale blue halo in a drafted pawn's hands and lying on the ground. " +
            "Only a look: it doesn't light up the area. Not shown while it is sheathed, or on Adaptive Storage shelves that " +
            "draw their items themselves.\n\n" +
            "Not in the original mod. Applies immediately.");

        public static readonly FloatTweak ArayashikiUnsheatheWarmup = new FloatTweak(
            "arayashiki.unsheatheWarmup", "Unsheathe ability warmup (s)", 0.3f, 0f, 10f,
            "Original mod: 0.3.");

        public static readonly List<AttackGroup> ArayashikiAttacks = new List<AttackGroup>
        {
            new AttackGroup("Unsheathed",
                new AttackTweak("LRW_ArayashikiUnsheathed", 0, "blade", "Blade", 1.4f, 100f, 1f, 15f, 1f)),
            new AttackGroup("Sheathed",
                new AttackTweak("LRW_ArayashikiSheathed", 0, "scabbard", "Scabbard", 1.4f, 18f, -1f)),
        };

        // ───────────────────────── Vanilla Gravship Expanded ─────────────────────────

        public static readonly BoolTweak ContinuousVacRoof = new BoolTweak(
            "gravship.continuousVacRoof", "Continuous vac roof", true,
            "Vacroof borders are no longer per tile and instead border the area of your vacroof");

        public const string GunnerCoreDef = "VGE_GunnerSubpersonaCore";
        public const string OperatorCoreDef = "VGE_OperatorSubpersonaCore";

        public static readonly FloatTweak GunnerCoreMaxTurrets = new FloatTweak(
            "gravship.gunnerCore.maxTurrets", "Gunner subpersona core: max turrets", 4f, 1f, 100f,
            "How many turrets the gunner subpersona core can control at once. Original mod: 1.");

        public static readonly FloatTweak OperatorCoreMaxTurrets = new FloatTweak(
            "gravship.operatorCore.maxTurrets", "Operator subpersona core: max turrets", 1f, 1f, 100f,
            "How many turrets the operator subpersona core (Biotech) can control at once. Original mod: 1.");

        public static readonly FloatTweak GunnerCoreLinkRange = new FloatTweak(
            "gravship.gunnerCore.linkRange", "Gunner subpersona core: control radius", 36f, 1f, 79f,
            "How far (in tiles) a turret can be from the gunner subpersona core to be linked to it. " +
            "Original mod: 36. Max 79 (game limit for range rings). Turrets already linked stay linked.");

        public static readonly FloatTweak OperatorCoreLinkRange = new FloatTweak(
            "gravship.operatorCore.linkRange", "Operator subpersona core: control radius", 36f, 1f, 79f,
            "How far (in tiles) a turret can be from the operator subpersona core to be linked to it. " +
            "Original mod: 36. Max 79 (game limit for range rings). Turrets already linked stay linked.");

        public static readonly BoolTweak AirlockVacBarrier = new BoolTweak(
            "gravship.airlockVacBarrier", "Draw airlock vac barrier", true,
            "Open airlocks show the vac barrier forcefield between their doors while they are powered, switched on and " +
            "not broken down, like the vanilla vac barrier. Unpowered or switched-off airlocks show no forcefield.\n\n" +
            "Each airlock's forcefield color can be changed, copied and pasted from its buttons, like standard vac barriers " +
            "(colors copy between airlocks and barriers).");

        public const string ScannerClusterDef = "VGE_GravshipScannerCluster";

        public static readonly BoolTweak ScannerClusterIndoors = new BoolTweak(
            "gravship.scannerCluster.indoors", "Scanner cluster works indoors", true,
            "The gravship scanner cluster can be operated under a roof.");

        public const string AstronautDef = "VGE_Astronaut";

        public static readonly BoolTweak AstronautHaulAndClean = new BoolTweak(
            "gravship.astronaut.haulAndClean", "Astronaut can haul and clean", true,
            "The astronaut mechanoid also does hauling and cleaning. Order: firefighting, construction, hauling, " +
            "cleaning. Original mod: construction and firefighting only.\n\n" +
            "Applies straight away, to astronauts you already have too. Like the other worker mechs, it skips the " +
            "hauling and cleaning jobs the game doesn't let mechs do (stripping, feeding animals, and so on). Turning " +
            "it off takes the two work types away again.");

        // 1.7/Defs/Astronaut/AstronautBeam.xml (needs Odyssey).
        public const string AstronautBeamDef = "VT_Gun_AstronautBeam";

        public static readonly BoolTweak AstronautBeam = new BoolTweak(
            "gravship.astronaut.beamWeapon", "Astronaut fires beam repeater lasers", true,
            "Gives the astronaut mechanoid a built-in ranged weapon (needs Odyssey): each shot is a single laser of " +
            "Odyssey's beam repeater (5 damage, 0.5 armor penetration, pierces shields). Aiming time 0.2 s, cooldown " +
            "2.3 s. Range 20.9 and accuracy 80/70/55/40%, the charge cycler pistol's (Vanilla Factions Expanded - " +
            "Deserters, charged shot; that mod isn't needed). It isn't " +
            "drawn on the astronaut " +
            "and can't be dropped or taken off. Original mod: melee only.\n\n" +
            "Applies straight away, to astronauts you already have too; turning it off takes the weapon away. With " +
            "Vagrant CE Patch under Combat Extended it fires CE's mech beam repeater laser instead, no ammo, with CE's charge cycler range (12) and accuracy.");

        public const string GravhulkEngineDef = "VGE_GravhulkEngine";

        public static readonly FloatTweak GravhulkFootprintRadius = new FloatTweak(
            "gravship.gravhulk.footprintRadius", "Placement radius", 23.9f, 1f, 79f,
            "Radius around the gravhulk engine in which substructure and grav field extenders can be placed. " +
            "Original mod: 23.9. Max 79 (engine limit).");

        public static readonly FloatTweak GravhulkSubstructureSupport = new FloatTweak(
            "gravship.gravhulk.substructureSupport", "Substructure capacity", 500f, 1f, 100000f,
            "How many substructure tiles the gravhulk engine can support (before facility bonuses). Original mod: 500.");

        public static readonly FloatTweak GravhulkLaunchRange = new FloatTweak(
            "gravship.gravhulk.launchRange", "Launch range", 0f, 0f, 10000f, LaunchRangeTooltip("gravhulk engine"));

        public const string GravjumperEngineDef = "VGE_GravjumperEngine";

        public static readonly FloatTweak GravjumperFootprintRadius = new FloatTweak(
            "gravship.gravjumper.footprintRadius", "Placement radius", 7.9f, 1f, 79f,
            "Radius around the gravjumper engine in which substructure and grav field extenders can be placed. " +
            "Original mod: 7.9. Max 79 (engine limit).");

        public static readonly FloatTweak GravjumperSubstructureSupport = new FloatTweak(
            "gravship.gravjumper.substructureSupport", "Substructure capacity", 100f, 1f, 100000f,
            "How many substructure tiles the gravjumper engine can support (before facility bonuses). Original mod: 100.");

        public static readonly FloatTweak GravjumperLaunchRange = new FloatTweak(
            "gravship.gravjumper.launchRange", "Launch range", 0f, 0f, 10000f, LaunchRangeTooltip("gravjumper engine"));

        public const string GravEngineDef = "GravEngine";

        public static readonly FloatTweak GravEngineFootprintRadius = new FloatTweak(
            "gravship.gravEngine.footprintRadius", "Placement radius", 11.9f, 1f, 79f,
            "Radius around the grav engine (Odyssey's, called \"gravship engine\" with this mod) in which substructure " +
            "and grav field extenders can be placed. Original: 11.9 (set by Vanilla Gravship Expanded; Odyssey alone: " +
            "18.9). Max 79 (engine limit).");

        public static readonly FloatTweak GravEngineSubstructureSupport = new FloatTweak(
            "gravship.gravEngine.substructureSupport", "Substructure capacity", 250f, 1f, 100000f,
            "How many substructure tiles the grav engine can support (before facility bonuses). Original: 250 (set by " +
            "Vanilla Gravship Expanded; Odyssey alone: 500).");

        public static readonly FloatTweak GravEngineLaunchRange = new FloatTweak(
            "gravship.gravEngine.launchRange", "Launch range", 0f, 0f, 10000f, LaunchRangeTooltip("grav engine"));

        private static string LaunchRangeTooltip(string engine) =>
            "How far (in world tiles) the " + engine + " can fly on its own, added to the range its thrusters give. " +
            "This extra range needs no fuel: a trip uses up the free range first and only the rest costs fuel. The " +
            "gravship still needs its thrusters, a fuel tank and controls to launch. Original: 0 (all range comes " +
            "from thrusters). In orbit, range counts for fewer tiles, as for thrusters.";

        public const string PointDefenseTurretDef = "VGE_PointDefenseTurret";

        public static readonly FloatTweak PointDefenseRange = new FloatTweak(
            "gravship.pointDefense.interceptionRange", "Interception range", 14.9f, 1f, 79f,
            "How far (in tiles) the point defense turret intercepts explosive projectiles and incoming drop pods. " +
            "Its range ring follows this value. Original mod: 14.9. Max 79 (game limit for range rings).\n\n" +
            "With Chapter 2, an active warcomputer replaces this with its own range (Chapter 2 section > Warcomputer).");

        public static readonly FloatTweak PointDefenseWarcomputerRange = new FloatTweak(
            "gravship2.warcomputer.pointDefenseRange", "Point defense interception range", 19.9f, 1f, 79f,
            "Interception range (in tiles) of your point defense turrets while an active warcomputer is on the map. " +
            "It replaces the normal interception range set in the Chapter 1 section, and the turret shows it as a " +
            "green ring. Original mod: 19.9. Max 79 (game limit for range rings).");

        // Chapter 2's 3x1 targeting console (VanillaGravshipExpanded2.Building_TargetingConsole).
        public const string TargetingConsoleDef = "VGE_TargetingConsole";

        public static readonly FloatTweak TargetingConsoleLinkRange = new FloatTweak(
            "gravship2.targetingConsole.linkRange", "Targeting console: link range", 55f, 1f, 79f,
            "How far (in tiles) a gravship artillery piece can be from the targeting console to be linked to it. " +
            "Original mod: 55. Max 79 (game limit for range rings). Artillery already linked stays linked.");

        // Chapter 2's hellpod warpod (a CompProperties_Transporter, massCapacity 150).
        public const string HellpodDef = "VGE_Warpod_Hellpod";

        public static readonly FloatTweak HellpodCapacityMultiplier = new FloatTweak(
            "gravship2.hellpod.capacityMultiplier", "Hellpod capacity multiplier", 1f, 0.1f, 100f,
            "Multiplies how much a hellpod can carry. Original mod: 1x, 150 kg; 2x is 300 kg. Applies immediately, " +
            "also to hellpods that are already built or being loaded.");

        public const string AgrocellDef = "VGE_Agrocell";
        public const string GravshipCapacitorDef = "VGE_GravshipCapacitor";

        public static readonly BoolTweak GravtechSlimFrames = new BoolTweak(
            "gravship.gravtech.slimFrames", "Slim agrocell and gravship capacitor frames", true,
            "Removes the light grey surround from the agrocell and gravship capacitor (floor battery) textures and turns " +
            "their dark grey border into the standard black outline, so the floor they sit on stays visible.");

        public static readonly BoolTweak AgrocellSoilPlants = new BoolTweak(
            "gravship.gravtech.agrocellSoilPlants", "Agrocells mimic VFE artificial ecosystem", true,
            "Agrocells can grow everything that can be sown on soil (trees, devilstrand, ...) on top of their " +
            "hydroponic plants, and their fertility goes from 320% to 350%, the same as Vanilla Furniture Expanded's " +
            "artificial ecosystem. Like the artificial ecosystem, the usual soil rules still apply: trees can't be " +
            "sown under a roof and need free space around them. Turning this off switches agrocells growing a " +
            "soil-only plant back to their default plant.");

        // VGE's 2x1 compact benches; 1.7/Patches/CompactBenchMirrors.xml adds a mirrored copy of each.
        public static readonly string[] CompactBenchDefs =
        {
            "VGE_CompactStove", "VGE_CompactDrugLab", "VGE_CompactMachiningTable", "VGE_CompactSmithy",
            "VGE_CompactTailor", "VGE_CompactRefinery"
        };

        /// <summary>The mirrored copy's defName: VGE_CompactStove → VT_CompactStove_Mirrored.</summary>
        public static string MirroredCompactBenchDef(string original) =>
            "VT_" + (original.StartsWith("VGE_") ? original.Substring(4) : original) + "_Mirrored";

        // Read at load by Patches/CompactBenchMirrors.xml (PatchOperationTweakEnabled), so a change needs a restart.
        public static readonly BoolTweak CompactBenchMirrors = new BoolTweak(
            "gravship.compactBenches.mirrored", "Mirrored compact benches", true,
            "Adds a mirrored version of each two-cell compact bench (stove, drug lab, machining table, smithy, tailor " +
            "bench, biofuel refinery): the work spot is in front of the other half of the bench, and the art is " +
            "mirrored to match. Right-click a compact bench in the build menu to pick its mirrored version. Everything " +
            "else (cost, research, bills, facilities) is the same as the original.\n\n" +
            "Takes effect after restarting RimWorld. Turning it off removes the mirrored benches from the game: built " +
            "ones in a save are lost when it loads.");

        // ───────────────────────── [sbz] Gravship Storage ─────────────────────────

        public static readonly string[] TierOneShelfDefs =
        {
            "sbz_GravshipShelf", "sbz_SmallGravshipShelf", "sbz_GravshipGlassShelf", "sbz_SmallGravshipGlassShelf"
        };

        public const int TierOneShelfItemsPerTile = 6;

        public static readonly BoolTweak TierOneShelfBuff = new BoolTweak(
            "gravshipStorage.tierOneShelfBuff", "Gravship Tier 1 shelves unit size buff", true,
            "Gravship shelf, small gravship shelf and both gravship glass shelves hold 6 stacks per tile. " +
            "Descriptions and item layout are updated to match. Shelves that are already built pick up the new " +
            "capacity when the save is reloaded; if you turn this off, stacks over the old limit are hauled away.");

        // [sbz] Fridge (sbz.NeatStorageFridge): the 1x1 "fridge" holds 2 stacks.
        public const string SbzFridgeDef = "sbz_Fridge";
        public const int SbzFridgeStacks = 5;

        public static readonly BoolTweak SbzFridgeFiveStacks = new BoolTweak(
            "sbzFridge.fridgeFiveStacks", "Single fridge unit stack capacity 5", true,
            "The single (1x1) fridge holds 5 stacks instead of 2. Its description is updated, and the stacks are drawn " +
            "smaller, 3 on the top shelf and 2 on the bottom one, so they fit inside the fridge. Fridges that are " +
            "already built pick up the new capacity when the save is reloaded; if you turn this off, stacks over the " +
            "old limit are hauled away.");

        // ───────────────────────── Dlc collaboration - Void universe ─────────────────────────

        public const string VoidThrusterDef = "UV_VoidThruster";
        public const string GravFieldAmplifierDef = "VGE_GravFieldAmplifier";
        public const string FloorGravFieldAmplifierDef = "FMGA_GravFieldAmplifier";

        public static readonly FloatTweak VoidThrusterMaxPerShip = new FloatTweak(
            "voidUniverse.voidThruster.maxPerShip", "Max per gravship", 2f, 1f, 100f,
            "How many void thrusters a single gravship can have connected to its engine. The description is updated " +
            "to match. Original mod: 1.\n\nIf you lower it, extra thrusters that are already connected may stay " +
            "connected until they are rebuilt or the save is reloaded.");

        public static readonly BoolTweak GravExtendersInVoidRadius = new BoolTweak(
            "voidUniverse.voidExtender.gravExtendersInVoidRadius", "Allow grav field extenders in the extended radius", true,
            "Grav field extenders and amplifiers can be placed anywhere inside the purple radius that void grav field " +
            "extenders add around a grav engine (+1 tile per void extender), not only inside the engine's normal " +
            "radius. The placement lines turn green to match.\n\nApplies to every building that extends the " +
            "substructure area and must be placed near a grav engine: the grav field extender, the grav field " +
            "amplifier, and the floor-mounted extender and amplifier.\n\nNeeds Vanilla Gravship Expanded - Chapter 1, " +
            "which lets these buildings connect to the engine from that far.");

        // ───────────────────────── Playable Apocriton ─────────────────────────

        public const string ApocritonDef = "PA_Apocriton";

        // ───────────────────────── Vanilla Factions Expanded - Pirates ─────────────────────────

        public const string HazardHelmetDef = "VFEP_WarcasketHelmet_Hazard";

        // Read live by HazardHelmetPatches, so it applies without a restart.
        public static readonly BoolTweak HazardHelmetRetexture = new BoolTweak(
            "vfep.hazardHelmet.retexture", "Retexture the hazard warcasket helmet", true,
            "Replaces the hazard warcasket helmet's art (front, side and back, and its item icon) with a gas-mask " +
            "style helmet: a respirator snout fed by a tube, side filters and cheek guards wrapping round to the back. " +
            "The warcasket colour tints the shell, the back of the head and the respirator; the cheek guards, side " +
            "filters, rear bolts, collar and glass keep their own colour. Stats are unchanged. Applies immediately, also to " +
            "helmets already worn.");

        // ───────────────────────── Vanilla Nutrient Paste Expanded ─────────────────────────

        public const string PasteGrinder1x2Def = "VT_NutrientPasteGrinderCompact";

        // Read at load by Patches/PasteGrinder1x2.xml (PatchOperationTweakEnabled), so a change needs a restart.
        public static readonly BoolTweak PasteGrinder1x2Enabled = new BoolTweak(
            "vnpe.pasteGrinder1x2.enabled", "1x2 nutrient paste grinder", true,
            "Adds \"nutrient paste grinder (1x2)\" to the pipe networks build menu, next to the 3x3 grinder: the same " +
            "machine in two cells, rotatable. Same cost, power, research and grinding speed as the original; hoppers " +
            "and paste pipes connect to any cell next to it.\n\n" +
            "Takes effect after restarting RimWorld. Turning it off removes the building from the game: built ones in a " +
            "save are lost when it loads.");

        // Retired key, never reuse: "vnpe.hiddenPastePipe.enabled" (the hidden paste pipe toggle, removed 2026-12-06).

        // ───────────────────────── Vanilla Psycasts Expanded ─────────────────────────

        public const string TimeskipMeditationDef = "VPE_TimeskipMeditation";
        public const string TimeReversalDef = "VPE_TimeReversal";

        // Read live by PsycastComaPatches, so they apply without a restart.
        public static readonly BoolTweak TimeskipMeditationNoComa = new BoolTweak(
            "vpe.timeskipMeditation.noComa", "Timeskip meditation doesn't cause a psychic coma", true,
            "The Chronopath's timeskip meditation no longer puts the caster in a psychic coma (original: 24 hours, " +
            "scaled by psychic sensitivity). It still ages the caster by 5 years, grants psycast experience and " +
            "refills psyfocus. The psycast's description and its coma line are updated to match. Applies immediately.");

        public static readonly BoolTweak TimeReversalNoComa = new BoolTweak(
            "vpe.timeReversal.noComa", "Time reversal doesn't cause a psychic coma", true,
            "The Chronopath's time reversal (ages the caster by 5 years, de-ages the target by 10) no longer puts the " +
            "caster in a psychic coma (original: 12 hours, scaled by psychic sensitivity). The psycast's description " +
            "and its coma line are updated to match. Applies immediately.");

        // ───────────────────────── Vanilla Recycling Expanded ─────────────────────────

        public const string AlloypackSplitterDef = "VRecyclingE_AlloypackSplitter";

        public static readonly FloatTweak AlloypackSplitterSpeed = new FloatTweak(
            "vre.alloypackSplitter.speedMultiplier", "Alloypack splitter speed multiplier", 1f, 1f, 10f,
            "How many times faster the alloypack splitter turns each stabilized alloypack into steel, plasteel and " +
            "gold. Original mod: 1x, 15000 ticks (6 in-game hours) per alloypack; 10x makes it 1500 ticks (36 " +
            "minutes). The output per alloypack and the power use stay the same. Applies immediately, also to " +
            "splitters that are already working.");

        // ───────────────────────── Vagrant Tweaks - Additions ─────────────────────────

        public const string BioticorDef = "VT_Mech_Bioticor";

        // Read at load by Patches/Bioticor.xml (PatchOperationTweakEnabled), so a change needs a restart.
        public static readonly BoolTweak BioticorEnabled = new BoolTweak(
            "additions.bioticor.enabled", "Bioticor mechanoid", true,
            "Adds the bioticor, a large worker mech gestated in the large mech gestator (High mechtech research, 5 " +
            "gestation cycles, 250 steel, 8 components and a high subcore). Bandwidth 4, speed 2.2, armor and health " +
            "between a legionary's and a tunneler's. It is a copy of Alpha Mechs' geneticor with white vanilla-style " +
            "plating.\n\n" +
            "Work, by starting priority: doctoring (surgical inspection included), research jobs (research benches, " +
            "scanners, xenogerms, studying, hacking; genetics work too when Vanilla Genetics Expanded is loaded), " +
            "cleaning, hauling. Skill level 12, used for its Medicine and Intellectual stats too.\n\n" +
            "Needs Biotech. Takes effect after restarting RimWorld. Turning it off removes the mech from the game: " +
            "bioticors in a save are lost when it loads.");

        // Read at load by Patches/WallTemp.xml (PatchOperationTweakEnabled), so a change needs a restart.
        public static readonly BoolTweak WallTempEnabled = new BoolTweak(
            "additions.wallTemp.enabled", "Over-the-wall industrial cooler and wall-mounted industrial heater", true,
            "Adds two buildings to the Temperature build menu, two cells long, that leave the wall in place:\n\n" +
            "- Over-the-wall industrial cooler: built on top of two wall cells; cools one side and blows hot air out " +
            "the other. Removed with the wall under it.\n" +
            "- Wall-mounted industrial heater: built on the two floor cells in front of a wall and heats them. " +
            "Removed with its wall.\n\n" +
            "Same cost, power, heating/cooling, research and work as Vanilla Temperature Expanded's industrial " +
            "cooler and heater, but they don't need that mod.\n\n" +
            "Takes effect after restarting RimWorld. Turning it off removes both buildings from the game: built ones " +
            "in a save are lost when it loads.");

        public const string TunnelerDef = "Mech_Tunneler";

        // Read live by TunnelerPatches, so it applies without a restart.
        public static readonly BoolTweak TunnelerDeepDrills = new BoolTweak(
            "additions.tunneler.deepDrills", "Tunnelers can use deep drills", true,
            "Colony tunnelers also operate deep drills, as part of their Mining work. Vanilla lets mechs mine but " +
            "marks deep drilling as work mechs can't do.\n\n" +
            "They drill at the same speed they mine, with full yield. Needs Biotech. Applies immediately.");

        public const string CryptosleepCasketDef = "CryptosleepCasket";

        public static readonly BoolTweak CasketNoInteractionSpot = new BoolTweak(
            "additions.cryptosleepCasket.noInteractionSpot", "Cryptosleep casket has no interaction spot", true,
            "The cryptosleep casket no longer reserves the cell beside it, so other buildings can be placed there. " +
            "Pawns still enter it and carry others into it from any free cell next to it, and sleepers come out " +
            "there too.\n\nThe regular cryptosleep casket and the floor cryptosleep casket, not the ship's. Applies immediately.");

        public const string FloorCryptosleepCasketDef = "VT_FloorCryptosleepCasket";

        // Read at load by Patches/FloorCryptosleepCasket.xml (PatchOperationTweakEnabled), so a change needs a restart.
        public static readonly BoolTweak FloorCryptosleepCasketEnabled = new BoolTweak(
            "additions.floorCryptosleepCasket.enabled", "Floor cryptosleep casket", true,
            "Adds \"floor cryptosleep casket\" to the Gravship build menu (under More; the Odyssey menu without " +
            "Vanilla Gravship Expanded): the same 1x2 casket set into the floor under a glass deck cover, so pawns " +
            "can walk over it (like the floor-mounted gravship shield generators). Needs Odyssey, and the basic " +
            "gravtech and cryptosleep research. Same cost and use as the original.\n\n" +
            "Takes effect after restarting RimWorld. Turning it off removes the building from the game: built ones in a " +
            "save are lost when it loads, along with anyone sleeping in them.");

        public const string CaduceusDef = "VT_Caduceus";

        // Read at load by Patches/Caduceus.xml (PatchOperationTweakEnabled), so a change needs a restart.
        public static readonly BoolTweak CaduceusEnabled = new BoolTweak(
            "additions.caduceus.enabled", "Caduceus", true,
            "Adds Caduceus, Rien's vial from Limbus Company: a relic-class melee weapon found like Limbus Relic " +
            "Weapons' relics (exotic traders, quest rewards, ideoligion relics). In a fight the vial shifts into nine " +
            "weapon forms, a different one every few strikes; psychically deaf bearers get the deadliest forms more " +
            "often. Once it has taken all nine shapes, its bearer can use Furioso replica, a flurry of dashes and " +
            "strikes that grants Indulgence in the prescripts.\n\n" +
            "Takes effect after restarting RimWorld. Turning it off removes Caduceus from the game: any in a save are " +
            "lost when it loads.");

        // Live (CaduceusPatches.ApplySettings swaps the forms' meleeHitSound; user, 2026-12-13).
        public static readonly BoolTweak CaduceusLimbusSounds = new BoolTweak(
            "additions.caduceus.limbusSounds", "Limbus sounds", true,
            "Caduceus' forms hit with Limbus Company's sounds, a few per form picked at random. Off, every form " +
            "hits with the monosword's sound.");

        // Live (CaduceusSwap.SwapTo; CaduceusPatches.ApplySettings for the equip sound).
        public static readonly BoolTweak CaduceusSwapSound = new BoolTweak(
            "additions.caduceus.swapSound", "Swap sound", true,
            "Plays Limbus Company's shape-changing sound whenever Caduceus changes form (and back to the vial, and at " +
            "every set of Furioso replica), and silences the monosword's equip sound Caduceus otherwise makes when " +
            "picked up. Off, swaps make no sound, whatever the Limbus sounds setting, and equipping it plays the " +
            "monosword's equip sound.");

        // Retired keys (user, 2026-12-13: the Furioso replica delays are fixed now, CaduceusMath), never reuse:
        // "additions.caduceus.furiosoDelay", "additions.caduceus.furiosoStrikeDelay".

        // Read when an orbital trade ship arrives (OrbitalTraderPatches), so it applies to the next ship.
        public static readonly BoolTweak OrbitalTraderScaling = new BoolTweak(
            "additions.orbitalTraderScaling.enabled", "Orbital trader goods and silver scale with colony wealth", false,
            "Orbital trade ships bring more silver, bigger stacks and more different goods the richer the colony is. " +
            "Normally they carry 2000-4000 silver whatever your wealth.\n\n" +
            "Each multiplier below = its slider x colony wealth / 1,000,000, never below 1x. Colony wealth is the " +
            "total wealth of the map the ship arrives at (the History tab number).\n\n" +
            "Ships already in orbit keep their stock; applies to ships that arrive from now on. Off by default.");

        // Was the single scaling factor before the split into three sliders; kept as the silver slider (never rename).
        public static readonly FloatTweak OrbitalTraderScalingFactor = new FloatTweak(
            "additions.orbitalTraderScaling.factor", "Silver Multiplier", 10f, 1f, 20f,
            "The silver multiplier for traders per million wealth: silver x (this x colony wealth / 1,000,000), never " +
            "below 1x.\n\n" +
            "10 (default): 1x up to 100,000 wealth, 5x at 500,000, 10x at 1,000,000 (about 30,000 silver), 20x at " +
            "2,000,000.\n1: 1x up to 1,000,000, 2x at 2,000,000.");

        public static readonly FloatTweak OrbitalTraderVolumeFactor = new FloatTweak(
            "additions.orbitalTraderScaling.volumeFactor", "Volume Multiplier", 5f, 1f, 20f,
            "The factor on the amount stock items grow in quantity per million wealth: every stack the trader sells " +
            "(resources, food, drugs, medicine, components, ...) x (this x colony wealth / 1,000,000), never below " +
            "1x.\n\n" +
            "5 (default): 1x up to 200,000 wealth, 5x at 1,000,000, 10x at 2,000,000.\n\n" +
            "Single items (weapons, apparel, furniture, animals, slaves) are not stacks and stay as generated.");

        public static readonly FloatTweak OrbitalTraderVarietyFactor = new FloatTweak(
            "additions.orbitalTraderScaling.varietyFactor", "Variety Multiplier", 3f, 1f, 20f,
            "The multiplier of the amount of unique items sold per million wealth: this x colony wealth / 1,000,000, " +
            "never below 1x. It multiplies how many different item types the trader rolls in each category (raw " +
            "food, drugs, textiles, ...), how many weapons, apparel and other single items it brings, how many " +
            "animal species and how many techprints. Limited by how many different items exist in each " +
            "category.\n\n" +
            "3 (default): 1x up to about 333,000 wealth, 3x at 1,000,000, 6x at 2,000,000.");

        public static BoolTweak FindBool(string key)
        {
            foreach (var field in typeof(Tweaks).GetFields(BindingFlags.Public | BindingFlags.Static))
                if (field.FieldType == typeof(BoolTweak) && field.GetValue(null) is BoolTweak t && t.Key == key)
                    return t;
            return null;
        }

        public static IEnumerable<AttackTweak> AllLimbusAttacks()
        {
            foreach (var list in new[] { LaevateinnAttacks, DihuiAttacks, ArayashikiAttacks })
                foreach (var group in list)
                    foreach (var attack in group.Attacks)
                        yield return attack;
        }
    }
}
