# Mirrored compact benches — design

Status: built, deployed and tested in-game by the user (2026-11-28). Ships in 1.1.1. This document describes the final
state, including the two fixes made after the first in-game test (upright textures, recipes).

## Why
VGE Chapter 1's six 2×1 compact benches always put the work spot in front of the bench's right half. Rotating
doesn't change that, so some gravship layouts can't fit them. A mirrored version with the spot on the left fixes it.

## Goals / non-goals
- Goal: a mirrored version of each 2×1 compact bench (stove, drug lab, machining table, smithy, tailor bench,
  biofuel refinery) that behaves exactly like the original apart from the seat side and mirrored art.
- Goal: reached by **right-clicking the original's build button** (user's choice); no extra build-menu buttons.
- Goal: one toggle in the "Vanilla Gravship Expanded - Chapter 1 - Tweaks" section that makes them available or not.
- Non-goal: the 3×1 benches (fabrication bench, research bench); their seat is centred.
- Non-goal: flipping a bench after it's built.

## Approaches
- **A. Mirrored copies of each bench (picked by the user).** The game's placement rules (seat ghost, "interaction
  spot blocked", seat overlap, building on another bench's seat) all read the seat from the building type, so a
  copy with its own seat position works with all of them unchanged.
- B. A "flip seat" button on each built bench. Needs patches to every placement rule, and still can't place a bench
  where its normal seat would be a wall. Rejected.
- C. B plus a flip key while placing. Most patching, most clash risk. Rejected.

## Design (as built)
- **Defs (`1.7/Patches/CompactBenchMirrors.xml`)**, wrapped in `PatchOperationTweakEnabled` on the key below, with a
  `PatchOperationConditional` per bench so a missing VGE (or bench) is skipped silently:
  - Give each original VGE def a `Name` attribute (`VT_MirrorParent_<def>`), then add a child ThingDef per bench with
    `ParentName` pointing at it, so the copy inherits everything, including other mods' patches to the original.
  - Child overrides: `defName` `VT_<Bench>_Mirrored` (e.g. `VT_CompactStove_Mirrored`), label
    "compact stove (mirrored)", `interactionCellOffset` `(0,0,-1)`, `graphicData/texPath` to the mirrored textures,
    `canGenerateDefaultDesignator` false (no own build button; blueprints and frames are still generated).
- **Textures:** `Source/Tools/GenCompactMirrorTextures.py` writes `Textures/VagrantTweaks/CompactMirrored/`. Every
  view is flipped **left-right only**: the art uses RimWorld's top-down perspective, so a top-bottom flip (the first
  version) turned flasks and the smithy oven upside down. North/south come from the same view. For the upright
  views the work spot moves to the other end, and VGE's art for the opposite side already has its parts in that
  order, so mirrored east = VGE west flipped left-right, mirrored west = VGE east flipped left-right.
  Pre-made files instead of runtime flipping, so building, placing ghost, menu icon and minified item all render
  with no drawing patches; a VGE art change needs the tool re-run.
- **Code (`CompactBenchMirrorPatches.cs`):**
  - Right-click options: a postfix on `Designator.RightClickFloatMenuOptions` adds "Compact stove (mirrored)" (with
    icon) to the original's build button; picking it selects a cached `Designator_Build` for the copy. Shown only
    when the copy is researched (same research as the original).
  - Copy button on a built mirrored bench: a postfix on `BuildCopyCommandUtility.FindAllowedDesignator` returns the
    cached designator, since a hidden def has none in the menu.
  - **Recipes follow the original live** (user's choice, replacing a one-off startup copy): a postfix on
    `ThingDef.AllRecipes` returns the original's list for the copy. Combat Extended adds its ammo recipes late in
    startup (`AmmoInjector`, a long event, re-run when its ammo setting changes) and only to the benches named in
    its `AmmoInjectorOptions` (compact smithy, drug lab, machining table), so the first version's copies lacked
    them; following the original covers CE and any other mod. The reverse lookup, `RecipeDef.AllRecipeUsers`
    (resuming unfinished items at a bench, mech work, info card), gets a postfix listing each original's copy.
  - General rule for lists that name the originals: work givers' `fixedBillGiverDefs` (VGE's cooking/crafting work
    givers list the benches by name) and facilities' `linkableBuildings` also get the copies.
- **Setting:** `BoolTweak` `gravship.compactBenches.mirrored`, label "Mirrored compact benches", default on,
  restart needed. UI: `H2` "Compact benches" in the Chapter 1 section, with a restart note when the setting differs
  from what was loaded.
- About.xml description and CLAUDE.md feature map updated.

## Known limits
- Turning the toggle off, or removing the mod, deletes built mirrored benches from saves.
- A built bench can't be switched between original and mirrored; deconstruct and rebuild.
- The drug lab's paper texture reads backwards when mirrored.
- If CE's ammo system is switched off mid-game, CE deletes now-invalid ammo bills only on the benches it names;
  such bills on a mirrored bench stay but can't be done.
- Right-clicking one of the six compact benches' build buttons now opens a menu instead of acting like a left-click.
