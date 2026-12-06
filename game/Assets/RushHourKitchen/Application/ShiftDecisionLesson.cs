using System.Linq;
using RHK.Application.Contracts;
using RHK.Orders.Contracts;
namespace RHK.Application
{
 /// <summary>Coaches real commands in shift one. Never generates orders or changes priority/admission itself.</summary>
 public sealed class ShiftDecisionLesson
 {
  int phase,continueTick,closedTick,declinedAtClose;long orderId;string recipe;
  public bool NeedsPause=>phase==1||phase==2||phase==4||phase==6||phase==7;
  public DecisionLessonView View {get;private set;}
  public void Skip(){phase=8;View=null;}
  public bool Continue()
  {
   if(phase==2){phase=3;continueTick=lastTick;View=null;return true;}
   if(phase==7){Skip();return true;}return false;
  }
  int lastTick;
  public void Observe(GameSnapshot game)
  {
   var s=game.Shift;lastTick=s.Tick;if(s.Phase!=ShiftPhase.Running){View=null;return;}
   if(phase==0)
   {
    var active=s.Orders.Where(o=>o.Status==OrderStatus.Active).ToArray();
    if(active.Length>=2&&s.PriorityOrderId!=0&&active.Any(o=>o.Id==s.PriorityOrderId)){orderId=s.PriorityOrderId;phase=2;}
    else if(active.Length>=2){var target=active.Where(o=>o.Id!=s.PriorityOrderId).Join(game.Decisions?.Orders??System.Array.Empty<OrderDecisionEstimate>(),o=>o.Id,e=>e.OrderId,(o,e)=>new{o,e}).Where(x=>x.e.SlackTicks.HasValue&&x.e.SlackTicks>=0).OrderBy(x=>x.e.SlackTicks).ThenBy(x=>x.o.Id).FirstOrDefault();if(target!=null){orderId=target.o.Id;phase=1;}}
   }
   if(phase==1&&s.PriorityOrderId==orderId)phase=2;
   if(phase==2&&s.PriorityOrderId!=orderId)phase=1;
   if(phase==3&&s.Tick>=continueTick+50)
   {
    recipe=s.Orders.Where(o=>o.Status==OrderStatus.Active&&!s.ClosedRecipes.Contains(o.RecipeId)).GroupBy(o=>o.RecipeId).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key,System.StringComparer.Ordinal).Select(g=>g.Key).FirstOrDefault();
    if(recipe!=null)phase=4;
    else if(s.ClosedRecipes.Count>0){recipe=s.ClosedRecipes.First();phase=6;}
   }
   if(phase==4&&s.ClosedRecipes.Contains(recipe)){phase=5;closedTick=s.Tick;declinedAtClose=s.StopListDeclined;}
   if(phase==5){if(!s.ClosedRecipes.Contains(recipe))phase=7;else if(s.Tick>=closedTick+30)phase=6;}
   if(phase==6&&!s.ClosedRecipes.Contains(recipe))phase=7;
   View=phase==1?new DecisionLessonView(DecisionLessonStep.Priority,orderId):phase==2?new DecisionLessonView(DecisionLessonStep.PriorityApplied,orderId):phase==4?new DecisionLessonView(DecisionLessonStep.StopAdmission,recipeId:recipe):phase==5?new DecisionLessonView(DecisionLessonStep.WatchingQueue,recipeId:recipe,declined:s.StopListDeclined-declinedAtClose):phase==6?new DecisionLessonView(DecisionLessonStep.ReopenAdmission,recipeId:recipe,declined:s.StopListDeclined-declinedAtClose):phase==7?new DecisionLessonView(DecisionLessonStep.Complete,recipeId:recipe):null;
  }
 }
}
