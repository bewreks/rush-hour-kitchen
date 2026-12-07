using System.Text.Json;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;

// Replays witnesses through the same command facade as the game, from a new campaign.
static class StarCampaignReplay
{
 static readonly JsonSerializerOptions Json=new(){IncludeFields=true,WriteIndented=true};
 sealed class Codec:ICampaignSaveCodec
 {
  public string Encode(CampaignSave s){if(!CampaignSaveValidator.TryValidate(s,out var why))throw new Exception(why);return JsonSerializer.Serialize(s,Json);}
  public bool TryDecode(string text,out CampaignSave save){try{save=JsonSerializer.Deserialize<CampaignSave>(text,Json);return CampaignSaveValidator.TryValidate(save,out _);}catch{save=null;return false;}}
 }
 sealed class Repository:ISaveRepository
 {
  public string primary,backup;
  public Task<SaveReadResult> ReadAsync(CancellationToken t)=>Task.FromResult(new SaveReadResult(true,primary,backup));
  public Task<SaveWriteResult> WriteAsync(string p,string b,CancellationToken t){primary=p;if(b!=null)backup=b;return Task.FromResult(new SaveWriteResult(true));}
 }
 public static void Run(string folder)
 {
  var codec=new Codec();var repository=new Repository();using var c=new CampaignController(repository,codec);
  var trace=new List<object>();var results=new List<object>();
  void Act(GameAction action)
  {var r=c.ExecuteAsync(action,CancellationToken.None).GetAwaiter().GetResult();if(!r.Succeeded)throw new Exception(action.Kind+":"+r.Failure+":"+r.Detail);trace.Add(new{shift=c.Export().ShiftNumber,tick=c.CurrentSession.Snapshot.Shift.Tick,action});}
  void Nav(GamePage p)=>Act(new GameAction(GameActionKind.Navigate,page:p));
  void Select(CampaignSave target)
  {
   Act(new GameAction(GameActionKind.SkipTutorial));
   Nav(GamePage.Menu);foreach(var id in c.CurrentSession.Snapshot.DraftMenu.Except(target.Plan.Menu).ToArray())Act(new GameAction(GameActionKind.ToggleRecipe,id));foreach(var id in target.Plan.Menu.Except(c.CurrentSession.Snapshot.DraftMenu).ToArray())Act(new GameAction(GameActionKind.ToggleRecipe,id));
   Nav(GamePage.Kitchen);Act(new GameAction(GameActionKind.SkipTutorial));
   if(target.ShiftNumber>1)
   {foreach(var id in c.CurrentSession.Snapshot.DraftCrew.ToArray())Act(new GameAction(GameActionKind.ToggleChef,id));foreach(var crew in target.Plan.Crew)Act(new GameAction(GameActionKind.ToggleChef,crew.ChefId));}
  }
  Act(new GameAction(GameActionKind.InitializeCampaign));Act(new GameAction(GameActionKind.NewCampaign));
  using var document=JsonDocument.Parse(File.ReadAllText(Path.Combine(folder,"star-witnesses.json")));
  foreach(var row in document.RootElement.EnumerateArray())
  {
   var target=JsonSerializer.Deserialize<CampaignSave>(row.GetProperty("save").GetRawText(),Json);
   var expected=row.GetProperty("outcome");int Expected(string name)=>expected.GetProperty(name).GetInt32();
   if(target.ShiftNumber>1)
   {
    Nav(GamePage.Upgrades);Nav(GamePage.Kitchen);Select(target);Nav(GamePage.Upgrades);
    int added=target.Checkpoint.Upgrades&~c.Export().Checkpoint.Upgrades;Act(new GameAction(GameActionKind.SelectUpgrade,value:added));Act(new GameAction(GameActionKind.ConfirmAdvance));
   }
   Select(target);Act(new GameAction(GameActionKind.ResetLayout));
   foreach(var item in target.Checkpoint.Equipment.Where(e=>!c.Export().Checkpoint.Equipment.Any(old=>old.Id==e.Id)))Act(new GameAction(GameActionKind.BuyEquipment,value:item.Kind));
   foreach(var station in target.Plan.Stations.Where(s=>!s.IsFixed))Act(new GameAction(GameActionKind.DeployEquipment,station.Id,station.Rotation,anchor:new Cell(station.X,station.Y)));
   Nav(GamePage.Shopping);
   foreach(var item in target.Plan.Cart)Act(new GameAction(GameActionKind.SetCartQuantity,item.IngredientId,item.Quantity));
   Act(new GameAction(GameActionKind.BuyCart));Nav(GamePage.Kitchen);Act(new GameAction(GameActionKind.Start));Act(new GameAction(GameActionKind.SkipTutorial));
   var actions=JsonSerializer.Deserialize<StarFeasibilityStudy.ActionRow[]>(expected.GetProperty("commands").GetRawText(),Json).Where(a=>a.kind!=ShiftCommandKind.Start&&a.kind!=ShiftCommandKind.ConfirmPurchase).ToArray();int cursor=0;
   c.CurrentSession.AdvanceElapsedMilliseconds(0);
   while(c.CurrentSession.Snapshot.Shift.Phase!=ShiftPhase.Closed)
   {
    int tick=c.CurrentSession.Snapshot.Shift.Tick;
    while(cursor<actions.Length&&actions[cursor].tick==tick)
    {var a=actions[cursor++];var kind=a.kind==ShiftCommandKind.AssignOrder?GameActionKind.AssignOrder:a.kind==ShiftCommandKind.ReorderOrder?GameActionKind.ReorderOrder:a.kind==ShiftCommandKind.SetRecipeClosed?GameActionKind.SetRecipeClosed:throw new Exception("Unknown replay action");Act(new GameAction(kind,a.target,a.index,a.flag,chefId:a.chef));}
    if(c.CurrentSession.AdvanceElapsedMilliseconds(100)!=1)throw new Exception("Unexpected pause at "+tick);
    if(tick>4000)throw new Exception("Unfinished public replay");
   }
   c.WaitForPendingAsync(CancellationToken.None).GetAwaiter().GetResult();var actual=c.Export().CurrentResult;
   long elapsed=expected.GetProperty("orders").EnumerateArray().Where(o=>o.GetProperty("Status").GetInt32()==(int)RHK.Orders.Contracts.OrderStatus.Delivered&&o.GetProperty("CompletedTick").GetInt32()<=ShiftDemandProfiles.CloseTick(target.ShiftNumber)).Sum(o=>(long)o.GetProperty("CompletedTick").GetInt32()-o.GetProperty("ArrivalTick").GetInt32());
   if(actual==null||actual.Stars!=Expected("stars")||actual.OnTimeDelivered!=Expected("onTime")||actual.Delivered!=Expected("delivered")||actual.AfterHoursDelivered!=Expected("afterHours")||actual.Money!=Expected("money")||actual.PurchaseCost!=Expected("purchase")||actual.DeliveredElapsedTicks!=elapsed)throw new Exception("Public campaign differs in shift "+target.ShiftNumber);
   var actualOrders=c.CurrentSession.Snapshot.Shift.Orders;
   if(actualOrders.Count!=expected.GetProperty("orders").GetArrayLength())throw new Exception("Order count differs");
   foreach(var order in expected.GetProperty("orders").EnumerateArray())
   {
    var match=actualOrders.Single(o=>o.Id==order.GetProperty("Id").GetInt64());
    if(match.RecipeId!=order.GetProperty("RecipeId").GetString()||match.AssignedChefId!=order.GetProperty("AssignedChefId").GetString()||match.ArrivalTick!=order.GetProperty("ArrivalTick").GetInt32()||match.StartedTick!=order.GetProperty("StartedTick").GetInt32()||match.CompletedTick!=order.GetProperty("CompletedTick").GetInt32()||match.Paid!=order.GetProperty("Paid").GetInt32()||(int)match.Status!=order.GetProperty("Status").GetInt32())throw new Exception("Order differs: "+match.Id);
   }
   if(cursor!=actions.Length)throw new Exception("Unused replay commands");
   if(!codec.TryDecode(repository.primary,out var restored)||restored.CurrentResult.Stars!=actual.Stars)throw new Exception("Persisted result differs");
   results.Add(new{shift=target.ShiftNumber,verified=true,actual,commands=cursor,ordersMatchedIndividually=true,persistedAndValidated=true});Console.WriteLine("Public campaign replay verified shift "+target.ShiftNumber+": "+actual.Stars+" stars");
   File.WriteAllText(Path.Combine(folder,"star-public-replay.json"),JsonSerializer.Serialize(new{results,trace},Json));
  }
 }
}
