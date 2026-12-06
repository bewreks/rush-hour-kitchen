using System.Text.Json;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Staff;
using RHK.Staff.Contracts;
using RHK.ShiftDecisions;

static class Research
{
 public const string Source="587a56f6c46218132d6de882a5a932a7f36a1b9d";
 static readonly JsonSerializerOptions Json=new(){IncludeFields=true,WriteIndented=false};
 public record CommandLog(int tick,ShiftCommandKind kind,long order,string chef,int index,bool flag,PauseReason pause,bool success,string reason,string target=null);
 public record Result(string id,string condition,int shift,uint seed,string layout,string pair,int reaction,int window,int delivered,int onTime,int late,int lost,int stopDeclined,int otherDeclined,int fullValue,int revenue,int discount,int consumedCost,int purchase,int fixedCost,int fines,int cashProfit,int operatingProfit,int money,bool passed,int goal50,long assignmentWait,long queueWait,long walk,long work,long idle,long waitStation,long waitChef,double meanService,double notDelivered,int commands,int rejected,int pauseCount,long holdAfterDeadline,string hash,string status="completed");
 static string[] Menu(int n)=>n==5?new[]{"salad","sandwich","cheese-salad"}:n==6?new[]{"salad","sandwich","burger"}:new[]{"salad","burger","soup"};
 public static InputCase Case(int n,uint seed,string[] pair,string arrangement)
 {
  var room=CampaignKitchenConfigurations.CreateLayout(n);var menu=Menu(n);
  var d=new InputCase {id=$"s{n}-seed{seed}-{string.Join("+",pair)}-{arrangement}",scenario="manual-independent",kind="independent-identical-500-snapshot",shift=n,completedShifts=5,goal=ShiftDefinition.Baseline[n-1].Goal,seed=seed,money=500,width=room.Width,height=room.Height,menu=menu,layout=arrangement,
   zones=room.Zones.Select(z=>new ZoneInput(z.Id,new Point(z.Entry.X,z.Entry.Y),z.Cells.Select(c=>new Point(c.X,c.Y)).ToArray())).ToArray(),blocked=room.Blocked.Select(c=>new Point(c.X,c.Y)).ToArray(),
   stations=room.Stations.Select(StationInput.From).Concat(new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly}.Select(k=>new StationInput(k.ToString(),"kitchen",k,0,0,0))).ToArray(),
   crew=pair.Select((id,i)=>new ChefInput(id,"kitchen",2+i,0)).ToArray(),demand=CampaignScenarios.Generate(n,seed,menu).Select(q=>new DemandInput(q.Id,q.AtTick,q.RecipeId,q.ServingTargetId)).ToArray()};
  d.stations=Inputs.Arrangement(d,arrangement).stations;
  d.cart=d.demand.Select(q=>PlanningRecipes.All.Single(r=>r.Id==q.recipe)).Concat(menu.Select(id=>PlanningRecipes.All.Single(r=>r.Id==id))).SelectMany(r=>r.Ingredients).GroupBy(i=>i.IngredientId).Select(g=>new StockInput("kitchen",g.Key,g.Sum(i=>i.Quantity))).ToArray();return d;
 }
 public static ShiftSetup Setup(InputCase d,int window)=>new(1,d.Layout(),d.menu,d.crew.Select(c=>new ChefAssignment(c.id,c.zone,new Cell(c.x,c.y))),new AttemptCheckpoint(d.money,d.initialStock.Select(s=>new StockItem(s.zone,s.ingredient,s.quantity))),d.demand.Select(q=>new DemandRequest(q.id,q.tick,q.recipe,q.target)),d.seed,5,new SimulationRules(lateWindowTicks:window),PlanningRecipes.All,PlanningRecipes.Version,d.goal,d.demand.Length,CampaignScenarios.Version);
 static StockItem[] Cart(InputCase d)=>d.cart.Select(s=>new StockItem(s.zone,s.ingredient,s.quantity)).ToArray();
 static int Work(OrderSnapshot o,ShiftSnapshot s,string chef)
 {
  var r=PlanningRecipes.All.Single(r=>r.Id==o.RecipeId);var c=StaffRoster.All.Single(c=>c.Id==chef);var p=new ChefWorkPolicy();
  return (o.Stage<0?10:0)+r.Steps.Skip(Math.Max(0,o.Stage)).Sum(st=>OperationTiming.WorkTicks(st.BaseTicks,p.DurationTenths(c,st.RequiredSkill,true),false))+5;
 }
 public static List<CommandLog> Decide(ShiftSimulation sim,ShiftSnapshot s,int delay,string tactic,List<CommandLog> journal)
 {
  var newCommands=new List<CommandLog>();
  void Send(ShiftCommandKind k,long id=0,string chef=null,int index=int.MaxValue,PauseReason pause=PauseReason.None,bool flag=false,string target=null){var r=sim.Execute(new ShiftCommand(1,sim.ReplayTrace.Count+1,k,target??id.ToString(),flag,pause,chefId:chef,queueIndex:index));var log=new CommandLog(s.Tick,k,id,chef,index,flag,pause,r.Succeeded,r.Detail??r.Failure.ToString(),target);journal.Add(log);newCommands.Add(log);}
  if(tactic=="stop-list")
  {
   int backlog=s.Orders.Count(o=>o.Status==OrderStatus.Active);
   if(backlog>=4&&!s.ClosedRecipes.Contains("soup"))Send(ShiftCommandKind.SetRecipeClosed,flag:true,target:"soup");
   else if(backlog<=1&&s.ClosedRecipes.Contains("soup"))Send(ShiftCommandKind.SetRecipeClosed,flag:false,target:"soup");
  }
  var pending=s.Orders.Where(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==null&&s.Tick-o.ArrivalTick>=delay).ToArray();if(pending.Length==0)return newCommands;
  bool manual=tactic!="auto-whole";if(manual&&delay==0)Send(ShiftCommandKind.SetPause,pause:PauseReason.Manual,flag:true);
  foreach(var o in pending.OrderBy(o=>tactic=="auto-whole"?o.Id:-PlanningRecipes.All.Single(r=>r.Id==o.RecipeId).Price))
  {
   var current=sim.Snapshot;
   var chef=current.Chefs.Where(c=>c.ZoneId==o.ZoneId&&sim.CanAssign(o.Id,c.Id).Succeeded).OrderBy(c=>current.Orders.Where(q=>q.Status==OrderStatus.Active&&q.AssignedChefId==c.Id).Sum(q=>Work(q,current,c.Id))+(tactic=="auto-whole"?0:Work(o,current,c.Id))+Math.Abs(c.Position.X-2)*5).ThenBy(c=>c.Id,StringComparer.Ordinal).FirstOrDefault();
   if(chef!=null)Send(ShiftCommandKind.AssignOrder,o.Id,chef.Id);
  }
  if(manual)
  {
   foreach(var chef in s.Chefs)
   {
    var current=sim.Snapshot;var waiting=current.Orders.Where(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==chef.Id&&o.StartedTick<0).OrderByDescending(o=>(double)PlanningRecipes.All.Single(r=>r.Id==o.RecipeId).Price/Work(o,current,chef.Id)).ThenBy(o=>o.Id).ToArray();
    int offset=current.Orders.Any(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==chef.Id&&o.StartedTick>=0)?1:0;
    for(int i=0;i<waiting.Length;i++)if(sim.Snapshot.Orders.Single(o=>o.Id==waiting[i].Id).QueueIndex!=offset+i)Send(ShiftCommandKind.ReorderOrder,waiting[i].Id,index:offset+i);
   }
  }
  if(manual&&delay==0)Send(ShiftCommandKind.Resume);return newCommands;
 }
 static Result Summarize(InputCase d,string condition,int delay,int window,ShiftSnapshot s,ShiftReport report,List<CommandLog> commands)
 {
  var delivered=s.Orders.Where(o=>o.Status==OrderStatus.Delivered).ToArray();
  long assign=0,queue=0,hold=0;
  foreach(var o in s.Orders){var first=commands.FirstOrDefault(c=>c.success&&c.order==o.Id&&c.kind==ShiftCommandKind.AssignOrder);int start=o.StartedTick>=0?o.StartedTick:o.CompletedTick;if(first!=null){assign+=first.tick-o.ArrivalTick;queue+=Math.Max(0,start-first.tick);}else assign+=Math.Max(0,o.CompletedTick-o.ArrivalTick);if(o.StartedTick>=0&&o.CompletedTick>o.DeadlineTick)hold+=o.CompletedTick-Math.Max(o.DeadlineTick,o.StartedTick);}
  return new Result(d.id,condition,d.shift,d.seed,d.layout,string.Join("+",d.crew.Select(c=>c.id)),delay,window,s.Delivered,delivered.Count(o=>o.CompletedTick<=o.DeadlineTick),delivered.Count(o=>o.CompletedTick>o.DeadlineTick),s.Lost,s.StopListDeclined,s.OtherMissed,delivered.Sum(o=>PlanningRecipes.All.Single(r=>r.Id==o.RecipeId).Price),s.Revenue,window==0?0:s.LateDiscount,report.ConsumedIngredientCost,s.PurchaseCost,s.FixedCosts,s.Fines,report.NetCashFlow,s.Revenue-report.ConsumedIngredientCost-s.FixedCosts-s.Fines,s.Money,s.GoalReached,delivered.Count(o=>o.CompletedTick<=o.DeadlineTick||o.Paid>0&&(long)o.Paid*2>=o.FullPrice),assign,queue,s.MovementPersonTicks,s.WorkingPersonTicks,2L*2400-s.MovementPersonTicks-s.WorkingPersonTicks,s.OrderDelays.Sum(x=>x.WaitingStationTicks),s.OrderDelays.Sum(x=>x.WaitingChefTicks),delivered.Length==0?0:delivered.Average(o=>o.CompletedTick-o.ArrivalTick)/10,1-(double)s.Delivered/s.PotentialDemand,commands.Count(c=>c.kind==ShiftCommandKind.AssignOrder||c.kind==ShiftCommandKind.ReturnOrder||c.kind==ShiftCommandKind.ReorderOrder),commands.Count(c=>!c.success),commands.Count(c=>c.kind==ShiftCommandKind.SetPause),hold,DataJson.Hash(s.ToCanonicalString()));
 }
 public static (Result result,List<CommandLog> log) Run(InputCase d,string condition,int window=0,int delay=0,List<CommandLog> replay=null,string folder=null)
 {
  using var sim=new ShiftSimulation(Setup(d,window));var purchase=sim.Execute(new ShiftCommand(1,1,ShiftCommandKind.ConfirmPurchase,cart:Cart(d)));if(!purchase.Succeeded)throw new Exception("purchase "+d.id);
  var start=sim.Execute(new ShiftCommand(1,2,ShiftCommandKind.Start));if(!start.Succeeded)throw new Exception("start "+d.id+" "+start.Failure+" "+string.Join(";",sim.ValidatePreparation().Select(x=>x.EntityId)));
  var journal=new List<CommandLog>();int cursor=0;
  for(int tick=0;tick<2400;tick++)
  {
   if(replay!=null){while(cursor<replay.Count&&replay[cursor].tick==tick){var c=replay[cursor++];var q=sim.Execute(new ShiftCommand(1,sim.ReplayTrace.Count+1,c.kind,c.target??c.order.ToString(),c.flag,c.pause,chefId:c.chef,queueIndex:c.index));journal.Add(c with {success=q.Succeeded,reason=q.Detail??q.Failure.ToString()});}}
   else if(tick%(delay==0?1:10)==0)Decide(sim,sim.Snapshot,delay,condition,journal);
   if(!sim.Step())throw new Exception("step paused "+tick);
  }
  var s=sim.Snapshot;var result=Summarize(d,condition,delay,window,s,sim.Report,journal);
  if(folder!=null){var stem=d.id+"-"+condition+"-L"+window+"-r"+delay;File.WriteAllText(Path.Combine(folder,stem+".json"),JsonSerializer.Serialize(new{source=Source,balance="manual-symmetric-v1",model="manual-whole-order-v1",rounding="floor-integer-unit",termination="min(deadline+L,close), serve-first",goal="on-time-only",input=d,commands=journal,result,snapshot=s},Json));}
  return(result,journal);
 }
 public static Result Control(InputCase d,bool legacy)
 {
  using var sim=new StageControlSimulation(Setup(d,0),legacy?new LegacyChefWorkPolicy():new ChefWorkPolicy());
  sim.Execute(new ShiftCommand(1,1,ShiftCommandKind.ConfirmPurchase,cart:Cart(d)));var started=sim.Execute(new ShiftCommand(1,2,ShiftCommandKind.Start));if(!started.Succeeded)return Summarize(d,legacy?"A-original-stages":"B-symmetric-stages",0,0,sim.Snapshot,sim.Report,new()) with{status="INVALID_START:"+started.Failure};
  while(sim.Step()){}return Summarize(d,legacy?"A-original-stages":"B-symmetric-stages",0,0,sim.Snapshot,sim.Report,new());
 }
 public static void VerifyEvidence(string folder)
 {
  var all=Directory.GetFiles(Path.Combine(folder,"raw"),"*.json").OrderBy(x=>x,StringComparer.Ordinal).ToArray();var checks=new List<object>();
  foreach(var path in all.Take(12).Concat(all.Skip(Math.Max(0,all.Length-12))))
  {
   using var json=JsonDocument.Parse(File.ReadAllText(path));var root=json.RootElement;
   var input=JsonSerializer.Deserialize<InputCase>(root.GetProperty("input").GetRawText(),Json);
   var expected=JsonSerializer.Deserialize<Result>(root.GetProperty("result").GetRawText(),Json);
   var log=JsonSerializer.Deserialize<List<CommandLog>>(root.GetProperty("commands").GetRawText(),Json);
   var actual=Run(input,expected.condition,expected.window,expected.reaction,replay:log).result;
   bool same=actual.hash==expected.hash;checks.Add(new{file=Path.GetFileName(path),passed=same,expected=expected.hash,actual=actual.hash});if(!same)throw new Exception("Evidence diverged: "+path);
  }
  File.WriteAllText(Path.Combine(folder,"deterministic-replay.json"),JsonSerializer.Serialize(checks,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("Exact evidence replays "+checks.Count);
 }
 public static void SideStudy(string folder)
 {
  var raw=Path.Combine(folder,"side");Directory.CreateDirectory(raw);var results=new List<Result>();
  foreach(int n in new[]{2,3,4,6})foreach(uint seed in new uint[]{1,17,101})foreach(var arrangement in new[]{"compact","dispersed"})
  {
   var input=Case(n,seed,new[]{"anya","timur"},arrangement);
   var normal=Run(input,"D-manual-pause",folder:raw);results.Add(normal.result);
   results.Add(Run(input,"no-reorder",replay:normal.log.Where(c=>c.kind!=ShiftCommandKind.ReorderOrder).ToList(),folder:raw).result);
   var stop=Run(input,"stop-list",folder:raw);results.Add(stop.result);
   results.Add(Run(input,"stop-fixed-linear",400,replay:stop.log,folder:raw).result);
  }
  File.WriteAllText(Path.Combine(folder,"side.json"),JsonSerializer.Serialize(results,Json));
 }
 public static void RunStudy(string folder,bool quick=false)
 {
  var raw=Path.Combine(folder,"raw");Directory.CreateDirectory(raw);var watch=System.Diagnostics.Stopwatch.StartNew();var results=new List<Result>();var seeds=quick?new uint[]{1}:new uint[]{1,17,101};var pairs=Inputs.Pairs();var representative=new[]{new[]{"anya","timur"},new[]{"anya","sonya"},new[]{"timur","sonya"},new[]{"sonya","lev"},new[]{"anya","misha"},new[]{"timur","vera"}};
  int count=0;
  foreach(int n in quick?new[]{2}:new[]{2,1,3,4,5,6})foreach(var seed in seeds)foreach(var arrangement in new[]{"compact","dispersed"})foreach(var pair in n==2?pairs:n==1?new[]{new[]{"anya","timur"}}:representative)
  {
   var d=Case(n,seed,pair,arrangement);var baseline=Run(d,"D-manual-pause",folder:raw);results.Add(baseline.result);
   foreach(int window in new[]{200,400,600})results.Add(Run(d,"fixed-replay",window,replay:baseline.log,folder:raw).result);
   if(n==2){results.Add(Control(d,true));results.Add(Control(d,false));results.Add(Run(d,"auto-whole",folder:raw).result);foreach(int delay in new[]{10,30,50})results.Add(Run(d,"E-real-time",delay:delay,folder:raw).result);results.Add(Run(d,"adaptive-linear",400,folder:raw).result);}
   if(++count%5==0){File.WriteAllText(Path.Combine(folder,"summary.json"),JsonSerializer.Serialize(results,Json));Console.WriteLine($"Cases {count}; runs {results.Count}; seconds {watch.Elapsed.TotalSeconds:F1}");}
  }
  File.WriteAllText(Path.Combine(folder,"summary.json"),JsonSerializer.Serialize(results,Json));
 }
}
