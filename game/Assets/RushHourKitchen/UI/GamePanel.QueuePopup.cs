using System;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Orders.Contracts;
using UnityEngine;
using UnityEngine.UIElements;
namespace RHK.UI
{
 public sealed partial class GamePanel
 {
  string queuePopupChef,queuePopupKey;int queuePopupPage;
  Controls.AnchoredPopup queuePopup;Bindings queuePopupBindings;
  OrderSnapshot[] WaitingOrders(GameSnapshot state,string chef)=>state.Shift.Orders.Where(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==chef&&o.StartedTick<0).OrderBy(o=>o.QueueIndex).ToArray();
  void ToggleQueuePopup(string chef)
  {
   if(!Background||TutorialInteractionPolicy.Active(current))return;
   if(queuePopupChef==chef){CloseQueuePopup();return;}
   CloseQueuePopup(false);queuePopupChef=chef;queuePopupPage=0;
   var content=new VisualElement{name="queue-popover"};content.AddToClassList("queue-popover");
   content.styleSheets.Add(Resources.Load<StyleSheet>("ServiceScreen"));
   queuePopup=new Controls.AnchoredPopup(host.Transients,content,320,matchAnchorWidth:true);
   RenderQueuePanel(current);content.schedule.Execute(()=>content.Q<Button>(className:"queue-popup-ticket")?.Focus());
  }
  void CloseQueuePopup(bool restoreFocus=true)
  {
   if(queuePopup==null)return;string chef=queuePopupChef;
   queuePopupBindings?.Dispose();queuePopupBindings=null;queuePopup.Dispose();queuePopup=null;queuePopupChef=null;queuePopupKey=null;
   var button=screen?.Q<Button>("queue-more-"+chef);
   if(button!=null){button.text="Ещё "+Math.Max(0,WaitingOrders(current,chef).Length-2)+" ▾";button.EnableInClassList("selected",false);}
   if(restoreFocus){if(button!=null&&button.enabledInHierarchy&&AncestorsVisible(button))button.Focus();else FocusWorld();}
  }
  void DismissQueuePopupOutside(VisualElement target)
  {
   if(queuePopup==null||target==null)return;var button=screen.Q<Button>("queue-more-"+queuePopupChef);
   if(!queuePopup.Content.Contains(target)&&target!=queuePopup.Content&&target!=button&&button?.Contains(target)!=true)CloseQueuePopup(false);
  }
  void RefreshQueuePopup(GameSnapshot state)
  {
   if(queuePopup==null)return;var waiting=WaitingOrders(state,queuePopupChef);
   if(state.Page!=GamePage.Service||waiting.Length<=2||TutorialInteractionPolicy.Active(state)){CloseQueuePopup(false);return;}
   int pageSize=Mathf.Clamp((int)((host.Transients.layout.height-160)/40),2,6);int pages=(waiting.Length+pageSize-1)/pageSize;
   queuePopupPage=Mathf.Clamp(queuePopupPage,0,pages-1);
   string key=state.Shift.AttemptId+":"+queuePopupChef+":"+queuePopupPage+":"+pageSize+":"+string.Join(",",waiting.Select(o=>o.Id+"/"+o.QueueIndex));
   queuePopup.SetAnchor(screen.Q("chef-queue-"+queuePopupChef));
   if(key==queuePopupKey)return;queuePopupKey=key;queuePopupBindings?.Dispose();var owned=queuePopupBindings=new Bindings();var content=queuePopup.Content;content.Clear();
   var heading=new VisualElement();heading.AddToClassList("queue-popup-heading");content.Add(heading);
   string owner=queuePopupChef=="anya"?"Ани":queuePopupChef=="misha"?"Миши":queuePopupChef=="timur"?"Тимура":queuePopupChef=="vera"?"Веры":queuePopupChef=="sonya"?"Сони":queuePopupChef=="lev"?"Льва":state.Crew.First(c=>c.Id==queuePopupChef).Name;
   var title=new Label("Очередь "+owner+" · "+waiting.Length+" "+(waiting.Length%10==1&&waiting.Length%100!=11?"заказ":waiting.Length%10>=2&&waiting.Length%10<=4&&(waiting.Length%100<12||waiting.Length%100>14)?"заказа":"заказов"));title.AddToClassList("queue-popup-title");heading.Add(title);
   var close=new Button{name="queue-popup-close",text="×",tooltip="Закрыть очередь · Esc"};heading.Add(close);owned.Click(close,()=>CloseQueuePopup());
   int first=queuePopupPage*pageSize;
   for(int index=first;index<Math.Min(waiting.Length,first+pageSize);index++)
   {
    var order=waiting[index];string dish=state.Recipes.FirstOrDefault(r=>r.Id==order.RecipeId)?.Name??order.RecipeId;
    var ticket=new Button{name="queue-popup-order-"+order.Id,text=(index+1)+". "+dish+" · №"+order.Id};ticket.AddToClassList("queue-popup-ticket");ticket.EnableInClassList("selected",selectedOrder==order.Id);content.Add(ticket);
    owned.Click(ticket,()=>{CloseQueuePopup(false);SelectQueueOrder(order.Id);screen.Q<Button>("priority-"+order.Id)?.Focus();});
   }
   if(pages>1)
   {
    var navigation=new VisualElement();navigation.AddToClassList("queue-popup-pages");content.Add(navigation);
    var previous=new Button{name="queue-popup-previous",text="‹",tooltip="Предыдущие заказы"};previous.SetEnabled(queuePopupPage>0);navigation.Add(previous);
    var range=new Label((first+1)+"–"+Math.Min(waiting.Length,first+pageSize)+" из "+waiting.Length);navigation.Add(range);
    var next=new Button{name="queue-popup-next",text="›",tooltip="Следующие заказы"};next.SetEnabled(queuePopupPage+1<pages);navigation.Add(next);
    owned.Click(previous,()=>{queuePopupPage--;queuePopupKey=null;RefreshQueuePopup(current);content.Q<Button>(className:"queue-popup-ticket")?.Focus();});
    owned.Click(next,()=>{queuePopupPage++;queuePopupKey=null;RefreshQueuePopup(current);content.Q<Button>(className:"queue-popup-ticket")?.Focus();});
   }
   var hint=new Label("Нажмите заказ, чтобы открыть карточку");hint.AddToClassList("queue-popup-hint");content.Add(hint);ApplyReferenceTypography(content);
   queuePopup.SetAnchor(screen.Q("chef-queue-"+queuePopupChef));
  }
 }
}
