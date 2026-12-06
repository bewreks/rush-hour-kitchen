using System;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Orders.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Orders;
namespace RHK.Application
{
 public sealed class ShiftDecisionLesson
 {
  int phase,declinedAtClose,queueBefore,deliveredAtClose,workBefore;long orderId;string recipe;int? beforeSlack,afterSlack;
  public bool NeedsPause=>phase==1||phase==3||phase==5||phase==7||phase==8;
  public DecisionLessonView View {get;private set;}
  public void Skip(){phase=9;View=null;}
  public bool Continue(){if(phase==3){phase=4;View=null;return true;}if(phase==8){Skip();return true;}return false;}
  static int Value(ShiftSnapshot s,DecisionForecast f)=>f.Orders.Where(e=>e.SlackTicks>=0).Sum(e=>PlanningRecipes.All.Single(r=>r.Id==s.Orders.Single(o=>o.Id==e.OrderId).RecipeId).Price);
  public void Observe(GameSnapshot game,Func<long,DecisionForecast> preview=null)
  {
   var s=game.Shift;var active=s.Orders.Where(o=>o.Status==OrderStatus.Active).ToArray();if(s.Phase!=ShiftPhase.Running){View=null;return;}
   if(phase==0&&s.Tick>=300&&s.Tick<800&&preview!=null)
   {
    foreach(var risk in (game.Decisions?.Orders??Array.Empty<OrderDecisionEstimate>()).Where(e=>e.Risk==DecisionRisk.AtRisk&&e.SlackTicks<0).OrderBy(e=>e.SlackTicks).ThenBy(e=>e.OrderId))
    {var forecast=preview(risk.OrderId);var changed=forecast.Orders.FirstOrDefault(e=>e.OrderId==risk.OrderId);if(changed?.SlackTicks>=20&&(forecast.Orders.Count(e=>e.SlackTicks>=0)>game.Decisions.Orders.Count(e=>e.SlackTicks>=0)||Value(s,forecast)>Value(s,game.Decisions))){orderId=risk.OrderId;beforeSlack=risk.SlackTicks;afterSlack=changed.SlackTicks;phase=s.PriorityOrderId==orderId?2:1;break;}}
   }
   if(phase==0&&s.Tick>=800)phase=4;
   if(phase==1&&s.PriorityOrderId==orderId)phase=2;
   if(phase==2)
   {
    var order=s.Orders.FirstOrDefault(o=>o.Id==orderId);
    if(order?.Status==OrderStatus.Delivered){afterSlack=order.DeadlineTick-order.CompletedTick;phase=3;}
    else if(order==null||order.Status==OrderStatus.Lost){phase=0;orderId=0;}
   }
   if(phase==4&&s.Tick>=900&&s.Tick<964)
   {
    int work=game.Decisions?.Workloads.Where(w=>w.Kind==StationKind.Stove).Sum(w=>w.WorkTicks)??0;
    if(active.Count(o=>o.RecipeId=="soup")>=2&&work>=200&&!s.ClosedRecipes.Contains("soup")){recipe="soup";phase=5;}
   }
   if(phase==5&&s.ClosedRecipes.Contains(recipe)){phase=6;queueBefore=active.Length;declinedAtClose=s.StopListDeclined;deliveredAtClose=s.Delivered;workBefore=game.Decisions?.Workloads.Sum(w=>w.WorkTicks)??0;}
   if(phase==6)
   {
    int work=game.Decisions?.Workloads.Sum(w=>w.WorkTicks)??workBefore;
    if(!s.ClosedRecipes.Contains(recipe)){phase=4;}
    else if(s.StopListDeclined>declinedAtClose&&s.Delivered>deliveredAtClose&&active.Length<queueBefore&&work<=workBefore-50)phase=7;
   }
   if(phase==7&&!s.ClosedRecipes.Contains(recipe))phase=8;
   var step=phase==1?DecisionLessonStep.Priority:phase==2?DecisionLessonStep.PriorityInFlight:phase==3?DecisionLessonStep.PriorityApplied:phase==5?DecisionLessonStep.StopAdmission:phase==6?DecisionLessonStep.WatchingQueue:phase==7?DecisionLessonStep.ReopenAdmission:DecisionLessonStep.Complete;
   View=phase==0||phase==4||phase==9?null:new DecisionLessonView(step,orderId,recipe,Math.Max(0,s.StopListDeclined-declinedAtClose),queueBefore,active.Length,beforeSlack,afterSlack);
  }
 }
}
