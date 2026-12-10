# Vagrant Tweaks changelog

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
