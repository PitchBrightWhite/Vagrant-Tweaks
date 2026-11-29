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

        public static readonly List<AttackGroup> DihuiAttacks = new List<AttackGroup>
        {
            new AttackGroup("Unsheathed",
                new AttackTweak("LRW_DihuiUnsheathed", 0, "edge", "Edge", 1.2f, 12f, 0.9f)),
            new AttackGroup("Sheathed",
                new AttackTweak("LRW_DihuiSheathed", 0, "scabbard", "Scabbard", 1.4f, 6f, -1f)),
        };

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
            "Vanilla gravship engine: 7.9. Max 79 (engine limit).");

        public static readonly FloatTweak GravhulkSubstructureSupport = new FloatTweak(
            "gravship.gravhulk.substructureSupport", "Substructure capacity", 500f, 1f, 100000f,
            "How many substructure tiles the gravhulk engine can support (before facility bonuses).");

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
