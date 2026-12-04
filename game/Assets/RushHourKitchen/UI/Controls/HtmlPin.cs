using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>Shared decorative source pin; never captures input or affects layout.</summary>
    public sealed class HtmlPin:VisualElement
    {
        public HtmlPin(float diameter=20)
        {
            name="html-pin";pickingMode=PickingMode.Ignore;AddToClassList("html-pin");
            style.position=Position.Absolute;style.left=Length.Percent(50);style.top=diameter>=20?-6:-5;
            style.width=diameter;style.height=diameter;style.marginLeft=-diameter/2;
            style.backgroundColor=Color.clear;style.borderLeftWidth=style.borderRightWidth=style.borderTopWidth=style.borderBottomWidth=0;
            generateVisualContent+=Draw;
        }
        private void Draw(MeshGenerationContext context)
        {
            var p=context.painter2D;var center=contentRect.center;float r=Mathf.Min(contentRect.width,contentRect.height)/2;
            if(r<=1)return;
            p.fillColor=new Color32(73,51,38,38);Circle(p,center+new Vector2(0,2),r);p.Fill();
            p.fillColor=new Color32(158,112,47,255);Circle(p,center,r);p.Fill();
            p.fillGradient=FillGradient.MakeLinearGradient(new Color32(241,205,120,255),new Color32(182,132,57,255),Vector2.zero,new Vector2(0,contentRect.height),AddressMode.Clamp);
            Circle(p,center,r-1);p.Fill();p.fillGradient=default;
        }
        private static void Circle(Painter2D p,Vector2 c,float r)
        {
            float d=r*.55228475f;p.BeginPath();p.MoveTo(new Vector2(c.x+r,c.y));
            p.BezierCurveTo(new Vector2(c.x+r,c.y+d),new Vector2(c.x+d,c.y+r),new Vector2(c.x,c.y+r));
            p.BezierCurveTo(new Vector2(c.x-d,c.y+r),new Vector2(c.x-r,c.y+d),new Vector2(c.x-r,c.y));
            p.BezierCurveTo(new Vector2(c.x-r,c.y-d),new Vector2(c.x-d,c.y-r),new Vector2(c.x,c.y-r));
            p.BezierCurveTo(new Vector2(c.x+d,c.y-r),new Vector2(c.x+r,c.y-d),new Vector2(c.x+r,c.y));p.ClosePath();
        }
    }
}
