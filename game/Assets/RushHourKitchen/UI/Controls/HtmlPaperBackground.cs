using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>One opaque paper mesh with a geometric camera aperture; no nested stencil clips.</summary>
    [UxmlElement]
    public partial class HtmlPaperBackground:VisualElement,IDisposable
    {
        private PaperPaint paint;
        private Rect? cutout,paintCutout;
        private Vector2 paintSize;
        private bool disposed;
        public HtmlPaperBackground()
        {
            name="html-paper-background";pickingMode=PickingMode.Ignore;
            style.position=Position.Absolute;style.left=style.top=style.right=style.bottom=0;
            RegisterCallback<GeometryChangedEvent>(OnGeometry);RegisterCallback<AttachToPanelEvent>(OnAttach);RegisterCallback<DetachFromPanelEvent>(OnDetach);
            generateVisualContent+=Draw;
        }
        public void SetCutout(Rect? rectangle)
        {if(disposed||Nullable.Equals(cutout,rectangle))return;cutout=rectangle;EnsurePaint();}
        private void OnGeometry(GeometryChangedEvent _)=>EnsurePaint();
        private void OnAttach(AttachToPanelEvent _)=>EnsurePaint();
        private void OnDetach(DetachFromPanelEvent _)=>ReleasePaint();
        private void EnsurePaint()
        {
            if(disposed||panel==null)return;var size=contentRect.size;if(size.x<=0||size.y<=0)return;
            if(paint!=null&&paintSize==size&&Nullable.Equals(paintCutout,cutout))return;
            var replacement=new PaperPaint(size.x,size.y,cutout);var previous=paint;paint=replacement;paintSize=size;paintCutout=cutout;MarkDirtyRepaint();previous?.Dispose();
        }
        private void Draw(MeshGenerationContext context)=>paint?.Draw(context,Vector2.zero);
        private void ReleasePaint(){paint?.Dispose();paint=null;paintSize=Vector2.zero;paintCutout=null;MarkDirtyRepaint();}
        public void Dispose()
        {
            if(disposed)return;disposed=true;UnregisterCallback<GeometryChangedEvent>(OnGeometry);UnregisterCallback<AttachToPanelEvent>(OnAttach);UnregisterCallback<DetachFromPanelEvent>(OnDetach);generateVisualContent-=Draw;ReleasePaint();
        }

        private sealed class PaperPaint : IDisposable
        {
            private VectorImage grain, radial;
            private readonly float radialScaleY;
            public PaperPaint(float width, float height,Rect? cutout)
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
                        Rectangle(painter, width, height,cutout);
                        var wood = new Color32(137, 91, 52, 255);
                        var pattern = new Gradient();
                        pattern.SetKeys(new[] { new GradientColorKey(wood, 0), new GradientColorKey(wood, 1) },
                            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0, 5f / 7),
                                new GradientAlphaKey(16f / 255, 6f / 7), new GradientAlphaKey(0, 1) });
                        float angle = 3 * Mathf.Deg2Rad;
                        var start = new Vector2(0, height);
                        painter.fillGradient = FillGradient.MakeLinearGradient(pattern, start,
                            start + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * 7, AddressMode.Wrap);
                        Rectangle(painter, width, height,cutout);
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
                        Rectangle(painter, width, height / radialScaleY,cutout.HasValue?(Rect?)new Rect(cutout.Value.x,cutout.Value.y/radialScaleY,cutout.Value.width,cutout.Value.height/radialScaleY):null);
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
            private static void Rectangle(Painter2D p,float w,float h,Rect? cutout)
            {
                p.BeginPath();p.MoveTo(Vector2.zero);p.LineTo(new Vector2(w,0));p.LineTo(new Vector2(w,h));p.LineTo(new Vector2(0,h));p.ClosePath();
                if(cutout.HasValue)
                {
                    var r=cutout.Value;float l=Mathf.Clamp(r.xMin,0,w),t=Mathf.Clamp(r.yMin,0,h),right=Mathf.Clamp(r.xMax,0,w),bottom=Mathf.Clamp(r.yMax,0,h);
                    if(right>l&&bottom>t){p.MoveTo(new Vector2(l,t));p.LineTo(new Vector2(right,t));p.LineTo(new Vector2(right,bottom));p.LineTo(new Vector2(l,bottom));p.ClosePath();}
                }
                p.Fill(FillRule.OddEven);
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
