using RHK.Application;
using RHK.Application.Contracts;
using RHK.ShiftDecisions;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Economy;
namespace RHK.DecisionStudy;
// Diagnostic controller. Replays ONLY elapsed demand; no forecast uses a future request.
// This exact queue model is a research ceiling, not a cheap player heuristic or runtime AI.
public sealed class QueueModelPolicy
{
 readonly bool priorities,stops;
 public readonly List<object> Commands=new();
 public int Projections,VerifiedForks;
 public QueueModelPolicy(bool priorities,bool stops){this.priorities=priorities;this.stops=stops;}
 static string PresentKey(ShiftSnapshot s){var lines=s.ToCanonicalString().Split('\n');var head=lines[0].Split('|');head[11]="<elapsed-demand-only>";lines[0]=string.Join('|',head);return string.Join('\n',lines);}
 sealed record Outcome(int Delivered,int Contribution,bool ProbeDelivered);
 Outcome Project(ShiftSimulation live,InputCase input,long? priority=null,string probe=null,string hatch=null)
 {
  var current=live.Snapshot;var observed=input.Clone();observed.demand=observed.demand.Where(d=>d.tick<=current.Tick).ToArray();
  const long probeId=1000000;
  if(probe!=null)observed.demand=observed.demand.Append(new DemandInput(probeId,current.Tick+1,probe,hatch)).ToArray();
  using var fork=new ShiftSimulation(observed.Setup());var history=live.ReplayTrace;int index=0;
  for(int tick=0;tick<=current.Tick;tick++)
  {
   while(index<history.Count&&history[index].Tick==tick){var record=history[index++];var result=fork.Execute(record.Command);if(result.Failure!=record.Result.Failure)throw new Exception("Replay command diverged");}
   if(tick<current.Tick&&!fork.Step())throw new Exception("Replay clock failed");
  }
  if(PresentKey(current)!=PresentKey(fork.Snapshot))throw new Exception("Elapsed-only fork differs from real current state");VerifiedForks++;
  long seq=history.Last().Command.Sequence+1;
  void Send(ShiftCommandKind kind,string target,bool flag=false){if(!fork.Execute(new ShiftCommand(1,seq++,kind,target,flag)).Succeeded)throw new Exception("Projection command failed");}
  if(priority.HasValue&&priority.Value!=current.PriorityOrderId)Send(ShiftCommandKind.TogglePriority,(priority.Value==0?current.PriorityOrderId:priority.Value).ToString());
  if(probe!=null&&current.ClosedRecipes.Contains(probe))Send(ShiftCommandKind.SetRecipeClosed,probe,false);
  for(int t=0;t<Math.Min(651,2400-current.Tick)&&fork.CanAdvance;t++)fork.Step();
  var final=fork.Snapshot;Projections++;
  if(PresentKey(current)!=PresentKey(live.Snapshot))throw new Exception("Projection mutated live simulation");
  return new Outcome(final.Delivered,final.Revenue-final.Fines-fork.Report.ConsumedIngredientCost,probe!=null&&final.Orders.Any(o=>o.Id==probeId&&o.Status==OrderStatus.Delivered));
 }
 public void Step(ShiftSimulation live,InputCase input)
 {
  var s=live.Snapshot;if(s.Tick%100!=0)return;var active=s.Orders.Where(o=>o.Status==OrderStatus.Active).ToArray();
  if(active.Length<2&&s.PriorityOrderId==0&&s.ClosedRecipes.Count==0)return;
  void Send(ShiftCommandKind kind,string target,bool flag,object forecast)
  {
   var before=live.Snapshot;long seq=live.ReplayTrace.Last().Command.Sequence+1;if(!live.Execute(new ShiftCommand(1,seq,kind,target,flag)).Succeeded)throw new Exception("Decision failed");
   Commands.Add(new{tick=s.Tick,kind=kind.ToString(),target,flag,forecast,beforeState=before.ToCanonicalString()});
  }
  var baseline=Project(live,input);
  if(priorities&&active.Length>=2)
  {
   long selected=s.PriorityOrderId;var best=baseline;
   foreach(long target in active.Where(o=>!s.Tasks.Any(t=>t.OrderId==o.Id)&&o.WaitReason!=OrderWaitReason.Deadline&&o.WaitReason!=OrderWaitReason.Unavailable).Select(o=>o.Id).Prepend(0).Where(id=>id!=s.PriorityOrderId))
   {
    var result=Project(live,input,target);
    if(result.Delivered>best.Delivered||result.Delivered==best.Delivered&&result.Contribution>=best.Contribution+4){selected=target;best=result;}
   }
   if(selected!=s.PriorityOrderId){Send(ShiftCommandKind.TogglePriority,(selected==0?s.PriorityOrderId:selected).ToString(),false,new{baseline,best});baseline=best;}
  }
  if(!stops||s.Tick>=1700)return;
  foreach(string id in s.Menu)
  {
   var recipe=PlanningRecipes.All.Single(r=>r.Id==id);
   if(!recipe.Ingredients.All(i=>s.Stock.Sum(x=>x.IngredientId==i.IngredientId?x.Available:0)>=i.Quantity))continue;
   var probes=s.Stations.Where(st=>st.Kind==StationKind.Hatch).Select(h=>Project(live,input,probe:id,hatch:h.Id)).ToArray();
   bool reject=probes.All(p=>!p.ProbeDelivered||p.Delivered<baseline.Delivered||p.Delivered==baseline.Delivered&&p.Contribution<baseline.Contribution);
   if(reject!=live.Snapshot.ClosedRecipes.Contains(id))Send(ShiftCommandKind.SetRecipeClosed,id,reject,new{baseline,probes});
  }
 }
}
