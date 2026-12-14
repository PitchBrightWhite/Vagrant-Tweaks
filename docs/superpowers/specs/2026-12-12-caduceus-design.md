# Caduceus — design

Status: draft for the user's approval (2026-12-12). Nothing is built yet.

## Why
Limbus Relic Weapons brings Canto IX's relics into RimWorld but leaves out **Caduceus**, the golden vial of
ferrofluid that Rien (the Oracle's proxy of the Index) shapes into nine weapons. The user wants it as a relic-class
weapon whose identity is the shifting: you see every form as it changes, a deaf, faithful wielder gets the
deadliest shapes more often, and having taken all nine shapes unlocks a Furioso-style flurry.

## Goals
- One findable item, **Caduceus** (the vial), plus **nine form weapons** it turns into while its bearer fights.
- Forms shift after a few strikes, weighted by tier and by the bearer's **Affinity** (psychic sensitivity and
  Indulgence in the prescripts).
- **Furioso replica**: an equipped ability, charged by taking all nine shapes, that skips the bearer from enemy to
  enemy, striking with a different shape each time.
- **Indulgence in the prescripts**: a stacking status effect from each Furioso replica use.
- Each form drawn on the pawn with the user's own art and poses (per facing), in vanilla and under Combat Extended.
- Stats for vanilla and Combat Extended, at the agreed tiers and armor targets.

## Non-goals
- Prescripts as a mechanic (user: "flavour only").
- Unique on-hit effects per form (user: battles are too short for them to matter).
- Any dependency on Limbus Relic Weapons; it isn't required.
- Animated whip chains or swing animations (the user is handling whip poses as a single texture per facing).

## Anti-goals
- A form ever existing as a free-standing item: found, traded, rewarded, chosen as a relic, or left on the ground.
- Furioso replica missing, or bouncing back to an enemy it already struck while other enemies stand in range.
- Breaking saves if the mod or the toggle is removed.

## Approaches
- **A. Inside Vagrant Tweaks, as an Additions entry (picked by the user).** Reuses the existing Harmony setup,
  build/deploy, settings, `PatchOperationTweakEnabled`, and the per-mod Combat Extended folders and generator.
  Precedent: the bioticor and the wall cooler/heater. Can't be published on its own.
- B. A separate mod. Publishable alone, but needs its own project, build, CE loading and settings. Rejected.

## Design

### Things and defs
- **Vial** `VT_Caduceus` (label "Caduceus"): melee weapon, market value **10,000**, mass **1 kg**, no quality, no hit
  points (`useHitPoints` false, like Limbus relics), tech level Archotech. It never strikes as the vial: any melee
  attack made while holding it first shifts it into a form (see Shifting), and the attack is made with that form. It
  keeps a placeholder tool only so the game treats it as a melee weapon. Equipped ability: Furioso replica.
- **Forms** `VT_Caduceus_<Form>` for Hatchet, Stiletto, BastardSword, Rapier, Hammer, Greatsword, Lance, Whip, Scythe
  (no trailing digits). Mass 1 kg, value 10,000, same flags. Never generated, traded, rewarded or relic-eligible: no
  `tradeTags`, no `weaponTags`, `generateCommonality` 0, `generateAllowChance` 0, and not quest-reward eligible.
  Labels "Caduceus (Hatchet)" etc.
- **Toggle** `additions.caduceus.enabled`, label "Caduceus", default on, **needs a restart**. Defs live in
  `1.7/Patches/Caduceus.xml` wrapped in `PatchOperationTweakEnabled` (the floor casket pattern), so turning it off
  removes them.

### How the vial is found
Like a Limbus relic (pending the user's answer, see "Open questions"): exotic goods traders, quest rewards and
ideoligion relic choices. Only the vial; never a form.

### Shifting
- **Drafted player bearers:** when the bearer is **drafted**, the vial becomes a form (weighted draw). After the form has made
  its **uses** (completed melee attacks), it shifts to the next form. When the bearer is **undrafted**, drops it, or
  goes down, it returns to the vial.
- **Undrafted and non-player bearers** (user, 2026-12-12: "vial's attack undrafted should randomize to one of the
  weapon forms with the same rules as drafted"): the vial shifts into a form at their first melee attack, with the
  same draw, uses, no-repeat pool and meter as when drafted. It returns to the vial when the state expires (2 hours
  without attacking, below), or for a player bearer when they're drafted and then undrafted (my call). Drafting a
  bearer who already holds a form keeps that form.
- The swap replaces the equipped `ThingWithComps` (destroy old, make and equip new) without dropping it or ending the
  current job, and without letting any form reach the ground (a dropped or stripped form becomes the vial).
- **No repeats:** a form already taken this cycle leaves the draw pool until all nine have been taken; then the pool
  refills.
- **Procuration (internal) / charge meter:** each shape taken adds 1, including the first on draft. The gizmo shows
  "Shapes taken: n / 9". At 9 Furioso replica is ready; using it resets the meter to 0 and refills the pool (my call).
- **Expiry:** after **2 in-game hours** (5,000 ticks) without the bearer attacking with Caduceus, the meter and the
  pool reset.
- **State lives on the bearer** in a hidden hediff (`VT_CaduceusState`, Scribe keys prefixed `vagrantTweaks_`), so it
  survives the swaps and saves stay loadable without the mod.

### Affinity
- `affinity = clamp(0.55 − 0.30 × psychic sensitivity + 0.15 × Indulgence stacks, 0, 1)`. Deaf (0) = 55%, normal
  (100%) = 25%; each Indulgence stack +15%.
- **Draw weight per form** (linear in affinity, 0 → 1): Tier 1 **6 → 1**, Tier 2 **3**, Tier 3 **1 → 6**.
- **Uses per form** (linear, 0 → 1): Tier 1 **3 → 1**, Tier 2 **2 → 1**, Tier 3 **1 → 3**. Between the ends, roll
  the integer: floor of the value, +1 with probability equal to its fraction (my call). At the extremes this gives
  exactly the user's numbers (max: T1/T2 once, T3 thrice; min: T1 thrice, T2 twice, T3 once).
- Tiers: **T1** Hatchet, Stiletto, Bastard sword; **T2** Rapier, Hammer, Greatsword; **T3** Lance, Whip, Scythe.

### Furioso replica
- Equipped ability (vanilla `CompProperties_EquippableAbility`, like Limbus' unsheathe abilities), shown while
  drafted, disabled until the meter is at 9. No other cooldown (my call).
- **Raiders and other non-player bearers use it too** (user, 2026-12-12): when the meter is at 9 and a hostile pawn
  stands within 10 tiles, they cast it at the nearest one (my call on the trigger).
- **Target:** any hostile, non-downed pawn within **10 tiles**; no line of sight needed (my call).
- **Sequence:** skip to the target, pick a random form not yet used **in this Furioso**, make a random **1–3** strikes
  instantly with that form's tools, then skip to the **nearest other** standing hostile within 10 tiles of the
  bearer. The same enemy is struck again only when no other is in range. Ends after all nine forms have struck or
  when no standing hostile is in range.
- **Strikes never miss** and go through normal damage (armor, CE penetration apply). The bearer ends holding the last
  form used (my call), and the normal shifting carries on from there.
- Skip visuals: vanilla skip flecks/sound (no DLC needed).
- Each use adds a stack of Indulgence in the prescripts.

### Indulgence in the prescripts
- Hediff, **max 3 stacks**, lasts **one day** (60,000 ticks) from the latest stack; a new stack refreshes it.
- **Per stack:** +3 mood (thought "Indulging in the prescripts"), +10% move speed, +15% affinity, and the user's
  2026-12-12 additions:

| User's words | Stat | Per stack | Applies |
|---|---|---|---|
| +5 crit chance | `MeleeCritChance` | +0.05 | Combat Extended only |
| reduce melee weapon cooldown by 0.1 | `MeleeCooldownFactor` | −0.10 | always |
| dodge chance +5% | `MeleeDodgeChance` | +0.05 | always |
| parry chance +5% | `MeleeParryChance` | +0.05 | Combat Extended only |
| counter parry chance +5% | `MeleeCounterParryBonus` | +0.05 | Combat Extended only |

  The CE-only stats are added by the Combat Extended patch (they don't exist without CE).

### Drawing on the pawn
- **Textures:** the user's final SVGs are copied into `Source/Art/Caduceus/` and rendered to
  `Textures/VagrantTweaks/Caduceus/` by a new `Source/Tools/GenCaduceusTextures.py` (Inkscape, like the hazard helmet).
  Every texture is the whole SVG canvas, as drawn (blade direction as in the SVG). Resolution: **256 px per tile**
  (my call). The vial's ground/inventory graphic is `vial.svg` cropped to the vial (my call).
- **Scale:** 2.00x of the tool's base: **300 SVG units per tile**; the vial body is 0.277 tiles wide on every form.
- **Poses** (from the user's pose tool, `weapon-poses.md`, 2026-12-12): a Harmony prefix on
  `PawnRenderUtility.DrawCarriedWeapon` for Caduceus defs draws the mesh at the pawn's draw position plus the
  **texture centre** below, rotated **clockwise** by the angle, with `plane10Flip` when mirrored, scaled to drawSize.
  **West = East mirrored** (x negated, angle negated, mirror toggled). Facing north it stays behind the body (vanilla
  altitude, which the prefix keeps). Combat Extended replaces the aiming draw call; handle it the way
  `LimbusGlowPatches` does.

| Form (SVG) | drawSize (tiles) | South: centre x, z / angle / mirror | East | North |
|---|---|---|---|---|
| Hatchet (`final_hachet`) | 1.443 × 0.680 | −0.191, −0.114 / −135.0 / no | 0.207, −0.137 / 131.0 / yes | 0.208, −0.038 / 129.0 / yes |
| Stiletto (`final_stiletto`) | 2.157 × 0.780 | 0.342, 0.057 / 142.0 / yes | 0.438, −0.037 / 153.0 / yes | −0.435, 0.157 / 39.0 / yes |
| Bastard sword (`final_bastard`) | 1.917 × 0.467 | 0.222, −0.023 / −44.5 / no | 0.426, 0.126 / 137.0 / yes | −0.136, 0.040 / 45.0 / yes |
| Rapier (`final_rapier`) | 2.283 × 0.480 | 0.361, −0.015 / −38.0 / yes | 0.403, −0.052 / −38.0 / yes | 0.361, −0.015 / −38.0 / yes |
| Hammer (`final_hammer`) | 2.357 × 1.320 | −0.149, −0.035 / −130.0 / no | 0.250, −0.001 / 135.5 / yes | −0.156, 0.069 / 50.0 / yes |
| Greatsword (`final_greatsword`) | 2.967 × 1.050 | 0.533, 0.192 / 137.5 / yes | 0.738, 0.298 / 144.0 / yes | −0.535, 0.422 / 42.0 / yes |
| Lance (`final_Lance`) | 3.357 × 0.890 | −0.828, −0.497 / 162.0 / no | 0.919, 0.135 / 157.0 / yes | −0.887, −0.490 / 162.0 / no |
| Whip (`whip_rimworld`) | 5.110 × 2.667 | −0.098, 0.559 / 32.0 / yes | 0.123, 0.510 / −18.5 / no | −0.092, 0.597 / 15.0 / yes |
| Scythe (`final_scythe`) | 3.600 × 2.133 | 0.318, 0.235 / 39.0 / no | 0.319, 0.239 / 39.0 / no | 0.441, 0.206 / 53.0 / yes |
| Vial (`vial`) | 2.157 × 0.780 | 0.357, −0.538 / −137.0 / yes | −0.286, −0.545 / 142.0 / no | −0.268, 0.292 / 57.0 / yes |

  Centre x, z: tiles from the pawn's draw position (x right, z up). Angle: degrees clockwise on screen, applied after
  mirroring; 0 = the SVG as drawn. Mirror: left-right flip of the SVG.
- **While attacking** (user, 2026-12-12: "keep my poses"): the form keeps the carried pose for the pawn's facing; no
  vanilla swing toward the target. A Harmony prefix on `PawnRenderUtility.DrawEquipmentAiming` for Caduceus defs draws
  the same pose from the bearer's current facing (and the CE equivalent).

### Stats (vanilla)
Damage = base weapon × plasteel (sharp 1.1 / blunt 0.9) × (1 + 0.1 × tier); Scythe × 1.4. Armor penetration targets
(sharp / blunt, excellent quality): recon 1.196 / 0.52, marine 1.378 / 0.585, cataphract 1.56 / 0.65, Scythe
1.742 / 0.715; points × 1.1. Generated by `caduceus-stats.py` (to move into `Source/Tools/`).

| Form | Tool | Type | Damage | Cooldown (s) | Armor pen | chanceFactor |
|---|---|---|---|---|---|---|
| Hatchet | handle | Poke | 8.9 | 2.00 | 52% | 0.1 |
| | blade | Cut | 18.2 | 2.00 | 120% | |
| Stiletto | handle | Blunt | 8.9 | 2.00 | 52% | 0.33 |
| | point | Stab | 15.7 | 2.00 | 132% | |
| Bastard sword | handle | Blunt | 8.9 | 2.00 | 52% | 0.1 |
| | point | Stab | 27.8 | 2.60 | 132% | |
| | edge | Cut | 27.8 | 2.60 | 120% | |
| Rapier | handle | Blunt | 9.7 | 2.00 | 59% | 0.33 |
| | point | Stab | 21.1 | 2.00 | 152% | |
| | edge | Cut | 21.1 | 2.00 | 138% | 0.5 |
| Hammer | handle | Poke | 11.9 | 2.60 | 59% | 0.1 |
| | head | Blunt | 21.6 | 2.60 | 59% | |
| Greatsword | handle | Blunt | 9.7 | 2.00 | 59% | 0.1 |
| | point | Stab | 39.5 | 3.25 | 152% | |
| | edge | Cut | 39.5 | 3.25 | 138% | |
| Lance | shaft | Blunt | 15.2 | 2.60 | 65% | 0.15 |
| | point | Stab | 52.6 | 2.60 | 172% | |
| Whip | handle | Poke | 12.9 | 2.60 | 65% | 0.1 |
| | lash | Blunt | 23.4 | 2.60 | 65% | |
| Scythe | snath | Blunt | 11.3 | 2.00 | 72% | 0.1 |
| | tip | Stab | 35.4 | 2.00 | 192% | |
| | blade | Cut | 35.4 | 1.50 | 174% | |

### Stats (Combat Extended)
Written by `Source/Tools/GenCEPatches.py` into `1.7/CombatExtended/VagrantTweaks/` (files `CE_Caduceus*.xml`). Bulk 1
on every form; crit / parry / dodge equipped offsets copied from each form's base weapon under CE (axe, knife,
longsword, gladius, warhammer, longsword, spear, warhammer for the Whip, longsword for the Scythe).

| Form | Tool | Type | Damage | Cooldown (s) | Sharp pen (mm) | Blunt pen (MPa) | chanceFactor |
|---|---|---|---|---|---|---|---|
| Hatchet | handle | Poke | 3.0 | 1.66 | | 44.2 | 0.1 |
| | blade | Cut | 30.3 | 2.47 | 20.8 | 3.3 | |
| Stiletto | handle | Blunt | 1.0 | 1.26 | | 44.2 | 0.33 |
| | point | Stab | 13.3 | 1.20 | 22.9 | 1.2 | |
| Bastard sword | handle | Blunt | 4.0 | 1.78 | | 44.2 | 0.1 |
| | point | Stab | 21.8 | 1.78 | 22.9 | 1.2 | |
| | edge | Cut | 48.4 | 1.64 | 20.8 | 3.3 | |
| Rapier | handle | Blunt | 2.2 | 1.44 | | 58.5 | 0.33 |
| | point | Stab | 35.6 | 1.44 | 28.6 | 1.5 | |
| | edge | Cut | 26.4 | 1.34 | 26.0 | 4.2 | 0.5 |
| Hammer | handle | Poke | 4.3 | 1.89 | | 58.5 | 0.1 |
| | head | Blunt | 29.2 | 2.45 | | 58.5 | |
| Greatsword | handle | Blunt | 4.3 | 1.78 | | 58.5 | 0.1 |
| | point | Stab | 30.9 | 2.23 | 28.6 | 1.5 | |
| | edge | Cut | 68.6 | 2.05 | 26.0 | 4.2 | |
| Lance | shaft | Blunt | 8.2 | 1.35 | | 78.0 | 0.15 |
| | point | Stab | 41.2 | 1.19 | 40.0 | 2.1 | |
| Whip | handle | Poke | 4.7 | 1.89 | | 78.0 | 0.1 |
| | lash | Blunt | 31.6 | 2.45 | | 78.0 | |
| Scythe | snath | Blunt | 5.0 | 1.26 | | 94.9 | 0.1 |
| | tip | Stab | 27.7 | 1.20 | 48.6 | 2.5 | |
| | blade | Cut | 61.6 | 1.18 | 44.2 | 7.1 | |

### Texts (user-approved wording)
Every form's description: the quote, a blank line, the form's line, a blank line, then the shared paragraph "After a
few strikes, the fluid flows into a different shape. When its bearer stands down or lets go, it returns to the vial."

| Written to | Text |
|---|---|
| Vial: name | Caduceus |
| Vial: description | A golden vial of what looks like liquid metal capable of changing its shape and mass, its qualities potentially archotech in nature.<br><br>The form the fluid takes is contingent on its wielder: the firmer the bearer's will, the more often it takes its deadliest shapes and the longer it holds them. Those who are psychically deaf hear nothing but their faith, while the psychically sensitive find the vial fickle.<br><br>Once the fluid has taken all nine shapes, its bearer can perform a flurry of attacks. |
| Hatchet | "Cry the waterfall like the scent of fallen leaves..."<br><br>Caduceus's fluid, hardened into a short-handled hatchet with a heavy chopping blade. One of the vial's most common and humblest shapes. |
| Stiletto | "Enwrap 330 times in long swaths of frozen blood..."<br><br>A slender, edgeless spike of black fluid, made for slipping between armor plates. One of the vial's most common and humblest shapes. |
| Bastard Sword | "With tempered secret, sever the form..."<br><br>A hand-and-a-half sword of black fluid, as ready to thrust as to cut. One of the vial's most common and humblest shapes. |
| Rapier | "Raise and laugh the blade..."<br><br>A long, needle-pointed sword of black fluid, made for precise thrusts. One of the vial's less common shapes. |
| Hammer | "Destroy the sound, crush flat the thought..."<br><br>A heavy-headed war hammer of black fluid that breaks armor and bone alike. One of the vial's less common shapes. |
| Greatsword | "Slam down with weight, topple the body..."<br><br>A massive two-handed blade of black fluid. It's slow to swing, but every blow lands with crushing weight. One of the vial's less common shapes. |
| Lance | "Impale in voiceless sorrow..."<br><br>A long lance of black fluid that drives through even the heaviest armor. One of the vial's rarest shapes, given more readily to those of unshaken faith. |
| Whip | "Lash clean, an absence of mind..."<br><br>A heavy whip of black fluid whose lash lands like a war hammer. One of the vial's rarest shapes, given more readily to those of unshaken faith. |
| Scythe | "Revel with soundless Applause..."<br><br>A great scythe of black fluid, both swift and heavy, reaping through any armor. The rarest and deadliest of the vial's shapes, given most readily to those of unshaken faith. |
| Ability: name | Furioso replica |
| Ability: description | Revel in the waltz of blades and hammers, let them know your faith...<br><br>Needs Caduceus to have taken all nine of its shapes. Each use grants a stack of Indulgence in the prescripts. (What it does stays a mystery: user's choice.) |
| Charge meter: label | Shapes taken: 3 / 9 |
| Charge meter: tooltip | Caduceus gains a charge each time it takes a new shape. At 9, Furioso replica is ready. The charge is lost after two hours without using the vial. |
| Weapon info line (drafted) | Shape: Rapier (2 strikes until it shifts) |
| Weapon info line (affinity) | Affinity: 40% (from psychic sensitivity and Indulgence in the prescripts) |
| Status effect: name | Indulgence in the prescripts |
| Status effect: description | This person has obeyed Caduceus. Their faith quickens their step and steadies the vial in their hands. |
| Mood line: name | Indulging in the prescripts |
| Mood line: description | Through the vial I may indulge in all the suffering and pleasures of the world... |

### Code layout
- `Source/CaduceusPatches.cs`: `Init`/`Available`, the draft/undraft/drop/down hooks, the swap, the draw prefix,
  the CE draw hook.
- `Source/Caduceus/`: the state hediff, the ability comp (Furioso replica), the charge gizmo, affinity and draw math.
- `Log.ErrorOnce` ids from `0x56A61A1A` up.
- Update `About.xml`, the CLAUDE.md feature map, `docs/feature-notes.md`, and the Additions section in the settings UI.

## Open questions (the user's)
1. **How the vial is found:** like Limbus relics (exotic goods traders, quest rewards, ideoligion relic)? If not
   answered, that's the plan.

## Calls I made (check these)
- Undrafted/non-player forms return to the vial on the 2-hour expiry; a player bearer's form also returns on undraft.
- Raiders cast Furioso replica at the nearest hostile within 10 tiles once the meter is full.
- Meter counts the first shape on draft; Furioso replica resets the meter and the pool; no extra cooldown.
- Furioso: 10-tile target range, no line of sight; strikes 1–3 (uniform, your words); bearer keeps the last form.
- Affinity uses roll: floor + chance of the fraction.
- Textures at 256 px per tile; the vial's ground graphic cropped from `vial.svg`.
- Indulgence: the CE-only bonuses apply only with CE; the earlier bonuses stay.

## Left to the builder
Exact hook points for draft/undraft/drop/down, how the swap preserves the current job, gizmo layout, CE draw hook
details, skip flecks and sounds.

## Adjustments after the first build (user, 2026-12-12)

These replace what the sections above say on the same points.

- A drafted bearer always holds a form: drafting with the vial in hand shifts it, and so does getting the vial while
  already drafted.
- The meter goes up only when a form's strikes run out (that form then leaves the cycle's pool). Shifting from the vial
  counts nothing, so drafting and undrafting can't charge Furioso replica.
- Furioso replica: 3-6 strikes per form (was 1-3); no skip gate effect; targets picked at random among standing
  enemies within range; it can be aimed at any standing pawn, which then counts as a target for the run; when the
  next set is on the same target, the bearer moves to a random safe free cell around it.
- Furioso replica's icon is the ground vial turned 45 degrees on a square canvas (it was stretched).
- Textures at double resolution (512 px per tile; sizes in tiles unchanged).
- Every swap plays Limbus Company's indexfather_1_1-1 (from limbus-archive.com, converted to Ogg Vorbis).

## Second round of adjustments (user, 2026-12-12)

- The info card's stats show the bearer's affinity on every form (and the vial): "Bearer affinity", with the formula,
  the tier weights and this shape's strikes at that affinity.
- Settings: "Limbus sounds" (on; no effect yet), "Swap sound" (on; off, swaps make no sound,
  whatever "Limbus sounds" is),
  and "Furioso replica attack delay (s)" (default 0.2 s, the pause between sets). Without Limbus sounds, Caduceus uses
  the monosword's sounds (equip and hit).
- Once Furioso replica is unlocked (9/9), shifting draws from all nine forms, still weighted by tier and affinity,
  never the form held; the round robin starts again after Furioso resets the meter.
- Furioso replica's bearer dashes from A to B (drawn sliding over 4-15 ticks, eased; the strikes land when it
  arrives) instead of appearing at B.
- Furioso replica's range, and the range of its next-target search, is 15 tiles (was 10).
- Each form's description starts with the vial's first two paragraphs.
- The forms' inventory icons are the art turned 50 degrees and fitted on a square, head up and to the right.

## Third round of adjustments (user, 2026-12-12, after the first in-game test)

- Swap sound on also silences the monosword equip sound.
- Furioso replica goes: dash to a target, strike 3-6 times with a delay between strikes (new setting), wait the
  teleport delay (the old "attack delay" setting, relabelled), dash to the next.
- The bearer can't be stunned during Furioso replica, and every Furioso hit stuns its target.
- After Furioso replica the bearer holds the scythe, with 5 strikes.
- Strikes per form: floor 2, ceiling 4 at every affinity (the old 1-3 ranges moved up by one).
- The vial's inventory icon is square (the vial turned 50 degrees), no longer squished.
- Fixed: a killing blow in Furioso logged "Constructed TargetInfo with ... a null map" (the hit sound used the
  despawned target's map).

## Fourth round of adjustments (user, 2026-12-13, after the second in-game test)

- Furioso timing: strikes 0.15 s apart (+-0.03 s), 0.02 s quicker after every teleport; teleports 0.6 s apart,
  0.05 s quicker each time (the two settings are the starting values).
- Furioso ends with a scythe set of 4-8 strikes, then leaves the bearer the scythe with 5 strikes.
- The bearer's melee dodge is 200% during Furioso.
- The unique form queue applies after the unlock again (free random shifting reverted).
- A form shifts the moment its last strike lands, without waiting for the attack cooldown.
- God mode: a dev button fills the meter.
- The meter drains by one per Furioso teleport instead of emptying at once.

## Fifth round of adjustments (user, 2026-12-13, after the third in-game test)

- A gentler Furioso ramp: strikes 0.01 s quicker per teleport, teleports 0.03 s quicker.
- The two Furioso delay settings are removed (the timing is fixed).
- Each stack of Indulgence in the prescripts adds 10% ranged dodge chance.
- The dev fill button uses the red X icon of the other dev buttons.
- "Bearer affinity" reads: "The user's affinity for Caduceus. The greater their faith the stronger the weapons they
  find themselves using."
- With "Limbus sounds" on, each form hits with Limbus Company's indexfather sounds (the user's list, per form; the
  rapier has none and keeps the monosword's).

## Sixth round of adjustments (user, 2026-12-13, after the fourth in-game test)

- Limbus hit sounds 10% quieter, except the scythe's.
- Furioso draws the eight other forms in an affinity-weighted order, none twice, and always ends on the scythe;
  strikes per form still follow affinity.
- The 4_ sounds are the rapier's; 5_1 and 5_3 are the stiletto's.
- With Combat Extended, the bearer can't be suppressed during Furioso, and Furioso suppresses the enemies around.
- "Bearer affinity": the user's text replaces only the first paragraph; the calculation text is back.

## Seventh round (user, 2026-12-13)

- Furioso's suppression hits only pawns hostile to the bearer (it already did: neutral, allied and friendly pawns,
  even one Furioso was aimed at, are never suppressed).
- Hit sounds a step louder for the greatsword, lance and hammer (35) and the scythe (38.5).

## Eighth round (user, 2026-12-13)

- The scythe's draw chance is reduced, affinity still applying: its draw weight is half its tier's. Asked whether to
  make it skip some cycles instead, the user chose half weight, knowing the unique queue still brings it once per
  cycle, only later on average.
- Every attack with the scythe (Furioso replica's scythe strikes too) also hits all enemy pawns adjacent to the
  bearer, with the same attack and no hit roll.
- A relic Caduceus stays the relic through its shifts (the relic moves to the form in hand and back to the vial).
- Every greatsword or whip (the user's "chain") attack that hits a pawn also hits two other enemy pawns adjacent
  to the bearer, picked at random (Furioso's strikes with those forms too).
