using System.Linq;
using RHK.Application.Contracts;
using UnityEngine.UIElements;
namespace RHK.UI
{
 public sealed partial class GamePanel
 {
  VisualElement decisionCoach,decisionCoachScreen;
  Controls.AnchoredPopup decisionPopup;
  void RenderDecisionCoach(GameSnapshot state)
  {
   if(decisionCoachScreen!=screen){decisionCoach=null;decisionPopup=null;decisionCoachScreen=screen;}
   var view=state.Campaign?.DecisionLesson;var coach=decisionCoach;
   if(coach==null&&view!=null)
   {
    coach=decisionCoach=new VisualElement{name="decision-coach"};coach.AddToClassList("decision-coach");var text=new Label{name="decision-coach-text"};coach.Add(text);coach.Add(new Label{name="decision-coach-metric"});var controls=new VisualElement{name="decision-coach-controls"};coach.Add(controls);
    AddButton(controls,"decision-coach-next","",()=>Send(new GameAction(GameActionKind.ContinueDecisionLesson)));
    AddButton(controls,"decision-coach-skip",localization.Text("text.35716d53aa28"),()=>Send(new GameAction(GameActionKind.DismissDecisionLesson)));
    foreach(var sheet in new[]{"GameScreen","GameFidelity","ReferenceScreens"})coach.styleSheets.Add(UnityEngine.Resources.Load<StyleSheet>(sheet));
    decisionPopup=new Controls.AnchoredPopup(host.Transients,coach);var ownedPopup=decisionPopup;var ownedScreen=screen;bindings.Own(()=>{ownedPopup.Dispose();if(decisionCoachScreen==ownedScreen){decisionCoach=null;decisionPopup=null;decisionCoachScreen=null;}});
    ApplyReferenceTypography(coach);ReferenceButtons(coach);
   }
   bool waiting=view?.Step==DecisionLessonStep.PriorityInFlight||view?.Step==DecisionLessonStep.WatchingQueue;
   decisionPopup?.SetVisible(view!=null&&!waiting);
   string target=view?.Step==DecisionLessonStep.Priority?"priority-"+view.OrderId:view?.Step==DecisionLessonStep.StopAdmission||view?.Step==DecisionLessonStep.ReopenAdmission?"close-recipe-"+view.RecipeId:null;
   foreach(var button in screen.Query<Button>().ToList()){bool active=button.name==target;if(button.ClassListContains("tutorial-target")!=active){button.EnableInClassList("tutorial-target",active);button.MarkDirtyRepaint();}}
   screen.Q<Button>("pause-shift").SetEnabled(view==null||(state.Shift.PauseReasons&RHK.Core.PauseReason.Tutorial)==0);
   if(view!=null&&state.Error==null&&state.Shift.PauseReasons==RHK.Core.PauseReason.Tutorial)feedback.text="";
   foreach(var ticket in orderRows.Values)ticket.EnableInClassList("tutorial-order",view!=null&&(view.Step==DecisionLessonStep.Priority||view.Step==DecisionLessonStep.PriorityInFlight)&&ticket.name=="order-"+view.OrderId);
   if(view==null)return;
   bool orderStep=view.Step==DecisionLessonStep.Priority||view.Step==DecisionLessonStep.PriorityInFlight||view.Step==DecisionLessonStep.PriorityApplied;
   VisualElement anchor=orderStep?(orderRows.TryGetValue(view.OrderId,out var row)?row:screen.Q(className:"order-heading")):screen.Q<Button>("close-recipe-"+view.RecipeId)??screen.Q("stop-list");
   decisionPopup.SetAnchor(target!=null?screen.Q<Button>(target):anchor,target!=null);
   var metric=coach.Q<Label>("decision-coach-metric");bool predicted=view.Step==DecisionLessonStep.Priority||view.Step==DecisionLessonStep.PriorityInFlight;metric.style.display=predicted?DisplayStyle.Flex:DisplayStyle.None;
   int? now=state.Decisions?.Orders.FirstOrDefault(e=>e.OrderId==view.OrderId)?.SlackTicks;
   metric.text=predicted?localization.Text("text.8ab31e498fff",(view.BeforeSlack??0)/10f,(view.Step==DecisionLessonStep.Priority?view.AfterSlack:now??view.AfterSlack??0)/10f):"";
   string recipe=state.Recipes.FirstOrDefault(r=>r.Id==view.RecipeId)?.Name??view.RecipeId;if(recipe!=null)recipe=localization.Known(recipe);
   coach.Q<Label>("decision-coach-text").text=view.Step==DecisionLessonStep.Priority?localization.Text("text.81dda1559937"):view.Step==DecisionLessonStep.PriorityInFlight?localization.Text("text.042af5e3efbe"):view.Step==DecisionLessonStep.PriorityApplied?localization.Text("text.ea85dc808ae2",(view.AfterSlack??0)/10f):view.Step==DecisionLessonStep.StopAdmission?localization.Text("text.ccdf486618d6",recipe):view.Step==DecisionLessonStep.WatchingQueue?localization.Text("text.29d3992b7e5e",view.QueueBefore,view.QueueNow,view.Declined):view.Step==DecisionLessonStep.ReopenAdmission?localization.Text("text.d166144e2828",recipe):localization.Text("text.0e00671bc393");
   var next=coach.Q<Button>("decision-coach-next");next.style.display=view.Step==DecisionLessonStep.PriorityApplied||view.Step==DecisionLessonStep.Complete?DisplayStyle.Flex:DisplayStyle.None;next.text=localization.Text(view.Step==DecisionLessonStep.Complete?"text.0f89359068aa":"text.ea58bb0bc6d4");
  }
 }
}
