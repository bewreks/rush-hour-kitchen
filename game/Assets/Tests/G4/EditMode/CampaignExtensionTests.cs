using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign;
using RHK.Campaign.Contracts;
using RHK.Persistence;

namespace RHK.Tests.G4
{
 public sealed class CampaignExtensionTests
 {
  // Raw .NET evidence is not the game's presence-tagged wire envelope.
  // Unity materializes null inline classes on import; restore the fixture's explicit nulls.
  private static CampaignSave Raw(string name)
  {
   if(SimulationRules.DefaultLateWindowTicks!=400)Assert.Ignore("Run the release L40 fixture tests with RHK_LINEAR_PAYMENT; ordinary deadline is a separate control.");
   var text=File.ReadAllText(Path.GetFullPath("../outputs/CAMPAIGN-EXTENSION-QA/"+name+".json"));
   var data=UnityEngine.JsonUtility.FromJson<CampaignSave>(text);
   if(text.Contains("\"NextPlan\": null"))data.NextPlan=null;
   if(text.Contains("\"CurrentResult\": null"))data.CurrentResult=null;
   return data;
  }
  private static bool Decode(string name,out CampaignSave save)
  {var codec=new JsonCampaignSaveCodec();if(!codec.TryDecode(codec.Encode(Raw(name)),out var decoded)){save=null;return false;}bool ok=CampaignSaveValidator.TryMigrate(decoded,out save,out var reason);if(!ok)throw new Exception(name+": "+reason+"; window="+SimulationRules.DefaultLateWindowTicks+"; saved="+decoded.CurrentResult?.LateWindowTicks+"; ontime="+decoded.CurrentResult?.OnTimeDelivered+"; goal="+decoded.CurrentResult?.GoalDelivered+"; delivered="+decoded.CurrentResult?.Delivered+"; late="+decoded.CurrentResult?.LateDelivered);return true;}
  [TestCase(7,20,14,2400)] [TestCase(8,22,16,3000)]
  public void ExtendedDemandAndForecastAgreeForEveryAllowedMenu(int shift,int demand,int goal,int close)
  {
   Assert.That(ShiftDefinition.Baseline[shift-1].DemandCount,Is.EqualTo(demand));Assert.That(ShiftDefinition.Baseline[shift-1].Goal,Is.EqualTo(goal));
   Assert.That(ShiftDemandProfiles.CloseTick(shift),Is.EqualTo(close));
   var phases=ShiftDemandProfiles.Phases(shift);Assert.That(phases.Sum(p=>p.Count),Is.EqualTo(demand));Assert.That(phases.Last().UntilTick,Is.EqualTo(close));
   var ids=RHK.Orders.PlanningRecipes.All.Select(r=>r.Id).ToArray();
   for(int a=0;a<ids.Length;a++)for(int b=a+1;b<ids.Length;b++)for(int c=b+1;c<ids.Length;c++)
   {
    var menu=new[]{ids[a],ids[b],ids[c]};if(!CampaignScenarios.MenuAllowed(shift,menu))continue;
    foreach(uint seed in new uint[]{1,7,8,42,99})
    {
     var generated=CampaignScenarios.Generate(shift,seed,menu);
     Assert.That(generated.Count,Is.EqualTo(demand));Assert.That(generated.All(r=>r.AtTick<ShiftDemandProfiles.Rules(shift).AcceptUntilTick),Is.True);
     Assert.That(generated.Select(r=>r.Id).Distinct().Count(),Is.EqualTo(demand));
     foreach(var phase in phases)Assert.That(generated.Count(r=>r.AtTick>=phase.FromTick&&r.AtTick<phase.UntilTick),Is.EqualTo(phase.Count));
     foreach(int tick in phases.Select(p=>p.FromTick).Concat(new[]{close,close+100}))
     {var forecast=CampaignScenarios.Outlook(shift,seed,menu,tick);Assert.That(forecast.NextBurstTick.HasValue?forecast.NextBurstTick.Value>tick:true,Is.True);}
    }
   }
  }
  [Test] public async Task LegacyCompletedSixResumesAtItsResultAndCanAdvanceWithoutLosingWalletOrStock()
  {
   var codec=new JsonCampaignSaveCodec();var raw=Raw("legacy-complete-6");
   Assert.That(raw.CampaignComplete,Is.True);Assert.That(CampaignSaveValidator.TryValidate(raw,out var why),Is.True,why);
   Assert.That(Decode("legacy-complete-6",out var migrated),Is.True);
   Assert.That(migrated.CampaignComplete,Is.False);Assert.That(migrated.CurrentResult.Stars,Is.EqualTo(3));
   Assert.That(migrated.CurrentResult.Money,Is.EqualTo(raw.CurrentResult.Money));Assert.That(migrated.CurrentResult.DeliveredElapsedTicks,Is.EqualTo(raw.CurrentResult.DeliveredElapsedTicks));
   var repository=new MemoryCampaignRepository{Primary=codec.Encode(raw)};
   using var controller=new CampaignController(repository,codec);
   Assert.That((await controller.InitializeAsync(CancellationToken.None)).Succeeded,Is.True);
   Assert.That(controller.CurrentSession.Snapshot.Campaign.IsComplete,Is.False);
   Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.Navigate,page:GamePage.Upgrades),CancellationToken.None)).Succeeded,Is.True);
   Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.ConfirmAdvance),CancellationToken.None)).Succeeded,Is.True);
   var next=controller.Export();Assert.That(next.ShiftNumber,Is.EqualTo(7));Assert.That(next.CompletedResults.Length,Is.EqualTo(6));
   Assert.That(next.Checkpoint.Money,Is.EqualTo(raw.CurrentResult.Money));
   CollectionAssert.AreEquivalent(raw.CurrentResult.AvailableStock.Select(s=>s.IngredientId+":"+s.Quantity),next.Checkpoint.Stock.Select(s=>s.IngredientId+":"+s.Quantity));
   Assert.That(codec.TryDecode(codec.Encode(next),out var restored),Is.True);Assert.That(restored.ShiftNumber,Is.EqualTo(7));
  }
  [TestCase(7)] [TestCase(8)] public void PaidPreparationResultsAndRetryKeepTheSameAttemptEconomy(int shift)
  {
   var codec=new JsonCampaignSaveCodec();Assert.That(Decode("prepared-"+shift,out var prepared),Is.True);
   Assert.That(Decode("result-"+shift,out var result),Is.True);
   Assert.That(result.CurrentResult.Stars,Is.EqualTo(3));Assert.That(result.CampaignComplete,Is.EqualTo(shift==8));
   Assert.That(CampaignProgression.CanAdvance(result),Is.EqualTo(shift==7));
   var retry=CampaignProgression.Retry(result);Assert.That(CampaignSaveValidator.TryValidate(retry,out var why),Is.True,why);
   Assert.That(retry.CampaignComplete,Is.False);Assert.That(retry.CurrentResult,Is.Null);
   Assert.That(retry.Checkpoint.Money,Is.EqualTo(prepared.Checkpoint.Money));
   Assert.That(retry.AttemptId,Is.GreaterThan(result.AttemptId));
  }
  [Test] public void CompletionFlagsCannotPretendTheNewCampaignEndsAtSixOrSeven()
  {
   var invalidLegacy=Raw("legacy-complete-6");invalidLegacy.NextPlan=Raw("prepared-7").Plan;Assert.That(CampaignSaveValidator.TryValidate(invalidLegacy,out _),Is.False);
   var codec=new JsonCampaignSaveCodec();Assert.That(Decode("legacy-complete-6",out var sixth),Is.True);
   sixth.CampaignComplete=true;Assert.That(CampaignSaveValidator.TryValidate(sixth,out _),Is.False);
   Assert.That(Decode("result-7",out var seventh),Is.True);seventh.CampaignComplete=true;Assert.That(CampaignSaveValidator.TryValidate(seventh,out _),Is.False);
   Assert.That(Decode("result-8",out var eighth),Is.True);eighth.CampaignComplete=false;Assert.That(CampaignSaveValidator.TryValidate(eighth,out _),Is.False);
  }
 }
}
