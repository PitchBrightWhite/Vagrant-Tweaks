# Mirrored compact benches Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Status:** done. All tasks implemented, deployed and tested in-game by the user (2026-11-28). Not committed: it goes in
the 1.1.1 commit together with the industrial cooler/heater work (see CLAUDE.md, "Versioning").

**Goal:** Mirrored copies of VGE Chapter 1's six 2×1 compact benches, reached by right-clicking the original's build button.

**Architecture:** An XML patch (gated by a BoolTweak) makes each VGE bench an XML parent and adds a child def with the seat
on the other half and pre-mirrored textures. A small C# class adds the right-click menu entries and the copy-button
lookup, makes each copy's recipes follow its original live, and links the copies to work givers and facilities that
list the originals.

**Tech Stack:** RimWorld 1.7 XML patches, C# + Harmony (soft dependency on VGE), Python + PIL for textures.

**Spec:** `docs/superpowers/specs/2026-11-28-compact-bench-mirrors-design.md`

## Global Constraints
- Benches: `VGE_CompactStove`, `VGE_CompactDrugLab`, `VGE_CompactMachiningTable`, `VGE_CompactSmithy`, `VGE_CompactTailor`, `VGE_CompactRefinery`.
- Copy defName `VT_<name without VGE_>_Mirrored`; label `<original label> (mirrored)`; `interactionCellOffset` `(0,0,-1)`.
- Setting key `gravship.compactBenches.mirrored`, label "Mirrored compact benches", default on, restart needed.
- No commits (CLAUDE.md: commit only when the user asks). Another session's WallTemp work is uncommitted in the same
  files: edit around it, never revert it.
- Error id: `0x56A61A0D` (`0x56A61A0C` is taken by WallTemp).

## Review Focus
- Toggle off: copies absent, no XML errors, right-click shows nothing extra.
- VGE not loaded: patch skipped silently, no "could not find parent" errors.
- Copy not yet researched: right-click entry hidden (same research as original).
- Copy button on a built mirrored bench selects the mirrored designator.
- Bills/cooking jobs work on the copy, including recipes other mods add late (Combat Extended ammo).

No automated tests exist for this mod; verification is a clean build, the deploy diff, and the in-game checklist.

---

### Task 1: Mirrored textures
**Files:** `VagrantTweaks/Source/Tools/GenCompactMirrorTextures.py`, output `VagrantTweaks/Textures/VagrantTweaks/CompactMirrored/<VGE tex name>_<side>.png`.
- [x] Script: args `<VGE Textures/Things/Structures/Production folder> <output folder>`; every view flipped left-right;
      north/south from the same view, east from VGE's west, west from VGE's east.
- [x] Run it; 24 PNGs.
- [x] Fix after in-game test: the first version flipped east/west top-bottom, which turned the art upside down.

### Task 2: Defs patch
**Files:** `VagrantTweaks/1.7/Patches/CompactBenchMirrors.xml`.
- [x] `PatchOperationTweakEnabled` (`gravship.compactBenches.mirrored`) → `PatchOperationSequence` of per-bench
      `PatchOperationConditional` (original exists) → `PatchOperationAttributeAdd` `Name="VT_MirrorParent_<def>"` and
      `PatchOperationAdd` to `Defs` of the child ThingDef (defName, label, interactionCellOffset, graphicData/texPath,
      `canGenerateDefaultDesignator` false).
- [x] A CE-specific addition to `AmmoInjectorOptions` was tried and then removed in favour of the live recipe rule.

### Task 3: Code, setting, UI
**Files:** `VagrantTweaks/Source/CompactBenchMirrorPatches.cs`; `Tweaks.cs`, `VagrantTweaksStartup.cs`, `VagrantTweaksMod.cs`.
- [x] `Tweaks.CompactBenchMirrors` BoolTweak, `Tweaks.CompactBenchDefs`, `Tweaks.MirroredCompactBenchDef(string)`.
- [x] `CompactBenchMirrorPatches`: `Present`, `Available`; `Init(Harmony)` maps original↔copy, links work givers'
      `fixedBillGiverDefs` and facilities' `linkableBuildings`, postfixes `ThingDef.AllRecipes`,
      `RecipeDef.AllRecipeUsers`, `Designator.RightClickFloatMenuOptions` and
      `BuildCopyCommandUtility.FindAllowedDesignator`.
- [x] Registered in startup; H2 "Compact benches" in Chapter 1 with Toggle + Note + restart note.
- [x] Build: 0 errors, 0 warnings.

### Task 4: Docs and deploy
- [x] About.xml description; CLAUDE.md feature map row, Tools list, error id.
- [x] Deployed after checking the installed copy; in-game checks done by the user.
- [x] Version 1.1.1 in About.xml and the csproj (user's choice).
