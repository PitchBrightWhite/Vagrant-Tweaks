using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Limbus Relic Weapons: glowing blades, each weapon with its own "Glowing blade" toggle.
    ///  - Lævateinn: the three unsealed stages (first seal, second seal, fully unsealed) glow dark red, stronger the
    ///    fewer seals are left (Textures/VagrantTweaks/Laevateinn, GenLaevateinnGlowTextures.py).
    ///  - Tiansha Star's Blade, unsheathed: a bright pale blue glow (Textures/VagrantTweaks/Tiansha,
    ///    GenTianshaGlowTextures.py).
    /// Our own textures, drawn additively with the MoteGlow shader on top of the weapon, same canvas and drawSize as
    /// the original art. Only a look: they do not light the area.
    ///  - In hand: a postfix on PawnRenderUtility.DrawEquipmentAiming draws it with the same mesh and angle. Combat
    ///    Extended replaces that method's final draw call with its own (GunDrawExtension draw size/offset, plus its
    ///    stored recoil offset and muzzle jump), so when CE is loaded those are read (reflection) and applied too.
    ///  - On the ground: a comp prints it into the map mesh with the item (weapons are MapMeshOnly), with the item's
    ///    random tilt.
    /// A weapon can also have a "paint" texture: flat colour drawn with the normal Transparent shader on the weapon,
    /// under its glow (the fully unsealed Lævateinn's blade base, filled with the colours the user picked on a mockup,
    /// 2026-12-13; an additive glow can't darken the grey highlights there).
    /// Undrafted pawns carry the blade on the back through Limbus' sheath render node: no glow there.
    /// </summary>
    public static class LimbusGlowPatches
    {
        public static bool LaevateinnAvailable { get; private set; }
        public static bool TianshaAvailable { get; private set; }

        private sealed class Entry
        {
            public string defName, texture, paint;
            public BoolTweak toggle;
        }

        private static readonly Entry[] Entries =
        {
            new Entry { defName = "LRW_LaevateinnFirst", texture = "VagrantTweaks/Laevateinn/LaevateinnFirstGlow", toggle = Tweaks.LaevateinnGlowingBlade },
            new Entry { defName = "LRW_LaevateinnSecond", texture = "VagrantTweaks/Laevateinn/LaevateinnSecondGlow", toggle = Tweaks.LaevateinnGlowingBlade },
            new Entry { defName = "LRW_Laevateinn", texture = "VagrantTweaks/Laevateinn/LaevateinnGlow", paint = "VagrantTweaks/Laevateinn/LaevateinnPaint", toggle = Tweaks.LaevateinnGlowingBlade },
            new Entry { defName = "LRW_ArayashikiUnsheathed", texture = "VagrantTweaks/Tiansha/TianshaStarBladeUnsheathedGlow", toggle = Tweaks.TianshaGlowingBlade },
        };

        private sealed class Glow
        {
            public Material handMat, paintHandMat;
            public Graphic groundGraphic, paintGroundGraphic;
            public BoolTweak toggle;
        }

        private static readonly Dictionary<ThingDef, Glow> glows = new Dictionary<ThingDef, Glow>();
        private static readonly Dictionary<BoolTweak, bool> lastApplied = new Dictionary<BoolTweak, bool>();

        // Combat Extended (optional)
        private static FieldInfo ceRecoilOffset, ceMuzzleJump, ceDrawSize, ceDrawOffset;
        private static Type ceGunDrawExtension;

        public static void Init(Harmony harmony)
        {
            if (!LimbusPatches.Present) return;
            var draw = AccessTools.Method(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAiming));
            if (draw == null)
            {
                Log.Warning("[Vagrant Tweaks] The equipment draw method was not found; the Limbus glowing blades are skipped.");
                return;
            }
            foreach (Entry e in Entries)
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(e.defName);
                if (def?.graphicData == null || ContentFinder<Texture2D>.Get(e.texture, false) == null) continue;
                bool paint = e.paint != null && ContentFinder<Texture2D>.Get(e.paint, false) != null;
                glows[def] = new Glow
                {
                    handMat = MaterialPool.MatFrom(e.texture, ShaderDatabase.MoteGlow, Color.white),
                    groundGraphic = GroundGraphic(def, e.texture, ShaderDatabase.MoteGlow),
                    paintHandMat = paint ? MaterialPool.MatFrom(e.paint, ShaderDatabase.Transparent, Color.white) : null,
                    paintGroundGraphic = paint ? GroundGraphic(def, e.paint, ShaderDatabase.Transparent) : null,
                    toggle = e.toggle,
                };
                if (def.comps == null) def.comps = new List<CompProperties>();
                def.comps.Add(new CompProperties(typeof(CompLimbusGlow)));
                if (e.toggle == Tweaks.LaevateinnGlowingBlade) LaevateinnAvailable = true;
                if (e.toggle == Tweaks.TianshaGlowingBlade) TianshaAvailable = true;
            }
            if (glows.Count == 0)
            {
                Log.Warning("[Vagrant Tweaks] Limbus glow textures or weapons not found; the glowing blades are skipped.");
                return;
            }

            Type cePatch = AccessTools.TypeByName("CombatExtended.HarmonyCE.Harmony_PawnRenderer_DrawEquipmentAiming");
            if (cePatch != null)
            {
                ceRecoilOffset = AccessTools.Field(cePatch, "recoilOffset");
                ceMuzzleJump = AccessTools.Field(cePatch, "muzzleJump");
                ceGunDrawExtension = AccessTools.TypeByName("CombatExtended.GunDrawExtension");
                if (ceGunDrawExtension != null)
                {
                    ceDrawSize = AccessTools.Field(ceGunDrawExtension, "DrawSize");
                    ceDrawOffset = AccessTools.Field(ceGunDrawExtension, "DrawOffset");
                }
                if (ceRecoilOffset?.FieldType != typeof(Vector3) || ceMuzzleJump?.FieldType != typeof(float))
                    Log.Warning("[Vagrant Tweaks] Combat Extended's weapon drawing changed shape; the Limbus blade glow may sit slightly off the blade while recoiling.");
            }

            harmony.Patch(draw, postfix: new HarmonyMethod(typeof(LimbusGlowPatches), nameof(DrawEquipmentAiming_Postfix)));
        }

        private static Graphic GroundGraphic(ThingDef def, string texture, Shader shader)
        {
            Graphic ground = GraphicDatabase.Get<Graphic_Single>(texture, shader, def.graphicData.drawSize, Color.white);
            // Weapons lie on the ground tilted by a per-item angle (BaseWeapon's onGroundRandomRotateAngle, 35) and
            // turned on shelves: wrap the overlay the same way GraphicData does, so it gets the item's exact angle.
            if (def.graphicData.onGroundRandomRotateAngle > 0.01f)
                ground = new Graphic_RandomRotated(ground, def.graphicData.onGroundRandomRotateAngle);
            return ground;
        }

        /// <summary>Refreshes the map mesh of the weapons on the ground whose toggle changed.</summary>
        public static void ApplySettings()
        {
            if (glows.Count == 0) return;
            foreach (KeyValuePair<ThingDef, Glow> kv in glows)
            {
                BoolTweak toggle = kv.Value.toggle;
                bool on = toggle.Value;
                if (lastApplied.TryGetValue(toggle, out bool was) && was == on) continue;
                if (Current.Game == null) continue;
                foreach (Map map in Find.Maps)
                    foreach (Thing t in map.listerThings.ThingsOfDef(kv.Key))
                        map.mapDrawer.MapMeshDirty(t.Position, MapMeshFlagDefOf.Things);
            }
            foreach (Glow g in glows.Values) lastApplied[g.toggle] = g.toggle.Value;
        }

        internal static Graphic GroundGraphicFor(ThingDef def) =>
            glows.TryGetValue(def, out Glow g) && g.toggle.Value ? g.groundGraphic : null;

        internal static Graphic GroundPaintFor(ThingDef def) =>
            glows.TryGetValue(def, out Glow g) && g.toggle.Value ? g.paintGroundGraphic : null;

        // Mirrors the vanilla method (melee weapons have no recoil), then Combat Extended's replacement draw call.
        private static void DrawEquipmentAiming_Postfix(Thing eq, Vector3 drawLoc, float aimAngle)
        {
            if (eq == null || !glows.TryGetValue(eq.def, out Glow glow) || !glow.toggle.Value) return;
            try
            {
                float angle = aimAngle - 90f;
                Mesh mesh;
                bool flipped = aimAngle > 200f && aimAngle < 340f;
                if (flipped)
                {
                    mesh = MeshPool.plane10Flip;
                    angle -= 180f + eq.def.equippedAngleOffset;
                }
                else
                {
                    mesh = MeshPool.plane10;
                    angle += eq.def.equippedAngleOffset;
                }
                angle %= 360f;

                Vector2 size = eq.Graphic.drawSize;
                Vector3 pos = drawLoc;
                if (ceRecoilOffset != null && ceMuzzleJump != null)
                {
                    Vector2 offset = Vector2.zero;
                    object ext = ceGunDrawExtension == null ? null : FindExtension(eq.def);
                    if (ext != null)
                    {
                        var drawSize = (Vector2)ceDrawSize.GetValue(ext);
                        if (drawSize != Vector2.one) size = drawSize;
                        offset = (Vector2)ceDrawOffset.GetValue(ext);
                    }
                    if (flipped) offset.x = -offset.x;
                    float y = Quaternion.AngleAxis(angle, Vector3.up).eulerAngles.y;
                    pos += new Vector3(offset.x, 0f, offset.y).RotatedBy(y) + (Vector3)ceRecoilOffset.GetValue(null);
                    angle = y + (float)ceMuzzleJump.GetValue(null);
                }
                Quaternion rot = Quaternion.AngleAxis(angle, Vector3.up);
                var scale = new Vector3(size.x, 1f, size.y);
                if (glow.paintHandMat != null)
                {
                    pos.y += 0.0002f;
                    GenDraw.DrawMeshNowOrLater(mesh, Matrix4x4.TRS(pos, rot, scale), glow.paintHandMat, false);
                    pos.y += 0.0002f;
                }
                else
                    pos.y += 0.0004f;
                GenDraw.DrawMeshNowOrLater(mesh, Matrix4x4.TRS(pos, rot, scale), glow.handMat, false);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Limbus blade glow drawing failed: " + e, 0x56A61A15);
            }
        }

        private static object FindExtension(ThingDef def)
        {
            if (def.modExtensions == null) return null;
            foreach (DefModExtension ext in def.modExtensions)
                if (ceGunDrawExtension.IsInstanceOfType(ext)) return ext;
            return null;
        }
    }

    /// <summary>Prints a Limbus blade glow into the map mesh with the item lying on the map. Saves nothing.</summary>
    public class CompLimbusGlow : ThingComp
    {
        public override void PostPrintOnto(SectionLayer layer)
        {
            base.PostPrintOnto(layer);
            LimbusGlowPatches.GroundPaintFor(parent.def)?.Print(layer, parent, 0f);
            LimbusGlowPatches.GroundGraphicFor(parent.def)?.Print(layer, parent, 0f);
        }
    }
}
