using System;
using UnityEngine;
using UnityEngine.UIElements;
namespace RHK.UI.Controls
{
 /// <summary>Four input shields leave the real target visible and clickable, without cloning it.</summary>
 public sealed class TutorialSpotlight:IDisposable
 {
  readonly VisualElement root,layer;readonly VisualElement[] panels=new VisualElement[4];
  readonly EventCallback<GeometryChangedEvent> changed;VisualElement target;bool visible,disposed;
  public Rect Opening {get;private set;}
  public TutorialSpotlight(VisualElement layer)
  {
   this.layer=layer;root=new VisualElement{name="tutorial-spotlight",pickingMode=PickingMode.Ignore};root.style.position=Position.Absolute;root.style.left=root.style.right=root.style.top=root.style.bottom=0;
   for(int i=0;i<4;i++){var part=panels[i]=new VisualElement{name="tutorial-shade-"+i};part.AddToClassList("input-blocker");part.style.position=Position.Absolute;part.style.backgroundColor=new Color(.13f,.10f,.07f,.65f);root.Add(part);}
   layer.Add(root);changed=_=>Reposition();layer.RegisterCallback(changed);root.style.display=DisplayStyle.None;
  }
  public void SetTarget(VisualElement next,bool show)
  {
   if(disposed)return;
   if(target!=next){target?.UnregisterCallback(changed);target=next;target?.RegisterCallback(changed);}
   visible=show;root.style.display=show?DisplayStyle.Flex:DisplayStyle.None;Reposition();
  }
  void Reposition()
  {
   if(!visible||disposed)return;float width=layer.layout.width,height=layer.layout.height;if(width<=0||height<=0)return;
   if(target?.panel==null){Opening=default;Place(panels[0],0,0,width,height);for(int i=1;i<4;i++)Place(panels[i],0,0,0,0);return;}
   Rect box=target?.panel==null?new Rect(width/2,height/2,0,0):layer.WorldToLocal(target.worldBound);
   float x0=Mathf.Clamp(box.xMin-5,0,width),x1=Mathf.Clamp(box.xMax+5,0,width),y0=Mathf.Clamp(box.yMin-5,0,height),y1=Mathf.Clamp(box.yMax+5,0,height);
   Opening=new Rect(x0,y0,x1-x0,y1-y0);Place(panels[0],0,0,width,y0);Place(panels[1],0,y1,width,height-y1);Place(panels[2],0,y0,x0,y1-y0);Place(panels[3],x1,y0,width-x1,y1-y0);
  }
  static void Place(VisualElement p,float x,float y,float w,float h){p.style.left=x;p.style.top=y;p.style.width=w;p.style.height=h;}
  public void Dispose(){if(disposed)return;disposed=true;target?.UnregisterCallback(changed);layer.UnregisterCallback(changed);root.RemoveFromHierarchy();}
 }
}
