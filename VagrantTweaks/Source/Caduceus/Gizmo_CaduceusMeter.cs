using RimWorld;
using UnityEngine;
using Verse;

namespace VagrantTweaks.Caduceus
{
    /// <summary>The charge meter: "Shapes taken: n / 9", with the current shape and the affinity in its tooltip.</summary>
    [StaticConstructorOnStartup]
    public class Gizmo_CaduceusMeter : Gizmo
    {
        private static readonly Texture2D FullTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.78f, 0.66f, 0.30f));
        private static readonly Texture2D EmptyTex = SolidColorMaterials.NewSolidColorTexture(Color.clear);

        public const string MeterTooltip = "Caduceus gains a charge each time a shape's strikes run out. At 9, Furioso " +
            "replica is ready. The charge is lost after two hours without using the vial.";

        private readonly Pawn pawn;

        public Gizmo_CaduceusMeter(Pawn pawn)
        {
            this.pawn = pawn;
            Order = -90f;
        }

        public override float GetWidth(float maxWidth) => 140f;

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            var rect = new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), Height);
            Rect inner = rect.ContractedBy(6f);
            Widgets.DrawWindowBackground(rect);

            Hediff_CaduceusState state = Hediff_CaduceusState.For(pawn, false);
            int meter = state?.meter ?? 0;

            Text.Font = GameFont.Tiny;
            var title = new Rect(inner.x, inner.y, inner.width, inner.height / 2f);
            Widgets.Label(title, "Caduceus");
            var bar = new Rect(inner.x, inner.y + inner.height / 2f, inner.width, inner.height / 2f);
            Widgets.FillableBar(bar, meter / (float)CaduceusMath.FormCount, FullTex, EmptyTex, false);
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(bar, "Shapes taken: " + meter + " / " + CaduceusMath.FormCount);
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;

            TooltipHandler.TipRegion(rect, () => Tooltip(state), pawn.thingIDNumber ^ 0x5CAD0CE);
            return new GizmoResult(GizmoState.Clear);
        }

        private string Tooltip(Hediff_CaduceusState state)
        {
            string tip = MeterTooltip;
            int form = CaduceusDefs.IndexOf(pawn.equipment?.Primary?.def);
            if (state != null && form >= 0 && form < CaduceusMath.FormCount)
            {
                int uses = Mathf.Max(1, state.usesLeft);
                tip += "\n\nShape: " + CaduceusDefs.FormNames[form] + " (" + uses + (uses == 1 ? " strike" : " strikes") +
                       " until it shifts)";
            }
            float affinity = state?.Affinity ?? Hediff_CaduceusState.AffinityOf(pawn);
            tip += "\n" + (state != null && form >= 0 && form < CaduceusMath.FormCount ? "" : "\n") +
                   "Affinity: " + Mathf.RoundToInt(affinity * 100f) + "% (from psychic sensitivity and Indulgence in the prescripts)";
            return tip;
        }
    }
}
