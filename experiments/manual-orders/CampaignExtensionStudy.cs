using System.Text.Json;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Staff;
using RHK.Kitchen.Contracts;
using RHK.ShiftDecisions;

// Feasibility on production rules. Decisions read only the current snapshot:
// no future arrivals, deliberate expiry, free stock or injected equipment.
static class CampaignExtensionStudy
{
 static readonly JsonSerializerOptions Json=new(){IncludeFields=true,WriteIndented=true};
 static (StarFeasibilityStudy.Outcome outcome,CampaignSave result) Play(CampaignSave save,int reaction,int policy)
 {
  using var sim=new ShiftSimulation(StarFeasibilityStudy.Setup(save));
  var commands=new List<StarFeasibilityStudy.ActionRow>();
  void Send(ShiftCommandKind kind,string target=null,string chef=null,IEnumerable<StockItem> cart=null)
  {
   var r=sim.Execute(new ShiftCommand(save.AttemptId,sim.ReplayTrace.Count+1,kind,target,chefId:chef,cart:cart));
   if(!r.Succeeded)throw new Exception(kind+":"+r.Detail);
   commands.Add(new(sim.Snapshot.Tick,kind,target,chef,int.MaxValue,false));
  }
  Send(ShiftCommandKind.ConfirmPurchase,cart:save.Plan.Cart.Select(i=>new StockItem(i.ZoneId,i.IngredientId,i.Quantity)));
  Send(ShiftCommandKind.Start);
  var work=new ChefWorkPolicy();
  int Remaining(OrderSnapshot o,string chef)
  {
   var recipe=PlanningRecipes.All.Single(r=>r.Id==o.RecipeId);var employee=StaffRoster.All.Single(c=>c.Id==chef);
   return recipe.Steps.Skip(Math.Max(0,o.Stage)).Sum(st=>OperationTiming.WorkTicks(st.BaseTicks,work.DurationTenths(employee,st.RequiredSkill,true),true))+35;
  }
  while(sim.Snapshot.Phase!=ShiftPhase.Closed)
  {
   foreach(var order in sim.Snapshot.Orders.Where(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==null&&sim.Snapshot.Tick-o.ArrivalTick>=reaction).ToArray())
   {
    var s=sim.Snapshot;
    var chef=s.Chefs.OrderBy(c=>s.Orders.Where(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==c.Id).Sum(o=>Remaining(o,c.Id))+(policy==0?Remaining(order,c.Id):0)).ThenBy(c=>c.Id,StringComparer.Ordinal).First();
    Send(ShiftCommandKind.AssignOrder,order.Id.ToString(),chef.Id);
   }
   if(sim.Snapshot.Tick>4000||!sim.Step())throw new Exception("Unfinished extension shift");
  }
  var end=sim.Snapshot;
  var elapsed=end.Orders.Where(o=>o.Status==OrderStatus.Delivered&&o.CompletedTick<=end.CloseTick).Sum(o=>(long)o.CompletedTick-o.ArrivalTick);
  var decision=CampaignRules.RecordResult(save,end,sim.Report);if(!decision.Succeeded)throw new Exception("Record: "+decision.Result.Detail);
  return(new(save.ShiftNumber,end.Stars,end.OnTimeDelivered,end.PotentialDemand,end.Delivered,end.AfterHoursDelivered,end.Lost,end.Missed,end.Money,end.PurchaseCost,end.Delivered==0?0:elapsed/10.0/end.Delivered,end.GoalReached,DataJson.Hash(end.ToCanonicalString()),end.Orders.ToArray(),commands.ToArray()),decision.Candidate);
 }
 public static void Run(string folder)
 {
  using var prior=JsonDocument.Parse(File.ReadAllText("experiments/manual-orders/results/star-witnesses.json"));
  var rows=prior.RootElement.EnumerateArray().Select(r=>(object)r.Clone()).ToList();
  var legacy=JsonSerializer.Deserialize<CampaignSave>(prior.RootElement.EnumerateArray().Last().GetProperty("result").GetRawText(),Json);
  File.WriteAllText(Path.Combine(folder,"legacy-complete-6.json"),JsonSerializer.Serialize(legacy,Json));
  if(!CampaignSaveValidator.TryMigrate(legacy,out var previous,out var reason))throw new Exception("Legacy migration: "+reason);
  var attempts=new List<object>();var sensitivity=new List<object>();var crewComparisons=new List<object>();
  for(int n=7;n<=8;n++)
  {
   CampaignSave selected=null;StarFeasibilityStudy.Outcome outcome=null;CampaignSave result=null;int selectedPolicy=0;
   string[][] menus=n==7?new[]{new[]{"salad","sandwich","cheese-salad"},new[]{"salad","sandwich","burger"}}:new[]{new[]{"salad","sandwich","burger"},new[]{"salad","sandwich","soup"}};
   string[][] teams=n==7?new[]{new[]{"anya","misha"},new[]{"anya","sonya"}}:new[]{new[]{"anya","timur"},new[]{"sonya","lev"},new[]{"timur","vera"}};
   foreach(var menu in menus)foreach(var team in teams)foreach(bool secondStove in new[]{false,true})foreach(int policy in new[]{0,1})
   {
    try
    {
     var save=StarFeasibilityStudy.Next(previous,menu,team,UpgradeFlags.None,secondStove);var played=Play(save,20,policy);
     attempts.Add(new{shift=n,menu,team,secondStove,policy,played.outcome.stars,played.outcome.onTime,played.outcome.meanSeconds,played.outcome.lost,played.outcome.money});
     Console.WriteLine(JsonSerializer.Serialize(attempts.Last()));
     if(played.outcome.stars==3&&played.outcome.lost==0&&played.outcome.declined==0&&played.outcome.afterHours==0)
     {selected=save;outcome=played.outcome;result=played.result;selectedPolicy=policy;goto Found;}
    }
    catch(Exception e){attempts.Add(new{shift=n,menu,team,secondStove,policy,error=e.Message});Console.WriteLine(e.Message);}
   }
   Found:
   File.WriteAllText(Path.Combine(folder,"extension-attempts.json"),JsonSerializer.Serialize(attempts,Json));
   if(selected==null)throw new Exception("No fair three-star witness for shift "+n);
   var replay=Play(selected,20,selectedPolicy);if(replay.outcome.hash!=outcome.hash)throw new Exception("Replay differs");
   rows.Add(new{save=selected,outcome,result,reactionTicks=20,policy=selectedPolicy,noFutureKnowledge=true,noIntentionalExpiry=true,replayVerified=true});
   foreach(int reaction in new[]{0,20,50,100})
   {
    var check=Play(selected,reaction,selectedPolicy).outcome;
    sensitivity.Add(new{shift=n,reactionSeconds=reaction/10.0,check.stars,check.onTime,check.delivered,check.lost,check.afterHours,check.meanSeconds,check.money});
   }
   foreach(var pair in new[]{new[]{"anya","misha"},new[]{"anya","timur"},new[]{"timur","vera"},new[]{"sonya","lev"}})
   {
    var alternative=CampaignSaveCopy.Clone(selected);alternative.Plan.Crew=pair.Select((id,i)=>new CrewSave{ChefId=id,ZoneId="kitchen",X=2+i,Y=0}).ToArray();alternative.Plan.ConfirmedCrew=alternative.Plan.Crew.Select(CampaignSaveCopy.Clone).ToArray();
    var check=Play(alternative,20,selectedPolicy).outcome;
    crewComparisons.Add(new{shift=n,team=pair,sameMenuLayoutStockUpgrades=true,check.stars,check.onTime,check.delivered,check.lost,check.afterHours,check.meanSeconds,check.money});
   }
   previous=result;
   File.WriteAllText(Path.Combine(folder,"prepared-"+n+".json"),JsonSerializer.Serialize(selected,Json));
   File.WriteAllText(Path.Combine(folder,"result-"+n+".json"),JsonSerializer.Serialize(result,Json));
   File.WriteAllText(Path.Combine(folder,"star-witnesses.json"),JsonSerializer.Serialize(rows,Json));
   File.WriteAllText(Path.Combine(folder,"extension-sensitivity.json"),JsonSerializer.Serialize(sensitivity,Json));
   File.WriteAllText(Path.Combine(folder,"extension-crews.json"),JsonSerializer.Serialize(crewComparisons,Json));
  }
  if(!previous.CampaignComplete||previous.CompletedResults.Length!=7)throw new Exception("Eight-shift progression incomplete");
  StarCampaignReplay.Run(folder);
 }
}
