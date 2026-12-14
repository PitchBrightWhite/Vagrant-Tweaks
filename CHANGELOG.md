# Vagrant Tweaks changelog

## 1.3 (2026-12-14)

Everything added since 1.2.

### New: Caduceus (Vagrant Tweaks - Additions; toggle, needs a restart)

- Rien's vial from Limbus Company: a relic-class melee weapon, found like Limbus Relic Weapons' relics (exotic
  goods traders, quest rewards, ideoligion relics).
- While its bearer fights it shifts between nine forms (hatchet, stiletto, bastard sword, rapier, hammer,
  greatsword, lance, whip, scythe), each with its own art, pose and Limbus Company hit sounds.
- It takes a new form every few strikes that land. Misses, dodges and parries don't count, and one swing that hits
  several enemies counts once.
- Psychically deaf bearers get the deadliest forms more often and hold them longer; the info card shows the
  bearer's affinity.
- Every scythe attack also hits all enemies next to the bearer; every greatsword or whip hit on a pawn also hits
  two more. The scythe is drawn at half weight.
- It returns to the vial when its bearer stands down. Drafting them again within two hours brings back the same
  form with the strikes it had left.
- Furioso replica, once all nine shapes are taken: the bearer dashes between targets within 15 tiles, striking
  3-6 times with a different form each dash, every hit stunning, then finishes with 4-8 scythe strikes. The meter
  drains one per dash. During the run the bearer can't be stunned and dodges every melee attack (200%, applied
  after the dodge curve); under Combat Extended they can't be suppressed and every strike suppresses nearby
  enemies. A full run ends on the scythe with 5 strikes; a run cut short keeps the unused charge and the form in
  hand.
- Grants Indulgence in the prescripts: up to 3 stacks of mood, move speed, melee speed, melee dodge and 10% ranged
  dodge (with or without Vanilla Expanded Framework); under CE also crit, parry and counter-parry chance.
- Raiders can use it, Furioso replica included.
- Settings: Limbus Company hit sounds for the forms, and the swap sound. God mode: "DEV: Fill Caduceus".
- Combat Extended: CE melee tools and stats for every form.

### Limbus Relic Weapons

- Laevateinn's final form stays unsealed until it is re-sealed: no charge drain, no revert (always on; the
  setting was removed).
- No fire rain while the fully unsealed Laevateinn is on the map (always on; the setting was removed).
- Re-seal Laevateinn takes 10 seconds and sounds like sheathing Dihui.
- Laevateinn special heat: a fire about every 2 seconds (was 4), at full fire size.
- New Laevateinn unseal sounds (toggle) and hit sounds (toggle): Middlefather's battle sounds from Limbus Company,
  three hit sounds per stage.
- Glowing Laevateinn: the fully unsealed blade gets a hand-painted base under its glow, and its tang stays
  visible.
- Dihui's bladetrails follow pawns (toggle): a hit puts the trail on the pawn, and it pops for the sheathe damage
  when Dihui is sheathed, after 5 hours, or when the pawn dies. At most 5 are drawn per pawn; past that the
  oldest are drawn larger.
- Dihui, unsheathed: its bladetrails also land on up to 3 enemies next to the wielder (toggle).
- Combat Extended: Laevateinn rebalanced against the persona weapons (sealed like an excellent persona zeushammer,
  up to fully unsealed above a legendary persona plasmasword).
- Fix (Simple Sidearms): sidearm memory follows weapons that change form (Laevateinn, Dihui, Tiansha, Caduceus);
  pawns no longer get stuck swapping between two Laevateinns.
- Fix (Ideology): a relic weapon stays the relic when it changes form.

### Other

- Performance: one shared mech work patch for the bioticor and tunnelers, a cached wall check for the
  over-the-wall cooler and heater, and fewer allocations when drawing vac roof borders.

## 1.2 (2026-12-08)

Everything added since 1.1.1.

### Combat Extended support (replaces Vagrant CE Patch)

Vagrant CE Patch is now part of Vagrant Tweaks. **Remove Vagrant CE Patch from your mod list**: the two are marked
incompatible, and while it is still loaded Vagrant Tweaks leaves its own copies off and logs a warning. Each Combat
Extended patch loads only while Combat Extended and the mod it patches are both active; without Combat Extended
nothing changes.

- **Vagrant Tweaks' own content:** the bioticor gets what CE gives the geneticor (body shape, head attack, carry and
  melee stats), with CE armor (33 MPa / 14 mm) and armor durability (1750) between CE's legionary and tunneler. The
  astronaut's beam emitter is a CE gun firing CE's mech beam repeater laser, without ammo.
- **Limbus Relic Weapons:**
  - Dihui Star's Blade, every Laevateinn attack, the Moonlit Azure Blade and Tiansha Star's Blade use CE's melee
    attack, so they get CE armor penetration and ripostes work. Their on-hit effects are kept (bladetrails, Laevateinn
    charge, the Moonlit slash effect, sound and swing angle, Muga).
  - Tiansha Star's Blade gets CE attacks: unsheathed it keeps 100 damage, cuts through any armor, can't be parried and
    adds Flame 15 on every hit; the sheathed scabbard gets proper penetration. Dihui's sheathe slash, when deflected,
    uses 1 MPa instead of CE's 50 MPa fallback.
  - Higher armor penetration, measured against excellent-quality body armor: Laevateinn's sealed form pierces recon
    armor, the first unsealed form marine armor, the second cataphract armor and the final form more (edge 44 mm,
    point 61 mm). The first and second forms' edges had no sharp penetration at all under Limbus' own CE patch. The
    Moonlit Azure Blade and Dihui Star's Blade (unsheathed) pierce recon armor.
  - The per-attack settings are not applied under CE; the weapons keep Limbus Relic Weapons' own CE stats (charge
    build-up, warmups and fixes still apply).
- **Limbus Company: Gungnir** (new section): melee attacks rebalanced against CE's spear, then raised to pierce
  excellent-quality cataphract armor (speartip 37.6 mm, edge 36.4 mm, shaft 78 MPa); the harpoon throw gets the same
  damage and penetration scaling as the spear; CE bulk, parry bonus and equipped crit, parry and dodge offsets.
- **Vanilla Gravship Expanded - Chapter 1:** the hunter mech gets a CE body shape (Humanoid).
- **Vanilla Gravship Expanded - Chapter 2:** the exoworm, exopede, exoleech, moving exohive, exoworm knot and nullipede
  get CE body shapes, armor, melee attacks, dodge, crit, parry and armor durability (works alongside Vanilla Gravship
  CE Patch (Unofficial)); the enemy defender turret becomes a CE turret firing ammo-free 5.56mm rounds.
- **Vanilla Genetics Expanded - More Lab Stuff** (new section): the mecha-skin animal implant and the rending plasteel
  claws are rescaled to CE.
- **Integrated Implants** (new section, skipped with Medical System Expansion 2): re-applies CE's own stats for the
  night vision module and the arm blade, bionic claw, monowire, Zeus knuckles, plasma claw and laser arm blade, which
  CE's patch never reaches on Integrated Implants 1.7.

### Limbus Relic Weapons

- **Laevateinn special heat effects** (toggle, live): the fully unsealed Laevateinn, wielded or in a pawn's inventory,
  heats its room by 600 heat per second with no limit and starts a random fire within 7 tiles every ~4 seconds (the
  wielder is spared; a pawn carrying it in their inventory is set on fire).
- **Re-seal Laevateinn** button: turns the wielded Laevateinn back into the fully sealed blade, with its unseal
  progress reset.
- **Glowing Laevateinn blade** (toggle, live): each unsealed stage glows dark red, stronger the fewer seals are left,
  in hand and on the ground. A look only; it doesn't light the area.
- **Glowing Tiansha Star's Blade** (toggle, live): the unsheathed blade glows white with a bright pale blue halo, in
  hand and on the ground.

### Vanilla Factions Expanded - Pirates

- **Retextured hazard warcasket helmet** (toggle, live): a gas-mask style helmet with a respirator snout, side filters
  and cheek guards. The warcasket colour tints the shell and respirator; the glass, filters, cheek guards, bolts and
  collar keep their own colour.

### Vanilla Gravship Expanded - Chapter 1

- **Grav engines:** placement radius and substructure capacity now cover the gravjumper engine and Odyssey's grav
  engine as well as the gravhulk engine.
- **Grav engine launch range** (new): extra launch range on top of the thrusters, used before fuel and costing none.

### Vanilla Gravship Expanded - Chapter 2

- **Targeting console link range** (new): the link range of the 3x1 console that links gravship artillery.
- **Hellpod capacity multiplier** (new, default 1x = 150 kg).

### Vanilla Nutrient Paste Expanded (new section)

- **1x2 nutrient paste grinder** (toggle, restart): the grinder in two cells instead of nine, rotatable, with the same
  cost, power and grinding.

### Vanilla Psycasts Expanded (new section)

- **Timeskip meditation without a psychic coma** (toggle).
- **Time reversal without a psychic coma** (toggle).

### Vanilla Recycling Expanded (new section)

- **Alloypack splitter speed** multiplier, 1x to 10x.

### [sbz] Storage

- **[sbz] Fridge** (new): the single 1x1 fridge holds 5 stacks instead of 2, drawn smaller, 3 on the top shelf and 2 on
  the bottom one.

### Additions

- **Tunnelers can use deep drills** (needs Biotech; toggle, live): colony tunnelers operate deep drills as part of
  their Mining work.
- **Cryptosleep casket has no interaction spot** (toggle, live): pawns use any free cell next to the casket, so the
  cell beside it stays free for other buildings.
- **Floor cryptosleep casket** (needs Odyssey; toggle, restart): a 1x2 casket set into the floor under a glass deck
  cover, walkable. Built from the Gravship tab (More) after basic gravtech and cryptosleep.
- **Orbital traders scale with colony wealth** (toggle, off by default; next trade ship): Silver, Volume and Variety
  sliders (1-20), each multiplier = slider x colony wealth / 1,000,000, never below 1x.
- **Bioticor:** its corpse can now be brought back with Biotech's "resurrect heavy mechanoid".

### Settings window

- Sections can be collapsed; the collapsed ones are remembered.
- All Vanilla Expanded mods share one "Vanilla Expanded - Tweaks" section, with a collapsible group per mod; the [sbz]
  storage mods share one "[sbz] Storage - Tweaks" section.
- Combat Extended patches are listed as notes in the section of the mod they patch (there is no separate CE section).

### Compatibility

- Load after Combat Extended and the other supported mods (added to `loadAfter`).
- Settings from 1.1.1 carry over unchanged; no setting was renamed.
