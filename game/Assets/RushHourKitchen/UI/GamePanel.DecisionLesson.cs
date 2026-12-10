using System.Linq;
using RHK.Application.Contracts;
using UnityEngine;
using UnityEngine.UIElements;
namespace RHK.UI
{
 public sealed partial class GamePanel
 {
  VisualElement manualCoachScreen,manualCoach;Button manualSkip;Controls.AnchoredPopup manualCoachPopup;Controls.TutorialSpotlight manualSpotlight;
  void RenderDecisionCoach(GameSnapshot state)
  {
   var hint=screen.Q<Label>("manual-queue-help");if(hint==null){hint=new Label{name="manual-queue-help"};hint.AddToClassList("card-detail");inspector.Insert(1,hint);}
   var title=screen.Q<Label>("page-title");title.text="Смена "+(state.Campaign?.ShiftNumber??1);title.tooltip="";title.style.flexShrink=1;title.style.maxWidth=130;
   hint.text="Выберите заказ, затем имя повара.";hint.style.fontSize=11;hint.style.marginBottom=2;
   if(manualCoachScreen!=screen){manualCoach=null;manualCoachPopup=null;manualSpotlight=null;manualSkip=null;manualCoachScreen=screen;}
   var view=state.Campaign?.DecisionLesson;
   if(manualCoach==null&&view!=null)
   {
    var spotlight=manualSpotlight=new Controls.TutorialSpotlight(host.Transients);
    var coach=manualCoach=CreateMentorCard("decision-coach",out var speech);
    speech.Add(new Label{name="decision-coach-text"});var actions=new VisualElement();actions.style.alignItems=Align.Stretch;actions.style.marginTop=7;speech.Add(actions);
    var next=AddButton(actions,"decision-coach-next","Понятно",()=>Send(new GameAction(GameActionKind.ContinueDecisionLesson)));next.style.width=Length.Percent(100);next.style.marginLeft=next.style.marginRight=0;
    var popup=manualCoachPopup=new Controls.AnchoredPopup(host.Transients,coach,380,true,accessibility?.LoadAccessibility().ReduceMotion??false);
    var skip=manualSkip=CreateMentorSkip(host.Transients,"decision-coach-skip",()=>Send(new GameAction(GameActionKind.DismissDecisionLesson)),bindings);
    var ownedScreen=screen;bindings.Own(()=>{spotlight.Dispose();popup.Dispose();skip.RemoveFromHierarchy();if(manualCoachScreen==ownedScreen){manualCoach=null;manualCoachPopup=null;manualSpotlight=null;manualSkip=null;manualCoachScreen=null;}});ApplyReferenceTypography(coach);ApplyReferenceTypography(skip);ReferenceButtons(coach);
   }
   manualCoachPopup?.SetVisible(view!=null);if(manualSkip!=null)manualSkip.style.display=view!=null?DisplayStyle.Flex:DisplayStyle.None;
   if(view==null){manualSpotlight?.SetTarget(null,false);return;}
   var order=state.Shift.Orders.FirstOrDefault(o=>o.Id==view.OrderId);string dish=state.Recipes.FirstOrDefault(r=>r.Id==view.RecipeId)?.Name??view.RecipeId;
   bool choose=view.Step==DecisionLessonStep.ManualAssign,chefStep=choose&&selectedOrder==view.OrderId,stopStep=view.Step==DecisionLessonStep.AdmissionHint,reopenStep=view.Step==DecisionLessonStep.ReopenReady;
   VisualElement target=choose?(chefStep?screen.Q("order-chefs-"+view.OrderId):(VisualElement)screen.Q<Button>("priority-"+view.OrderId)):
    stopStep||view.Step==DecisionLessonStep.WaveWarning||view.Step==DecisionLessonStep.AdmissionStopped||view.Step==DecisionLessonStep.ReopenReady?screen.Q<Button>("close-recipe-"+view.RecipeId):
    order!=null&&orderRows.TryGetValue(order.Id,out var row)&&row.parent!=screen.Q("order-parking")?row:order?.AssignedChefId!=null?screen.Q("chef-lane-"+order.AssignedChefId):screen.Q("order-list");
   manualSpotlight.SetTarget(choose||stopStep||reopenStep?target:null,true);manualCoachPopup.SetAnchor(target??hint,true);
   manualCoach.Q<Button>("decision-coach-next").style.display=choose||stopStep||reopenStep?DisplayStyle.None:DisplayStyle.Flex;
   var admission=state.Decisions?.Admissions.FirstOrDefault(a=>a.RecipeId==view.RecipeId);
   string text=choose?(chefStep?"Кто возьмёт заказ? Нажми на имя повара прямо в карточке.":"Первый заказ принят. Продукты уже зарезервированы, поэтому свободный остаток уменьшился ещё до назначения повара. Списаны они будут при заборе из холодильника. Нажми «Выбрать»."):
    stopStep?"Началась последняя волна. Оба повара заняты, а ещё два заказа ждут в очереди. Давай временно остановим приём блюда «"+dish+"» и поможем поварам справиться с уже принятыми заказами.":
    view.Step==DecisionLessonStep.ManualAssigned?"Распределяй заказы между обоими поварами: если всё отдавать одному, второй будет простаивать. Под кухней «Сейчас» — заказ в работе, «Далее» — очередь по порядку. Пока повар не начал заказ, его можно переназначить. Повар холодного цеха тоже готовит на плите, но медленнее.":
    view.Step==DecisionLessonStep.PaymentRisk?(SimulationRules.DefaultLateWindowTicks>0?"Заказ может опоздать. Мы его доготовим. Оплата снижается до нуля в середине просрочки, затем начинается штраф. Поздняя выдача не засчитывается в цель.":"Можем не успеть. В этом варианте заказ после срока теряется. Давай проверим очередь."):
    view.Step==DecisionLessonStep.PaymentDelivered?(order?.Paid<0?"Выдали с опозданием: штраф "+(-order.Paid)+".":"Выдали с опозданием: заработали "+order?.Paid+" из "+order?.FullPrice+".")+" В цель смены этот заказ не вошёл.":
    view.Step==DecisionLessonStep.WaveWarning?"Скоро наплыв. Смотри на запас продуктов и очередь. Приём блюда можно временно остановить.":
    view.Step==DecisionLessonStep.AdmissionStopped?"Приём блюда «"+dish+"» закрыт. Принятые заказы мы доготовим.":
    "Один заказ уже выдали. Давай возобновим приём блюда «"+dish+"».";
   manualCoach.Q<Label>("decision-coach-text").text=text;
  }
 }
}
