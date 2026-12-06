using System.Linq;
using RHK.Application.Contracts;
using UnityEngine.UIElements;
namespace RHK.UI
{
 public sealed partial class GamePanel
 {
  VisualElement manualCoachScreen,manualCoach;Controls.AnchoredPopup manualCoachPopup;
  void RenderDecisionCoach(GameSnapshot state)
  {
   var hint=screen.Q<Label>("manual-queue-help");if(hint==null){hint=new Label{name="manual-queue-help"};hint.AddToClassList("card-detail");inspector.Insert(1,hint);}
   var title=screen.Q<Label>("page-title");title.text=SimulationRules.DefaultLateWindowTicks==0?"Тест · срок":"Тест · L40";title.tooltip="Эксперимент: ручное назначение, "+(SimulationRules.DefaultLateWindowTicks==0?"обычный дедлайн":"линейная оплата L=40 секунд");title.style.flexShrink=1;title.style.maxWidth=130;
   hint.text="Выберите заказ → повара. Очереди — под кухней.";hint.style.fontSize=11;hint.style.marginBottom=2;
   if(manualCoachScreen!=screen){manualCoach=null;manualCoachPopup=null;manualCoachScreen=screen;}
   var view=state.Campaign?.DecisionLesson;
   if(manualCoach==null&&view!=null)
   {
    var coach=manualCoach=new VisualElement{name="decision-coach"};coach.AddToClassList("decision-coach");coach.Add(new Label{name="decision-coach-text"});var actions=new VisualElement();coach.Add(actions);
    AddButton(actions,"decision-coach-next","Понятно",()=>Send(new GameAction(GameActionKind.ContinueDecisionLesson)));
    AddButton(actions,"decision-coach-skip","Пропустить обучение",()=>Send(new GameAction(GameActionKind.DismissDecisionLesson)));
    foreach(var sheet in new[]{"GameScreen","GameFidelity","ReferenceScreens"})coach.styleSheets.Add(UnityEngine.Resources.Load<StyleSheet>(sheet));
    var popup=manualCoachPopup=new Controls.AnchoredPopup(host.Transients,coach);var ownedScreen=screen;bindings.Own(()=>{popup.Dispose();if(manualCoachScreen==ownedScreen){manualCoach=null;manualCoachPopup=null;manualCoachScreen=null;}});ApplyReferenceTypography(coach);ReferenceButtons(coach);
   }
   manualCoachPopup?.SetVisible(view!=null);if(view==null)return;
   var order=state.Shift.Orders.FirstOrDefault(o=>o.Id==view.OrderId);string dish=state.Recipes.FirstOrDefault(r=>r.Id==view.RecipeId)?.Name??view.RecipeId;
   bool choose=view.Step==DecisionLessonStep.ManualAssign;bool chefStep=choose&&selectedOrder==view.OrderId;
   VisualElement target=choose?(chefStep?(VisualElement)screen.Q("crew-cards"):screen.Q<Button>("priority-"+view.OrderId)):
    view.Step==DecisionLessonStep.WaveWarning||view.Step==DecisionLessonStep.AdmissionStopped||view.Step==DecisionLessonStep.ReopenReady?screen.Q<Button>("close-recipe-"+view.RecipeId):
    order!=null&&orderRows.TryGetValue(order.Id,out var row)&&row.parent!=screen.Q("order-parking")?row:order?.AssignedChefId!=null?screen.Q("chef-lane-"+order.AssignedChefId):screen.Q("order-list");
   manualCoachPopup.SetAnchor(target??hint,true);
   manualCoach.Q<Button>("decision-coach-next").style.display=choose?DisplayStyle.None:DisplayStyle.Flex;
   string text=choose?(chefStep?"Теперь нажмите карточку повара внизу кухни. Он получит заказ целиком. Холодный тоже умеет плиту, но работает на ней медленнее.":"Заказ принят, продукты зарезервированы. Время остановлено для первого назначения. Нажмите «Выбрать», затем повара."):
    view.Step==DecisionLessonStep.ManualAssigned?"Заказ назначен, время идёт. Повар ведёт его до выдачи. Следующие ждут в очереди; до первого движения их можно переставить, вернуть или переназначить. Пробел — ручная пауза.":
    view.Step==DecisionLessonStep.PaymentRisk?(SimulationRules.DefaultLateWindowTicks>0?"Есть риск опоздания. Готовить продолжим, но оплата после срока уменьшается. В карточке — прогноз оплаты и конечный предел. Поздняя выдача в цель не идёт.":"Есть риск не успеть: в этом контрольном варианте истёкший заказ теряется. Проверьте очередь повара и прогноз выдачи."):
    view.Step==DecisionLessonStep.PaymentDelivered?"Заказ действительно выдан с опозданием: получено "+order?.Paid+" из "+order?.FullPrice+". Это выручка, но не своевременная выдача для цели.":
    view.Step==DecisionLessonStep.WaveWarning?"Скоро наплыв. У блюд в стоп-листе теперь видны очередь, свободные порции и прогноз ещё одного заказа. Если кухня перегружена, заранее остановите приём блюда. Это ваш выбор.":
    view.Step==DecisionLessonStep.AdmissionStopped?"Приём «"+dish+"» закрыт. Принятые заказы остаются. Новые заявки этого блюда будут отклоняться без резерва продуктов; число отказов — фактическое.":
    "Очередь действительно сократилась. Проверьте прогноз у «"+dish+"»: приём можно возобновить той же кнопкой, когда сочтёте нужным.";
   manualCoach.Q<Label>("decision-coach-text").text=text;
  }
 }
}
