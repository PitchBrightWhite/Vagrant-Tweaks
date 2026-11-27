using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace VagrantTweaks
{
    /// <summary>
    /// Vanilla Gravship Expanded - Chapter 2 airlocks act as a vac barrier while powered, but never draw the forcefield.
    /// Every airlock def gets a <see cref="CompAirlockBarrier"/>, which draws the vac barrier forcefield just below the
    /// airlock's sliding doors (so it shows in the gap while open and is hidden by the doors when closed) and stores a
    /// per-airlock barrier color with the same change / copy / paste color gizmos as VGE's vac barriers.
    /// The forcefield uses the vac barrier graphic of the same width (1x1, 2x1, 3x1, 5x1), so it lines up with the
    /// opening exactly like the standard barriers do. Shown only while the airlock is active (powered, switched on,
    /// not broken down), matching when it holds vacuum.
    /// </summary>
    public static class AirlockPatches
    {
        public static bool Available { get; private set; }

        private static ThingDef barrierDef;
        private static readonly Dictionary<ThingDef, Graphic> graphicsByDef = new Dictionary<ThingDef, Graphic>();
        private static AccessTools.FieldRef<Building_Door, int> ticksSinceOpenRef;

        // Shared with VGE's recolorable vac barriers when present, so colors copy between barriers and airlocks.
        private static FieldInfo vgeClipboard;
        private static Color? ownClipboard;

        public delegate void ValueBarDrawer(Rect rect, ref Color color, ref bool dragging);
        public static ValueBarDrawer ValueBar { get; private set; }
        public static List<Color> PickableColors { get; private set; }
        public static Color DefaultColor { get; private set; } = Color.white;

        public static void Init(Harmony harmony)
        {
            Type airlockType = AccessTools.TypeByName("VanillaGravshipExpanded2.Building_Airlock");
            barrierDef = DefDatabase<ThingDef>.GetNamedSilentFail("VacBarrier");
            if (airlockType == null || barrierDef?.graphic == null) return;

            ticksSinceOpenRef = AccessTools.FieldRefAccess<Building_Door, int>("ticksSinceOpen");
            DefaultColor = barrierDef.colorGenerator?.ExemplaryColor ?? barrierDef.graphicData?.color ?? Color.white;

            vgeClipboard = AccessTools.Field(
                AccessTools.TypeByName("VanillaGravshipExpanded.Building_VacBarrier_Recolorable"), "ColorClipboard");

            MethodInfo valueBar = AccessTools.Method(
                AccessTools.TypeByName("VanillaGravshipExpanded.Dialog_NoLimitColorPicker"), "ColorValueBar");
            if (valueBar != null)
            {
                try { ValueBar = (ValueBarDrawer)Delegate.CreateDelegate(typeof(ValueBarDrawer), valueBar); }
                catch { ValueBar = null; }
            }
            PickableColors = AccessTools.Field(typeof(Dialog_GlowerColorPicker), "colors")?.GetValue(null) as List<Color>
                             ?? new List<Color> { DefaultColor, Color.white, Color.red, Color.green, Color.blue, Color.cyan, Color.magenta, Color.yellow };

            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.thingClass == null || !airlockType.IsAssignableFrom(def.thingClass)) continue;
                if (def.comps == null) def.comps = new List<CompProperties>();
                def.comps.Add(new CompProperties(typeof(CompAirlockBarrier)));
                Available = true;
            }
        }

        public static Color? Clipboard
        {
            get => vgeClipboard != null ? (Color?)vgeClipboard.GetValue(null) : ownClipboard;
            set
            {
                if (vgeClipboard != null) vgeClipboard.SetValue(null, value);
                else ownClipboard = value;
            }
        }

        public static void DrawBarrier(CompAirlockBarrier comp)
        {
            if (!Tweaks.AirlockVacBarrier.Value || !(comp.parent is Building_Door door) || !door.Spawned) return;
            try
            {
                if (!IsActive(door) || ticksSinceOpenRef(door) <= 0) return; // closed: nothing to show

                Vector3 loc = door.DrawPos;
                // Just under the sliding doors (DoorMoveable), above shadows.
                loc.y = AltitudeLayer.DoorMoveable.AltitudeFor() - Altitudes.AltInc * 0.5f;
                comp.ColoredGraphic(GraphicFor(door.def)).Draw(loc, door.Rotation, door);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Vagrant Tweaks] Airlock vac barrier drawing failed: " + e, 0x56A61A05);
            }
        }

        // Same rule as Building_Airlock.Active: no power comp counts as powered; flicked off turns power off.
        private static bool IsActive(Building door)
        {
            var power = door.GetComp<CompPowerTrader>();
            if (power != null && !power.PowerOn) return false;
            var breakdown = door.GetComp<CompBreakdownable>();
            return breakdown == null || !breakdown.BrokenDown;
        }

        // The vac barrier of the same width (vanilla 1x1, VGE 2x1 / 3x1 / 5x1), scaled by how wide the airlock's frame
        // is compared to that barrier's frame (only the 2x1 airlock frame is narrower), so the field fills the opening.
        // Widths with no matching barrier fall back to the 1x1 field stretched across the width.
        private static Graphic GraphicFor(ThingDef airlockDef)
        {
            if (graphicsByDef.TryGetValue(airlockDef, out Graphic g)) return g;

            int width = airlockDef.size.x;
            ThingDef match = width == 1 ? barrierDef : null;
            if (match == null)
                foreach (ThingDef d in DefDatabase<ThingDef>.AllDefsListForReading)
                    if (d.thingClass != null && typeof(Building_VacBarrier).IsAssignableFrom(d.thingClass)
                        && d.size.x == width && d.size.z == 1 && d.graphic != null && d.graphic != BaseContent.BadGraphic)
                    {
                        match = d;
                        break;
                    }

            if (match != null)
            {
                g = match.graphic;
                float airlockFrame = airlockDef.building?.doorTopGraphic?.drawSize.x ?? 0f;
                float barrierFrame = match.building?.doorTopGraphic?.drawSize.x ?? 0f;
                if (airlockFrame > 0f && barrierFrame > 0f && Mathf.Abs(airlockFrame - barrierFrame) > 0.01f)
                    g = g.GetCopy(new Vector2(g.drawSize.x * airlockFrame / barrierFrame, g.drawSize.y), null);
            }
            else
            {
                g = barrierDef.graphic;
                g = g.GetCopy(new Vector2(g.drawSize.x * width, g.drawSize.y), null);
            }
            graphicsByDef[airlockDef] = g;
            return g;
        }

        public static List<CompAirlockBarrier> SelectedComps()
        {
            var list = new List<CompAirlockBarrier>();
            foreach (object o in Find.Selector.SelectedObjectsListForReading)
            {
                var c = (o as ThingWithComps)?.GetComp<CompAirlockBarrier>();
                if (c != null) list.Add(c);
            }
            return list;
        }

        public static string Tr(string key, string fallback) => key.CanTranslate() ? key.Translate().ToString() : fallback;
    }

    /// <summary>Per-airlock vac barrier color, its gizmos, and the forcefield drawing.</summary>
    /// <remarks>
    /// [StaticConstructorOnStartup] only tells the game this class's static texture fields are safe: the gizmo icons
    /// are loaded lazily on the main thread (Tex), and without it the game logs "probably needs a
    /// StaticConstructorOnStartup attribute" at startup.
    /// </remarks>
    [StaticConstructorOnStartup]
    public class CompAirlockBarrier : ThingComp
    {
        public Color color;

        private Graphic cachedBase, cachedColored;
        private Color cachedColor;
        private static int lastMessageFrame = -1;

        private static Texture2D changeTex, copyTex, pasteTex;

        public override void Initialize(CompProperties props)
        {
            base.Initialize(props);
            color = AirlockPatches.DefaultColor;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref color, "vagrantTweaks_barrierColor", AirlockPatches.DefaultColor);
        }

        // Building_Door.DrawAt calls this every frame for both the 1x1 and multi-tile airlocks.
        public override void PostDraw() => AirlockPatches.DrawBarrier(this);

        public void SetColor(Color c)
        {
            color = c;
            cachedColored = null;
        }

        public Graphic ColoredGraphic(Graphic baseGraphic)
        {
            if (cachedColored == null || cachedBase != baseGraphic || cachedColor != color)
            {
                cachedBase = baseGraphic;
                cachedColor = color;
                cachedColored = baseGraphic.GetColoredVersion(baseGraphic.Shader, color, baseGraphic.ColorTwo);
            }
            return cachedColored;
        }

        private static Texture2D Tex(ref Texture2D cache, string path)
        {
            if (cache == null) cache = ContentFinder<Texture2D>.Get(path, false) ?? BaseContent.BadTex;
            return cache;
        }

        private static void MessageOnce(string text, MessageTypeDef type)
        {
            // Grouped gizmos run once per selected airlock; show the message once.
            if (lastMessageFrame == Time.frameCount) return;
            lastMessageFrame = Time.frameCount;
            Messages.Message(text, type, false);
        }

        private static Color32 Opaque(Color c)
        {
            c.a = 1f;
            return c;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (!Tweaks.AirlockVacBarrier.Value || parent.Faction != Faction.OfPlayer) yield break;

            List<CompAirlockBarrier> selected = AirlockPatches.SelectedComps();
            Color32? shown = Opaque(color);
            foreach (CompAirlockBarrier c in selected)
                if (c.color != color) { shown = null; break; }

            yield return new Command_ColorIcon
            {
                defaultLabel = AirlockPatches.Tr("GlowerChangeColor", "Change color"),
                defaultDesc = "Change the color of the vac barrier forcefield shown in this airlock while it is open.",
                icon = Tex(ref changeTex, "UI/Commands/ChangeColor"),
                color = shown,
                groupKey = 0x56A61A06, // don't merge with VGE's barrier color button (different dialog)
                action = () =>
                {
                    if (Find.WindowStack.IsOpen(typeof(Dialog_AirlockBarrierColor))) return;
                    List<CompAirlockBarrier> targets = AirlockPatches.SelectedComps();
                    if (!targets.Contains(this)) targets.Add(this);
                    Find.WindowStack.Add(new Dialog_AirlockBarrierColor(this, targets));
                }
            };

            yield return new Command_ColorIcon
            {
                defaultLabel = AirlockPatches.Tr("CommandCopyColorLabel", "Copy color"),
                defaultDesc = AirlockPatches.Tr("CommandCopyColorDesc", "Copy this color to the clipboard."),
                icon = Tex(ref copyTex, "UI/Commands/CopyColor"),
                color = Opaque(color),
                hotKey = KeyBindingDefOf.Misc4,
                action = () =>
                {
                    AirlockPatches.Clipboard = color;
                    MessageOnce(AirlockPatches.Tr("ColorCopiedSuccessfully", "Color copied."), MessageTypeDefOf.PositiveEvent);
                }
            };

            Color? clip = AirlockPatches.Clipboard;
            var paste = new Command_ColorIcon
            {
                defaultLabel = AirlockPatches.Tr("CommandPasteColorLabel", "Paste color"),
                defaultDesc = AirlockPatches.Tr("CommandPasteColorDesc", "Paste the copied color."),
                icon = Tex(ref pasteTex, "UI/Commands/PasteColor"),
                color = clip.HasValue ? (Color32?)Opaque(clip.Value) : null,
                hotKey = KeyBindingDefOf.Misc5,
                action = () =>
                {
                    SoundDefOf.Tick_High.PlayOneShotOnCamera();
                    Color? value = AirlockPatches.Clipboard;
                    if (value.HasValue)
                    {
                        SetColor(value.Value);
                        MessageOnce(AirlockPatches.Tr("ColorPastedSuccessfully", "Color pasted."), MessageTypeDefOf.PositiveEvent);
                    }
                    else
                        MessageOnce(AirlockPatches.Tr("ClipboardInvalidColor", "No color copied."), MessageTypeDefOf.RejectInput);
                }
            };
            if (!clip.HasValue) paste.Disable(AirlockPatches.Tr("ClipboardInvalidColor", "No color copied."));
            yield return paste;
        }
    }

    /// <summary>Color picker for airlock barriers, laid out like VGE's vac barrier picker (incl. its brightness bar).</summary>
    public class Dialog_AirlockBarrierColor : Dialog_ColorPickerBase
    {
        private readonly List<CompAirlockBarrier> targets;
        private bool valueBarDragging;

        public Dialog_AirlockBarrierColor(CompAirlockBarrier main, List<CompAirlockBarrier> targets)
            : base(RGB, RGB)
        {
            this.targets = targets;
            color = main.color;
            oldColor = main.color;
        }

        private const Widgets.ColorComponents RGB =
            Widgets.ColorComponents.Red | Widgets.ColorComponents.Green | Widgets.ColorComponents.Blue;

        protected override bool ShowDarklight => false;
        protected override Color DefaultColor => AirlockPatches.DefaultColor;
        protected override List<Color> PickableColors => AirlockPatches.PickableColors;
        protected override bool ShowColorTemperatureBar => false;

        // Keep the brightness the user picked instead of forcing full brightness.
        protected override float ForcedColorValue
        {
            get
            {
                Color.RGBToHSV(color, out _, out _, out float v);
                return v;
            }
        }

        protected override void SaveColor(Color c)
        {
            foreach (CompAirlockBarrier t in targets) t.SetColor(c);
        }

        public override void DoWindowContents(Rect inRect)
        {
            base.DoWindowContents(inRect);
            if (AirlockPatches.ValueBar == null) return;
            // Same slot VGE's picker uses (the unused color temperature row).
            var layout = new RectDivider(inRect, 195906069);
            layout.NewRow(245f);
            AirlockPatches.ValueBar(layout.NewRow(34f), ref color, ref valueBarDragging);
        }
    }
}
