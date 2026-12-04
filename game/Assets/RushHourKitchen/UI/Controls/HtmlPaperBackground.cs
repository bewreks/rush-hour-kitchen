using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>The approved #screen paper background, shared by every game screen.</summary>
    [UxmlElement]
    public partial class HtmlPaperBackground : VisualElement, IDisposable
    {
        private readonly Patch[] patches = new Patch[4];
        private PaperPaint paint;
        private Rect? cutout;
        private Vector2 paintSize;
        private bool disposed;

        public HtmlPaperBackground()
        {
            name = "html-paper-background";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.top = style.right = style.bottom = 0;
            for (int i = 0; i < patches.Length; i++)
            {
                patches[i] = new Patch();
                Add(patches[i]);
            }
            RegisterCallback<GeometryChangedEvent>(OnGeometry);
            RegisterCallback<AttachToPanelEvent>(OnAttach);
            RegisterCallback<DetachFromPanelEvent>(OnDetach);
        }

        /// <summary>Transparent camera viewport in this element's local coordinates.</summary>
        public void SetCutout(Rect? rectangle)
        {
            if (disposed || Nullable.Equals(cutout, rectangle)) return;
            cutout = rectangle;
            LayoutPatches();
        }

        private void OnGeometry(GeometryChangedEvent _) { EnsurePaint(); }
        private void OnAttach(AttachToPanelEvent _) { EnsurePaint(); }
        private void OnDetach(DetachFromPanelEvent _) { ReleasePaint(); }

        private void EnsurePaint()
        {
            if (disposed || panel == null) return;
            var size = contentRect.size;
            if (size.x <= 0 || size.y <= 0) return;
            if (paint != null && paintSize == size) return;
            var replacement = new PaperPaint(size.x, size.y);
            var previous = paint;
            paint = replacement;
            paintSize = size;
            LayoutPatches();
            previous?.Dispose();
        }

        private void LayoutPatches()
        {
            if (paint == null) return;
            float w = paintSize.x, h = paintSize.y;
            var hole = cutout ?? Rect.zero;
            float left = Mathf.Clamp(hole.xMin, 0, w), right = Mathf.Clamp(hole.xMax, 0, w);
            float top = Mathf.Clamp(hole.yMin, 0, h), bottom = Mathf.Clamp(hole.yMax, 0, h);
            if (!cutout.HasValue || hole.width <= 0 || hole.height <= 0 || right <= left || bottom <= top)
            {
                patches[0].Set(paint, new Rect(0, 0, w, h));
                for (int i = 1; i < patches.Length; i++) patches[i].Set(null, Rect.zero);
                return;
            }
            patches[0].Set(paint, new Rect(0, 0, w, top));
            patches[1].Set(paint, new Rect(0, bottom, w, h - bottom));
            patches[2].Set(paint, new Rect(0, top, left, bottom - top));
            patches[3].Set(paint, new Rect(right, top, w - right, bottom - top));
        }

        private void ReleasePaint()
        {
            foreach (var patch in patches) patch.Set(null, Rect.zero);
            paint?.Dispose();
            paint = null;
            paintSize = Vector2.zero;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            UnregisterCallback<GeometryChangedEvent>(OnGeometry);
            UnregisterCallback<AttachToPanelEvent>(OnAttach);
            UnregisterCallback<DetachFromPanelEvent>(OnDetach);
            ReleasePaint();
            foreach (var patch in patches) patch.Disconnect();
        }

        // The parent clips the drawing child, including custom vector geometry.
        private sealed class Patch : VisualElement
        {
            private readonly Drawing drawing = new Drawing();
            public Patch()
            {
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.overflow = Overflow.Hidden;
                Add(drawing);
            }
            public void Set(PaperPaint source, Rect rectangle)
            {
                bool visible = source != null && rectangle.width > 0 && rectangle.height > 0;
                style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                style.left = rectangle.x; style.top = rectangle.y;
                style.width = rectangle.width; style.height = rectangle.height;
                drawing.Set(source, -rectangle.position);
            }
            public void Disconnect() { drawing.Disconnect(); }
        }

        private sealed class Drawing : VisualElement
        {
            private PaperPaint paint;
            private Vector2 offset;
            public Drawing()
            {
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = style.top = style.right = style.bottom = 0;
                generateVisualContent += Draw;
            }
            public void Set(PaperPaint source, Vector2 position)
            {
                if (paint == source && offset == position) return;
                paint = source; offset = position;
                MarkDirtyRepaint();
            }
            private void Draw(MeshGenerationContext context) { paint?.Draw(context, offset); }
            public void Disconnect() { generateVisualContent -= Draw; paint = null; }
        }

        private sealed class PaperPaint : IDisposable
        {
            private VectorImage grain, radial;
            private readonly float radialScaleY;
            public PaperPaint(float width, float height)
            {
                grain = ScriptableObject.CreateInstance<VectorImage>(); grain.name = "RHK UI paper grain";
                radial = ScriptableObject.CreateInstance<VectorImage>(); radial.name = "RHK UI paper radial";
                // CSS: farthest-corner ellipse at 30% 0%, transparent at 58%.
                float rx = width * .7f * Mathf.Sqrt(2) * .58f;
                radialScaleY = height * Mathf.Sqrt(2) * .58f / rx;
                try
                {
                    using (var painter = new Painter2D())
                    {
                        painter.fillColor = new Color32(234, 214, 180, 255);
                        Rectangle(painter, width, height);
                        var wood = new Color32(137, 91, 52, 255);
                        var pattern = new Gradient();
                        pattern.SetKeys(new[] { new GradientColorKey(wood, 0), new GradientColorKey(wood, 1) },
                            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0, 5f / 7),
                                new GradientAlphaKey(16f / 255, 6f / 7), new GradientAlphaKey(0, 1) });
                        float angle = 3 * Mathf.Deg2Rad;
                        var start = new Vector2(0, height);
                        painter.fillGradient = FillGradient.MakeLinearGradient(pattern, start,
                            start + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * 7, AddressMode.Wrap);
                        Rectangle(painter, width, height);
                        if (!painter.SaveToVectorImage(grain)) throw new InvalidOperationException("Could not build UI paper grain.");
                    }
                    using (var painter = new Painter2D())
                    {
                        var light = new Color32(255, 245, 220, 255);
                        var wash = new Gradient();
                        // The two-Color helper in 6000.3.24f1 drops endpoint alpha; use explicit alpha keys.
                        wash.SetKeys(new[] { new GradientColorKey(light, 0), new GradientColorKey(light, 1) },
                            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
                        var center = new Vector2(width * .3f, 0);
                        painter.fillGradient = FillGradient.MakeRadialGradient(wash, center, rx, center, AddressMode.Clamp);
                        Rectangle(painter, width, height / radialScaleY);
                        if (!painter.SaveToVectorImage(radial)) throw new InvalidOperationException("Could not build UI paper wash.");
                    }
                }
                catch { Dispose(); throw; }
            }
            public void Draw(MeshGenerationContext context, Vector2 offset)
            {
                context.DrawVectorImage(grain, offset, new Angle(0), Vector2.one);
                context.DrawVectorImage(radial, offset, new Angle(0), new Vector2(1, radialScaleY));
            }
            private static void Rectangle(Painter2D p, float w, float h)
            {
                p.BeginPath(); p.MoveTo(Vector2.zero); p.LineTo(new Vector2(w, 0));
                p.LineTo(new Vector2(w, h)); p.LineTo(new Vector2(0, h)); p.ClosePath(); p.Fill();
            }
            public void Dispose()
            {
                DestroyOwned(grain); DestroyOwned(radial);
                grain = null; radial = null;
            }
            private static void DestroyOwned(VectorImage image)
            {
                if (image == null) return;
                if (UnityEngine.Application.isPlaying) UnityEngine.Object.Destroy(image);
                else UnityEngine.Object.DestroyImmediate(image);
            }
        }
    }
}
