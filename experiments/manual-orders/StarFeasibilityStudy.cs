using System.Text.Json;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy;
using RHK.Economy.Contracts;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Staff;
using RHK.Staff.Contracts;
using RHK.ShiftDecisions;

// Offline audit only: compiles the unchanged runtime sources. Never edits player saves.
static class StarFeasibilityStudy
{
 static readonly JsonSerializerOptions Json=new(){IncludeFields=true,WriteIndented=true};
 public record ActionRow(int tick,ShiftCommandKind kind,string target,string chef,int index,bool flag);
 public record Outcome(int shift,int stars,int onTime,int demand,int delivered,int afterHours,int lost,int declined,int money,int purchase,double meanSeconds,bool goal,string hash,OrderSnapshot[] orders,ActionRow[] commands);
 static CampaignSave PrepareFirst()
 {
  var save=CampaignRules.NewCampaign("three-star-audit");
  foreach(var kind in EquipmentRules.Kinds)
  {
   using var session=new PlayableSession(save,GamePage.Kitchen);
   var r=EquipmentRules.Apply(save,session.Snapshot,new GameAction(GameActionKind.BuyEquipment,value:(int)kind),1,save.Plan);
   if(!r.Succeeded)throw new Exception("First buy: "+r.Detail);
   var item=save.Checkpoint.Equipment.Last();var p=TutorialKitchen.Slots(item.Id,kind)[0];
   using var deployed=new PlayableSession(save,GamePage.Kitchen);
   r=EquipmentRules.Apply(save,deployed.Snapshot,new GameAction(GameActionKind.DeployEquipment,item.Id,p.Rotation,anchor:p.Anchor),1,save.Plan);
   if(!r.Succeeded)throw new Exception("First deploy: "+r.Detail);
  }
  return Stock(save);
 }
 internal static CampaignSave Stock(CampaignSave save)
 {
  using var session=new PlayableSession(save,GamePage.Shopping);
  var r=session.Execute(new GameAction(GameActionKind.ForecastCart));if(!r.Succeeded)throw new Exception("Cart: "+r.Detail);
  save.Plan=session.ExportPlan();return save;
 }
 internal static ShiftSetup Setup(CampaignSave save)
 {
  int n=save.ShiftNumber;var plan=save.Plan;
  return new ShiftSetup(save.AttemptId,CampaignKitchenConfigurations.CreateLayout(n,plan.Stations.Select(CampaignKitchenConfigurations.FromSave)),plan.Menu,
   plan.Crew.Select(c=>new ChefAssignment(c.ChefId,c.ZoneId,new Cell(c.X,c.Y))),new AttemptCheckpoint(save.Checkpoint.Money,save.Checkpoint.Stock.Select(s=>new StockItem(s.ZoneId,s.IngredientId,s.Quantity)),(UpgradeFlags)save.Checkpoint.Upgrades),
   CampaignScenarios.Generate(n,save.Seed,plan.Menu),save.Seed,save.CompletedResults.Length,ShiftDemandProfiles.Rules(n),PlanningRecipes.All,PlanningRecipes.Version,ShiftDefinition.Baseline[n-1].Goal,ShiftDefinition.Baseline[n-1].DemandCount,ShiftDemandProfiles.Version);
 }
 static (Outcome outcome,CampaignSave result) Play(CampaignSave save,int[] owners,int[] priorities=null)
 {
  using var sim=new ShiftSimulation(Setup(save));var log=new List<ActionRow>();
  void Send(ShiftCommandKind kind,string target=null,string chef=null,int index=int.MaxValue,bool flag=false,IEnumerable<StockItem> cart=null)
  {var r=sim.Execute(new ShiftCommand(save.AttemptId,sim.ReplayTrace.Count+1,kind,target,flag,chefId:chef,queueIndex:index,cart:cart));if(!r.Succeeded)throw new Exception(kind+":"+r.Failure+":"+r.Detail);log.Add(new(sim.Snapshot.Tick,kind,target,chef,index,flag));}
  Send(ShiftCommandKind.ConfirmPurchase,cart:save.Plan.Cart.Select(i=>new StockItem(i.ZoneId,i.IngredientId,i.Quantity)));Send(ShiftCommandKind.Start);
  int seen=0;
  while(sim.Snapshot.Phase!=ShiftPhase.Closed)
  {
   var s=sim.Snapshot;
   if(s.Orders.Count!=seen)
   {
    seen=s.Orders.Count;
    foreach(var o in s.Orders.Where(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==null))
    {int index=(int)o.Id-1;int who=owners[index];if(who<2)Send(ShiftCommandKind.AssignOrder,o.Id.ToString(),save.Plan.Crew[who].ChefId);}
    if(priorities!=null)foreach(var c in save.Plan.Crew)
    {
     var waiting=sim.Snapshot.Orders.Where(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==c.ChefId&&o.StartedTick<0).OrderBy(o=>priorities[(int)o.Id-1]).ThenBy(o=>o.Id).ToArray();
     int offset=sim.Snapshot.Orders.Any(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==c.ChefId&&o.StartedTick>=0)?1:0;
     for(int i=0;i<waiting.Length;i++)if(sim.Snapshot.Orders.Single(o=>o.Id==waiting[i].Id).QueueIndex!=offset+i)Send(ShiftCommandKind.ReorderOrder,waiting[i].Id.ToString(),index:offset+i);
    }
   }
   if(s.Tick>4000||!sim.Step())throw new Exception("Unfinished audit");
  }
  var end=sim.Snapshot;var elapsed=end.Orders.Where(o=>o.Status==OrderStatus.Delivered&&o.CompletedTick<=end.CloseTick).Sum(o=>(long)o.CompletedTick-o.ArrivalTick);
  var decision=CampaignRules.RecordResult(save,end,sim.Report);if(!decision.Succeeded)throw new Exception("Record: "+decision.Result.Detail);
  return(new(save.ShiftNumber,end.Stars,end.OnTimeDelivered,end.PotentialDemand,end.Delivered,end.AfterHoursDelivered,end.Lost,end.Missed,end.Money,end.PurchaseCost,end.Delivered==0?0:elapsed/10.0/end.Delivered,end.GoalReached,DataJson.Hash(end.ToCanonicalString()),end.Orders.ToArray(),log.ToArray()),decision.Candidate);
 }
 static double Score(Outcome x)=> (x.goal?10000:0)+x.stars*1000+Math.Min(x.onTime,(x.demand*4+4)/5)*100-Math.Max(0,x.meanSeconds-40)*20+x.money*.001;
 static readonly Dictionary<string,StationPlacement[]> Layouts=new();
 static StationPlacement[] Layout(int shift,bool extraStove)
 {
  string key=CampaignKitchenConfigurations.Id(shift)+extraStove;
  if(Layouts.TryGetValue(key,out var found))return found;
  var template=Research.Case(shift,(uint)shift,new[]{"timur","vera"},"compact");
  if(extraStove)template.stations=template.stations.Append(new StationInput("Stove2","kitchen",StationKind.Stove,0,0,0)).ToArray();
  var initial=Inputs.Arrangement(template,"compact").stations.Select(s=>s.ToStation()).ToArray();
  var random=new Random(81226+shift);var room=CampaignKitchenConfigurations.CreateLayout(shift,initial);var best=room;double cost=RouteCost(room),bestCost=cost;
  for(int iteration=0;iteration<1200;iteration++)
  {
   var item=room.Stations.Where(s=>!s.IsFixed).ElementAt(random.Next(room.Stations.Count(s=>!s.IsFixed)));
   var replacement=new StationPlacement(item.Id,item.ZoneId,item.Kind,new Cell(random.Next(10),random.Next(8)),random.Next(4));
   var candidate=room.Replace(replacement);
   if(candidate.Stations.Any(s=>!PlacementRules.Validate(candidate,s).Allowed))continue;
   if(new[]{new Cell(2,0),new Cell(3,0)}.Any(c=>candidate.Stations.Any(s=>s.Contains(c))))continue;
   if(candidate.Stations.Any(s=>KitchenNavigation.FindPath(candidate,"kitchen",new Cell(2,0),s.Access).Count==0))continue;
   double value=RouteCost(candidate);
   if(value<bestCost){best=candidate;bestCost=value;}
   if(value<=cost||random.NextDouble()<.025){room=candidate;cost=value;}
  }
  Console.WriteLine($"Layout {key}: route objective {RouteCost(CampaignKitchenConfigurations.CreateLayout(shift,initial)):F1} -> {bestCost:F1}");
  return Layouts[key]=best.Stations.ToArray();
 }
 static double RouteCost(KitchenLayout room)
 {
  var distances=new Dictionary<(string,string),int>();
  int Distance(StationPlacement a,StationPlacement b)
  {if(!distances.TryGetValue((a.Id,b.Id),out int value)){int n=KitchenNavigation.FindPath(room,"kitchen",a.Access,b.Access).Count;value=n==0?10000:n-1;distances[(a.Id,b.Id)]=value;}return value;}
  var f=room.Stations.Single(s=>s.Kind==StationKind.Fridge);var p=room.Stations.Single(s=>s.Kind==StationKind.Prep);var a=room.Stations.Single(s=>s.Kind==StationKind.Assembly);var stoves=room.Stations.Where(s=>s.Kind==StationKind.Stove).ToArray();
  return room.Stations.Where(s=>s.IsFixed).Sum(h=>Distance(h,f)+Distance(f,p)+Distance(a,h)+.7*stoves.Average(stove=>Distance(p,stove)+Distance(stove,a))+.3*Distance(p,a));
 }
 internal static CampaignSave Next(CampaignSave completed,string[] menu,string[] pair,UpgradeFlags upgrade,bool extraStove)
 {
  int n=completed.ShiftNumber+1;var plan=CampaignSaveCopy.Clone(completed.Plan);plan.Menu=menu;plan.Crew=pair.Select((id,i)=>new CrewSave{ChefId=id,ZoneId="kitchen",X=2+i,Y=0}).ToArray();plan.Cart=Array.Empty<StockSave>();plan.CartPaid=false;
  var advanced=CampaignRules.ConfirmAdvance(completed,plan,upgrade);if(!advanced.Succeeded)throw new Exception("Advance: "+advanced.Result.Detail);var save=advanced.Candidate;
  void Equipment(GameAction action)
  {using var session=new PlayableSession(save,GamePage.Kitchen);var r=EquipmentRules.Apply(save,session.Snapshot,action,n,save.Plan);if(!r.Succeeded)throw new Exception(action.Kind+":"+r.Failure+":"+r.Detail);}
  Equipment(new GameAction(GameActionKind.ResetLayout));
  if(extraStove&&save.Checkpoint.Equipment.Count(e=>e.Kind==(int)StationKind.Stove)<2)Equipment(new GameAction(GameActionKind.BuyEquipment,value:(int)StationKind.Stove));
  foreach(var station in Layout(n,extraStove).Where(s=>!s.IsFixed))
  {var item=save.Checkpoint.Equipment.First(e=>e.Kind==(int)station.Kind&&!save.Plan.Stations.Any(s=>s.Id==e.Id));Equipment(new GameAction(GameActionKind.DeployEquipment,item.Id,station.Rotation,anchor:station.Anchor));}
  return Stock(save);
 }
 static (Outcome outcome,CampaignSave result,int[] owners,int[] priorities) Search(CampaignSave save,int iterations,int seed,int[] warmOwners=null,int[] warmPriorities=null)
 {
  int count=ShiftDefinition.Baseline[save.ShiftNumber-1].DemandCount;var random=new Random(seed);
  var population=new List<(Outcome outcome,CampaignSave result,int[] owners,int[] priorities)>();
  if(warmOwners!=null){var warm=Play(save,warmOwners,warmPriorities);population.Add((warm.outcome,warm.result,warmOwners,warmPriorities));}
  for(int iteration=0;iteration<iterations;iteration++)
  {
   int[] owners,priorities;
   if(iteration<16||population.Count==0){owners=Enumerable.Range(0,count).Select(i=>iteration==0?i%2:random.Next(2)).ToArray();priorities=Enumerable.Range(0,count).ToArray();}
   else
   {
    var parent=population[random.Next(Math.Min(8,population.Count))];owners=parent.owners.ToArray();priorities=parent.priorities.ToArray();
    for(int k=0;k<1+random.Next(3);k++){int i=random.Next(count);if(random.Next(3)>0)owners[i]=random.Next(3);else priorities[i]=random.Next(count);}
   }
   var played=Play(save,owners,priorities);population.Add((played.outcome,played.result,owners,priorities));population=population.OrderByDescending(x=>Score(x.outcome)).Take(16).ToList();
   if(iteration%50==0)Console.WriteLine($"Shift {save.ShiftNumber}, iteration {iteration}, best {population[0].outcome.stars} stars, on time {population[0].outcome.onTime}, mean {population[0].outcome.meanSeconds:F1}s");
   if(population[0].outcome.stars==3)break;
  }
  return population[0];
 }
 public static void Run(string folder)
 {
  if(SimulationRules.DefaultLateWindowTicks!=400)throw new Exception("Audit the current L40 game");
  var resumePath=Path.Combine(folder,"star-witnesses.json");
  var witnesses=new List<object>();CampaignSave previous;
  if(File.Exists(resumePath))
  {
   using var document=JsonDocument.Parse(File.ReadAllText(resumePath));foreach(var row in document.RootElement.EnumerateArray())witnesses.Add(row.Clone());
   previous=JsonSerializer.Deserialize<CampaignSave>(document.RootElement.EnumerateArray().Last().GetProperty("result").GetRawText(),Json);
   if(!CampaignSaveValidator.TryValidate(previous,out var reason))throw new Exception("Resume: "+reason);Console.WriteLine("Resume after shift "+previous.ShiftNumber);
  }
  else
  {
  var save=PrepareFirst();var best=Search(save,400,81226);
  var replay=Play(save,best.owners,best.priorities);if(replay.outcome.hash!=best.outcome.hash)throw new Exception("Replay differs");
  File.WriteAllText(Path.Combine(folder,"star-first.json"),JsonSerializer.Serialize(new{source="84c6413",save,outcome=best.outcome,result=best.result,owners=best.owners,priorities=best.priorities,replayVerified=true},Json));
  Console.WriteLine(JsonSerializer.Serialize(new{best.outcome.shift,best.outcome.stars,best.outcome.onTime,best.outcome.meanSeconds,best.outcome.money}));
  witnesses.Add(new{save,outcome=best.outcome,result=best.result,owners=best.owners,priorities=best.priorities,replayVerified=true});previous=best.result;
  }
  var attempts=new List<object>();
  for(int n=previous.ShiftNumber+1;n<=6;n++)
  {
   (Outcome outcome,CampaignSave result,int[] owners,int[] priorities)? winner=null;CampaignSave winningSave=null;
   string bestPath=Path.Combine(folder,$"star-best-{n}.json");
   if(File.Exists(bestPath))
   {
    using var stored=JsonDocument.Parse(File.ReadAllText(bestPath));var root=stored.RootElement;var prepared=JsonSerializer.Deserialize<CampaignSave>(root.GetProperty("save").GetRawText(),Json);
    var refined=Search(prepared,400,n*3187,JsonSerializer.Deserialize<int[]>(root.GetProperty("owners").GetRawText()),JsonSerializer.Deserialize<int[]>(root.GetProperty("priorities").GetRawText()));winner=refined;winningSave=prepared;
    if(refined.outcome.stars==3)goto Found;
   }
   string[][] menus=n==2?new[]{new[]{"salad","burger","soup"}}:n==3?new[]{new[]{"sandwich","burger","soup"},new[]{"salad","burger","soup"}}:n==4?new[]{new[]{"sandwich","burger","stew"},new[]{"salad","burger","soup"}}:n==5?new[]{new[]{"salad","sandwich","cheese-salad"}}:new[]{new[]{"salad","sandwich","burger"},new[]{"salad","sandwich","soup"}};
   var pairs=new[]{new[]{"timur","vera"},new[]{"timur","sonya"},new[]{"sonya","lev"},new[]{"anya","timur"},new[]{"anya","misha"}};
   foreach(var menu in menus)foreach(bool extra in new[]{true,false})foreach(var upgrade in new[]{UpgradeFlags.Training,UpgradeFlags.SharpKnife,UpgradeFlags.PowerfulBurner,UpgradeFlags.Assembly,UpgradeFlags.None}.Where(u=>u==0||((UpgradeFlags)previous.Checkpoint.Upgrades&u)==0))foreach(var pair in pairs)
   {
    CampaignSave candidate=null;
    try
    {
     candidate=Next(previous,menu,pair,upgrade,extra);var current=Search(candidate,70,n*7919+(extra?1:0)+(int)upgrade);
     attempts.Add(new{shift=n,menu,pair,extra,upgrade,outcome=new{current.outcome.stars,current.outcome.onTime,current.outcome.meanSeconds,current.outcome.money},error=(string)null});
     if(!winner.HasValue||Score(current.outcome)>Score(winner.Value.outcome)){winner=current;winningSave=candidate;File.WriteAllText(Path.Combine(folder,$"star-best-{n}.json"),JsonSerializer.Serialize(new{save=candidate,outcome=current.outcome,result=current.result,owners=current.owners,priorities=current.priorities},Json));}
     if(current.outcome.stars==3)goto Found;
    }
    catch(Exception e){attempts.Add(new{shift=n,menu,pair,extra,upgrade,error=e.Message});Console.WriteLine("Candidate blocked: "+n+" "+e.Message);}
    File.WriteAllText(Path.Combine(folder,"star-attempts.json"),JsonSerializer.Serialize(attempts,Json));
   }
   Found:
   if(!winner.HasValue)throw new Exception("No runnable configuration for shift "+n);
   var value=winner.Value;var check=Play(winningSave,value.owners,value.priorities);if(check.outcome.hash!=value.outcome.hash)throw new Exception("Shift "+n+" replay differs");
   witnesses.Add(new{save=winningSave,outcome=value.outcome,result=value.result,owners=value.owners,priorities=value.priorities,replayVerified=true});
   File.WriteAllText(Path.Combine(folder,"star-witnesses.json"),JsonSerializer.Serialize(witnesses,Json));File.WriteAllText(Path.Combine(folder,"star-attempts.json"),JsonSerializer.Serialize(attempts,Json));
   Console.WriteLine("WINNER "+JsonSerializer.Serialize(new{value.outcome.shift,value.outcome.stars,value.outcome.onTime,value.outcome.meanSeconds,value.outcome.money}));
   if(!value.outcome.goal)break;previous=value.result;
  }
 }
}
