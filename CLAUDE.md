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
| `Source/Tools/` | Asset generators: `GenResetIcon.py`, `GenSlimFrameTextures.py`, `GenVacRoofTextures.ps1`. |
| `Textures/VagrantTweaks/` | The mod's own textures: `UI/ResetField.png`, `VacRoof/`, `Gravtech/`. The `Gravtech/` ones were hand-edited after generation, so the generator's output no longer matches them. |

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
  The ids `0x56A61A01`–`0x56A61A08` are taken (Limbus seal ×2, vac roof, scanner, airlock, the airlock colour
  button's `groupKey`, and the Void universe extender placement check and ghost lines). Use `0x56A61A09` next.
- **Range caps:** `GenDraw.DrawRadiusRing` can't draw past `GenRadial.MaxRadialPatternRadius` (about 79), so cap
  range fields at 79 and clamp when applying.

## Settings UI conventions (`VagrantTweaksMod.cs`)

- **Section order and names:**
  1. "Limbus Relic Weapons - Tweaks"
  2. "Vanilla Gravship Expanded - Chapter 1 - Tweaks"
  3. "Vanilla Gravship Expanded - Chapter 2 - Tweaks"
  4. "[sbz] Gravship Storage - Tweaks"
  5. "Dlc collaboration Void universe - Tweaks"

  Names follow the pattern "mod name - Tweaks" (the user's choice). Each `H1` section belongs to one target mod. A tweak goes in the section of the mod that **owns the thing it
  changes**. For example, the warcomputer is a Chapter 2 building, so its point-defence setting lives in Chapter 2
  even though the turret is from Chapter 1.
- **Missing mod:** show a `Note(...)` ("… is not active. These tweaks are skipped.") and skip the section. Detect the
  mod with `ModActive(packageId)`, which also matches the `_steam` suffix, or with the patch class's `Present` flag.
- **Subsections:** `H2` subsections are named after the in-game thing ("Subpersona cores", "Scanner cluster",
  "Point defense turret", "Floor buildings", "Gravhulk engine", "Warcomputer", "Void thruster",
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
| VE Gravship Chapter 2 (`vanillaexpanded.gravship2`, 3799737423) | `AirlockPatches.cs` | Draws the vac barrier forcefield in open, active airlocks, using the vac barrier texture of matching width. Per-airlock colour (`CompAirlockBarrier`) with change, copy and paste buttons; copy/paste shares VGE's barrier clipboard. |
| | `PointDefensePatches.cs` | Warcomputer point defense range. It replaces VGE2's flat 19.9 with a postfix at `Priority.Last`. |
| [sbz] Gravship Storage (`sbz.GravshipStorage`, 3537905298) + Adaptive Storage Framework (`adaptive.storage.framework`, 3033901359) | `StoragePatches.cs` | Tier 1 shelves hold 6 per tile: `maxItemsInCell`, the description (and its `descriptionDetailedCached` cache), and a compressed ASF "Stack" layout so items don't overflow. ASF caches capacity per building, so built shelves pick it up on reload. |
| Dlc collaboration - Void universe (`HaiLuan.VoidUniverse`, 3587277884) | `VoidUniversePatches.cs` | Void thruster max per gravship (`maxSimultaneous` on its thruster comp props, plus its description); the default is 2 by the user's request (original 1). "Allow grav field extenders in the extended radius": Void universe grows each engine's radius by 1 per linked void extender (`VoidUniverse.Patch_InsideFootprint.GetRadius`, called via a delegate). General rule, not per building: extenders are placed by two shared checks, VGE's `PlaceWorker_InRangeOfGravSource` (grav field extender, FANTA floor-mounted extender) and the game's `PlaceWorker_InRangeOfGravEngine` as transpiled by VGE (VGE grav field amplifier, FANTA floor-mounted amplifier). Both only check the engine's base footprint radius. On each, a postfix on `AllowsPlacing` and a prefix replacing `DrawGhost` use Void's radius for engines, for any building with a substructure footprint and gravship facility comp, capped at the building's link distance. Linking already works because VGE sets those link distances to 500. Without VGE the toggle is unavailable (vanilla's 18.9 link distance would also need patching). |

Other relevant workshop ids: Harmony 2009463077, VFE Farming 1957158779 (reference only).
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
