using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>Shared source .button paint, preserving the existing Button and its handlers.</summary>
    public sealed class HtmlButtonSurface : IDisposable
    {
        private static readonly CustomStyleProperty<float> Brightness = new CustomStyleProperty<float>("--rhk-button-brightness");
        private static readonly CustomStyleProperty<float> Pressed = new CustomStyleProperty<float>("--rhk-button-pressed");
        private readonly Button button;
        private readonly bool primary;
        private readonly Sprite icon;
        private readonly StyleBackground originalImage;
        private readonly StyleLength originalPaddingLeft;
        private readonly float iconSize, iconLeft;
        private float brightness = 1, pressed;
        private bool disposed;
        private bool pointerFocus, showFocus;

        public HtmlButtonSurface(Button button, bool primary, Sprite icon = null, float iconSize = 20, float iconLeft = 9, float iconGap = 15)
        {
            this.button = button ?? throw new ArgumentNullException(nameof(button));
            this.primary = primary; this.icon = icon;this.iconSize=iconSize;this.iconLeft=iconLeft;
            originalImage=button.style.backgroundImage;originalPaddingLeft=button.style.paddingLeft;
            // TextElement registers its text painter in the constructor. Paint before it,
            // without adding children that would change intrinsic text measurement.
            var textPaint = button.generateVisualContent;
            button.generateVisualContent = Draw;
            button.generateVisualContent += textPaint;
            button.RegisterCallback<CustomStyleResolvedEvent>(StyleChanged);
            button.RegisterCallback<PointerDownEvent>(PointerFocus,TrickleDown.TrickleDown);
            button.RegisterCallback<FocusInEvent>(FocusEntered);
            button.RegisterCallback<FocusOutEvent>(FocusLeft);
            button.RegisterCallback<NavigationSubmitEvent>(KeyboardFocus,TrickleDown.TrickleDown);
            button.RegisterCallback<NavigationMoveEvent>(KeyboardFocus,TrickleDown.TrickleDown);
            button.AddToClassList("html-button-surface");
            if (icon != null){button.style.backgroundImage = StyleKeyword.None;button.style.paddingLeft=iconLeft+iconSize+iconGap;}
        }

        private void StyleChanged(CustomStyleResolvedEvent evt)
        {
            brightness = evt.customStyle.TryGetValue(Brightness, out var light) ? light : 1;
            pressed = evt.customStyle.TryGetValue(Pressed, out var down) ? down : 0;
            button.MarkDirtyRepaint();
        }

        private void PointerFocus(PointerDownEvent _) { pointerFocus=true;showFocus=false;button.MarkDirtyRepaint(); }
        private void FocusEntered(FocusInEvent evt)
        {
            showFocus=!pointerFocus && evt.direction!=FocusChangeDirection.unspecified && evt.direction!=FocusChangeDirection.none;
            button.MarkDirtyRepaint();
        }
        private void FocusLeft(FocusOutEvent _) { showFocus=false;pointerFocus=false;button.MarkDirtyRepaint(); }
        private void KeyboardFocus<T>(T _) where T:EventBase<T>,new()
        { pointerFocus=false;showFocus=true;button.MarkDirtyRepaint(); }

        private Color Tint(byte r, byte g, byte b)
        {
            var c = (Color)new Color32(r, g, b, 255);
            return new Color(Mathf.Min(1,c.r*brightness), Mathf.Min(1,c.g*brightness), Mathf.Min(1,c.b*brightness), 1);
        }

        private void Draw(MeshGenerationContext context)
        {
            if (disposed) return;
            float w = button.layout.width, h = button.layout.height;
            if (w <= 2 || h <= 2) return;
            var p = context.painter2D;
            if(showFocus && button.enabledInHierarchy)
            {
                p.strokeColor=new Color32(22,102,97,255);p.lineWidth=3;
                Rounded(p,new Rect(-5.5f,-5.5f,w+11,h+11),18.5f);p.Stroke();
            }
            if (pressed < .5f)
                Solid(p, new Rect(0,3,w,h), 13, primary ? Tint(41,79,71) : Tint(198,163,122));
            Solid(p,new Rect(0,0,w,h),13,primary ? Tint(49,88,78) : Tint(187,148,101));
            p.fillGradient = FillGradient.MakeLinearGradient(
                primary ? Tint(98,142,128) : Tint(255,247,231),
                primary ? Tint(62,108,98) : Tint(245,223,185),
                Vector2.zero,new Vector2(0,h),AddressMode.Clamp);
            Rounded(p,new Rect(1,1,w-2,h-2),12); p.Fill();
            p.fillGradient = default;
            // The one-pixel upper inset highlight follows the rounded inside edge.
            p.strokeColor = primary ? Tint(172,208,178) : Color.white; p.lineWidth = 1;
            p.BeginPath(); p.MoveTo(new Vector2(1.5f,13));
            p.ArcTo(new Vector2(1.5f,1.5f),new Vector2(13,1.5f),11.5f);
            p.LineTo(new Vector2(w-13,1.5f));
            p.ArcTo(new Vector2(w-1.5f,1.5f),new Vector2(w-1.5f,13),11.5f); p.Stroke();
            if(button.ClassListContains("tutorial-target")){p.strokeColor=new Color32(209,143,32,255);p.lineWidth=3;Rounded(p,new Rect(1.5f,1.5f,w-3,h-3),11.5f);p.Stroke();}
            if (icon != null) DrawIcon(context,w,h);
        }

        private void DrawIcon(MeshGenerationContext context,float w,float h)
        {
            float size=iconSize, left=iconLeft;
            float aspect=icon.rect.width/icon.rect.height;
            float iw=aspect>=1?size:size*aspect, ih=aspect>=1?size/aspect:size;
            float x=left+(size-iw)/2, y=(h-ih)/2;
            var uv=UnityEngine.Sprites.DataUtility.GetOuterUV(icon);
            var mesh=context.Allocate(4,6,icon.texture);
            var tint=(Color32)(primary?Tint(255,243,219):Tint(73,51,38));
            mesh.SetNextVertex(new Vertex{position=new Vector3(x,y,Vertex.nearZ),uv=new Vector2(uv.x,uv.w),tint=tint});
            mesh.SetNextVertex(new Vertex{position=new Vector3(x+iw,y,Vertex.nearZ),uv=new Vector2(uv.z,uv.w),tint=tint});
            mesh.SetNextVertex(new Vertex{position=new Vector3(x+iw,y+ih,Vertex.nearZ),uv=new Vector2(uv.z,uv.y),tint=tint});
            mesh.SetNextVertex(new Vertex{position=new Vector3(x,y+ih,Vertex.nearZ),uv=new Vector2(uv.x,uv.y),tint=tint});
            mesh.SetNextIndex(0);mesh.SetNextIndex(1);mesh.SetNextIndex(2);
            mesh.SetNextIndex(2);mesh.SetNextIndex(3);mesh.SetNextIndex(0);
        }

        private static void Solid(Painter2D p,Rect rect,float radius,Color color)
        { p.fillGradient=default;p.fillColor=color;Rounded(p,rect,radius);p.Fill(); }
        private static void Rounded(Painter2D p,Rect r,float radius)
        {
            float q=Mathf.Min(radius,Mathf.Min(r.width,r.height)/2);
            p.BeginPath();p.MoveTo(new Vector2(r.xMin+q,r.yMin));
            p.LineTo(new Vector2(r.xMax-q,r.yMin));p.ArcTo(new Vector2(r.xMax,r.yMin),new Vector2(r.xMax,r.yMin+q),q);
            p.LineTo(new Vector2(r.xMax,r.yMax-q));p.ArcTo(new Vector2(r.xMax,r.yMax),new Vector2(r.xMax-q,r.yMax),q);
            p.LineTo(new Vector2(r.xMin+q,r.yMax));p.ArcTo(new Vector2(r.xMin,r.yMax),new Vector2(r.xMin,r.yMax-q),q);
            p.LineTo(new Vector2(r.xMin,r.yMin+q));p.ArcTo(new Vector2(r.xMin,r.yMin),new Vector2(r.xMin+q,r.yMin),q);p.ClosePath();
        }

        public void Dispose()
        {
            if(disposed)return;disposed=true;
            button.generateVisualContent-=Draw;
            button.UnregisterCallback<CustomStyleResolvedEvent>(StyleChanged);
            button.UnregisterCallback<PointerDownEvent>(PointerFocus,TrickleDown.TrickleDown);
            button.UnregisterCallback<FocusInEvent>(FocusEntered);
            button.UnregisterCallback<FocusOutEvent>(FocusLeft);
            button.UnregisterCallback<NavigationSubmitEvent>(KeyboardFocus,TrickleDown.TrickleDown);
            button.UnregisterCallback<NavigationMoveEvent>(KeyboardFocus,TrickleDown.TrickleDown);
            button.RemoveFromClassList("html-button-surface");
            if(icon!=null){button.style.backgroundImage=originalImage;button.style.paddingLeft=originalPaddingLeft;}
        }
    }
}
