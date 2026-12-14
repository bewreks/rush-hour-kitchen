using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign;
using RHK.Campaign.Contracts;
using RHK.Economy.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Persistence;
using UnityEngine;
namespace RHK.Tests.G4
{
 public sealed class CampaignReplayTests
 {
  static readonly CancellationToken None=CancellationToken.None;
  public static ResultSave Result(int shift,long attempt,int startingMoney,int delivered=-1)
  {
   var definition=ShiftDefinition.Baseline[shift-1];int n=delivered<0?definition.Goal:delivered;bool goal=n>=definition.Goal;
   return new ResultSave{ShiftNumber=shift,AttemptId=attempt,Seed=CampaignScenarios.Seed(shift),Delivered=n,OnTimeDelivered=n,GoalDelivered=n,Missed=definition.DemandCount-n,PotentialDemand=definition.DemandCount,Revenue=n*14,FixedCosts=50,Money=startingMoney+n*14-50,GoalReached=goal,Stars=(goal?1:0)+(n*5>=definition.DemandCount*4?1:0),DeliveredElapsedTicks=500L*n,LateWindowTicks=SimulationRules.DefaultLateWindowTicks};
  }
  public static CampaignSave Completed(int shift=8)
  {
   var s=CampaignRules.NewCampaign("replay-tests");s.Revision=20;s.ShiftNumber=shift;s.Seed=CampaignScenarios.Seed(shift);s.AttemptId=shift;s.NextAttemptId=shift+1;s.Plan=CampaignPlans.Empty(shift);s.Phase=2;s.ResultPending=true;s.CampaignComplete=shift==ShiftDefinition.Count;s.TutorialCompleted=7;
   s.Checkpoint.Equipment=new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly}.Select((kind,index)=>new EquipmentSave{Id="equipment-"+(index+1),Kind=(int)kind}).ToArray();s.Checkpoint.NextEquipmentId=5;s.Checkpoint.Upgrades=(int)UpgradeFlags.SharpKnife;
   s.CurrentResult=Result(shift,shift,s.Checkpoint.Money);s.CurrentResult.AvailableStock=new[]{new StockSave{ZoneId="kitchen",IngredientId="vegetables",Quantity=3}};
   s.CompletedResults=Enumerable.Range(1,shift-1).Select(n=>Result(n,n,500)).ToArray();s.BestResults=s.CompletedResults.Concat(new[]{s.CurrentResult}).Select(CampaignSaveCopy.Clone).ToArray();
   Assert.That(CampaignSaveValidator.TryValidate(s,out var why),Is.True,why);return s;
  }
  [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)] [TestCase(8)]
  public void EveryCompletedShiftKeepsExactEntryCashProductsEquipmentAndUpgrades(int shift)
  {
   var main=Completed();var codec=new JsonCampaignSaveCodec();var wire=codec.Encode(main);int money=main.CurrentResult.Money;
   var replay=CampaignReplayRules.Begin(main,shift,wire,money,main.CurrentResult.AvailableStock);
   Assert.That(replay.Checkpoint.Money,Is.EqualTo(money));Assert.That(replay.Checkpoint.Equipment.Length,Is.EqualTo(4));Assert.That(replay.Checkpoint.Upgrades,Is.EqualTo(main.Checkpoint.Upgrades));Assert.That(replay.Checkpoint.Stock.Single().Quantity,Is.EqualTo(3));
   Assert.That(replay.AttemptId,Is.EqualTo(main.NextAttemptId));Assert.That(replay.CompletedResults.Length,Is.EqualTo(shift-1));Assert.That(replay.Seed,Is.EqualTo(CampaignScenarios.Seed(shift)));Assert.That(replay.Plan.CartPaid,Is.False);Assert.That(CampaignProgression.CanAdvance(replay),Is.False);
   replay.Checkpoint.Equipment[0].Id="changed";replay.Checkpoint.Stock[0].Quantity=0;Assert.That(main.Checkpoint.Equipment[0].Id,Is.EqualTo("equipment-1"));Assert.That(main.CurrentResult.AvailableStock[0].Quantity,Is.EqualTo(3));Assert.That(codec.Encode(main),Is.EqualTo(wire));
  }
  [Test] public void LockedShiftsAndNestedReplaysAreRejected()
  {
   var main=Completed(3);var codec=new JsonCampaignSaveCodec();Assert.That(CampaignReplayRules.Available(main,4),Is.False);
   Assert.Throws<ArgumentException>(()=>CampaignReplayRules.Begin(main,4,codec.Encode(main),100,Array.Empty<StockSave>()));
   var r=CampaignReplayRules.Begin(main,1,codec.Encode(main),100,Array.Empty<StockSave>());Assert.That(CampaignReplayRules.Available(r,1),Is.False);
  }
  [Test] public async Task ReloadKeepsReplayAndReturnRestoresCampaignAndDistinctAttemptIds()
  {
   var codec=new JsonCampaignSaveCodec();var main=Completed(4);var repo=new Repository{Primary=codec.Encode(main)};
   using(var c=new CampaignController(repo,codec))
   {
    Assert.That((await c.InitializeAsync(None)).Succeeded,Is.True);
    Assert.That((await c.ExecuteAsync(new GameAction(GameActionKind.ReplayCampaignShift,value:1),None)).Succeeded,Is.True);
    Assert.That(c.CurrentSession.Snapshot.Campaign.IsReplay,Is.True);Assert.That(c.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(main.CurrentResult.Money));Assert.That(c.CurrentSession.Snapshot.Equipment.Owned.Count,Is.EqualTo(4));Assert.That(c.CurrentSession.Snapshot.Campaign.CanAdvance,Is.False);
    Assert.That((await c.ExecuteAsync(new GameAction(GameActionKind.ConfirmAdvance),None)).Succeeded,Is.False);
   }
   using(var c=new CampaignController(repo,codec))
   {
    Assert.That((await c.InitializeAsync(None)).Succeeded,Is.True);Assert.That(c.CurrentSession.Snapshot.Campaign.IsReplay,Is.True);
    Assert.That((await c.ExecuteAsync(new GameAction(GameActionKind.ReturnToCampaign),None)).Succeeded,Is.True);
    var restored=c.Export();Assert.That(restored.ReplayResumeJson,Is.Null.Or.Empty);Assert.That(restored.ShiftNumber,Is.EqualTo(4));Assert.That(restored.CurrentResult.Money,Is.EqualTo(main.CurrentResult.Money));Assert.That(restored.Checkpoint.Money,Is.EqualTo(main.Checkpoint.Money));Assert.That(restored.CompletedResults.Length,Is.EqualTo(3));Assert.That(restored.NextAttemptId,Is.GreaterThan(main.NextAttemptId));Assert.That(c.CurrentSession.Snapshot.Page,Is.EqualTo(GamePage.Campaign));
   }
  }
  [Test] public async Task FailedReplayWriteNeverAdoptsTheNewShiftOrChangesTheStoredWallet()
  {
   var codec=new JsonCampaignSaveCodec();var main=Completed();var repo=new Repository{Primary=codec.Encode(main)};using var c=new CampaignController(repo,codec);await c.InitializeAsync(None);string before=repo.Primary;var session=c.CurrentSession;repo.Fail=true;
   Assert.That((await c.ExecuteAsync(new GameAction(GameActionKind.ReplayCampaignShift,value:2),None)).Succeeded,Is.False);Assert.That(c.CurrentSession,Is.SameAs(session));Assert.That(c.Export().ShiftNumber,Is.EqualTo(8));Assert.That(repo.Primary,Is.EqualTo(before));
  }
  [Serializable] sealed class Envelope { public int FormatVersion;public string Payload,Sha256; }
  [Test] public void ExistingVersion2WireStillDecodesAndMissingOrTamperedNewFieldsDoNotPassVersion3()
  {
   var codec=new JsonCampaignSaveCodec();var original=Completed();var envelope=JsonUtility.FromJson<Envelope>(codec.Encode(original));Assert.That(envelope.FormatVersion,Is.EqualTo(3));
   string suffix=",\"ReplayResumeJson\":\"\",\"ReplayProgressShift\":0,\"HasPostResultResources\":false,\"PostResultMoney\":0,\"PostResultStock\":[]";Assert.That(envelope.Payload,Does.Contain(suffix));envelope.Payload=envelope.Payload.Replace(suffix,"").Replace(",\"AllowDebt\":false","");envelope.Sha256=Digest(envelope.Payload);
   Assert.That(codec.TryDecode(JsonUtility.ToJson(envelope),out _),Is.False,"New-format fields cannot be omitted while retaining the current canonical version.");
   envelope.FormatVersion=2;Assert.That(codec.TryDecode(JsonUtility.ToJson(envelope),out var decoded),Is.True,"The previous public wire remains readable.");Assert.That(CampaignSaveValidator.TryMigrate(decoded,out var migrated,out var why),Is.True,why);Assert.That(migrated.CurrentResult.Money,Is.EqualTo(original.CurrentResult.Money));Assert.That(migrated.Checkpoint.Equipment.Length,Is.EqualTo(4));
  }
  [Test] public async Task CorruptOrNestedReturnWireCannotLoadAsAValidReplay()
  {
   var codec=new JsonCampaignSaveCodec();var main=Completed();var r=CampaignReplayRules.Begin(main,1,codec.Encode(main),main.CurrentResult.Money,Array.Empty<StockSave>());r.ReplayResumeJson="broken";var repo=new Repository{Primary=codec.Encode(r)};using var c=new CampaignController(repo,codec);Assert.That((await c.InitializeAsync(None)).Succeeded,Is.False);Assert.That(c.CurrentSession.Snapshot.Page,Is.EqualTo(GamePage.Recovery));
  }
  [Test] public void ReturningAWeakerResultCannotEraseBestStarsOrUnlockFurtherProgress()
  {
   var main=Completed(4);var codec=new JsonCampaignSaveCodec();var r=CampaignReplayRules.Begin(main,1,codec.Encode(main),main.CurrentResult.Money,Array.Empty<StockSave>());
   var improved=Result(1,r.AttemptId,r.Checkpoint.Money,10);r.BestResults=r.BestResults.Where(x=>x.ShiftNumber!=1).Concat(new[]{improved}).ToArray();var returned=CampaignReplayRules.Return(r,main,improved.Money,improved.AvailableStock);Assert.That(returned.BestResults.First(x=>x.ShiftNumber==1).Stars,Is.EqualTo(2));Assert.That(returned.ShiftNumber,Is.EqualTo(main.ShiftNumber));Assert.That(returned.CompletedResults[0].Stars,Is.EqualTo(main.CompletedResults[0].Stars));
   var again=CampaignReplayRules.Begin(returned,1,codec.Encode(returned),CampaignRules.ResultMoney(returned),Array.Empty<StockSave>());again.BestResults=again.BestResults.Where(x=>x.ShiftNumber!=1).Concat(new[]{Result(1,again.AttemptId,again.Checkpoint.Money)}).ToArray();Assert.That(CampaignReplayRules.Return(again,returned,again.Checkpoint.Money,Array.Empty<StockSave>()).BestResults.First(x=>x.ShiftNumber==1).Stars,Is.EqualTo(2));
  }
  static async Task Act(CampaignController c,GameAction action){var result=await c.ExecuteAsync(action,None);Assert.That(result.Succeeded,Is.True,action.Kind+": "+result.Failure+" "+result.Detail);}
  static async Task PrepareFirst(CampaignController c)
  {
   await Act(c,new GameAction(GameActionKind.ReplayCampaignShift,value:1));await Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Shopping));await Act(c,new GameAction(GameActionKind.ForecastCart));await Act(c,new GameAction(GameActionKind.BuyCart));await Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));
   foreach(var equipment in c.Export().Checkpoint.Equipment){var slot=TutorialKitchen.Slots(equipment.Id,(StationKind)equipment.Kind).Single();await Act(c,new GameAction(GameActionKind.DeployEquipment,equipment.Id,value:slot.Rotation,anchor:slot.Anchor));}
   await Act(c,new GameAction(GameActionKind.BuyEquipment,value:(int)StationKind.Fridge));await Act(c,new GameAction(GameActionKind.Start));c.CurrentSession.AdvanceElapsedMilliseconds(0);
  }
  [Test] public async Task WholeReplayRecordsRealResultAndCarriesEarningsPurchasesThroughRetryReturnReloadAndReentry()
  {
   var main=Completed();var codec=new JsonCampaignSaveCodec();var repo=new Repository{Primary=codec.Encode(main)};int final;
   using(var c=new CampaignController(repo,codec))
   {
    await c.InitializeAsync(None);await PrepareFirst(c);
    for(int tick=0;tick<6000&&c.Export().CurrentResult==null;tick++)
    {
     foreach(var order in c.CurrentSession.Snapshot.Shift.Orders.Where(o=>o.Status==RHK.Orders.Contracts.OrderStatus.Active&&o.AssignedChefId==null))
      await Act(c,new GameAction(GameActionKind.AssignOrder,order.Id.ToString(),chefId:order.RecipeId=="salad"?"anya":"timur"));
     c.CurrentSession.AdvanceElapsedMilliseconds(100);
    }
    await c.WaitForPendingAsync(None);var result=c.Export().CurrentResult;Assert.That(result,Is.Not.Null,"Replay closes through the actual controller, not an injected report.");Assert.That(c.CurrentSession.Snapshot.Page,Is.EqualTo(GamePage.Results));final=result.Money;
    await Act(c,new GameAction(GameActionKind.RetryCampaign));Assert.That(c.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(final),"Another replay cannot refund food, costs or lose earnings.");Assert.That(c.Export().Checkpoint.Equipment.Length,Is.EqualTo(5));
    await Act(c,new GameAction(GameActionKind.ReturnToCampaign));Assert.That(c.Export().CampaignComplete,Is.True);Assert.That(c.Export().CurrentResult.ShiftNumber,Is.EqualTo(8));Assert.That(c.Export().CurrentResult.Money,Is.EqualTo(main.CurrentResult.Money),"Historical report is immutable");Assert.That(c.CurrentSession.Snapshot.Campaign.Wallet,Is.EqualTo(final));Assert.That(c.Export().Checkpoint.Equipment.Length,Is.EqualTo(5));
   }
   using(var c=new CampaignController(repo,codec))
   {await c.InitializeAsync(None);Assert.That(c.CurrentSession.Snapshot.Campaign.Wallet,Is.EqualTo(final));await Act(c,new GameAction(GameActionKind.ReplayCampaignShift,value:2));Assert.That(c.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(final));Assert.That(c.Export().Checkpoint.Equipment.Length,Is.EqualTo(5));}
  }
  [Test] public async Task AbandonmentSettlesOrdinaryCostOnceAndReturnsUnpickedReservations()
  {
   var main=Completed();var codec=new JsonCampaignSaveCodec();var repo=new Repository{Primary=codec.Encode(main)};using var c=new CampaignController(repo,codec);await c.InitializeAsync(None);await PrepareFirst(c);
   for(int tick=0;tick<240;tick++)c.CurrentSession.AdvanceElapsedMilliseconds(100);
   var live=c.CurrentSession.Snapshot.Shift;Assert.That(live.Stock.Sum(x=>x.Reserved),Is.GreaterThan(0));int remaining=live.Stock.Sum(x=>x.Available+x.Reserved);
   await Act(c,new GameAction(GameActionKind.ReturnToCampaign));Assert.That(c.CurrentSession.Snapshot.Campaign.Wallet,Is.EqualTo(live.Money-50));Assert.That(c.Export().PostResultStock.Sum(x=>x.Quantity),Is.EqualTo(remaining));Assert.That(c.Export().Checkpoint.Equipment.Length,Is.EqualTo(5));
   Assert.That((await c.ExecuteAsync(new GameAction(GameActionKind.ReturnToCampaign),None)).Succeeded,Is.False);Assert.That(c.CurrentSession.Snapshot.Campaign.Wallet,Is.EqualTo(live.Money-50));
  }
  [Test] public void ReturnedResourcesFundTheNextShiftWithoutRewritingItsPredecessorReport()
  {
   var main=Completed(4);var codec=new JsonCampaignSaveCodec();var replay=CampaignReplayRules.Begin(main,1,codec.Encode(main),main.CurrentResult.Money,main.CurrentResult.AvailableStock);var stock=new[]{new StockSave{ZoneId="kitchen",IngredientId="vegetables",Quantity=7}};
   var returned=CampaignReplayRules.Return(replay,main,777,stock);var advance=CampaignRules.ConfirmAdvance(returned,CampaignPlans.Empty(5),UpgradeFlags.None);Assert.That(advance.Succeeded,Is.True,advance.Result.Detail);Assert.That(advance.Candidate.Checkpoint.Money,Is.EqualTo(777));Assert.That(advance.Candidate.Checkpoint.Stock.Single().Quantity,Is.EqualTo(7));Assert.That(advance.Candidate.HasPostResultResources,Is.False);Assert.That(advance.Candidate.CompletedResults.Last().Money,Is.EqualTo(main.CurrentResult.Money));
  }
  [TestCase(-15)] [TestCase(0)] [TestCase(142)] public async Task ReturnToAnExistingPreparationKeepsExactBalanceIncludingDebt(int money)
  {
   var main=Completed(4);main.Phase=0;main.ResultPending=false;main.CurrentResult=null;main.CampaignComplete=false;var codec=new JsonCampaignSaveCodec();var replay=CampaignReplayRules.Begin(main,1,codec.Encode(main),main.Checkpoint.Money,main.Checkpoint.Stock);var returned=CampaignReplayRules.Return(replay,main,money,Array.Empty<StockSave>());
   Assert.That(returned.Checkpoint.Money,Is.EqualTo(money));Assert.That(returned.Checkpoint.AllowDebt,Is.EqualTo(money<0));using var c=new CampaignController(new Repository{Primary=codec.Encode(returned)},codec);Assert.That((await c.InitializeAsync(None)).Succeeded,Is.True);Assert.That(c.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(money));
   var ledger=new RHK.Economy.WalletLedger(money);if(money<0){Assert.That(ledger.Buy("existing-products",0),Is.True);Assert.That(ledger.Money,Is.EqualTo(money));Assert.That(ledger.Buy("paid",1),Is.False);}
  }
  [Test] public void UnsuccessfulPerformanceStarsCannotEraseACompletedShift()
  {
   var main=Completed();var passed=main.BestResults.First(x=>x.ShiftNumber==1);var failed=Result(1,main.NextAttemptId,-200,10);failed.GoalReached=false;failed.DeliveredElapsedTicks=3000;failed.Stars=2;
   Assert.That(CampaignRules.IsBetterResult(failed,passed),Is.False,"A high-performance but bankrupt attempt must not remove the only successful completion.");Assert.That(CampaignRules.IsBetterResult(passed,failed),Is.True);
   var codec=new JsonCampaignSaveCodec();var replay=CampaignReplayRules.Begin(main,1,codec.Encode(main),main.CurrentResult.Money,Array.Empty<StockSave>());replay.BestResults=replay.BestResults.Where(x=>x.ShiftNumber!=1).Concat(new[]{failed}).ToArray();var returned=CampaignReplayRules.Return(replay,main,10,Array.Empty<StockSave>());Assert.That(returned.BestResults.First(x=>x.ShiftNumber==1).GoalReached,Is.True);Assert.That(CampaignReplayRules.Available(returned,1),Is.True);
  }
  static string Digest(string text){using var hash=SHA256.Create();return string.Concat(hash.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b=>b.ToString("x2")));}
  sealed class Repository:ISaveRepository
  {
   public string Primary;public bool Fail;
   public Task<SaveReadResult> ReadAsync(CancellationToken token)=>Task.FromResult(new SaveReadResult(true,Primary));
   public Task<SaveWriteResult> WriteAsync(string primary,string backup,CancellationToken token){if(Fail)return Task.FromResult(new SaveWriteResult(false,"test write failure"));Primary=primary;return Task.FromResult(new SaveWriteResult(true));}
  }
 }
}
