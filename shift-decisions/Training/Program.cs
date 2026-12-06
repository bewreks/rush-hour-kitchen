using System.Text.Json;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.ShiftDecisions;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
Directory.CreateDirectory("outputs/TRAINING-IMPACT-QA");
ShiftSimulation Start(InputCase input){var sim=new ShiftSimulation(input.Setup());var buy=sim.Execute(new ShiftCommand(1,1,ShiftCommandKind.ConfirmPurchase,cart:input.cart.Select(s=>new StockItem(s.zone,s.ingredient,s.quantity))));if(!sim.Execute(new ShiftCommand(1,2,ShiftCommandKind.Start)).Succeeded)throw new Exception("start "+buy.Failure);return sim;}
 var rows=new List<object>();
 foreach(var file in Directory.GetFiles("outputs/SHIFT-DECISIONS-QA/inputs","official-shift-1-s1-*.json").OrderBy(x=>x))
 {
  var input=JsonSerializer.Deserialize<InputCase>(File.ReadAllText(file),DataJson.Options);input.demand=FirstShiftDemand.Generate(input.menu).Select(d=>new DemandInput(d.Id,d.AtTick,d.RecipeId,d.ServingTargetId)).ToArray();input.cart=input.demand.SelectMany(d=>PlanningRecipes.All.Single(r=>r.Id==d.recipe).Ingredients.Select(i=>new StockInput("kitchen",i.IngredientId,i.Quantity))).GroupBy(s=>s.ingredient).Select(g=>new StockInput("kitchen",g.Key,g.Sum(s=>s.quantity))).ToArray();
  var actions=new List<(int tick,ShiftCommandKind kind,string target,bool flag)>();using(var sim=Start(input))
  {
   var lesson=new ShiftDecisionLesson();var estimator=new ShiftDecisionEstimator(input.Layout(),PlanningRecipes.All);long sequence=3;
   while(sim.CanAdvance)
   {
    var snapshot=sim.Snapshot;var game=new GameSnapshot(GamePage.Service,snapshot,decisions:estimator.Estimate(snapshot));lesson.Observe(game,id=>estimator.Estimate(snapshot,id));var view=lesson.View;
    if(view!=null){ShiftCommandKind? kind=null;string target=null;bool flag=false;
     if(view.Step==DecisionLessonStep.Priority){kind=ShiftCommandKind.TogglePriority;target=view.OrderId.ToString();}
     if(view.Step==DecisionLessonStep.StopAdmission||view.Step==DecisionLessonStep.ReopenAdmission){kind=ShiftCommandKind.SetRecipeClosed;target=view.RecipeId;flag=view.Step==DecisionLessonStep.StopAdmission;}
     if(kind.HasValue){actions.Add((snapshot.Tick,kind.Value,target,flag));if(!sim.Execute(new ShiftCommand(1,sequence++,kind.Value,target,flag)).Succeeded)throw new Exception("command");}
     if(view.Step==DecisionLessonStep.PriorityApplied||view.Step==DecisionLessonStep.Complete)lesson.Continue();
    }
    sim.Step();
   }
  }
  var branches=new List<(string name,ShiftSnapshot snapshot,long area)>();
  foreach(string name in new[]{"none","priority","stop","both"})
  {
   using var sim=Start(input);long sequence=3,area=0;while(sim.CanAdvance){foreach(var a in actions.Where(a=>a.tick==sim.Snapshot.Tick&&(name=="both"||name=="priority"&&a.kind==ShiftCommandKind.TogglePriority||name=="stop"&&a.kind==ShiftCommandKind.SetRecipeClosed)))sim.Execute(new ShiftCommand(1,sequence++,a.kind,a.target,a.flag));if(sim.Snapshot.Tick>=900&&sim.Snapshot.Tick<1400)area+=sim.Snapshot.Orders.Count(o=>o.Status==OrderStatus.Active);sim.Step();}branches.Add((name,sim.Snapshot,area));
  }
  long targetId=actions.FirstOrDefault(a=>a.kind==ShiftCommandKind.TogglePriority).target is string targetString?long.Parse(targetString):0;var row=new{input=input.id,inputHash=input.Fingerprint(),actions=actions.Select(a=>new{a.tick,kind=a.kind.ToString(),a.target,a.flag}),target=targetId,branches=branches.Select(b=>new{b.name,b.snapshot.Delivered,b.snapshot.Lost,b.snapshot.StopListDeclined,b.snapshot.Money,queueArea=b.area,targetStatus=b.snapshot.Orders.FirstOrDefault(o=>o.Id==targetId)?.Status.ToString(),orders=b.snapshot.Orders.Select(o=>new{o.Id,o.RecipeId,status=o.Status.ToString(),o.CompletedTick,o.DeadlineTick})})};rows.Add(row);Console.WriteLine(input.id+" :: "+string.Join(" / ",branches.Select(b=>b.name+":"+b.snapshot.Delivered+" served,"+b.snapshot.StopListDeclined+" refused")));
 }
 File.WriteAllText("outputs/TRAINING-IMPACT-QA/course-study.json",DataJson.Write(rows));
