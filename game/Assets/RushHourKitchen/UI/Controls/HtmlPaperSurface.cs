using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>Source .paper: diagonal fill, four-pixel inset rim and isolated blurred shadow.</summary>
    public sealed class HtmlPaperSurface : IDisposable
    {
        private readonly VisualElement target;
        private readonly VisualElement shadow=new VisualElement {name="html-paper-shadow",pickingMode=PickingMode.Ignore};
        private readonly VisualElement face=new VisualElement {name="html-paper-face",pickingMode=PickingMode.Ignore};
        private readonly StyleColor oldBackground,oldLeft,oldRight,oldTop,oldBottom;
        private bool disposed;
        private readonly bool modal;
        private readonly HtmlPin pin;

        public HtmlPaperSurface(VisualElement target,bool modal=false,bool pinned=false)
        {
            this.target=target??throw new ArgumentNullException(nameof(target));
            this.modal=modal;
            if(target is TextElement)throw new ArgumentException("A paper surface cannot change text measurement.",nameof(target));
            oldBackground=target.style.backgroundColor;oldLeft=target.style.borderLeftColor;oldRight=target.style.borderRightColor;
            oldTop=target.style.borderTopColor;oldBottom=target.style.borderBottomColor;
            target.style.backgroundColor=Color.clear;
            target.style.borderLeftColor=target.style.borderRightColor=target.style.borderTopColor=target.style.borderBottomColor=Color.clear;
            foreach(var part in new[]{shadow,face}){part.style.position=Position.Absolute;part.style.overflow=Overflow.Visible;}
            var blur=new FilterFunction(FilterFunctionType.Blur);blur.AddParameter(new FilterParameter(modal?50f:15f));
            shadow.style.filter=new List<FilterFunction>{blur};
            shadow.generateVisualContent+=DrawShadow;face.generateVisualContent+=DrawFace;
            target.Insert(0,shadow);target.Insert(1,face);
            if(pinned){pin=new HtmlPin();target.Add(pin);}
            target.RegisterCallback<GeometryChangedEvent>(GeometryChanged);Layout();
        }
        private void GeometryChanged(GeometryChangedEvent _) { Layout(); }
        private void Layout()
        {
            if(disposed)return;
            float w=target.layout.width,h=target.layout.height;
            if(float.IsNaN(w)||float.IsNaN(h)||w<=0||h<=0)return;
            foreach(var part in new[]{shadow,face})
            {
                part.style.left=-target.resolvedStyle.borderLeftWidth;
                part.style.top=-target.resolvedStyle.borderTopWidth+(part==shadow?(modal?28:12):0);
                part.style.width=w;part.style.height=h;
            }
            face.MarkDirtyRepaint();shadow.MarkDirtyRepaint();
        }
        private void DrawShadow(MeshGenerationContext c)
        {
            var p=c.painter2D;p.fillColor=modal?new Color32(31,18,10,102):new Color32(58,32,21,41);
            Round(p,new Rect(Vector2.zero,shadow.layout.size),modal?23:21);p.Fill();
        }
        private void DrawFace(MeshGenerationContext c)
        {
            var rect=new Rect(Vector2.zero,face.layout.size);if(rect.width<10||rect.height<10)return;
            bool chosen=target.ClassListContains("chosen"),bought=target.ClassListContains("bought");
            var p=c.painter2D;p.fillColor=chosen?new Color32(67,130,109,255):bought?new Color32(133,164,109,255):modal?new Color32(167,124,73,255):new Color32(188,150,104,255);Round(p,rect,modal?23:21);p.Fill();
            p.fillColor=chosen?new Color32(190,214,184,255):bought?new Color32(216,230,191,255):modal?new Color32(255,240,210,255):new Color32(255,243,218,255);Round(p,new Rect(1,1,rect.width-2,rect.height-2),modal?22:20);p.Fill();
            float angle=modal?130:125;
            var direction=new Vector2(Mathf.Sin(angle*Mathf.Deg2Rad),-Mathf.Cos(angle*Mathf.Deg2Rad));
            float extent=(Mathf.Abs(direction.x)*rect.width+Mathf.Abs(direction.y)*rect.height)/2;
            var center=rect.center;
            p.fillGradient=FillGradient.MakeLinearGradient(modal?new Color32(255,244,219,255):new Color32(255,245,223,255),modal?new Color32(241,220,184,255):new Color32(245,225,189,255),center-direction*extent,center+direction*extent,AddressMode.Clamp);
            Round(p,new Rect(5,5,rect.width-10,rect.height-10),modal?18:16);p.Fill();
        }
        private static void Round(Painter2D p,Rect r,float radius)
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
            if(disposed)return;disposed=true;target.UnregisterCallback<GeometryChangedEvent>(GeometryChanged);
            shadow.generateVisualContent-=DrawShadow;face.generateVisualContent-=DrawFace;
            shadow.RemoveFromHierarchy();face.RemoveFromHierarchy();pin?.RemoveFromHierarchy();
            target.style.backgroundColor=oldBackground;target.style.borderLeftColor=oldLeft;target.style.borderRightColor=oldRight;
            target.style.borderTopColor=oldTop;target.style.borderBottomColor=oldBottom;
        }
    }
}
