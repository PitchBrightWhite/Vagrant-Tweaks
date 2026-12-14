# In-game testing checklist, round 2 (2026-12-14)

The fixes from your first checklist ([testing-checklist.md](testing-checklist.md)) and the new Lævateinn sounds.
Everything below is deployed but not committed, and none of it has been tried in-game yet.

## Caduceus: Furioso replica

- [x] Cut a run short (undraft, get downed, or run out of targets after a few dashes): the meter keeps what it hadn't
      drained (for example 6 / 9 after three dashes) instead of emptying.
- [x] After a run cut short, the bearer keeps the form in hand with fresh strikes, not the scythe. Undrafted, they get
      the vial, and drafting again brings back that form.
- [x] A full run still ends on the scythe with 5 strikes and the meter at 0.
- [x] During a run, the bearer's melee dodge chance on the info card reads 200% as the final value (also under CE),
      with a "Furioso replica: final value set to 200%" line, and they dodge every melee attack.

## Lævateinn

- [x] The settings no longer have the "No fire rain" and "Final form stays unsealed" toggles; two grey "Always on"
      notes are there instead, and both behaviours still work.
- [x] Re-seal takes 10 seconds.
- [x] Re-seal sounds like sheathing Dihui: the warmup click when it starts, the katana sheathe when it's done.
- [x] New "Hit sounds" toggle (on by default). Hits play one of two Middlefather sounds per stage:
  - [x, add middlefather_1_1] Sealed: middlefather_0_1, middlefather_0_3
  - [x, add middlefather_1_2-1] First seal removed: middlefather_0_7-1, middlefather_0_7-2
  - [x, add middlefather_0_8] Second seal removed: middlefather_0_9-1, middlefather_0_9-2
  - [x, add middlefather_f_1-1 ] Fully unsealed: middlefather_f_1, middlefather_f_1-2
- [x] The volume sits well next to other combat sounds. The clips are 2-3 seconds long, so check that fast attacks
      don't pile up into noise (at most 2 play at once).
- [x] Turning the toggle off brings back the original monosword hit sound right away; on brings the new ones back.
- [x] Under CE the same sounds play.

## Dihui

- [x, reduce it to more than 5] A pawn with more than 10 trails shows only 10; each extra trail makes the oldest one bigger, in turn (up to
      twice the size). Every trail still pops.

## General

- [x - finished testing, check] The log no longer warns that DihuiBladetrailPatches needs a StaticConstructorOnStartup attribute.
- [x - finished testing, check] No red errors in the log at startup, during fights, or when saving and loading.

## Round 3: retest (after round 2)

- [ ] Each Lævateinn stage now also plays its third sound: sealed middlefather_1_1, first seal removed
      middlefather_1_2-1, second seal removed middlefather_0_8, fully unsealed middlefather_f_1-1.
- [ ] Dihui: a pawn with more than 5 trails shows only 5; each extra trail makes the oldest one bigger, in turn.
