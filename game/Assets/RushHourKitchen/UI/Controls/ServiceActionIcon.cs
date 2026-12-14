using System;
using UnityEngine;
using UnityEngine.UIElements;
namespace RHK.UI.Controls
{
    /// <summary>Fixed-size toolbar glyph; commands and focus remain on the existing Button.</summary>
    public sealed class ServiceActionIcon : IDisposable
    {
        public enum Glyph { Pause, Play, Fullscreen }
        readonly Button button; Glyph glyph;
        public ServiceActionIcon(Button button,Glyph glyph){this.button=button;this.glyph=glyph;button.generateVisualContent+=Draw;}
        public void SetGlyph(Glyph value){if(glyph==value)return;glyph=value;button.MarkDirtyRepaint();}
        void Draw(MeshGenerationContext context)
        {
            var p=context.painter2D;var center=button.contentRect.center;var color=new Color32(248,231,198,255);p.fillColor=color;p.strokeColor=color;p.lineWidth=2;
            if(glyph==Glyph.Pause)
            {
                foreach(float x in new[]{center.x-6,center.x+3}){p.BeginPath();p.MoveTo(new Vector2(x,center.y-7));p.LineTo(new Vector2(x+3,center.y-7));p.LineTo(new Vector2(x+3,center.y+7));p.LineTo(new Vector2(x,center.y+7));p.ClosePath();p.Fill();}
            }
            else if(glyph==Glyph.Play){p.BeginPath();p.MoveTo(center+new Vector2(-4,-7));p.LineTo(center+new Vector2(7,0));p.LineTo(center+new Vector2(-4,7));p.ClosePath();p.Fill();}
            else foreach(float x in new[]{-1f,1f})foreach(float y in new[]{-1f,1f}){p.BeginPath();p.MoveTo(center+new Vector2(x*3,y*8));p.LineTo(center+new Vector2(x*8,y*8));p.LineTo(center+new Vector2(x*8,y*3));p.Stroke();}
        }
        public void Dispose(){button.generateVisualContent-=Draw;}
    }
}
