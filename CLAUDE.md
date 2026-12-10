# Vagrant Tweaks — maintenance guide

Personal RimWorld **1.7** mod (`vagrant.vagranttweaks`, author "Vagrant"). It changes other mods **at runtime**
(Harmony + reflection + editing loaded Defs) instead of editing their files. Every tweak is a Mod Settings entry,
and every target mod is optional: if it isn't loaded, its tweaks are skipped silently.

## Repository layout

```
Vagrant-Tweaks/              ← this repo (git, branch main, remote origin on GitHub)
├─ CLAUDE.md                 ← this guide (not part of the mod)
├─ CHANGELOG.md              ← per-release changelog (from 1.2 on)
├─ TODO.md                   ← the user's todo list (the only one: keep todo items here, not in memory)
├─ docs/feature-notes.md     ← detailed per-feature notes (not part of the mod)
├─ .gitignore / .gitattributes
└─ VagrantTweaks/            ← the mod itself; this folder is what RimWorld loads
   ├─ About/About.xml
   ├─ LoadFolders.xml
   ├─ 1.7/Assemblies/VagrantTweaks.dll   ← built output, committed on purpose
   ├─ 1.7/CombatExtended/    ← Combat Extended patches, loaded only with CE (see "Combat Extended" below)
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
- **Git:** commit only when the user asks, and never push unless asked (`origin` is a GitHub repo, so a push publishes; that includes tags). Commit the rebuilt
  `VagrantTweaks/1.7/Assemblies/VagrantTweaks.dll` together with the source changes that produced it, so a clone is
  always a working mod.

## Versioning

- The mod's version lives in two places, which must match: `<modVersion>` in `VagrantTweaks/About/About.xml` (shown
  in RimWorld's mod list) and `<Version>` in `VagrantTweaks/Source/VagrantTweaks.csproj` (stamped on the DLL).
- **1.0** is the first published release (the user's choice). It covers everything up to and including the Void
  universe tweaks and the section renames.
- **1.1.1** (the user's choice, commit `09a2d6e`, tagged `v1.1.1`) adds the over-the-wall industrial cooler /
  wall-mounted industrial heater, the mirrored compact benches, the astronaut's hauling and cleaning, and the
  astronaut's beam repeater weapon. The user tested all four in-game with no issues.
- **1.2** (the user's choice, commit `3ae4d91`, tagged `v1.2` on the follow-up commit that adds `CHANGELOG.md`) adds everything since 1.1.1: the Combat
  Extended patches moved in from Vagrant CE Patch (with the armor-tier penetration), the glowing Limbus blades,
  Laevateinn heat and re-seal, orbital traders scaling with wealth, the hazard warcasket helmet, the floor cryptosleep
  casket and casket without interaction spot, the 1x2 paste grinder, the [sbz] fridge layout, the hellpod capacity,
  targeting console range, grav engine launch range, psycast comas, alloypack splitter, tunneler deep drilling and
  the new fixes.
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
  referenced, so parse strings by hand or add the reference from the RimWorld folder. The game runs on the Waylith
  engine layer: `UnityEngine.Graphics.DrawMesh` doesn't compile (its overloads need `Waylith.dll`), so draw with the
  game's `GenDraw.DrawMeshNowOrLater(mesh, matrix, mat, false)`.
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
| `Source/VagrantTweaksSettings.cs` | Stores **only values that differ from the default** (`Dictionary<string,float>`). `IsChanged(key)` drives the reset icons. Also stores which settings sections are collapsed (`collapsedSections`). |
| `Source/VagrantTweaksStartup.cs` | `[StaticConstructorOnStartup]`: calls each `XPatches.Init(harmony)` inside `Safe(...)`, then `ApplyAll()`. `ApplyAll` also runs from `WriteSettings` when the settings window closes. |
| `Source/VagrantTweaksMod.cs` | Settings UI (scroll view, sections, widgets). |
| `Source/*Patches.cs` | One static class per feature area (see the feature map below). |
| `Source/Tools/` | Asset generators: `GenResetIcon.py`, `GenSlimFrameTextures.py`, `GenVacRoofTextures.ps1`, `GenBioticorTextures.py`, `GenWallTempTextures.py`, `GenCompactMirrorTextures.py`, `GenPasteGrinderTextures.py`, `GenFloorCasketTextures.py`, `GenHazardHelmetTextures.py` (renders `Source/Art/` SVGs with Inkscape), `GenLaevateinnGlowTextures.py`, `GenTianshaGlowTextures.py`; and `GenCEPatches.py`, which writes the Combat Extended XML in `1.7/CombatExtended/`. |
| `Source/Art/` | Hand-made source art kept with the mod for later edits: `HazardHelmet/HazardHelmet_{south,east,north}.svg` (the user's own hazard warcasket helmet design, one 256×256 texture per file). |
| `1.7/Defs/`, `1.7/Patches/` | The mod's own defs (the bioticor, the wall cooler/heater, the astronaut beam emitter) and XML patches (including the copies of other mods' defs: mirrored compact benches, 1x2 paste grinder, floor cryptosleep casket). `Source/PatchOperationTweakEnabled.cs` is a patch operation that branches on a `BoolTweak` key (`<tweak>`, `<match>`, `<nomatch>`), for toggles that add or remove defs; settings are read at load, so those need a restart. |
| `1.7/CombatExtended/<Mod>/` | Combat Extended patches (`Patches/`, `Defs/`) per target mod, each loaded by `LoadFolders.xml` only while CE and that mod are active. Generated by `Source/Tools/GenCEPatches.py` (edit the generator, not the XML), except the hand-written `IntegratedImplants/` one. Code-side CE fixes are in `Source/CombatExtendedPatches.cs`. |
| `Textures/VagrantTweaks/` | The mod's own textures: `UI/ResetField.png`, `VacRoof/`, `Gravtech/`, `Bioticor/`, `WallTemp/`, `CompactMirrored/`, `PasteGrinder/`, `FloorCasket/`, `HazardHelmet/` (textures and colour masks), `Laevateinn/` and `Tiansha/` (blade glow overlays), `Astronaut/` (a transparent 64×64 image). The `Gravtech/` ones were hand-edited after generation, so the generator's output no longer matches them. |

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
6. Update the description in `About/About.xml`, the feature map below and `docs/feature-notes.md`.
7. Build, deploy, then tell the user what to check in-game.

## Conventions and patterns

- **Soft dependencies only.** Never reference a target mod's assembly at compile time. Use these instead:
  - `AccessTools.TypeByName("Namespace.Type")`, `AccessTools.Field/Method/PropertyGetter`, `FieldRefAccess`;
  - `DefDatabase<ThingDef>.GetNamedSilentFail`;
  - a manual `harmony.Patch(...)`, never `[HarmonyPatch]` attributes on target-mod types;
  - matching a comp-properties type by name, for example `cp.GetType().FullName == "...CompProperties_PointDefence"`;
  - for public static methods of other mods, a delegate via `Delegate.CreateDelegate`, for example VGE2's
    `WarcomputerHelper.IsWarcomputerPresent` and VGE's `Dialog_NoLimitColorPicker.ColorValueBar`.
- **ThingDef names must not end in a digit** (the game reports it as a config error). A thing's saved ID is its defName
  plus its ID number, and on load the number is read back as the trailing digits, so a defName like `..._1x2` corrupts
  the ID: references to the thing (its power connection, for one) no longer resolve, and the ID grows by a digit
  each save until it overflows. The generated `Blueprint_`/`Frame_` defs inherit the name. Seen with the 1x2 grinder.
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
  `0x56A61A0A` is the apocriton shield fix, `0x56A61A0B` the bioticor skill fix, `0x56A61A0C` the wall cooler/heater patches, `0x56A61A0D` the mirrored compact benches, `0x56A61A0E` the astronaut work setup, `0x56A61A0F` the astronaut beam emitter, `0x56A61A10` the [sbz] Fridge item layout, `0x56A61A11` the VPE psychic coma patch, `0x56A61A12` the grav engine launch range fuel patches, `0x56A61A13` the orbital trader wealth scaling, `0x56A61A14` the Laevateinn special heat effects, `0x56A61A15` the Limbus blade glow drawing, `0x56A61A16`–`0x56A61A19` the Combat Extended Limbus melee effects (Dihui bladetrail, Laevateinn charge, Moonlit slash, Muga). Use `0x56A61A1A` next.
- **Range caps:** `GenDraw.DrawRadiusRing` can't draw past `GenRadial.MaxRadialPatternRadius` (about 79), so cap
  range fields at 79 and clamp when applying.
- **Combat Extended** (optional, like every target mod; moved in from the retired Vagrant CE Patch on 2026-12-08):
  - XML goes in `1.7/CombatExtended/<Mod>/Patches` (or `Defs`), listed in `LoadFolders.xml` with
    `IfModActiveAll="CETeam.CombatExtended, <target packageId>" IfModNotActive="vagrant.cepatch"` (ids are matched
    case-insensitively, `_steam` ignored). Write it through `Source/Tools/GenCEPatches.py` and rerun it.
  - **Every CE file name starts with `CE_`.** RimWorld keys patch and def files by their path inside each load
    folder, so a CE `Patches/Bioticor.xml` would silently replace the mod's own `1.7/Patches/Bioticor.xml`. Patch
    files also apply in alphabetical order of that path across all of the mod's load folders.
  - Code: `CombatExtendedPatches.IsActive` (CE loaded), `.OldPatchActive` (the old `vagrant.cepatch` still loaded,
    which then does the CE work: Vagrant Tweaks leaves its own copies off and warns; it is also in `incompatibleWith`),
    `.Applies` (CE on, old patch off). CE types only by name, never a compile-time reference.
  - Balance rule for CE stats: CE's value for the closest vanilla match × (target mod value ÷ vanilla match value);
    vanilla tools without an explicit armor penetration use power × 0.015.
  - "Pierces X armor" (the user's armor-tier requests) means beating CE's body armor X at excellent quality (× 1.3;
    recon 16 mm / 34 MPa, marine 20 / 45, cataphract 28 / 60 at normal) in the attack's own damage category; the
    constants are at the top of `GenCEPatches.py`. Raise values only; never lower one below the target mod's.
  - Under CE the Limbus per-attack values are not written (Limbus Relic Weapons' own CE patch sets those tools).

## Settings UI conventions (`VagrantTweaksMod.cs`)

- **Section order and names:**
  1. "Vagrant Tweaks - Additions" (new content this mod adds itself, not a tweak to another mod)
  2. "Dlc collaboration Void universe - Tweaks"
  3. "Integrated Implants - Tweaks" (Combat Extended patch only)
  4. "Limbus Company: Gungnir - Tweaks" (Combat Extended patch only)
  5. "Limbus Relic Weapons - Tweaks"
  6. "Playable Apocriton - Tweaks"
  7. "[sbz] Storage - Tweaks" (one section for the [sbz] storage mods, with an `H2` per mod: "[sbz] Gravship
     Storage", "[sbz] Fridge"; each shows its own "not active" note; user's choice)
  8. "Vanilla Expanded - Tweaks" (one section for every Vanilla Expanded mod, user's choice: an `H2` per mod,
     alphabetical: "Vanilla Expanded Framework", "Vanilla Factions Expanded - Pirates", "Vanilla Genetics Expanded - More Lab Stuff" (Combat Extended patch only), "Vanilla Gravship Expanded - Chapter 1", "Vanilla Gravship
     Expanded - Chapter 2", "Vanilla Nutrient Paste Expanded", "Vanilla Psycasts Expanded", "Vanilla Recycling Expanded"; each shows its own "not
     active" note; the things inside a mod use `ThingHeader` (an `H3`) instead of `H2`). Each mod subsection is a
     collapsible `ModGroup(l, id, title, DrawX)` (expanded by default, remembered in `collapsedSections` like the
     sections; ids `ve.framework`, `ve.pirates`, `ve.moreLabStuff`, `ve.gravship1`, `ve.gravship2`, `ve.nutrientPaste`, `ve.psycasts`, `ve.recycling`,
     saved, never rename; user's choice). A new VE mod gets its own `ModGroup` with a new id in
     `DrawVanillaExpanded`, in its alphabetical place. VPE Skipdoor Pathing Redux is not a VE mod.
  9. "VPE Skipdoor Pathing Redux - Tweaks"

  There is no Combat Extended section (user's choice): a CE patch is a note in the section of the mod it patches
  (`CombatExtendedNote`, shown only while the CE patches apply), and a mod that only has CE patches gets its own
  section or VE `ModGroup` like any other, whose body starts with `CombatExtendedOnly(l, packageId, name)` (it
  explains when the mod, CE, or the old Vagrant CE Patch makes it a no-op).

  Additions always comes first; the rest are sorted alphabetically, case-insensitive, with "[sbz]" sorted under S
  (user's choice). Put a new section in its alphabetical place.

  Names follow the pattern "mod name - Tweaks" (the user's choice). Each section belongs to one target mod. A tweak goes in the section of the mod that **owns the thing it
  changes**. For example, the warcomputer is a Chapter 2 building, so its point-defence setting lives in Chapter 2
  even though the turret is from Chapter 1.
- **Collapsible sections:** `DoSettingsWindowContents` lists them as `Section(l, id, title, DrawX)`, which draws a
  clickable header with an arrow, then calls `DrawX` only when open. The `DrawX` methods draw only the body (no title).
  Sections start expanded (user's choice); collapsed ones are remembered across restarts in the settings file
  (`collapsedSections` in `VagrantTweaksSettings`), keyed by the id (`limbus`, `storage`, `vanillaExpanded`, `gungnir`, `integratedImplants`,
  `voidUniverse`, `skipdoorPathing`, `apocriton`, `additions`; `gravship1`, `gravship2` and `vef` are retired since
  the Vanilla Expanded merge and may still sit in old settings files, harmlessly). The ids are saved, so never rename
  one or reuse a retired one; a new section needs a new id.
- **Missing mod:** show a `Note(...)` ("… is not active. These tweaks are skipped.") and skip the section. Detect the
  mod with `ModActive(packageId)`, which also matches the `_steam` suffix, or with the patch class's `Present` flag.
- **Subsections:** `H2` subsections are named after the in-game thing ("Subpersona cores", "Scanner cluster",
  "Point defense turret", "Floor buildings", "Astronaut", "Gravhulk engine", "Gravjumper engine", "Grav engine", "Warcomputer", "Targeting console", "Hellpod", "Void thruster",
  "Void grav field extender", "Tunneler", "Cryptosleep casket", "Orbital traders", "Hazard warcasket helmet", and for CE notes "Hunter", "Creatures", "Defender turret"). Draw one only when its patch is
  `Available`.
- **Widgets:**
  - `Field` and `IntField` for numbers, `IntSlider` for a whole-number slider (value and suffix left of it, e.g.
    the alloypack splitter's "3x"), `Toggle` for booleans, `Foldout` for the Limbus weapon groups.
  - `Note` for always-on fixes, for example "Fix (always on): …".
  - `CombatExtendedNote` for Combat Extended patches ("Combat Extended patch: …", only while they apply).
  - Fire damage fields use `FireColor` (orange).
- **Resetting:** every row has a ↺ per-field reset icon that appears when the value differs from its default.
  **There is deliberately no "Reset all" button**; the user asked for it to be removed.
- Indented rows are pinned to `rightEdge`, and the listing uses `maxOneColumn = true`. Both prevent layout bugs, so
  don't remove them.

## Feature map

One line per feature. The full notes (hooks, why, edge cases, known gaps, history, the user's decisions) are in
`docs/feature-notes.md`: read the feature's row there before changing it, and add or update its row there too when a
feature is added or changed. "User's" marks the user's decisions: keep them.

| Target mod (packageId, workshop id) | File | Features |
|---|---|---|
| Limbus Relic Weapons (`thekiborg.LimbusWeapons`, 3793643834) | `LimbusPatches.cs` | **Fix (always on):** Laevateinn despawning itself when its seal reverts while stored. Laevateinn charge per attack and unseal warmup; Dihui and Tiansha (Arayashiki) unsheathe warmups; per-attack cooldown, damage, armor pen, fire amount/chance. |
| | `LaevateinnHeatPatches.cs` | **Laevateinn special heat effects** (toggle, live): the final form (`LRW_Laevateinn`) on the map, wielded or in a spawned pawn's inventory (which also sets that pawn on fire, user's request) pushes 600 heat/s into its room (user raised it from 200) with no limit and starts one random fire within 7 tiles every 250 ticks, sparing the wielder (user's numbers and choices); `Map.MapPostTick` postfix. **Re-seal** button (always, instant, user's choice): `Pawn_EquipmentTracker.GetGizmos` postfix swaps it for `LRW_LaevateinnSealed` at charge 0. |
| | `LimbusGlowPatches.cs`, `Source/Tools/GenLaevateinnGlowTextures.py`, `GenTianshaGlowTextures.py` | **Glowing blades**, one toggle per weapon (live; user's requests). Laevateinn: dark red additive (MoteGlow) overlays per unsealed stage (first, second, final), stronger and wider the fewer seals are left (user's requests), generated from Limbus' art. In hand: `DrawEquipmentAiming` postfix (mirrors CE's replacement draw call via reflection when CE is loaded); on the ground: `CompLimbusGlow.PostPrintOnto`, wrapped in `Graphic_RandomRotated` like the item (weapons lie tilted). Look only, no light (user's choice). **Tiansha Star's Blade** (`LRW_ArayashikiUnsheathed`, own toggle in its foldout): the blade glows white with a bright pale blue halo (user's pick from a preview, made brighter, then white on the blade after in-game testing). |
| VE Gravship Chapter 1 (`vanillaexpanded.gravship`, 3609835606) | `VacRoofPatches.cs` | Continuous vac-barrier roof borders (`Textures/VagrantTweaks/VacRoof`). |
| | `GravshipPatches.cs` | Subpersona core max turrets and control radius. **Grav engines** (gravhulk, gravjumper, Odyssey's `GravEngine`; live): placement radius, substructure capacity, launch range. Defaults are the in-game values with VGE (user's rule); launch range 0. Launch range is free "tiles added" (user's choice): `TotalFuel`/`MaxFuel` postfixes (`Priority.Last`) add range × `FuelPerTile`, a `ConsumeFuel` prefix (`Priority.First`) makes the free range get used first, and VGE's world-map per-tank cost list gets the same. Known gaps: VGE's launch ritual fuel report shows a little more than is used; gravlift launches cost proportionally less. |
| | `ScannerPatches.cs` | Scanner cluster works indoors. **Fix (always on):** keeps the scan target and progress on load. |
| | `PointDefensePatches.cs` | Point defense turret interception range (comp props and gun verb range); also the Chapter 2 warcomputer range below. |
| | `GravtechPatches.cs` | Slim agrocell and gravship capacitor frames (texture swap). Agrocells accept soil plants at fertility 3.5, with no code reference to VFE (user's choice). |
| | `1.7/Patches/CompactBenchMirrors.xml`, `CompactBenchMirrorPatches.cs` | **Mirrored compact benches** (restart): each 2×1 VGE compact bench gets a `Name` and an XML child `VT_<bench>_Mirrored` with the work spot on the other half and left-right-flipped art (`GenCompactMirrorTextures.py`). No build button; right-click the original's (user's choice); a `FindAllowedDesignator` postfix keeps "Copy". Recipes follow the original live (user's choice; `ThingDef.AllRecipes` postfix, since CE's ammo injector adds recipes by bench name late in startup); `RecipeDef.AllRecipeUsers` lists the copy; `fixedBillGiverDefs` and `linkableBuildings` that list an original get its copy. |
| | `AstronautPatches.cs` | **Astronaut hauls and cleans** (live): adds the work types to `race.mechEnabledWorkTypes`; priorities Firefighter 1, Construction 2, Hauling 3, Cleaning 4 (user's order), also set on existing astronauts. |
| | `1.7/Defs/Astronaut/AstronautBeam.xml`, `AstronautPatches.cs` | **Astronaut fires beam repeater lasers** (live, needs Odyssey): invisible built-in gun `VT_Gun_AstronautBeam` (Odyssey's `Bullet_BeamRepeater`; warmup, cooldown, range and accuracy from VFE Deserters' charge cycler, user's numbers), equipped by a `Pawn.SpawnSetup` postfix. Vagrant CE Patch makes it a CE gun with the charge cycler's CE stats (the beam repeater's sway made CE's AI miss nearly every shot). |
| VE Gravship Chapter 2 (`vanillaexpanded.gravship2`, 3799737423) | `AirlockPatches.cs` | Vac barrier forcefield in open, active airlocks; per-airlock colour (`CompAirlockBarrier`) sharing VGE's barrier clipboard. |
| | `PointDefensePatches.cs` | Warcomputer point defense range (replaces VGE2's flat 19.9; postfix at `Priority.Last`). |
| | `TargetingConsolePatches.cs` | **Targeting console link range** (live): postfix on `VGE_TargetingConsole`'s own `LinkRange` getter (55; base terminal 36); the enemy console is untouched. |
| | `HellpodPatches.cs` | **Hellpod capacity multiplier** (live, default 1, user's label): `VGE_Warpod_Hellpod`'s `CompProperties_Transporter.massCapacity` = 150 × multiplier. No Harmony patch. |
| [sbz] Gravship Storage (`sbz.GravshipStorage`, 3537905298) + Adaptive Storage Framework (`adaptive.storage.framework`, 3033901359) | `StoragePatches.cs` | Tier 1 shelves hold 6 per tile: `maxItemsInCell`, description (and its cache), compressed ASF "Stack" layout. ASF caches capacity per building, so built shelves update on reload. `Cells`/`Redescribe` are shared with `FridgePatches`. |
| [sbz] Fridge (`sbz.NeatStorageFridge`, 3486264784) + ASF | `FridgePatches.cs` | **Single fridge holds 5 stacks** (live; built ones on reload). A postfix on ASF's `ItemGraphicWorker.ItemOffsetAt` (the fridge's worker only) puts stacks 1-3 on the top shelf and 4-5 on the bottom, with smaller items (user's request). |
| Dlc collaboration - Void universe (`HaiLuan.VoidUniverse`, 3587277884) | `VoidUniversePatches.cs` | Void thrusters per gravship (default 2, user's request; original 1). Grav field extenders allowed in Void's extended radius: `AllowsPlacing` postfix and `DrawGhost` prefix on both shared place workers (VGE's `PlaceWorker_InRangeOfGravSource`, the game's `PlaceWorker_InRangeOfGravEngine`), using Void's radius (`Patch_InsideFootprint.GetRadius`, via a delegate). Needs VGE. |
| VPE Skipdoor Pathing Redux (`yahvk.vpeskipdoorpathingredux`, 3645096243) | `SkipdoorPathingPatches.cs` | **Fix (always on):** `AccessViolationException` bursts. For pawns that can't use skipdoors, the worker-thread `SkipPathFinderJob` got `Allocator.Temp` data that was freed before it finished; a transpiler swaps in shared persistent empty data. No settings. |
| Vanilla Factions Expanded - Pirates (`OskarPotocki.VFE.Pirates`, 2723801948) | `HazardHelmetPatches.cs`, `Source/Art/HazardHelmet/`, `Source/Tools/GenHazardHelmetTextures.py` | **Retextured hazard warcasket helmet** (live): the user's own design, kept as SVGs (user's request); the generator renders the PNGs and masks with Inkscape. Masks: red everywhere, black (own colour) on glass, side filters, cheek guards, rear bolts and collar (user's choice), picked by SVG element id. Swaps `wornGraphicPath` and the item `graphicData` (VFE Pirates' icon is its south view), then `ResolveIcon`; worn ones get `Notify_ColorChanged`. |
| Vanilla Expanded Framework (`OskarPotocki.VanillaFactionsExpanded.Core`, 2023507013) | `QuestChainPatches.cs` | **Fix (always on):** quest chains without an icon get `UI/QuestChainIcon` (VEF's quest tab drew a null texture every frame). |
| | `DoorTeleporterPatches.cs` | **Fix (always on):** flickering pawn buttons while a VEF door teleporter exists. Its `RecacheBackground` blits leave `RenderTexture.active` set; a prefix and finalizer restore it. |
| Vanilla Psycasts Expanded (`vanillaexpanded.vpsycastse`, 2842502659) | `PsycastComaPatches.cs` | **Timeskip meditation and time reversal without the psychic coma** (live; the user calls time reversal "age reversal"): a `GetComaDuration` postfix returns 0 for those two (the extension stays on the def: VEF caches extension lists per pawn); description sentences swapped. Hidden if Myf's VPE Tweaks already removed the comas. |
| Vanilla Recycling Expanded (`vanillaexpanded.recycling`, 3155781848) | `AlloypackSplitterPatches.cs` | **Alloypack splitter speed** 1-10x (live): `ticksToFinish` = original / multiplier. No Harmony patch. |
| Vanilla Nutrient Paste Expanded (`vanillaexpanded.vnutriente`, 2920385763) | `1.7/Patches/PasteGrinder1x2.xml` | **1x2 nutrient paste grinder** (`VT_NutrientPasteGrinderCompact`, restart): XML child of VNPE's grinder, 2×1, rotatable, own art (`GenPasteGrinderTextures.py`); VNPE's code needs no patch. Renamed from `VT_NutrientPasteGrinder1x2` on 2026-12-06 (trailing digit). Retired key `vnpe.hiddenPastePipe.enabled`: never reuse (VNPE already has a hidden pipe). |
| Playable Apocriton (`buttertoast.playableapocriton`, 3839018811) | `ApocritonShieldPatches.cs` | **Fix (always on):** the implant shield stayed "resetting" after loading. Cause (confirmed in-game): VEF's `CompAbilities` saves the same `energy`/`ticksToReset` keys and parks its timer at `int.MaxValue`. The shield now saves under `vagrantTweaks_shield*` keys, and `Sanitize` brings a stuck shield back up. Shield belt logic, except it allows shooting (user's wish); stays up while charging; other `CompShield`s on the race are held inert. Its workshop `Source/` is older than the 1.7 DLL: decompile. |
| Vagrant Tweaks - Additions (bioticor needs Biotech) | `1.7/Defs/Bioticor/Bioticor.xml`, `1.7/Patches/Bioticor.xml`, `BioticorPatches.cs` | **Bioticor** (restart): a large worker mech copied from Alpha Mechs' geneticor, white plating (`GenBioticorTextures.py`), stats between legionary and tunneler (user's request). Work: Doctor 1, Research and `GR_Genetics` 2, Cleaning 3, Hauling 4 (user's order), fixed skill 12, also used in medical/research stats (`StatWorker` transpiler). Skill-assuming research job drivers and comps are transpiled null-safe; a prefix/finalizer on `JobGiver_Work.PawnCanUseWorkGiver` lifts `canBeDoneByMechs` for its allowed work givers. Its corpse is added to `ResurrectHeavyMech`. Known gap: the multi-pawn hack order leaves it out. Vagrant CE Patch adds its CE stats. |
| | `1.7/Defs/WallTemp/WallTemp.xml`, `1.7/Patches/WallTemp.xml`, `WallTempPatches.cs` | **Over-the-wall industrial cooler and wall-mounted industrial heater** (one toggle, restart; labels by the user): standalone two-cell versions of Vanilla Temperature Expanded's, with its heat logic reimplemented (no VTE/VEF code reference). The cooler sits on two wall cells (VEF's over-wall rules rewritten: `BlocksConstruction`, `CanConstruct`, `Building.Destroy`); the heater is a wall attachment, with a `Gravship.AddThing` prefix so gravships move it correctly. |
| | `TunnelerPatches.cs` | **Tunnelers use deep drills** (live, needs Biotech): the bioticor's `canBeDoneByMechs` prefix/finalizer, for `WorkGiver_DeepDrill`. Known gap: the info card still lists only mining. |
| | `CryptosleepCasketPatches.cs` | **Cryptosleep casket has no interaction spot** (live): `hasInteractionCell` false on the vanilla casket and the floor casket; pawns use any free cell next to it. |
| | `1.7/Patches/FloorCryptosleepCasket.xml`, `CryptosleepCasketPatches.cs` | **Floor cryptosleep casket** (`VT_FloorCryptosleepCasket`, restart, needs Odyssey; user's wording "floor crypto sleep casket", spelling fixed): walkable XML child of the vanilla casket in the style of FANTA's floor-mounted extender, built from the Gravship tab's "More" after basic gravtech and cryptosleep (user's request); the empty-state overlay is removed. Art from `GenFloorCasketTextures.py` (VTE's casket under glass in a FANTA-style frame, user's choices). |
| | `OrbitalTraderPatches.cs` | **Orbital traders scale with colony wealth** (toggle default **off**, user's choice; next ship). Three sliders 1-20 (user's), each max(1, slider × arrival map `WealthTotal` / 1M) (user's formula): Silver (key `...factor`, kept from the single slider, default 10), Volume (default 5: stackable stock's `stackCount`, singles stay), Variety (default 3: a `TradeShip.GenerateThings` prefix scales the trader's Category/Tag def counts, MiscItems pick count, Animals kind count and Techprints counts; a finalizer restores them; all four the user's choice). |
| Combat Extended (`CETeam.CombatExtended`, 3822862833), with each target mod | `CombatExtendedPatches.cs`, `1.7/CombatExtended/`, `Source/Tools/GenCEPatches.py`, `LoadFolders.xml` | **Combat Extended patches**, moved in from the retired Vagrant CE Patch (user's request; XML output identical, files renamed `CE_*`). Each folder loads only with CE and its target: `VagrantTweaks` (bioticor CE stats, astronaut beam emitter as a CE gun), `VGE_Chapter1` (hunter body shape), `VGE_Chapter2` (six creatures; defender turret and its `VCP_Bullet_DefenderTurret` round, a defName to keep), `LimbusWeapons` (CE melee verb for Dihui, Laevateinn, Moonlit Azure Blade, Tiansha; Tiansha CE tools; sheathe slash deflection 1 MPa; armor penetration raised to the user's armor tiers: Laevateinn sealed/first/second/final pierce recon/marine/cataphract/more on a linear scale, Moonlit and Dihui pierce recon), `Gungnir` (spear-scaled tools lifted to pierce cataphract, user's request; bulk, parry), `MoreLabStuff`, `IntegratedImplants` (hand-written, skipped with MSE2). Code: Limbus per-attack values not written; Gungnir throw rescale; Limbus on-hit effects re-added on CE's verb, Tiansha unparryable. Notes in each mod's section; Gungnir and Integrated Implants got sections, More Lab Stuff a VE `ModGroup` (user's: no CE section). |

Other relevant workshop ids: Harmony 2009463077, VFE Farming 1957158779 (reference only).
Combat Extended (`CETeam.CombatExtended`) is workshop 3822862833. The old **Vagrant CE Patch** (`vagrant.cepatch`,
`...\RimWorld\Mods\VagrantCEPatch`, never in git) is retired: everything it did is in this mod since 2026-12-08.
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
