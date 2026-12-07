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
        bool pointsToTarget,visible=true,hovered;readonly bool handDrawn,reduceMotion;readonly float preferredWidth;float nudge;readonly IVisualElementScheduledItem animation;
        readonly EventCallback<PointerEnterEvent> entered;readonly EventCallback<PointerLeaveEvent> left;
        readonly EventCallback<GeometryChangedEvent> changed;
        VisualElement anchor;
        bool disposed;
        public VisualElement Content { get; }
        public AnchoredPopup(VisualElement layer,VisualElement content,float preferredWidth=320,bool handDrawn=false,bool reduceMotion=false)
        {
            this.layer=layer;this.preferredWidth=preferredWidth;this.handDrawn=handDrawn;this.reduceMotion=reduceMotion;Content=content;content.style.position=Position.Absolute;content.AddToClassList("anchored-popup");content.AddToClassList("input-blocker");
            arrow=new VisualElement{name=content.name+"-arrow",pickingMode=PickingMode.Ignore};arrow.style.position=Position.Absolute;arrow.style.left=arrow.style.right=arrow.style.top=arrow.style.bottom=0;arrow.generateVisualContent+=DrawArrow;layer.Add(arrow);
            changed=_=>Reposition();layer.Add(content);layer.RegisterCallback(changed);content.RegisterCallback(changed);
            entered=_=>{hovered=true;nudge=0;arrow.MarkDirtyRepaint();};left=_=>hovered=false;
            if(handDrawn&&!reduceMotion)animation=arrow.schedule.Execute(()=>{if(visible&&pointsToTarget&&handDrawn&&!reduceMotion&&!hovered){nudge=Mathf.Sin(Time.unscaledTime*2.24f)*3.5f;arrow.MarkDirtyRepaint();}}).Every(33);
        }
        public void SetAnchor(VisualElement target,bool pointToTarget=false)
        {
            if(disposed)return;pointsToTarget=pointToTarget;
            if(anchor!=target){anchor?.UnregisterCallback(changed);anchor?.UnregisterCallback(entered);anchor?.UnregisterCallback(left);anchor=target;hovered=false;nudge=0;anchor?.RegisterCallback(changed);anchor?.RegisterCallback(entered);anchor?.RegisterCallback(left);}
            Reposition();
        }
        void Reposition()
        {
            if(disposed||anchor?.panel==null||layer.layout.width<=0)return;
            const float edge=12;float gap=pointsToTarget?34:10;
            float width=Mathf.Min(preferredWidth,layer.layout.width-edge*2);Content.style.width=width;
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
            if(handDrawn)
            {
                start+=direction*nudge;tip+=direction*nudge;var painter=context.painter2D;var curveSide=new Vector2(-direction.y,direction.x);float distance=Vector2.Distance(start,tip);
                painter.strokeColor=new Color32(184,128,55,255);painter.fillColor=painter.strokeColor;painter.lineWidth=3;painter.lineCap=LineCap.Round;painter.lineJoin=LineJoin.Round;
                painter.BeginPath();painter.MoveTo(start);painter.BezierCurveTo(start+direction*distance*.35f+curveSide*12,tip-direction*distance*.3f+curveSide*9,tip-direction*5);painter.Stroke();
                painter.BeginPath();painter.MoveTo(tip-direction*12+curveSide*5);painter.QuadraticCurveTo(tip-direction*4,tip);painter.QuadraticCurveTo(tip-direction*5-curveSide*3,tip-direction*12-curveSide*5);painter.QuadraticCurveTo(tip-direction*8,tip-direction*12+curveSide*5);painter.ClosePath();painter.Fill();return;
            }
            var p=context.painter2D;p.strokeColor=new Color32(172,105,30,255);p.lineWidth=3;p.BeginPath();p.MoveTo(start);p.LineTo(tip-direction*7);p.Stroke();
            Vector2 side=new Vector2(-direction.y,direction.x)*5;p.fillColor=p.strokeColor;p.BeginPath();p.MoveTo(tip);p.LineTo(tip-direction*10+side);p.LineTo(tip-direction*10-side);p.ClosePath();p.Fill();
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;animation?.Pause();anchor?.UnregisterCallback(changed);anchor?.UnregisterCallback(entered);anchor?.UnregisterCallback(left);layer.UnregisterCallback(changed);Content.UnregisterCallback(changed);arrow.generateVisualContent-=DrawArrow;arrow.RemoveFromHierarchy();Content.RemoveFromHierarchy();
        }
    }
}
