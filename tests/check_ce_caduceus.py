"""Checks that every operation in the Combat Extended Caduceus patch matches Caduceus' defs.

RimWorld applies patches to the raw XML (before ParentName inheritance), and a PatchOperationSequence stops at the
first operation that matches nothing. This builds the Defs document that 1.7/Patches/Caduceus.xml adds and runs every
operation's xpath in CE_Caduceus.xml against it, applying the adds and replaces in order.
Usage (from the repo root): python -I tests/check_ce_caduceus.py
"""
import copy
import sys
from lxml import etree

BASE = "VagrantTweaks/1.7/Patches/Caduceus.xml"
CE = "VagrantTweaks/1.7/CombatExtended/VagrantTweaks/Patches/CE_Caduceus.xml"

defs = etree.Element("Defs")
for v in etree.parse(BASE).getroot().iter("value"):
    for child in v:
        if isinstance(child.tag, str):
            defs.append(copy.deepcopy(child))
doc = etree.ElementTree(defs)

failures = 0
ops = 0
root = etree.parse(CE).getroot()
for cond in root.findall("Operation"):
    if not doc.xpath("/" + cond.findtext("xpath")):
        print("FAIL: conditional matches nothing:", cond.findtext("xpath")); failures += 1
    for li in cond.find("match").find("operations"):
        if not isinstance(li.tag, str):
            continue
        ops += 1
        xp = li.findtext("xpath")
        nodes = doc.xpath("/" + xp)
        if not nodes:
            print("FAIL: matches nothing:", xp); failures += 1
            continue
        value = li.find("value")
        cls = li.get("Class")
        for n in nodes:
            for c in value:
                if not isinstance(c.tag, str):
                    continue
                if cls == "PatchOperationAdd":
                    n.append(copy.deepcopy(c))
                elif cls == "PatchOperationReplace":
                    n.addprevious(copy.deepcopy(c))
            if cls == "PatchOperationReplace":
                n.getparent().remove(n)

if failures:
    print(f"{failures} of {ops} CE Caduceus operations fail")
    sys.exit(1)
print(f"All {ops} CE Caduceus operations match")
