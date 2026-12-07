using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Orders.Contracts;
using UnityEngine.UIElements;
namespace RHK.UI
{
 public sealed partial class GamePanel
 {
  readonly Dictionary<long,Button> queueChips=new Dictionary<long,Button>();
  readonly Dictionary<long,Bindings> queueChipBindings=new Dictionary<long,Bindings>();
  string offerKey;IReadOnlyList<OrderAssignmentEstimate> selectedOffers=Array.Empty<OrderAssignmentEstimate>();
  void BuildQueuePanel(GameSnapshot state)
  {
   foreach(var b in queueChipBindings.Values)b.Dispose();queueChips.Clear();queueChipBindings.Clear();offerKey=null;selectedOrder=0;
   var heading=screen.Q(className:"order-heading");heading.Q<Label>(className:"card-title").text="Не назначены";
   var scroll=screen.Q<ScrollView>("order-scroll");scroll.style.flexGrow=1;scroll.style.flexBasis=0;scroll.style.minHeight=54;scroll.horizontalScrollerVisibility=ScrollerVisibility.Hidden;StyleOrderScroller(scroll);
   var parked=new VisualElement{name="order-parking"};parked.style.display=DisplayStyle.None;inspector.Add(parked);
   var detailScroll=new ScrollView{name="selection-scroll"};detailScroll.horizontalScrollerVisibility=ScrollerVisibility.Hidden;StyleOrderScroller(detailScroll);detailScroll.style.flexShrink=1;detailScroll.style.minHeight=0;detailScroll.style.maxHeight=155;
   var detail=new VisualElement{name="selected-order-detail"};detail.AddToClassList("compact-orders");detailScroll.Add(detail);inspector.Insert(inspector.IndexOf(screen.Q("stop-list")),detailScroll);
   var error=new Label{name="queue-feedback"};error.AddToClassList("card-detail");error.style.fontSize=11;error.style.whiteSpace=WhiteSpace.Normal;inspector.Insert(inspector.IndexOf(detailScroll),error);
   foreach(var id in state.DraftCrew)
   {
    var lane=screen.Q("chef-lane-"+id);var queueScroll=new ScrollView(ScrollViewMode.Horizontal){name="chef-queue-scroll-"+id};queueScroll.style.height=41;queueScroll.style.minHeight=41;queueScroll.style.maxHeight=41;lane.Add(queueScroll);
    var chips=new VisualElement{name="chef-queue-"+id};chips.style.flexDirection=FlexDirection.Row;chips.style.flexWrap=Wrap.NoWrap;queueScroll.Add(chips);
    var offer=AddButton(lane,"assign-"+id,"",()=>SelectOrAssignChef(id));offer.style.marginLeft=0;offer.style.marginRight=0;offer.style.paddingTop=3;offer.style.paddingBottom=3;offer.style.minHeight=30;offer.style.minWidth=0;offer.style.fontSize=11;offer.style.whiteSpace=WhiteSpace.Normal;
   }
   crewBar.style.marginTop=6;var crewHeading=crewBar.Q(className:"crew-heading");crewHeading.style.marginBottom=3;
  }
  // Keep ScrollView's native wheel, thumb drag, track click and keyboard handling.
  static void StyleOrderScroller(ScrollView view)
  {
   var scroller=view.verticalScroller;scroller.lowButton.style.display=DisplayStyle.None;scroller.highButton.style.display=DisplayStyle.None;
   scroller.style.width=8;scroller.style.minWidth=8;scroller.style.marginLeft=4;scroller.style.marginRight=0;scroller.style.backgroundColor=UnityEngine.Color.clear;
   var slider=scroller.slider;slider.style.flexGrow=1;slider.style.minHeight=0;slider.style.marginLeft=0;slider.style.marginRight=0;slider.style.marginTop=0;slider.style.marginBottom=0;slider.style.paddingLeft=0;slider.style.paddingRight=0;
   var input=slider.Q(className:Slider.inputUssClassName);
   if(input!=null){input.style.width=8;input.style.minWidth=8;input.style.minHeight=0;input.style.paddingLeft=0;input.style.paddingRight=0;input.style.paddingTop=0;input.style.paddingBottom=0;input.style.borderLeftWidth=0;input.style.borderRightWidth=0;input.style.borderTopWidth=0;input.style.borderBottomWidth=0;input.style.backgroundColor=UnityEngine.Color.clear;}
   var track=slider.Q(className:Slider.trackerUssClassName);var thumb=slider.Q(className:Slider.draggerUssClassName);
   foreach(var part in new[]{track,thumb})
   {
    if(part==null)continue;part.style.width=8;part.style.minWidth=8;part.style.left=0;part.style.right=0;part.style.marginLeft=0;part.style.marginRight=0;
    part.style.borderLeftWidth=0;part.style.borderRightWidth=0;part.style.borderTopWidth=0;part.style.borderBottomWidth=0;
    part.style.borderTopLeftRadius=4;part.style.borderTopRightRadius=4;part.style.borderBottomLeftRadius=4;part.style.borderBottomRightRadius=4;
   }
   if(track!=null)track.style.backgroundColor=new UnityEngine.Color(.85f,.75f,.60f,.55f);
   if(thumb!=null){thumb.style.backgroundColor=new UnityEngine.Color(.32f,.48f,.44f);thumb.style.minHeight=26;}
  }
  void SelectQueueOrder(long id)
  {selectedOrder=id;offerKey=null;RenderOrders(current);RenderQueuePanel(current);RenderDecisionCoach(current);}
  void SelectOrAssignChef(string chef)
  {
   var chosen=current.Shift.Orders.FirstOrDefault(o=>o.Id==selectedOrder&&o.Status==OrderStatus.Active);
   if(chosen!=null&&chosen.StartedTick<0){if(chosen.AssignedChefId!=chef)Send(new GameAction(GameActionKind.AssignOrder,chosen.Id.ToString(),chefId:chef));return;}
   var order=current.Shift.Orders.Where(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==chef).OrderBy(o=>o.QueueIndex).FirstOrDefault();if(order!=null)SelectQueueOrder(order.Id);
  }
  string QueueCurrentText(GameSnapshot state,string chef)
  {
   var order=state.Shift.Orders.FirstOrDefault(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==chef&&o.StartedTick>=0);
   if(order==null)return "Текущий заказ: —";
   return "#"+order.Id+" "+(state.Recipes.FirstOrDefault(r=>r.Id==order.RecipeId)?.Name??order.RecipeId)+" · "+ChefActivity(state,chef);
  }
  void RenderQueuePanel(GameSnapshot state)
  {
   var active=state.Shift.Orders.Where(o=>o.Status==OrderStatus.Active).ToArray();
   foreach(var id in queueChips.Keys.Where(id=>!active.Any(o=>o.Id==id&&o.AssignedChefId!=null&&o.StartedTick<0)).ToArray())
   {queueChipBindings[id].Dispose();queueChipBindings.Remove(id);queueChips[id].RemoveFromHierarchy();queueChips.Remove(id);}
   var chosen=active.FirstOrDefault(o=>o.Id==selectedOrder);
   string key=state.Shift.AttemptId+":"+state.Shift.Tick/10+":"+selectedOrder+":"+string.Join(";",active.Select(o=>o.Id+":"+o.AssignedChefId+":"+o.QueueIndex+":"+o.Stage));
   if(key!=offerKey){offerKey=key;selectedOffers=chosen!=null&&chosen.StartedTick<0&&session is IOrderAssignmentPreview preview?preview.PreviewAssignment(chosen.Id):Array.Empty<OrderAssignmentEstimate>();}
   foreach(var chef in state.DraftCrew)
   {
    var holder=screen.Q("chef-queue-"+chef);foreach(var label in holder.Query<Label>().ToList())label.RemoveFromHierarchy();
    var waiting=active.Where(o=>o.AssignedChefId==chef&&o.StartedTick<0).OrderBy(o=>o.QueueIndex).ToArray();
    foreach(var order in waiting)
    {
     if(!queueChips.TryGetValue(order.Id,out var chip))
     {
      chip=new Button{name="queue-chip-"+order.Id};chip.AddToClassList("queue-chip");chip.style.minHeight=28;chip.style.minWidth=0;chip.style.paddingTop=3;chip.style.paddingBottom=3;chip.style.marginLeft=0;chip.style.marginRight=4;chip.style.fontSize=11;
      var owned=new Bindings();bindings.Own(owned.Dispose);owned.Click(chip,()=>SelectQueueOrder(order.Id));queueChips.Add(order.Id,chip);queueChipBindings.Add(order.Id,owned);
     }
     if(chip.parent!=holder)holder.Add(chip);chip.BringToFront();chip.text="#"+order.Id+" "+(state.Recipes.FirstOrDefault(r=>r.Id==order.RecipeId)?.Name??order.RecipeId);chip.EnableInClassList("selected",chosen?.Id==order.Id);
    }
    if(waiting.Length==0){var empty=new Label("Очередь пуста");empty.style.fontSize=11;holder.Add(empty);}
    var button=screen.Q<Button>("assign-"+chef);var offer=selectedOffers.FirstOrDefault(o=>o.ChefId==chef);
    button.style.display=chosen!=null&&chosen.StartedTick<0?DisplayStyle.Flex:DisplayStyle.None;
    bool allowed=chosen!=null&&chosen.StartedTick<0&&chosen.AssignedChefId!=chef&&(offer==null||offer.Failure==FailureCode.None);
    button.SetEnabled(allowed);
    button.text=chosen?.AssignedChefId==chef?"В этой очереди":(chosen?.AssignedChefId==null?"Назначить #":"Переназначить #")+chosen?.Id+(offer?.FinishTick.HasValue==true?" · ≈"+Math.Max(0,(offer.FinishTick.Value-state.Shift.Tick+9)/10)+" с · ≈"+offer.Payment+"/"+chosen?.FullPrice:offer?.Failure!=FailureCode.None&&offer!=null?" · недоступно":"");
    button.tooltip=offer?.Reason??"В конец очереди этого повара. Срок от принятия сохраняется; без будущих заявок.";
   }
   screen.Q("selection-scroll").style.display=chosen?.AssignedChefId!=null?DisplayStyle.Flex:DisplayStyle.None;
   screen.Q<Label>("queue-feedback").text=state.Error??(chosen?.StartedTick>=0?"Текущий заказ: исполнитель закреплён. Перестановка и переназначение недоступны.":"");
   screen.Q<Label>("queue-feedback").style.display=string.IsNullOrEmpty(screen.Q<Label>("queue-feedback").text)?DisplayStyle.None:DisplayStyle.Flex;
  }
 }
}
