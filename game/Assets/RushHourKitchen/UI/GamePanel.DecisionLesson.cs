using System.Linq;
using RHK.Application.Contracts;
using UnityEngine.UIElements;
namespace RHK.UI
{
 public sealed partial class GamePanel
 {
  void RenderDecisionCoach(GameSnapshot state)
  {
   var view=state.Campaign?.DecisionLesson;var coach=screen.Q("decision-coach");
   if(coach==null&&view!=null)
   {
    coach=new VisualElement{name="decision-coach"};coach.AddToClassList("decision-coach");var text=new Label{name="decision-coach-text"};coach.Add(text);
    AddButton(coach,"decision-coach-next","",()=>Send(new GameAction(GameActionKind.ContinueDecisionLesson)));
    AddButton(coach,"decision-coach-skip",localization.Text("text.35716d53aa28"),()=>Send(new GameAction(GameActionKind.DismissDecisionLesson)));
    var loads=screen.Q("station-workloads");loads.parent.Insert(loads.parent.IndexOf(loads),coach);ApplyReferenceTypography(coach);ReferenceButtons(coach);
   }
   if(coach!=null)coach.style.display=view==null?DisplayStyle.None:DisplayStyle.Flex;
   string target=view?.Step==DecisionLessonStep.Priority?"priority-"+view.OrderId:view?.Step==DecisionLessonStep.StopAdmission||view?.Step==DecisionLessonStep.ReopenAdmission?"close-recipe-"+view.RecipeId:null;
   foreach(var button in screen.Query<Button>().ToList()){bool active=button.name==target;if(button.ClassListContains("tutorial-target")!=active){button.EnableInClassList("tutorial-target",active);button.MarkDirtyRepaint();}}
   screen.Q<Button>("pause-shift").SetEnabled(view==null||(state.Shift.PauseReasons&RHK.Core.PauseReason.Tutorial)==0);
   if(view!=null&&state.Error==null&&state.Shift.PauseReasons==RHK.Core.PauseReason.Tutorial)feedback.text="";
   if(view==null)return;string recipe=state.Recipes.FirstOrDefault(r=>r.Id==view.RecipeId)?.Name??view.RecipeId;if(recipe!=null)recipe=localization.Known(recipe);
   coach.Q<Label>("decision-coach-text").text=view.Step==DecisionLessonStep.Priority?localization.Text("text.81dda1559937"):view.Step==DecisionLessonStep.PriorityInFlight?localization.Text("text.042af5e3efbe"):view.Step==DecisionLessonStep.PriorityApplied?localization.Text("text.ea85dc808ae2",(view.AfterSlack??0)/10f):view.Step==DecisionLessonStep.StopAdmission?localization.Text("text.ccdf486618d6",recipe):view.Step==DecisionLessonStep.WatchingQueue?localization.Text("text.29d3992b7e5e",view.QueueBefore,view.QueueNow,view.Declined):view.Step==DecisionLessonStep.ReopenAdmission?localization.Text("text.d166144e2828",recipe):localization.Text("text.0e00671bc393");
   var next=coach.Q<Button>("decision-coach-next");next.style.display=view.Step==DecisionLessonStep.PriorityApplied||view.Step==DecisionLessonStep.Complete?DisplayStyle.Flex:DisplayStyle.None;next.text=localization.Text(view.Step==DecisionLessonStep.Complete?"text.0f89359068aa":"text.ea58bb0bc6d4");
  }
 }
}
