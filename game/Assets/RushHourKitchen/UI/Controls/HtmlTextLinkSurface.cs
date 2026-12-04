using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>Source text-button underline without altering its text or native Button input.</summary>
    public sealed class HtmlTextLinkSurface:IDisposable
    {
        private readonly Button button;
        private bool disposed;
        public HtmlTextLinkSurface(Button button)
        {
            this.button=button??throw new ArgumentNullException(nameof(button));
            button.AddToClassList("html-text-link");button.generateVisualContent+=Draw;
        }
        private void Draw(MeshGenerationContext context)
        {
            if(disposed||string.IsNullOrEmpty(button.text))return;
            var style=button.resolvedStyle;var rect=button.contentRect;
            var measured=button.MeasureTextSize(button.text,0,VisualElement.MeasureMode.Undefined,0,VisualElement.MeasureMode.Undefined);
            if(measured.x<=0||measured.x>rect.width+.5f)return;
            var face=style.unityFontDefinition.fontAsset;
            float baselineOffset=style.fontSize*.3f,thickness=1;
            if(face!=null&&face.faceInfo.pointSize>0)
            {
                var info=face.faceInfo;float ratio=style.fontSize/info.pointSize;
                baselineOffset=(info.ascentLine+info.descentLine)*ratio*.5f;
                thickness=Mathf.Max(1,info.underlineThickness*ratio);
            }
            float left=rect.center.x-measured.x*.5f,y=rect.center.y+baselineOffset+4;
            var painter=context.painter2D;painter.strokeColor=style.color;painter.lineWidth=thickness;
            painter.BeginPath();painter.MoveTo(new Vector2(left,y));painter.LineTo(new Vector2(left+measured.x,y));painter.Stroke();
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;button.generateVisualContent-=Draw;button.RemoveFromClassList("html-text-link");
        }
    }
}
