using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>Nonmodal popup owned by its screen; consumes input only inside its bounds.</summary>
    public sealed class AnchoredPopup : IDisposable
    {
        readonly VisualElement layer;
        readonly EventCallback<GeometryChangedEvent> changed;
        VisualElement anchor;
        bool disposed;
        public VisualElement Content { get; }
        public AnchoredPopup(VisualElement layer,VisualElement content)
        {
            this.layer=layer;Content=content;content.style.position=Position.Absolute;content.AddToClassList("anchored-popup");content.AddToClassList("input-blocker");
            changed=_=>Reposition();layer.Add(content);layer.RegisterCallback(changed);content.RegisterCallback(changed);
        }
        public void SetAnchor(VisualElement target)
        {
            if(disposed)return;
            if(anchor!=target){anchor?.UnregisterCallback(changed);anchor=target;anchor?.RegisterCallback(changed);}
            Reposition();
        }
        void Reposition()
        {
            if(disposed||anchor?.panel==null||layer.layout.width<=0)return;
            const float edge=12,gap=10;
            float width=Mathf.Min(320,layer.layout.width-edge*2);Content.style.width=width;
            var point=layer.WorldToLocal(anchor.worldBound.position);float h=Content.layout.height;
            if(float.IsNaN(h))return;
            float x=Mathf.Clamp(point.x+anchor.worldBound.width/2-width/2,edge,Mathf.Max(edge,layer.layout.width-width-edge));
            float y=point.y-h-gap;
            if(y<edge)y=point.y+anchor.worldBound.height+gap;
            Content.style.left=x;Content.style.top=Mathf.Clamp(y,edge,Mathf.Max(edge,layer.layout.height-h-edge));
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;anchor?.UnregisterCallback(changed);layer.UnregisterCallback(changed);Content.UnregisterCallback(changed);Content.RemoveFromHierarchy();
        }
    }
}
