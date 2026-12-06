using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>Source paper colours/grain, uploaded once per viewport and reused by unclipped image quads.</summary>
    [UxmlElement]
    public partial class HtmlPaperBackground:VisualElement,IDisposable
    {
        private readonly VisualElement[] patches=new VisualElement[4];
        private Texture2D texture;
        private Vector2 paintSize;
        private Rect? cutout;
        private float cutoutRadius;
        private bool disposed;
        public HtmlPaperBackground()
        {
            name="html-paper-background";pickingMode=PickingMode.Ignore;style.position=Position.Absolute;style.left=style.top=style.right=style.bottom=0;
            for(int i=0;i<patches.Length;i++)
            {
                var patch=new VisualElement{pickingMode=PickingMode.Ignore};patch.style.position=Position.Absolute;patch.style.backgroundColor=(Color)new Color32(234,214,180,255);
                patch.style.backgroundRepeat=new BackgroundRepeat(Repeat.NoRepeat,Repeat.NoRepeat);patches[i]=patch;Add(patch);
            }
            generateVisualContent+=DrawCutoutCorners;
            RegisterCallback<GeometryChangedEvent>(OnGeometry);RegisterCallback<AttachToPanelEvent>(OnAttach);RegisterCallback<DetachFromPanelEvent>(OnDetach);
        }
        public void SetCutout(Rect? rectangle,float radius=0){if(disposed||Nullable.Equals(cutout,rectangle)&&Mathf.Approximately(cutoutRadius,radius))return;cutout=rectangle;cutoutRadius=Mathf.Max(0,radius);LayoutPatches();}
        private void OnGeometry(GeometryChangedEvent _)=>EnsurePaint();
        private void OnAttach(AttachToPanelEvent _)=>EnsurePaint();
        private void OnDetach(DetachFromPanelEvent _)=>ReleasePaint();
        private void EnsurePaint()
        {
            if(disposed||panel==null)return;var size=contentRect.size;if(size.x<=0||size.y<=0)return;
            if(texture!=null&&paintSize==size)return;
            float scale=Mathf.Min(1,2048f/Mathf.Max(size.x,size.y));int width=Mathf.Max(1,Mathf.CeilToInt(size.x*scale)),height=Mathf.Max(1,Mathf.CeilToInt(size.y*scale));
            var pixels=new Color32[width*height];float rx=size.x*.7f*Mathf.Sqrt(2)*.58f,ry=size.y*Mathf.Sqrt(2)*.58f,sin=Mathf.Sin(3*Mathf.Deg2Rad),cos=Mathf.Cos(3*Mathf.Deg2Rad);
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)
            {
                float px=(x+.5f)*size.x/width,py=(height-y-.5f)*size.y/height;
                float phase=Mathf.Repeat((px*sin+(size.y-py)*cos)/7,1);
                float grain=phase<5f/7?0:(phase<6f/7?(phase-5f/7)*7:(1-phase)*7)*16f/255;
                float dx=(px-size.x*.3f)/rx,dy=py/ry,wash=Mathf.Clamp01(1-Mathf.Sqrt(dx*dx+dy*dy));
                float r=Mathf.Lerp(Mathf.Lerp(234,137,grain),255,wash),g=Mathf.Lerp(Mathf.Lerp(214,91,grain),245,wash),b=Mathf.Lerp(Mathf.Lerp(180,52,grain),220,wash);
                pixels[y*width+x]=new Color32((byte)Mathf.RoundToInt(r),(byte)Mathf.RoundToInt(g),(byte)Mathf.RoundToInt(b),255);
            }
            var replacement=new Texture2D(width,height,TextureFormat.RGBA32,false){name="RHK UI paper raster",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            replacement.SetPixels32(pixels);replacement.Apply(false,true);var previous=texture;texture=replacement;paintSize=size;LayoutPatches();DestroyOwned(previous);
        }
        private void LayoutPatches()
        {
            MarkDirtyRepaint();if(texture==null)return;float w=paintSize.x,h=paintSize.y;var hole=cutout??Rect.zero;
            float l=Mathf.Clamp(hole.xMin,0,w),r=Mathf.Clamp(hole.xMax,0,w),t=Mathf.Clamp(hole.yMin,0,h),b=Mathf.Clamp(hole.yMax,0,h);
            if(!cutout.HasValue||r<=l||b<=t){Set(0,new Rect(0,0,w,h));for(int i=1;i<4;i++)Set(i,Rect.zero);}
            else{Set(0,new Rect(0,0,w,t));Set(1,new Rect(0,b,w,h-b));Set(2,new Rect(0,t,l,b-t));Set(3,new Rect(r,t,w-r,b-t));}
        }
        // A camera viewport is rectangular. Cover its four outer corners with the same
        // paper texture/UVs, leaving the rounded inner viewport completely transparent.
        private void DrawCutoutCorners(MeshGenerationContext context)
        {
            if(texture==null||!cutout.HasValue||cutoutRadius<=0)return;
            var hole=cutout.Value;float radius=Mathf.Min(cutoutRadius,Mathf.Min(hole.width,hole.height)/2);
            const int segments=24;
            for(int corner=0;corner<4;corner++)
            {
                bool right=(corner&1)!=0,bottom=(corner&2)!=0;
                var origin=new Vector2(right?hole.xMax:hole.xMin,bottom?hole.yMax:hole.yMin);
                float sx=right?-1:1,sy=bottom?-1:1;
                var mesh=context.Allocate(segments+2,segments*3,texture);
                void VertexAt(Vector2 point)=>mesh.SetNextVertex(new Vertex{position=new Vector3(point.x,point.y,Vertex.nearZ),uv=new Vector2(point.x/paintSize.x,1-point.y/paintSize.y),tint=Color.white});
                VertexAt(origin);
                for(int i=0;i<=segments;i++)
                {
                    float angle=(-90f-90f*i/segments)*Mathf.Deg2Rad;
                    VertexAt(origin+new Vector2(sx*radius*(1+Mathf.Cos(angle)),sy*radius*(1+Mathf.Sin(angle))));
                }
                for(int i=0;i<segments;i++)
                {
                    mesh.SetNextIndex(0);mesh.SetNextIndex((ushort)(i+(right!=bottom?2:1)));mesh.SetNextIndex((ushort)(i+(right!=bottom?1:2)));
                }
            }
        }
        private void Set(int index,Rect rect)
        {
            var p=patches[index];p.style.display=rect.width>0&&rect.height>0?DisplayStyle.Flex:DisplayStyle.None;p.style.left=rect.x;p.style.top=rect.y;p.style.width=rect.width;p.style.height=rect.height;
            p.style.backgroundImage=Background.FromTexture2D(texture);p.style.backgroundSize=new BackgroundSize(new Length(paintSize.x),new Length(paintSize.y));
            p.style.backgroundPositionX=new BackgroundPosition(BackgroundPositionKeyword.Left,new Length(-rect.x));p.style.backgroundPositionY=new BackgroundPosition(BackgroundPositionKeyword.Top,new Length(-rect.y));
        }
        private static void DestroyOwned(Texture2D value){if(value==null)return;if(UnityEngine.Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);}
        private void ReleasePaint(){foreach(var p in patches){p.style.display=DisplayStyle.None;p.style.backgroundImage=StyleKeyword.None;}DestroyOwned(texture);texture=null;paintSize=Vector2.zero;}
        public void Dispose(){if(disposed)return;disposed=true;UnregisterCallback<GeometryChangedEvent>(OnGeometry);UnregisterCallback<AttachToPanelEvent>(OnAttach);UnregisterCallback<DetachFromPanelEvent>(OnDetach);ReleasePaint();generateVisualContent-=DrawCutoutCorners;}
    }
}
