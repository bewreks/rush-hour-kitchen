using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>Source radio appearance on the native RadioButton, retaining its input/group semantics.</summary>
    public sealed class HtmlRadioSurface:IDisposable
    {
        private readonly RadioButton radio;
        private readonly VisualElement card,paint;
        private bool disposed;
        public HtmlRadioSurface(RadioButton radio,VisualElement card)
        {
            this.radio=radio??throw new ArgumentNullException(nameof(radio));this.card=card;
            var marker=radio.Q(className:"unity-radio-button__checkmark")??throw new InvalidOperationException("Radio checkmark missing.");
            paint=new VisualElement{name="html-radio-paint",pickingMode=PickingMode.Ignore};paint.AddToClassList("html-radio-paint");marker.parent.Add(paint);
            paint.generateVisualContent+=Draw;radio.AddToClassList("html-radio-surface");
            radio.RegisterValueChangedCallback(Change);radio.RegisterCallback<CustomStyleResolvedEvent>(StyleChanged);
            if(card!=null)card.RegisterCallback<PointerUpEvent>(CardClicked);
        }
        private void Change(ChangeEvent<bool> _) { paint.MarkDirtyRepaint(); }
        private void StyleChanged(CustomStyleResolvedEvent _) { paint.MarkDirtyRepaint(); }
        private void CardClicked(PointerUpEvent evt)
        {
            if(evt.button!=0||!radio.enabledInHierarchy||evt.target is VisualElement target&&radio.Contains(target))return;
            radio.value=true;radio.Focus();evt.StopPropagation();
        }
        private void Draw(MeshGenerationContext context)
        {
            var p=context.painter2D;var center=new Vector2(paint.contentRect.width/2,paint.contentRect.height/2);
            float radius=Mathf.Min(paint.contentRect.width,paint.contentRect.height)/2;
            if(radius<=0)return;
            var accent=(Color)new Color32(77,121,114,255);
            Disk(p,center,radius,radio.value?accent:(Color)new Color32(153,153,153,255));
            Disk(p,center,Mathf.Max(0,radius-(radio.value?2:1)),Color.white);
            if(radio.value)Disk(p,center,radius*.55f,accent);
        }
        private static void Disk(Painter2D p,Vector2 c,float r,Color color)
        {
            const float k=.55228475f;float d=r*k;p.fillColor=color;p.BeginPath();p.MoveTo(new Vector2(c.x+r,c.y));
            p.BezierCurveTo(new Vector2(c.x+r,c.y+d),new Vector2(c.x+d,c.y+r),new Vector2(c.x,c.y+r));
            p.BezierCurveTo(new Vector2(c.x-d,c.y+r),new Vector2(c.x-r,c.y+d),new Vector2(c.x-r,c.y));
            p.BezierCurveTo(new Vector2(c.x-r,c.y-d),new Vector2(c.x-d,c.y-r),new Vector2(c.x,c.y-r));
            p.BezierCurveTo(new Vector2(c.x+d,c.y-r),new Vector2(c.x+r,c.y-d),new Vector2(c.x+r,c.y));p.ClosePath();p.Fill();
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;radio.UnregisterValueChangedCallback(Change);radio.UnregisterCallback<CustomStyleResolvedEvent>(StyleChanged);
            if(card!=null)card.UnregisterCallback<PointerUpEvent>(CardClicked);paint.generateVisualContent-=Draw;paint.RemoveFromHierarchy();radio.RemoveFromClassList("html-radio-surface");
        }
    }
}
