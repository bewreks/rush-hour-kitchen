using UnityEngine;
using UnityEngine.UIElements;
namespace RHK.UI.Controls
{
 /// <summary>Hand-drawn paper speech shape; layout and accessible text remain ordinary UI Toolkit elements.</summary>
 public sealed class MentorBubble:VisualElement
 {
  public MentorBubble(){generateVisualContent+=Draw;style.paddingLeft=17;style.paddingRight=14;style.paddingTop=14;style.paddingBottom=12;style.flexGrow=1;style.flexShrink=1;style.minWidth=0;}
  void Draw(MeshGenerationContext c)
  {
   float w=contentRect.width+resolvedStyle.paddingLeft+resolvedStyle.paddingRight,h=contentRect.height+resolvedStyle.paddingTop+resolvedStyle.paddingBottom;if(w<30||h<30)return;
   var p=c.painter2D;p.fillColor=new Color32(255,241,207,255);p.strokeColor=new Color32(183,139,73,255);p.lineWidth=1.5f;
   p.BeginPath();p.MoveTo(new Vector2(16,2));p.BezierCurveTo(new Vector2(w*.33f,0),new Vector2(w*.72f,4),new Vector2(w-14,2));p.QuadraticCurveTo(new Vector2(w-1,2),new Vector2(w-2,16));
   p.LineTo(new Vector2(w-3,h-15));p.QuadraticCurveTo(new Vector2(w-1,h-2),new Vector2(w-16,h-3));p.LineTo(new Vector2(17,h-2));p.QuadraticCurveTo(new Vector2(3,h),new Vector2(4,h-16));
   p.LineTo(new Vector2(4,h*.58f));p.QuadraticCurveTo(new Vector2(-4,h*.56f),new Vector2(-12,h*.43f));p.QuadraticCurveTo(new Vector2(-3,h*.46f),new Vector2(4,h*.43f));p.LineTo(new Vector2(3,17));p.QuadraticCurveTo(new Vector2(2,3),new Vector2(16,2));p.ClosePath();p.Fill();p.Stroke();
  }
 }
}
