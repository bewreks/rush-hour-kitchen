using System;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Orders.Contracts;
namespace RHK.Application
{
 public sealed class ShiftDecisionLesson
 {
  bool skipped,riskShown,waveShown,closedShown,reopenShown,stockShown;int intro,closedQueue,closedDelivered;long orderId;string closedRecipe;
  public bool NeedsPause=>View?.Step==DecisionLessonStep.ManualAssign||View?.Step==DecisionLessonStep.AdmissionHint;
  public DecisionLessonView View {get;private set;}
  public void Skip(){skipped=true;View=null;}
  public bool Continue(){if(View==null||(View.Step==DecisionLessonStep.ManualAssign||View.Step==DecisionLessonStep.AdmissionHint))return false;if(View.Step==DecisionLessonStep.ManualAssigned)intro=3;View=null;return true;}
  void Show(DecisionLessonStep step,long id=0,string recipe=null)=>View=new DecisionLessonView(step,id,recipe);
  public void Observe(GameSnapshot game,Func<long,DecisionForecast> preview=null)
  {
   var s=game.Shift;if(skipped||s.Phase!=ShiftPhase.Running){View=null;return;}
   var active=s.Orders.Where(o=>o.Status==OrderStatus.Active).ToArray();
   if(intro==0&&active.Length>0){orderId=active.OrderBy(o=>o.ArrivalTick).ThenBy(o=>o.Id).First().Id;intro=1;}
   if(intro==1)
   {
    var first=s.Orders.FirstOrDefault(o=>o.Id==orderId);
    if(first?.AssignedChefId==null){Show(DecisionLessonStep.ManualAssign,orderId);return;}
    intro=2;Show(DecisionLessonStep.ManualAssigned,orderId);return;
   }
   if(intro<2){View=null;return;}
   // React to an actual stop-list command even if another explanation was showing.
   if(!closedShown&&s.ClosedRecipes.Count>0)
   {intro=3;closedRecipe=s.ClosedRecipes.OrderBy(id=>id,StringComparer.Ordinal).First();closedQueue=active.Length;closedDelivered=s.Delivered;closedShown=true;Show(DecisionLessonStep.AdmissionStopped,recipe:closedRecipe);return;}
   if(closedShown&&!s.ClosedRecipes.Contains(closedRecipe))
   {if(View?.Step==DecisionLessonStep.AdmissionStopped||View?.Step==DecisionLessonStep.ReopenReady)View=null;reopenShown=true;}
   if(!stockShown&&!closedShown&&game.DemandOutlook?.IsFinishing!=true)
   {
    var low=game.Decisions?.Admissions.Where(a=>a.AvailablePortions<=1&&a.Accepted>0&&!s.ClosedRecipes.Contains(a.RecipeId)).OrderBy(a=>a.AvailablePortions).ThenBy(a=>a.RecipeId,StringComparer.Ordinal).FirstOrDefault();
    if(low!=null){intro=3;stockShown=true;waveShown=true;Show(DecisionLessonStep.AdmissionHint,recipe:low.RecipeId);return;}
   }
   if(intro==2)return;
   if(View!=null)
   {if((View.Step==DecisionLessonStep.PaymentRisk)&&!active.Any(o=>o.Id==View.OrderId)){View=null;}else return;}
   if(closedShown&&!reopenShown&&s.ClosedRecipes.Contains(closedRecipe)&&(active.Length==0||active.Length<closedQueue&&s.Delivered>closedDelivered))
   {reopenShown=true;Show(DecisionLessonStep.ReopenReady,recipe:closedRecipe);return;}
   if(!waveShown&&game.DemandOutlook?.IsWarning==true)
   {
    waveShown=true;var dish=game.Decisions?.Admissions.OrderBy(a=>a.Payment.HasValue?(double)a.Payment/a.Price:0).ThenByDescending(a=>a.Accepted).ThenBy(a=>a.RecipeId,StringComparer.Ordinal).FirstOrDefault();
    Show(DecisionLessonStep.WaveWarning,recipe:dish?.RecipeId??s.Menu.FirstOrDefault());return;
   }
   if(!riskShown)
   {
    var risk=active.Where(o=>o.AssignedChefId!=null).OrderBy(o=>o.DeadlineTick).FirstOrDefault(o=>s.Tick>o.DeadlineTick||game.Decisions?.Orders.Any(e=>e.OrderId==o.Id&&e.SlackTicks<0)==true);
    if(risk!=null){riskShown=true;orderId=risk.Id;Show(DecisionLessonStep.PaymentRisk,orderId);return;}
   }
   if(riskShown&&orderId>0)
   {
    var delivered=s.Orders.FirstOrDefault(o=>o.Id==orderId&&o.Status==OrderStatus.Delivered&&o.CompletedTick>o.DeadlineTick);
    if(delivered!=null){orderId=0;Show(DecisionLessonStep.PaymentDelivered,delivered.Id);}
   }
  }
 }
}
