using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>Nonmodal popup owned by its screen; consumes input only inside its bounds.</summary>
    public sealed class AnchoredPopup : IDisposable
    {
        readonly VisualElement layer;
        readonly VisualElement arrow;
        bool pointsToTarget,visible=true;
        readonly EventCallback<GeometryChangedEvent> changed;
        VisualElement anchor;
        bool disposed;
        public VisualElement Content { get; }
        public AnchoredPopup(VisualElement layer,VisualElement content)
        {
            this.layer=layer;Content=content;content.style.position=Position.Absolute;content.AddToClassList("anchored-popup");content.AddToClassList("input-blocker");
            arrow=new VisualElement{name=content.name+"-arrow",pickingMode=PickingMode.Ignore};arrow.style.position=Position.Absolute;arrow.style.left=arrow.style.right=arrow.style.top=arrow.style.bottom=0;arrow.generateVisualContent+=DrawArrow;layer.Add(arrow);
            changed=_=>Reposition();layer.Add(content);layer.RegisterCallback(changed);content.RegisterCallback(changed);
        }
        public void SetAnchor(VisualElement target,bool pointToTarget=false)
        {
            if(disposed)return;pointsToTarget=pointToTarget;
            if(anchor!=target){anchor?.UnregisterCallback(changed);anchor=target;anchor?.RegisterCallback(changed);}
            Reposition();
        }
        void Reposition()
        {
            if(disposed||anchor?.panel==null||layer.layout.width<=0)return;
            const float edge=12;float gap=pointsToTarget?34:10;
            float width=Mathf.Min(320,layer.layout.width-edge*2);Content.style.width=width;
            var point=layer.WorldToLocal(anchor.worldBound.position);float h=Content.layout.height;
            if(float.IsNaN(h))return;
            float x=Mathf.Clamp(point.x+anchor.worldBound.width/2-width/2,edge,Mathf.Max(edge,layer.layout.width-width-edge));
            float y=point.y-h-gap;
            if(y<edge)y=point.y+anchor.worldBound.height+gap;
            Content.style.left=x;Content.style.top=Mathf.Clamp(y,edge,Mathf.Max(edge,layer.layout.height-h-edge));
            arrow.style.display=visible&&pointsToTarget?DisplayStyle.Flex:DisplayStyle.None;arrow.MarkDirtyRepaint();
        }
        public void SetVisible(bool value)
        {
            visible=value;Content.style.display=value?DisplayStyle.Flex:DisplayStyle.None;
            arrow.style.display=value&&pointsToTarget?DisplayStyle.Flex:DisplayStyle.None;arrow.MarkDirtyRepaint();
        }
        static Vector2 Edge(Rect box,Vector2 toward)
        {
            Vector2 d=toward-box.center;
            float t=Mathf.Min(Mathf.Abs(d.x)>.001f?box.width/2/Mathf.Abs(d.x):float.PositiveInfinity,Mathf.Abs(d.y)>.001f?box.height/2/Mathf.Abs(d.y):float.PositiveInfinity);
            return box.center+d*(float.IsInfinity(t)?0:t);
        }
        void DrawArrow(MeshGenerationContext context)
        {
            if(!visible||!pointsToTarget||anchor?.panel==null)return;
            var body=arrow.WorldToLocal(Content.worldBound);var target=arrow.WorldToLocal(anchor.worldBound);
            Vector2 direction=(target.center-body.center).normalized;if(direction.sqrMagnitude<.5f)return;
            Vector2 start=Edge(body,target.center)+direction*2,tip=Edge(target,body.center)-direction*4;
            if(Vector2.Dot(tip-start,direction)<8)return;
            var p=context.painter2D;p.strokeColor=new Color32(172,105,30,255);p.lineWidth=3;p.BeginPath();p.MoveTo(start);p.LineTo(tip-direction*7);p.Stroke();
            Vector2 side=new Vector2(-direction.y,direction.x)*5;p.fillColor=p.strokeColor;p.BeginPath();p.MoveTo(tip);p.LineTo(tip-direction*10+side);p.LineTo(tip-direction*10-side);p.ClosePath();p.Fill();
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;anchor?.UnregisterCallback(changed);layer.UnregisterCallback(changed);Content.UnregisterCallback(changed);arrow.generateVisualContent-=DrawArrow;arrow.RemoveFromHierarchy();Content.RemoveFromHierarchy();
        }
    }
}
