using RHK.Application;
using RHK.Application.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Kitchen.Contracts;
using RHK.ShiftDecisions;
namespace RHK.DecisionStudy;
public sealed class LegacyReactive
{
 private enum ObservedBias {Balanced,Hot,Cold}
 public readonly string Name;
 public readonly List<object> Commands=new();
 private readonly bool priority,stop;
 public LegacyReactive(string name,bool priority=true,bool stop=true){Name=name;this.priority=priority;this.stop=stop;}
 public void Step(ShiftSimulation sim,InputCase input)=>Evaluate(sim.Snapshot,input.shift,(kind,target,flag)=>sim.Execute(new ShiftCommand(sim.Snapshot.AttemptId,sim.ReplayTrace.Last().Command.Sequence+1,kind,target,flag)));
 public void Step(CampaignController controller)=>Evaluate(controller.CurrentSession.Snapshot.Shift,controller.CurrentSession.Snapshot.Campaign.ShiftNumber,(kind,target,flag)=>controller.ExecuteAsync(new GameAction(kind==ShiftCommandKind.TogglePriority?GameActionKind.TogglePriority:GameActionKind.SetRecipeClosed,target,flag:flag),System.Threading.CancellationToken.None).GetAwaiter().GetResult());
 private void Evaluate(ShiftSnapshot s,int shift,Func<ShiftCommandKind,string,bool,CommandResult> send)
 {
   if(Name=="none"||s.Tick%50!=0)return;
   void Send(ShiftCommandKind kind,string target,bool flag=false){var result=send(kind,target,flag);if(!result.Succeeded)throw new InvalidOperationException(result.Failure.ToString());Commands.Add(new{tick=s.Tick,kind=kind.ToString(),target,flag,beforeState=s.ToCanonicalString()});}
   var active=s.Orders.Where(o=>o.Status==OrderStatus.Active).ToArray();
   if(Name=="close-hot")
   {foreach(var id in s.Menu.Where(id=>PlanningRecipes.All.Single(r=>r.Id==id).Steps.Any(x=>x.Station==StationKind.Stove)&&!s.ClosedRecipes.Contains(id)))Send(ShiftCommandKind.SetRecipeClosed,id,true);return;}
   OrderSnapshot chosen=null;
   if(Name=="earliest")chosen=active.OrderBy(o=>o.DeadlineTick).ThenBy(o=>o.Id).FirstOrDefault();
   else if(Name=="reactive")
   {
     if(!s.Menu.Any(id=>PlanningRecipes.All.Single(r=>r.Id==id).Steps.Any(step=>step.Station==StationKind.Stove)))return;
     bool Viable(OrderSnapshot o)
     {
#if !BASELINE
       return o.WaitReason!=OrderWaitReason.Deadline&&o.WaitReason!=OrderWaitReason.Unavailable;
#else
       var recipe=PlanningRecipes.All.Single(r=>r.Id==o.RecipeId);return o.DeadlineTick-s.Tick>=5+recipe.Steps.Skip(Math.Max(0,o.Stage)).Sum(step=>step.BaseTicks)*4/5;
#endif
     }
     var viable=active.Where(Viable).ToArray();
     var first=viable.OrderBy(o=>o.DeadlineTick).ThenBy(o=>o.Id).FirstOrDefault();
     int Remaining(OrderSnapshot o)=>PlanningRecipes.All.Single(r=>r.Id==o.RecipeId).Steps.Skip(Math.Max(0,o.Stage)).Sum(step=>step.BaseTicks)+(o.Stage<0?10:0)+5;
     var shortOrder=viable.Where(o=>!s.Tasks.Any(t=>t.OrderId==o.Id)).OrderBy(Remaining).ThenBy(o=>o.DeadlineTick).ThenBy(o=>o.Id).FirstOrDefault();
     chosen=s.PriorityOrderId==0&&shortOrder!=null&&first!=null&&shortOrder.Id!=first.Id&&Remaining(first)-Remaining(shortOrder)>=80?shortOrder:null;
     bool warning=false,admitting=true,breather=false;ObservedBias bias=ObservedBias.Balanced;int observedMissed=0;
#if !BASELINE
     var outlook=shift>0?CampaignScenarios.Outlook(shift,s.Seed,s.Menu,s.Tick):null;warning=outlook?.IsWarning==true;bias=outlook==null?ObservedBias.Balanced:(ObservedBias)(int)(warning?outlook.NextBias:outlook.Bias);admitting=outlook==null||s.Tick<outlook.LastArrivalTick;breather=outlook!=null&&!outlook.IsBurst&&!outlook.IsWarning&&!outlook.IsFinishing&&outlook.FromTick>0;observedMissed=s.Missed;
#endif
     int slack=s.PotentialDemand-s.Goal-s.Lost-observedMissed-(active.Length-viable.Length);
     if(stop&&admitting&&!breather&&slack>1&&(viable.Length>=4||(warning&&viable.Length>=3)))
     {
       var bottleneck=s.Stations.Where(st=>st.Kind==StationKind.Stove||st.Kind==StationKind.Prep).Select(st=>new{st.Kind,n=viable.Count(o=>o.Stage<PlanningRecipes.All.Single(r=>r.Id==o.RecipeId).Steps.Count&&PlanningRecipes.All.Single(r=>r.Id==o.RecipeId).Steps.Skip(Math.Max(0,o.Stage)).Any(step=>step.Station==st.Kind))}).OrderByDescending(x=>x.n).FirstOrDefault();
       if(bottleneck!=null&&bottleneck.n>=3)
       {
          var close=s.Menu.Select(id=>PlanningRecipes.All.Single(r=>r.Id==id)).Where(r=>r.Steps.Any(step=>step.Station==bottleneck.Kind)&&(bias==ObservedBias.Balanced||r.Steps.Any(step=>step.Station==StationKind.Stove)==(bias==ObservedBias.Hot))).OrderBy(r=>s.Delivered<s.Goal?-r.Steps.Sum(step=>step.BaseTicks):(double)(r.Price-r.Ingredients.Sum(i=>i.Quantity*RHK.Economy.EconomyRules.Prices[i.IngredientId]))/r.Steps.Where(step=>step.Station==bottleneck.Kind).Sum(step=>step.BaseTicks)).ThenBy(r=>r.Id).FirstOrDefault();
          if(close!=null&&s.ClosedRecipes.Count==0)Send(ShiftCommandKind.SetRecipeClosed,close.Id,true);
       }
     }
     if(stop&&(viable.Length<=1||slack<=1||breather))foreach(var id in s.ClosedRecipes)Send(ShiftCommandKind.SetRecipeClosed,id,false);
   }
   if(priority&&chosen!=null&&chosen.Id!=s.PriorityOrderId)Send(ShiftCommandKind.TogglePriority,chosen.Id.ToString());
 }
}
