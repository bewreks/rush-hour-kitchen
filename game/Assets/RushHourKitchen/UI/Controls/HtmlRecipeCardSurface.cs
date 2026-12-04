using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>Source recipe-card border, inset selection rim and three-pixel shadow.</summary>
    public sealed class HtmlRecipeCardSurface:IDisposable
    {
        private readonly VisualElement card;
        private readonly bool campaign;
        private static readonly CustomStyleProperty<float> Selected=new CustomStyleProperty<float>("--rhk-recipe-selected");
        private static readonly CustomStyleProperty<float> Focused=new CustomStyleProperty<float>("--rhk-recipe-focus");
        private static readonly CustomStyleProperty<float> Hovered=new CustomStyleProperty<float>("--rhk-recipe-hover");
        private readonly StyleColor background,left,right,top,bottom;
        private bool selected,focused,hovered,disposed;
        public HtmlRecipeCardSurface(VisualElement card,bool campaign=false)
        {
            this.card=card??throw new ArgumentNullException(nameof(card));this.campaign=campaign;
            background=card.style.backgroundColor;left=card.style.borderLeftColor;right=card.style.borderRightColor;
            top=card.style.borderTopColor;bottom=card.style.borderBottomColor;
            card.style.backgroundColor=Color.clear;
            card.style.borderLeftColor=card.style.borderRightColor=card.style.borderTopColor=card.style.borderBottomColor=Color.clear;
            var content=card.generateVisualContent;card.generateVisualContent=Draw;card.generateVisualContent+=content;
            selected=card.ClassListContains("selected")||card.ClassListContains("campaign-current");card.RegisterCallback<CustomStyleResolvedEvent>(Changed);
        }
        private void Changed(CustomStyleResolvedEvent evt)
        {
            selected=evt.customStyle.TryGetValue(Selected,out var value)&&value>.5f;
            focused=evt.customStyle.TryGetValue(Focused,out var focus)&&focus>.5f;
            hovered=evt.customStyle.TryGetValue(Hovered,out var hover)&&hover>.5f;card.MarkDirtyRepaint();
        }
        private void Draw(MeshGenerationContext c)
        {
            if(disposed)return;float w=card.layout.width,h=card.layout.height;if(w<8||h<8)return;
            var p=c.painter2D;
            if(campaign)
            {
                p.fillColor=selected?new Color32(130,162,134,255):new Color32(207,173,131,255);Round(p,new Rect(0,4,w,h),18);p.Fill();
                p.fillColor=selected?new Color32(86,140,121,255):new Color32(201,167,121,255);Round(p,new Rect(0,0,w,h),18);p.Fill();
                float border=selected?2:1;p.fillColor=new Color32(255,241,215,255);Round(p,new Rect(border,border,w-2*border,h-2*border),18-border);p.Fill();return;
            }
            if(focused){p.strokeColor=new Color32(22,102,97,255);p.lineWidth=3;Round(p,new Rect(-5.5f,-5.5f,w+11,h+11),21.5f);p.Stroke();}
            p.fillColor=selected?new Color32(142,172,138,255):new Color32(223,197,160,255);Round(p,new Rect(0,3,w,h),16);p.Fill();
            p.fillColor=selected?new Color32(79,141,124,255):hovered?new Color32(156,128,96,255):new Color32(215,188,150,255);Round(p,new Rect(0,0,w,h),16);p.Fill();
            p.fillColor=selected?new Color32(213,234,217,255):new Color32(255,245,223,255);Round(p,new Rect(2,2,w-4,h-4),14);p.Fill();
            if(selected){p.fillColor=new Color32(255,245,223,255);Round(p,new Rect(4,4,w-8,h-8),12);p.Fill();}
        }
        private static void Round(Painter2D p,Rect r,float q)
        {
            q=Mathf.Min(q,Mathf.Min(r.width,r.height)/2);p.BeginPath();p.MoveTo(new Vector2(r.xMin+q,r.yMin));
            p.LineTo(new Vector2(r.xMax-q,r.yMin));p.ArcTo(new Vector2(r.xMax,r.yMin),new Vector2(r.xMax,r.yMin+q),q);
            p.LineTo(new Vector2(r.xMax,r.yMax-q));p.ArcTo(new Vector2(r.xMax,r.yMax),new Vector2(r.xMax-q,r.yMax),q);
            p.LineTo(new Vector2(r.xMin+q,r.yMax));p.ArcTo(new Vector2(r.xMin,r.yMax),new Vector2(r.xMin,r.yMax-q),q);
            p.LineTo(new Vector2(r.xMin,r.yMin+q));p.ArcTo(new Vector2(r.xMin,r.yMin),new Vector2(r.xMin+q,r.yMin),q);p.ClosePath();
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;card.generateVisualContent-=Draw;card.UnregisterCallback<CustomStyleResolvedEvent>(Changed);
            card.style.backgroundColor=background;card.style.borderLeftColor=left;card.style.borderRightColor=right;card.style.borderTopColor=top;card.style.borderBottomColor=bottom;
        }
    }
}
