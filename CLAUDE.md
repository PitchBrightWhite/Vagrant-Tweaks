# Vagrant Tweaks — maintenance guide

Personal RimWorld **1.7** mod (`vagrant.vagranttweaks`, author "Vagrant"). It changes other mods **at runtime**
(Harmony + reflection + editing loaded Defs) instead of editing their files. Every tweak is a Mod Settings entry,
and every target mod is optional: if it isn't loaded, its tweaks are skipped silently.

## Repository layout

```
Vagrant-Tweaks/              ← this repo (git, branch main, no remote yet)
├─ CLAUDE.md                 ← this guide (not part of the mod)
├─ .gitignore / .gitattributes
└─ VagrantTweaks/            ← the mod itself; this folder is what RimWorld loads
   ├─ About/About.xml
   ├─ LoadFolders.xml
   ├─ 1.7/Assemblies/VagrantTweaks.dll   ← built output, committed on purpose
   ├─ Source/                ← C# project (Source/obj is ignored)
   └─ Textures/VagrantTweaks/
```

The game runs the **installed copy** at
`C:\Program Files (x86)\Steam\steamapps\common\RimWorld\Mods\VagrantTweaks`, which is a plain copy of
`VagrantTweaks/` (not a link). Changes made in the repo do nothing in-game until they're deployed (see below).

## Ground rules

- **The repo is the master copy.** Make every change here, then deploy it to the installed folder.
- **The user sometimes edits the installed copy by hand.** For example, they retouched the
  `Textures/VagrantTweaks/Gravtech/*.png` textures there after generation. **Before deploying, compare the two
  copies.** If the installed copy has changes that aren't in the repo, tell the user and ask before overwriting. If
  they want to keep the changes, copy them into the repo first. Never regenerate or overwrite assets without asking.
- **Never edit the target mods' files** (Steam workshop folders). Patch them at runtime from here. Some target mods
  have an `_edited_backup/` folder holding the user's old hand edits; leave those alone.
- **Ask before making changes the user didn't ask for** (behaviour changes, extra rules, side effects of a request).
  The user wants to be consulted. Mention any bugs you find, but ask before fixing them.
- **Defaults:** number fields default to the target mod's original value, and new toggles default to **on**. Use the
  user's wording for labels; fix only obvious typos, and say that you did.
- **Never rename a settings key or a saved-data key.** Keys are stored in the user's config and saves, so renaming one
  silently resets the value. Labels can change freely.
- **Git:** commit only when the user asks, and never push unless asked (there's no remote yet). Commit the rebuilt
  `VagrantTweaks/1.7/Assemblies/VagrantTweaks.dll` together with the source changes that produced it, so a clone is
  always a working mod.

## Versioning

- The mod's version lives in two places, which must match: `<modVersion>` in `VagrantTweaks/About/About.xml` (shown
  in RimWorld's mod list) and `<Version>` in `VagrantTweaks/Source/VagrantTweaks.csproj` (stamped on the DLL).
- **1.0** is the first published release (the user's choice). It covers everything up to and including the Void
  universe tweaks and the section renames.
- **1.1.1** (the user's choice) adds the over-the-wall industrial cooler / wall-mounted industrial heater and the
  mirrored compact benches. Not committed or tagged yet: it goes in one commit with both features, tagged `v1.1.1`.
- Change the version only when the user asks (they decide what a release is). Bump both places, rebuild, and when the
  user asks for the release commit, tag it `v<version>` (for example `v1.0`) on that commit.

## Build, deploy, test

Build (from the repo root):

```bash
dotnet build "VagrantTweaks/Source/VagrantTweaks.csproj" -c Release -v q -nologo
```

The DLL goes to `VagrantTweaks/1.7/Assemblies/VagrantTweaks.dll`, inside the repo, not the game.

Deploy to the game. First check for hand edits in the installed copy:

```bash
M="/c/Program Files (x86)/Steam/steamapps/common/RimWorld/Mods/VagrantTweaks"
diff -rq --exclude=obj VagrantTweaks "$M"
```

Any difference other than the files you just changed, or a leftover `CLAUDE.md` (see below), means the installed
copy was edited; ask the user before continuing. Then copy the mod over, skipping build intermediates and any `CLAUDE.md`, and check the result:

```bash
tar --exclude=obj --exclude=CLAUDE.md -cf - -C VagrantTweaks . | tar -xf - -C "$M"
rm -f "$M/CLAUDE.md"
diff -rq --exclude=obj VagrantTweaks "$M"
```

- **Keep `CLAUDE.md` out of the installed mod folder.** The guide belongs only at the repo root, so never put a
  `CLAUDE.md` inside `VagrantTweaks/` or copy one into the installed folder. If the installed folder has one (an
  old guide from before the repo existed), delete it when deploying, as above, and say that you did.
- **RimWorld must be closed** to deploy. While the game runs, the DLL is locked, and copying fails with
  "Device or resource busy". Ask the user to close the game, then retry.
- Deploying only adds and overwrites files. If a file was deleted or renamed in the repo, delete the old one from the
  installed folder too.
- The project compiles against the game's own .NET 10 runtime DLLs (`System.Private.CoreLib`, `System.Runtime`,
  `System.Collections`, `System.Linq`, …), Unity stubs and Harmony's 1.7 build, all referenced from the RimWorld
  install. Anything outside those references won't compile. For example, `System.Text.RegularExpressions` isn't
  referenced, so parse strings by hand or add the reference from the RimWorld folder.
- Changes take effect on the next game start. Settings changes apply live when the settings window closes.
- Nothing can be tested from here. After deploying, tell the user exactly what to check in-game, and say plainly that
  it hasn't been verified in-game.
- **Line endings:** `.gitattributes` has `* text=auto`, so git stores text files with LF. Working copies on Windows
  may be CRLF. Keep each file's existing style when editing; scripted edits that flip line endings make the whole
  file look rewritten in diffs.

## Mod files (paths inside `VagrantTweaks/`)

| File | Purpose |
|---|---|
| `About/About.xml` | Metadata. Its description lists every feature, grouped by target mod. Keep it in sync, and add new target mods to `loadAfter`. |
| `Source/Tweaks.cs` | **Every setting**: `FloatTweak(key, label, default, min, max, tooltip)` and `BoolTweak(key, label, default, tooltip)`, plus target def names as constants. Limbus attack stats use `AttackTweak` / `AttackGroup`. |
| `Source/VagrantTweaksSettings.cs` | Stores **only values that differ from the default** (`Dictionary<string,float>`). `IsChanged(key)` drives the reset icons. |
| `Source/VagrantTweaksStartup.cs` | `[StaticConstructorOnStartup]`: calls each `XPatches.Init(harmony)` inside `Safe(...)`, then `ApplyAll()`. `ApplyAll` also runs from `WriteSettings` when the settings window closes. |
| `Source/VagrantTweaksMod.cs` | Settings UI (scroll view, sections, widgets). |
| `Source/*Patches.cs` | One static class per feature area (see the feature map below). |
| `Source/Tools/` | Asset generators: `GenResetIcon.py`, `GenSlimFrameTextures.py`, `GenVacRoofTextures.ps1`, `GenBioticorTextures.py`, `GenWallTempTextures.py`, `GenCompactMirrorTextures.py`. |
| `1.7/Defs/`, `1.7/Patches/` | The mod's own defs (the bioticor, the wall cooler/heater, the astronaut beam emitter) and XML patches. `Source/PatchOperationTweakEnabled.cs` is a patch operation that branches on a `BoolTweak` key (`<tweak>`, `<match>`, `<nomatch>`), for toggles that add or remove defs; settings are read at load, so those need a restart. |
| `Textures/VagrantTweaks/` | The mod's own textures: `UI/ResetField.png`, `VacRoof/`, `Gravtech/`, `Bioticor/`, `WallTemp/`, `CompactMirrored/`, `Astronaut/` (a transparent 64×64 image). The `Gravtech/` ones were hand-edited after generation, so the generator's output no longer matches them. |

## Adding a tweak (checklist)

1. **Investigate the target first.** Decompile its DLL (see "Researching target mods") and read the relevant
   defs/XML. Find where the value is actually read, and whether something else (another mod or a patch) overrides it.
2. Add the `FloatTweak` / `BoolTweak` to `Tweaks.cs`.
   - **Key:** dotted and namespaced by area, for example `gravship.pointDefense.interceptionRange` or
     `gravship2.warcomputer.pointDefenseRange`.
   - **Tooltip:** what it does, the original mod's value, and any limits or caveats.
3. Implement it in the right `*Patches.cs`, or a new one:
   - `public static bool Available`, set only once everything it needs was found.
   - `Init(Harmony)` resolves types, defs and fields, and applies patches. Return early, with a `Log.Warning`, if the
     target changed shape.
   - `ApplySettings()` must be **safe to call repeatedly**. Snapshot the original values in `Init` so turning a toggle
     off restores them. Heavy toggles keep a `bool? lastApplied` and only do work when the value changes.
   - In a running game, refresh what's on the map, for example `Thing.Notify_ColorChanged()`,
     `map.mapDrawer.WholeMapChanged(MapMeshFlagDefOf.Things)` or `map.substructureGrid.MarkDirty()`.
4. Register it in `VagrantTweaksStartup`: `Init` in the constructor, and `ApplySettings` in `ApplyAll` if it has one.
5. Add the UI row in `VagrantTweaksMod.cs`, in the target mod's section, inside the right `H2` subsection. Guard it
   with the patch's `Available` flag.
6. Update the description in `About/About.xml`.
7. Build, deploy, then tell the user what to check in-game.

## Conventions and patterns

- **Soft dependencies only.** Never reference a target mod's assembly at compile time. Use these instead:
  - `AccessTools.TypeByName("Namespace.Type")`, `AccessTools.Field/Method/PropertyGetter`, `FieldRefAccess`;
  - `DefDatabase<ThingDef>.GetNamedSilentFail`;
  - a manual `harmony.Patch(...)`, never `[HarmonyPatch]` attributes on target-mod types;
  - matching a comp-properties type by name, for example `cp.GetType().FullName == "...CompProperties_PointDefence"`;
  - for public static methods of other mods, a delegate via `Delegate.CreateDelegate`, for example VGE2's
    `WarcomputerHelper.IsWarcomputerPresent` and VGE's `Dialog_NoLimitColorPicker.ColorValueBar`.
- **Prefer changing defs over patching code** when the target reads the value live:
  - comp properties, read through `Props`;
  - `VerbProperties`, which built things share with the def by reference;
  - `statBases`, `maxItemsInCell`, `fertility`;
  - `graphicData` swaps, followed by `def.graphic = def.graphicData.Graphic` and `Notify_ColorChanged()` on spawned
    things.
- **Inherited getters:** Harmony must patch the method on the type that declares it. `AccessTools.PropertyGetter`
  can return an inherited getter reflected through the subclass, so re-resolve it with
  `AccessTools.DeclaredPropertyGetter(getter.DeclaringType, name)`.
- **Overriding another mod's postfix:** add your own postfix with `priority = Priority.Last`, as the warcomputer
  range does.
- **Per-thing saved state:** add a `ThingComp` to the target defs in `Init` (`def.comps.Add(new CompProperties(typeof(...)))`)
  and prefix its Scribe keys with `vagrantTweaks_`. Example: `CompAirlockBarrier` stores the airlock barrier colour.
  Saves stay loadable if the mod is removed.
- **Errors:** inside per-frame or per-tick patches, wrap the body in try/catch and use `Log.ErrorOnce(msg, id)`.
  The ids `0x56A61A01`–`0x56A61A09` are taken (Limbus seal ×2, vac roof, scanner, airlock, the airlock colour
  button's `groupKey`, the Void universe extender placement check and ghost lines, and the Skipdoor pathing fix), and
  `0x56A61A0A` is the apocriton shield fix, `0x56A61A0B` the bioticor skill fix, `0x56A61A0C` the wall cooler/heater patches, `0x56A61A0D` the mirrored compact benches, `0x56A61A0E` the astronaut work setup, `0x56A61A0F` the astronaut beam emitter. Use `0x56A61A10` next.
- **Range caps:** `GenDraw.DrawRadiusRing` can't draw past `GenRadial.MaxRadialPatternRadius` (about 79), so cap
  range fields at 79 and clamp when applying.

## Settings UI conventions (`VagrantTweaksMod.cs`)

- **Section order and names:**
  1. "Limbus Relic Weapons - Tweaks"
  2. "Vanilla Gravship Expanded - Chapter 1 - Tweaks"
  3. "Vanilla Gravship Expanded - Chapter 2 - Tweaks"
  4. "[sbz] Gravship Storage - Tweaks"
  5. "Dlc collaboration Void universe - Tweaks"
  6. "VPE Skipdoor Pathing Redux - Tweaks"
  7. "Vanilla Expanded Framework - Tweaks"
  8. "Playable Apocriton - Tweaks"
  9. "Vagrant Tweaks - Additions" (new content this mod adds itself, not a tweak to another mod)

  Names follow the pattern "mod name - Tweaks" (the user's choice). Each `H1` section belongs to one target mod. A tweak goes in the section of the mod that **owns the thing it
  changes**. For example, the warcomputer is a Chapter 2 building, so its point-defence setting lives in Chapter 2
  even though the turret is from Chapter 1.
- **Missing mod:** show a `Note(...)` ("… is not active. These tweaks are skipped.") and skip the section. Detect the
  mod with `ModActive(packageId)`, which also matches the `_steam` suffix, or with the patch class's `Present` flag.
- **Subsections:** `H2` subsections are named after the in-game thing ("Subpersona cores", "Scanner cluster",
  "Point defense turret", "Floor buildings", "Astronaut", "Gravhulk engine", "Warcomputer", "Void thruster",
  "Void grav field extender"). Draw one only when its patch is
  `Available`.
- **Widgets:**
  - `Field` and `IntField` for numbers, `Toggle` for booleans, `Foldout` for the Limbus weapon groups.
  - `Note` for always-on fixes, for example "Fix (always on): …".
  - Fire damage fields use `FireColor` (orange).
- **Resetting:** every row has a ↺ per-field reset icon that appears when the value differs from its default.
  **There is deliberately no "Reset all" button**; the user asked for it to be removed.
- Indented rows are pinned to `rightEdge`, and the listing uses `maxOneColumn = true`. Both prevent layout bugs, so
  don't remove them.

## Feature map

| Area / target mod (packageId, workshop id) | File | Features |
|---|---|---|
| Limbus Relic Weapons (`thekiborg.LimbusWeapons`, 3793643834) | `LimbusPatches.cs` | **Always-on fix:** Laevateinn despawning itself when its seal reverts while stored. Laevateinn charge per attack and unseal warmup. Dihui and Tiansha Star's Blade (Arayashiki) unsheathe warmups. Per-attack cooldown, damage, armor pen, and fire amount/chance. |
| VE Gravship Chapter 1 (`vanillaexpanded.gravship`, 3609835606) | `VacRoofPatches.cs` | Continuous vac-barrier roof borders (textures in `Textures/VagrantTweaks/VacRoof`). |
| | `GravshipPatches.cs` | Gunner and operator subpersona core max turrets and control radius (`Building_TargetingTerminal.MaxLinkedTurrets` / `LinkRange`). Gravhulk engine placement radius and substructure capacity. |
| | `ScannerPatches.cs` | Scanner cluster works indoors. **Always-on fix:** keeps the scan target and progress on load (only for saves made with this version). |
| | `PointDefensePatches.cs` | Point defense turret interception range (comp props plus gun verb range). Also the Chapter 2 warcomputer override (see below). |
| | `GravtechPatches.cs` | Slim agrocell and gravship capacitor frames (texture swap). "Agrocells mimic VFE artificial ecosystem": accept "Ground" (soil) plants, with fertility hard-coded to 3.5. There is **no code reference to VFE**, by the user's choice. Vanilla roof and adjacent-sow rules for trees still apply, as they do on VFE's ecosystem. |
| | `1.7/Patches/CompactBenchMirrors.xml`, `CompactBenchMirrorPatches.cs` | **Mirrored compact benches** (toggle `gravship.compactBenches.mirrored`, default on, restart needed). The six 2×1 compact benches (stove, drug lab, machining table, smithy, tailor bench, biofuel refinery) always have their work spot in front of the right half (`interactionCellOffset` `(1,0,-1)`); rotating can't change that and vanilla has no way to mirror a building. The patch gives each VGE def a `Name` (`VT_MirrorParent_<def>`) and adds a child `VT_<bench>_Mirrored` (label "… (mirrored)", offset `(0,0,-1)`, textures from `Textures/VagrantTweaks/CompactMirrored`, made by `GenCompactMirrorTextures.py`: every view flipped left-right only, since a top-bottom flip turns the top-down-perspective art upside down; north/south from the same view, mirrored east from VGE's west and mirrored west from VGE's east, whose parts are already in the order the moved work spot needs), so the copy inherits everything including other mods' patches; every placement rule reads the work spot from the def, so they need nothing. `canGenerateDefaultDesignator` false: no build button; by the user's choice it is reached by right-clicking the original's build button (postfix on `Designator.RightClickFloatMenuOptions`, shown when researched). A postfix on `BuildCopyCommandUtility.FindAllowedDesignator` keeps the "Copy" button of a built mirrored bench. **Recipes follow the original live** (user's choice): a postfix on `ThingDef.AllRecipes` returns the original's list for the copy. Needed because mods add recipes at different times and by bench name: Combat Extended's `AmmoInjector` (a long event, late in startup, and re-run when its ammo setting changes) adds ammo recipes via `recipeUsers` only to the benches named in `CombatExtended.AmmoInjectorOptions` `benchesByTag` (compact smithy, drug lab, machining table); a one-off copy at startup missed them. The reverse lookup, `RecipeDef.AllRecipeUsers` (resuming unfinished items at a bench, mech work, info card), gets a postfix listing each original's copy after it. General rule: work givers' `fixedBillGiverDefs` and facilities' `linkableBuildings` that list an original get its copy; VEF's facility-link extension is inherited by the copy. Toggle off: copies never added, built ones lost from saves. |
| | `AstronautPatches.cs` | **Astronaut can haul and clean** (toggle `gravship.astronaut.haulAndClean`, default on, applies live). VGE's astronaut mech (`VGE_Astronaut`, in VGE's Biotech folder) only had Construction and Firefighter. Adds Hauling and Cleaning to `race.mechEnabledWorkTypes` (edited in place; colony mechs have every other work type disabled, read live) and sets `mechWorkTypePriorities` (used when a mech is made): Firefighter 1, Construction 2, Hauling 3, Cleaning 4 (user's order; separate numbers so the closest job can't win over a higher-ranked type). Existing astronauts get those priorities when the toggle turns on (`Notify_DisabledWorkTypesChanged`, then `SetPriority`, only if hauling is still 0, or if firefighting is still at 2 from the first build, which had it level with construction), and after loading a save made with it off (`Pawn_WorkSettings.ExposeData` postfix). Off: the game zeroes the two work types, their own work goes back to 3. Mech-blocked hauling/cleaning work givers stay blocked, as for the lifter and cleansweeper. |
| | `1.7/Defs/Astronaut/AstronautBeam.xml`, `AstronautPatches.cs` | **Astronaut fires beam repeater lasers** (toggle `gravship.astronaut.beamWeapon`, default on, applies live; needs Odyssey, the def has `MayRequire="Ludeon.RimWorld.Odyssey"`). `VT_Gun_AstronautBeam`: a built-in gun like Odyssey's sentry drone scattergun (`tradeability` None, `destroyOnDrop`, no recipe, no `weaponTags` so the weapon generator never picks it), firing Odyssey's `Bullet_BeamRepeater` once per shot: warmup 0.2, `RangedWeapon_Cooldown` 2.3, range 20.9 and accuracy 0.8/0.7/0.55/0.4 of VFE Deserters' charge cycler pistol in charged-shot mode (`VFED_Gun_ChargeCycler`, workshop 3025493377; it sets accuracy on the verb for MVCF), hard-coded (user's numbers and choices). No tools, so melee stays the astronaut's own torso attack. Invisible by the user's choice: transparent `Textures/VagrantTweaks/Astronaut/BeamEmitter.png`, with the beam repeater's icon as `uiIconPath` for the attack button. The astronaut's pawn kind is left alone; a `Pawn.SpawnSetup` postfix equips any astronaut without a weapon (gestation, map load, caravans arriving), and the toggle equips or destroys it on every astronaut live. Vagrant CE Patch makes it a CE gun (`ModPatches/VagrantTweaks/Patches/AstronautBeam.xml`, from its `gen_patches.py`): CE's `Bullet_Laser_BeamRepeater_Mech`, no ammo, mass/bulk 1; range 12, sway factor 1.15, spread 0.15, sights 0.8 from CE's charge cycler patch, hard-coded (user's choice). Note: CE snapshots (the AI mode, kept so the 0.2 s aim holds) sway (4.5 - weapon handling) × sway factor, not reduced by sights; a light mech has handling 0.769, so with the beam repeater's sway (1.95) nearly every shot missed. |
| VE Gravship Chapter 2 (`vanillaexpanded.gravship2`, 3799737423) | `AirlockPatches.cs` | Draws the vac barrier forcefield in open, active airlocks, using the vac barrier texture of matching width. Per-airlock colour (`CompAirlockBarrier`) with change, copy and paste buttons; copy/paste shares VGE's barrier clipboard. |
| | `PointDefensePatches.cs` | Warcomputer point defense range. It replaces VGE2's flat 19.9 with a postfix at `Priority.Last`. |
| [sbz] Gravship Storage (`sbz.GravshipStorage`, 3537905298) + Adaptive Storage Framework (`adaptive.storage.framework`, 3033901359) | `StoragePatches.cs` | Tier 1 shelves hold 6 per tile: `maxItemsInCell`, the description (and its `descriptionDetailedCached` cache), and a compressed ASF "Stack" layout so items don't overflow. ASF caches capacity per building, so built shelves pick it up on reload. |
| Dlc collaboration - Void universe (`HaiLuan.VoidUniverse`, 3587277884) | `VoidUniversePatches.cs` | Void thruster max per gravship (`maxSimultaneous` on its thruster comp props, plus its description); the default is 2 by the user's request (original 1). "Allow grav field extenders in the extended radius": Void universe grows each engine's radius by 1 per linked void extender (`VoidUniverse.Patch_InsideFootprint.GetRadius`, called via a delegate). General rule, not per building: extenders are placed by two shared checks, VGE's `PlaceWorker_InRangeOfGravSource` (grav field extender, FANTA floor-mounted extender) and the game's `PlaceWorker_InRangeOfGravEngine` as transpiled by VGE (VGE grav field amplifier, FANTA floor-mounted amplifier). Both only check the engine's base footprint radius. On each, a postfix on `AllowsPlacing` and a prefix replacing `DrawGhost` use Void's radius for engines, for any building with a substructure footprint and gravship facility comp, capped at the building's link distance. Linking already works because VGE sets those link distances to 500. Without VGE the toggle is unavailable (vanilla's 18.9 link distance would also need patching). |

| VPE Skipdoor Pathing Redux (`yahvk.vpeskipdoorpathingredux`, 3645096243) | `SkipdoorPathingPatches.cs` | **Always-on fix:** pathfinding crash (`AccessViolationException` bursts). When a pawn may not use skipdoors, `TranspilerHelpers.ParameterizeSkipJob` gives the worker-thread `SkipPathFinderJob` an empty `skipdoorIndices` list and `skipdoorMap` bitmap made with `Allocator.Temp`, which Waylith frees when the frame's temp scope closes, before the job is done with them. A transpiler calls `SafeIndices` / `SafeMap` right before each of those two `stfld`s and swaps an empty value for a shared persistent one: an empty list, and an all-clear bitmap sized to the map (cached per cell count, never written, never freed). The "may use skipdoors" branch already passes the map component's persistent data and is left alone. No settings; the section only shows a `Note`. |
| Vanilla Expanded Framework (`OskarPotocki.VanillaFactionsExpanded.Core`, 2023507013) | `QuestChainPatches.cs` | **Always-on fix:** VEF's quest tab postfix draws `QuestChainDef.icon` without a null check, and quest chains with no `iconPath` (Vanilla Quests Expanded - Ancients' "The Ancient Lab", Drone Factory's "The Drone Factory") log "null texture passed to GUI.DrawTexture" every frame. At startup any quest chain with a null icon gets the shared `UI/QuestChainIcon` the other Vanilla Quests Expanded chains use (transparent if no loaded mod provides it). General rule, not per def; the UI note lists the fixed chains. |
| | `DoorTeleporterPatches.cs` | **Always-on fix:** flickering pawn buttons while a VEF door teleporter (VPE skipdoor, etc.) exists. `VEF.Buildings.DoorTeleporter.RecacheBackground` runs every tick and makes two `Graphics.Blit` calls into the portal's render textures. Blit sets `RenderTexture.active` to its destination, and VEF never restores it. Waylith's `Graphics.DrawTexture` (the material path: greyed-out gizmos, some icons) then draws into that texture instead of the screen, logging a "DrawTexture … Stub!" warning when it can't. Frames with a tick lose those buttons. A prefix saves `RenderTexture.active` and a finalizer restores it. `GUI.DrawTexture` ignores the active render texture, so plain UI wasn't affected. |
| Playable Apocriton (`buttertoast.playableapocriton`, 3839018811) | `ApocritonShieldPatches.cs` | **Always-on fix:** personal shield generator. The race has a built-in `CompShield` subclass (`CompPA_ApocritonShield`, implant-gated, `blocksRangedWeapons` false). **Cause (confirmed in-game with a temporary diagnostic):** a save-key clash. VEF adds `CompAbilities` (a `VEF.CompShieldBubble`, not a vanilla `CompShield`) to every humanlike race; it also saves `energy`/`ticksToReset` and parks its own timer at `int.MaxValue`. All comps share the thing's XML node, `Scribe_Values` reads the first matching key, and a value equal to its default isn't written; an active shield's timer is -1, the default, so a save made while the shield was up held only VEF's `ticksToReset`, and on load the shield read `int.MaxValue` and stayed "resetting" (no absorb, no bubble; the gizmo still showed full energy). Fix: a `PostExposeData` postfix saves the working shield's timer and energy under `vagrantTweaks_shieldTicksToReset` / `vagrantTweaks_shieldEnergy` (sentinel defaults so they are always written) and restores them on load. Safety net (`Sanitize`, on load, each tick and each hit): a timer over 60000 ticks is the bug, so the shield comes straight back up (-1, energy kept); one between its own reset time and 60000 is cut to the reset time. Also: any other vanilla `CompShield` on the apocriton is held inert (`CompTick`/`PostPreApplyDamage` prefixes at `Priority.First`, before CE's absorb prefix; gizmo hidden). **The user wants it to follow shield belt logic, except that ranged weapons can be used.** `CompShield` code is shared by belts and built-in shields apart from two built-in-only rules: Disabled while the pawn is charging / self-shutdown (undone for the working shield by a `ShieldState` getter postfix) and "show the bubble when a selected colony mech" (never applies: the apocriton's flesh type isn't Mechanoid). Pawn comps are never consulted for `CompAllowVerbCast` (only apparel), so the shield never blocks shooting; Playable Apocriton's own "shield blocks shooting" option is left alone. The mod ships its C# source in its workshop folder (`Source/`), but the 1.7 DLL is newer: decompile to confirm. |
| Vagrant Tweaks - Additions (bioticor needs Biotech) | `1.7/Defs/Bioticor/Bioticor.xml`, `1.7/Patches/Bioticor.xml`, `BioticorPatches.cs` | **Bioticor** (`VT_Mech_Bioticor`, toggle `additions.bioticor.enabled`, default on, restart needed): a copy of Alpha Mechs' geneticor (`AM_Mech_Geneticor`, source `github.com/juanosarg/AlphaMechs`, not installed; `Mech_Light` body, militor sounds, drawSize 2, light-mech head attack). Differences, by the user's request: a large mech (`HeavyMechanoid` parent, heavy weight class; `LargeMechGestator`, `HighMechtech`, 5 gestation cycles, 250 steel + 8 components + high subcore; bandwidth 4, speed 2.2, armor 0.30/0.60 and health scale 1.25, halfway between legionary and tunneler; body size 2.0 and the steel/component amounts were the assistant's call; `allowInMechClusters` false, `isFighter` false); work types `Doctor`, `Research`, `Cleaning`, `Hauling`, plus `GR_Genetics` (`MayRequire` Vanilla Genetics Expanded), with starting priorities (user's order) Doctor 1, Research and GR_Genetics 2, Cleaning 3, Hauling 4 (`mechWorkTypePriorities`, applied when a mech is made); doctoring covers Anomaly's surgical inspection (a surgery bill, as for the paramedic); skill 12 in Medicine and Intellectual (`mechFixedSkillLevel` 12, and a `StatWorker` transpiler routing `noSkillFactor`/`noSkillOffset` through `BioticorPatches` so medical/research stats use their skill needs at level 12); white shell (`GenBioticorTextures.py`: the geneticor's clean texture recoloured to vanilla colony-mech white, matched against Vanilla Textures Expanded's paramedic; the ancient texture is an unchanged copy; the allegiance mask is clipped to the light shell, since the geneticor's covered the back's shoulder bulbs and the front's groin pipes). No vanilla mech does Research-type work, and its code assumes skills: a transpiler on `JobDriver_Research`, `JobDriver_OperateScanner`, `JobDriver_CreateXenogerm`, `JobDriver_StudyInteract`, `JobDriver_Hack`, `CompStudiable`, `CompHackable` (and their nested closures/iterators) turns `skills.Learn` into a null-safe call and `skills.GetSkill(x).Level` into one returning the bioticor's fixed level when skills are null; a postfix on `HackUtility.IsCapableOfHacking` (which refuses pawns without skills) passes the bioticor on vanilla's other rules. Vanilla flags every research work giver but hacking `canBeDoneByMechs = false` (VGE's scanner cluster too), which `JobGiver_Work.PawnCanUseWorkGiver` checks, so a prefix lifts the flag for the bioticor on an allowed work giver for that one check (a finalizer restores it). Within Research the bioticor only takes the allowed work givers (user's list plus VGE's gravdata collection at the gravtech console, `WorkGiver_CollectGravdata` / `JobDriver_CollectGravdata`, by name; other mods' research work givers weren't checked) via a postfix on the same method. Like vanilla mechs, it still skips the mech-blocked Doctor/Hauling work givers (tend self/animals, feed animals, visit sick, strip, fermenting barrels, carry to growth vat/gene extractor, haul mechs to charger). Known gap: the multi-pawn right-click hack order on Odyssey hackables with a skill prerequisite leaves the bioticor out (vanilla `skills?.` check). Toggle off: `PatchOperationTweakEnabled` removes its ThingDef, PawnKindDef and recipe at load, so bioticors in saves are lost. Vagrant CE Patch adds what CE gives the geneticor (body shape Humanoid, armor durability, light-mech head ToolCE, carry/melee stats) with CE armor 33/14 and durability 1750, halfway between CE's legionary and tunneler. |
| | `1.7/Defs/WallTemp/WallTemp.xml`, `1.7/Patches/WallTemp.xml`, `WallTempPatches.cs` | **Over-the-wall industrial cooler** (`VT_OverWallIndustrialCooler`) and **wall-mounted industrial heater** (`VT_WallMountedIndustrialHeater`), one toggle `additions.wallTemp.enabled` (default on, restart needed; off removes both defs at load). Standalone two-cell versions of Vanilla Temperature Expanded's industrial cooler/heater (`VTE_IndustrialCooler`/`VTE_IndustrialHeater`, workshop 3202046258) with VTE's stats and TwoCell heat logic reimplemented (VTE's cooler efficiency reads only the hot side, 1 - T/130; the heater heats up to 1000 °C), no VTE or VEF code reference. Cooler: sits on two wall cells like VTE's wall-mounted cooler (non-edifice, `canPlaceOverWall`, marker `CompOverWallMount`); VEF's three patches for that are rewritten here: `GenConstruct.BlocksConstruction` postfix (the wall doesn't block it), `GenConstruct.CanConstruct` postfix (needs a finished wall under both cells), `Building.Destroy` prefix (a destroyed/deconstructed wall takes it along; `WillReplace` keeps it). Wall rule as VEF's `IsWall` plus full fillage. `gravshipSpawnPriority` 0 so it lands after walls. Heater: a vanilla wall attachment (`isAttachment`, on the two floor cells in front of the wall, drawn 0.9 onto it like VTE's wall-mounted heater), heats its own cells; its place worker checks every cell (vanilla's checks only the centre). Vanilla removes attachments with the wall for every cell, but the gravship places an attachment from whichever wall it reaches first, so a prefix on `Gravship.AddThing` uses the heater's own position. With VEF loaded the patch adds VEF's `GravshipLaunchExtension` `isHeater`. Labels by the user's choice. Textures generated from VTE's wall-mounted cooler (arrows repeated per cell) and `WallMountedHeaterM_*` (middle stretched). |

Other relevant workshop ids: Harmony 2009463077, VFE Farming 1957158779 (reference only).
CE-specific fixes live in the separate, non-git mod **Vagrant CE Patch** (`vagrant.cepatch`,
`...\RimWorld\Mods\VagrantCEPatch`, see its README), not here.
Workshop folder: `C:\Program Files (x86)\Steam\steamapps\workshop\content\294100\<id>`.

## Researching target mods

- Decompile with ILSpy's CLI: install it with `dotnet tool install -g ilspycmd`, then run
  `ilspycmd -p -o <temp folder> <mod>\1.7\Assemblies\<Mod>.dll`. Decompile the game too (`Assembly-CSharp.dll` in
  the RimWorld folder) to see base classes. Put decompiled output in a temp folder, **never** in this repo.
- Look in both the mod's `1.7/Defs` and its `Patches` folders; XML patches often change the vanilla defs. VGE, for
  instance, patches the vanilla `VacBarrier` texture, draw size, colour and `thingClass`.
- Texture zips that use zstd compression open with Windows' `tar.exe`, not `unzip`. Odyssey's `.dds.split`
  textures can't be read with PIL.
- Python with PIL is available for inspecting and generating textures (run it with `python -I`).
