"""Caduceus' melee stats (Vagrant Tweaks - Additions; 1.7/Patches/Caduceus.xml, the Combat Extended values in
Source/Tools/GenCEPatches.py's CADUCEUS table). Prints the vanilla and CE tool tables of the design
(docs/superpowers/specs/2026-12-12-caduceus-design.md), which were copied into those two files by hand.

Each form starts from a base weapon (vanilla tool and its Combat Extended tool) and is scaled by plasteel (sharp x1.1,
blunt x0.9) and its tier (x1.1 / 1.2 / 1.3; the scythe x1.4), with armor penetration set to pierce the form's armor
tier at excellent quality (recon, marine, cataphract; the scythe a step above), points 10% higher.
Usage: python -I VagrantTweaks/Source/Tools/CaduceusStats.py
"""
SHARP = {'Cut', 'Stab'}
# vanilla armor at excellent (x1.3): sharp, blunt
V = {'recon': (0.92*1.3, 0.40*1.3), 'marine': (1.06*1.3, 0.45*1.3), 'cata': (1.20*1.3, 0.50*1.3)}
C = {'recon': (16*1.3, 34*1.3), 'marine': (20*1.3, 45*1.3), 'cata': (28*1.3, 60*1.3)}
def above(T):  # a step above cataphract, same rule as Laevateinn's final form: recon + (cata-recon)/2*3
    r, c = T['recon'], T['cata']
    return (r[0] + (c[0]-r[0])/2*3, r[1] + (c[1]-r[1])/2*3)
V['scythe'] = above(V); C['scythe'] = above(C)
POINT = 1.1   # points concentrate force: 10% above the tier target
# (form, tier, mult, armor, matchV, matchC, tools[(label, cap, vPow, vCd, cPow, cCd, cf)])
F = [
 ('Hatchet', 1, 1.1, 'recon', 'axe', 'axe', [('handle','Poke',9,2,3,1.66,0.1), ('blade','Cut',15,2,25,2.47,None)]),
 ('Stiletto', 1, 1.1, 'recon', 'knife', 'knife', [('handle','Blunt',9,2,1,1.26,0.33), ('point','Stab',13,2,11,1.2,None)]),
 ('Bastard sword', 1, 1.1, 'recon', 'longsword', 'longsword', [('handle','Blunt',9,2,4,1.78,0.1), ('point','Stab',23,2.6,18,1.78,None), ('edge','Cut',23,2.6,40,1.64,None)]),
 ('Rapier', 2, 1.2, 'marine', 'gladius', 'gladius', [('handle','Blunt',9,2,2,1.44,0.33), ('point','Stab',16,2,27,1.44,None), ('edge','Cut',16,2,20,1.34,0.5)]),
 ('Hammer', 2, 1.2, 'marine', 'warhammer', 'warhammer', [('handle','Poke',11,2.6,4,1.89,0.1), ('head','Blunt',20,2.6,27,2.45,None)]),
 ('Greatsword', 2, 1.2, 'marine', 'longsword', 'longsword', [('handle','Blunt',9,2,4,1.78,0.1), ('point','Stab',23*1.3,2.6*1.25,18*1.3,1.78*1.25,None), ('edge','Cut',23*1.3,2.6*1.25,40*1.3,1.64*1.25,None)]),
 ('Lance', 3, 1.3, 'cata', 'spear', 'spear', [('shaft','Blunt',13,2.6,7,1.35,0.15), ('point','Stab',23*1.6,2.6,18*1.6,1.19,None)]),
 ('Whip', 3, 1.3, 'cata', 'warhammer', 'warhammer', [('handle','Poke',11,2.6,4,1.89,0.1), ('lash','Blunt',20,2.6,27,2.45,None)]),
 ('Scythe', 3, 1.4, 'scythe', 'longsword dmg / knife cd', 'longsword dmg / knife cd', [('snath','Blunt',9,2,4,1.26,0.1), ('tip','Stab',23,2,18,1.2,None), ('blade','Cut',23,1.5,40,1.18,None)]),
]
def stuff(cap): return 1.1 if cap in SHARP else 0.9
print('VANILLA')
for name, tier, m, arm, mv, mc, tools in F:
    for lab, cap, vp, vc, cp, cc, cf in tools:
        s, b = V[arm]
        ap = (s*(POINT if cap=='Stab' else 1)) if cap in SHARP else b
        d=vp*stuff(cap)*m; print(f"{name}|{tier}|{lab}|{cap}|{d:.1f}|{vc:.2f}|{ap*100:.0f}%|{cf or ''}|dps {d/vc:.1f}")
print('CE')
EBS = 2.88/18; PBS = 1.28/25
for name, tier, m, arm, mv, mc, tools in F:
    for lab, cap, vp, vc, cp, cc, cf in tools:
        s, b = C[arm]
        if cap == 'Cut': sh, bl = s, s*EBS
        elif cap == 'Stab': sh = s*POINT; bl = sh*PBS
        else: sh, bl = None, b
        d=cp*stuff(cap)*m; print(f"{name}|{tier}|{lab}|{cap}|{d:.1f}|{cc:.2f}|dps {d/cc:.1f}|{'' if sh is None else f'{sh:.1f}'}|{bl:.1f}|{cf or ''}")
print('targets V', {k:(round(a,3),round(b,3)) for k,(a,b) in V.items()})
print('targets C', {k:(round(a,1),round(b,1)) for k,(a,b) in C.items()})
