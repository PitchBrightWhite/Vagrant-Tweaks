# In-game testing checklist

Everything below is deployed but not committed, and none of it has been tried in-game yet. It's grouped by
feature, with the newest changes first.

## Caduceus: how forms switch

- [X] Drafting a bearer holding the vial shifts it into a form. Undrafted pawns and raiders shift at their first
      melee attack.
- [X] Only hits that land count as strikes. Misses, dodges and CE parries don't move the strikes count in the
      meter's tooltip.
- [x] A scythe swing that hits several enemies counts as one strike. If the scythe's target dodges but the sweep hits
      someone next to it, that also counts as one.
- [x] A form shifts right after its last strike lands, during the cooldown, and never repeats the form it just left.
- [x] Undraft, then draft again: you get the same form with the same strikes left.
- [x] Use up a form's last strike, then undraft and draft again: you get a new form.
- [x] Wait 2 in-game hours undrafted, then draft: yo u get a new form and the meter is at 0.
- [x] Stay drafted and idle for 2 hours with the meter above 0: the meter resets, but the form and its strikes stay.
- [x] A bearer who gets downed holding a form goes back to the vial. Drafted again within 2 hours, they get the same
      form back.
- [x] Dropping a form, or swapping weapons with Simple Sidearms, turns it back into the vial. Drafting again within
      2 hours brings the same form back.
- [x] Save and load with a form out, and with a remembered form waiting: both are kept.

## Caduceus: Furioso replica

- [ERROR, it drops by 1 per dash, but if it ends early, it fully erases it and leaves off at the scythe. You should only get teh scythe if you do a full furioso, if it ends early for any reason retain the shapes] At 9 / 9, Furioso dashes between targets, and the meter drops by one per dash.
- [ERROR, the stun immunity works, but in the dodge calculation it states furioso replica sets it to 200% but post process curve brings it don to 70%, so final value is 70%] During the run the bearer can't be stunned, dodges every melee attack, and under CE can't be suppressed.
- [Check prior Errors] It ends holding the scythe with 5 strikes.
- [x] If you undraft during a run, you get the vial; drafting again brings back the scythe with 5 strikes.
- [x] Raiders with a full meter use it too.
- [x] The "DEV: Fill Caduceus" button (god mode) fills the meter.

## Caduceus: extra hits and dodge

- [x] Every scythe attack also hits all enemies next to the bearer. Every greatsword or whip hit on a pawn also hits
      two of them. Furioso's strikes with those forms do the same.
- [x] Indulgence in the prescripts gives 10% ranged dodge per stack: with Vanilla Expanded Framework, without it,
      and under CE.

## Lævateinn

- [x] Heat and fires start as soon as it reaches its final form: one fire about every 2 seconds, and the wielder
      isn't set on fire.
- [x, remove the setting keep it on by default] No fire rain while unsealed (setting).
- [x, remove the setting keep it on by default] The final form stays unsealed (setting).
- [x, make it 10 seconds] The Re-seal button takes 5 seconds.
- [x] The unseal sounds play.
- [x] The glow, including your painted layer, shows in hand and on the ground.
- [x] Under CE: its attacks, the CE rebalance, and charge per attack.

## Dihui

- [x, at 10 blade trails or more it becomes too crowded. after 10 blade trails, re-draw the oldest blade trail at a larger size] Trails are drawn on pawns.
- [x] Trails pop when Dihui is sheathed, when they time out, and when the pawn carrying them dies.
- [x] The attack hits only its target, and up to 3 adjacent enemies get trails, also under CE.
- [x] After loading a save, trails are still drawn and still pop.

## Other Limbus weapons and Simple Sidearms

- [x, if glow for tiansha is turned on, remove the black outline on the blade and keep the glow, show me a mockup before implementation] Tiansha Star's Blade glows.
- [x] Simple Sidearms follows Lævateinn and Caduceus form changes without loops or lost entries.
- [x] A weapon that is an Ideology relic stays the relic after changing form.

## Optimisations from the code review (should behave the same as before)

- [x] The bioticor still does research.
- [x] Tunnelers still use deep drills, and the setting still switches that on and off.
- [x]The over-the-wall cooler still builds only over full walls (not embrasures). It's removed when its wall is
      destroyed, but stays when the wall is replaced.
- [x] Vac roof borders look the same.

## General

- [Finished testing, ended rimworld, check log] No red errors in the log at startup, during fights, or when saving and loading.
