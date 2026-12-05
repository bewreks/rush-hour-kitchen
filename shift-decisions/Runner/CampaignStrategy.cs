using System.Threading;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy;
using RHK.Economy.Contracts;
using RHK.Kitchen.Contracts;

namespace RHK.ShiftDecisions;

public sealed class RunnerSaveCodec:ICampaignSaveCodec
{
    public string Encode(CampaignSave save)
    {if(!CampaignSaveValidator.TryValidate(save,out var reason))throw new ArgumentException(reason);return DataJson.Write(save);}
    public bool TryDecode(string json,out CampaignSave save)
    {try{save=System.Text.Json.JsonSerializer.Deserialize<CampaignSave>(json,DataJson.Options);return CampaignSaveValidator.TryValidate(save,out _);}catch{save=null;return false;}}
}
public sealed class RunnerRepository:ISaveRepository
{
    public string Primary,Backup;
    public Task<SaveReadResult> ReadAsync(CancellationToken token){token.ThrowIfCancellationRequested();return Task.FromResult(new SaveReadResult(true,Primary,Backup));}
    public Task<SaveWriteResult> WriteAsync(string primary,string backup,CancellationToken token)
    {token.ThrowIfCancellationRequested();Primary=primary;if(backup!=null)Backup=backup;return Task.FromResult(new SaveWriteResult(true));}
}
public sealed class CampaignOutcome
{
    public string id,profile,profileVersion,configHash,pair,layout,assignment,status,failure;
    public int seedBase;
    public int[] actualSeedVector={1,2,3,4,5,6};
    public int[] requestedSeedVector=>Enumerable.Range(seedBase,6).ToArray();
    public int? stopShift;
    public List<InputCase> preparations=new();
    public CampaignSave failureSnapshot;
    public int? finalMoney;
    public bool complete;
    public List<RunResult> shifts=new();
    public List<object> interventions=new();
}
public static class CampaignStrategy
{
    public static string[] Menu(int n)=>n==5?new[]{"salad","sandwich","cheese-salad"}:n==6?new[]{"salad","sandwich","burger"}:new[]{"salad","burger","soup"};
    public static string[] ReferenceCrew(int n)=>n==5?new[]{"anya","misha"}:n==6?new[]{"anya","sonya"}:n>=3?new[]{"sonya","lev"}:new[]{"anya","timur"};
    public static UpgradeFlags UpgradeAfter(int n)=>n==4?UpgradeFlags.SharpKnife:n==5?UpgradeFlags.Training:UpgradeFlags.None;
    public static CampaignOutcome Run(string profile,string version,string hash,string[] pair,string arrangement,bool swapped,int seedBase,
        Func<ISaveRepository,ICampaignSaveCodec,CampaignController> factory,List<InputCase> goldenSnapshots=null,string evidenceFolder=null,string tacticName="none")
    {
        var outcome=new CampaignOutcome{id="campaign-"+string.Join("+",pair)+"-"+arrangement+"-"+(swapped?"swapped":"ordinal")+"-seed"+seedBase,profile=profile,profileVersion=version,configHash=hash,pair=string.Join("+",pair),layout=arrangement,assignment=swapped?"swapped":"ordinal",seedBase=seedBase};
        if(seedBase!=1)
        {
            outcome.actualSeedVector=null;
            outcome.status="NOT_RUN";outcome.failure="CampaignSaveValidator requires Seed == CampaignScenarios.Seed(ShiftNumber), including stored results. Only the authored vector [1,2,3,4,5,6] is legal; changing this would change campaign rules.";
            return outcome;
        }
        var codec=new RunnerSaveCodec();var repository=new RunnerRepository();
        var initial=CampaignRules.NewCampaign(outcome.id);repository.Primary=codec.Encode(initial);
        using var c=factory(repository,codec);
        string operation="Initialize";
        try
        {
            Act(c,new GameAction(GameActionKind.InitializeCampaign));Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Menu));Act(c,new GameAction(GameActionKind.SkipTutorial));
            if(c.Export().Checkpoint.Money!=500||c.Export().Checkpoint.Equipment.Length!=0)throw new InvalidOperationException("Campaign did not start with the actual empty 500-budget checkpoint.");
            Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));
            foreach(var kind in new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly})Act(c,new GameAction(GameActionKind.BuyEquipment,value:(int)kind));
            for(int n=1;n<=6;n++)
            {
                outcome.stopShift=n;
                operation="Prepare shift "+n;
                Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Menu));SetMenu(c,Menu(n));
                var team=goldenSnapshots!=null?ReferenceCrew(n):swapped?pair.Reverse().ToArray():pair;
                Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));
                if(n==5)Act(c,new GameAction(GameActionKind.BuyEquipment,value:(int)StationKind.Prep));
                if(goldenSnapshots!=null)DeployReference(c,n);else Deploy(c,n,arrangement);
                SetCrew(c,team);
                Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Shopping));Act(c,new GameAction(GameActionKind.ForecastCart));
                Act(c,new GameAction(GameActionKind.BuyCart));Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));
                var saved=c.Export();var input=Inputs.FromPreparedCampaign(saved);input.layout=arrangement;input.assignment=outcome.assignment;
                input.crew=saved.Plan.ConfirmedCrew.Select(a=>new ChefInput(a.ChefId,a.ZoneId,a.X,a.Y)).ToArray();input.id=outcome.id+"-shift"+n;input.kind="continuous-official-campaign";
                outcome.preparations.Add(input);
                if(goldenSnapshots!=null)
                {
                    var gold=input.Clone();gold.scenario="official-shift-"+n;gold.kind="independent-official-campaign-snapshot";
                    goldenSnapshots.Add(gold);
                }
                if(evidenceFolder!=null){Directory.CreateDirectory(evidenceFolder);File.WriteAllText(Path.Combine(evidenceFolder,input.id+"-prepared-save.json"),codec.Encode(saved));}
                var start=c.ExecuteAsync(new GameAction(GameActionKind.Start),CancellationToken.None).GetAwaiter().GetResult();
                var result=Measurements.Header(input,profile,version,hash);
                if(!start.Succeeded)
                {
                    result.status="INVALID_START";result.failure=start.Failure+" "+start.Detail+"; "+string.Join("; ",c.CurrentSession.Snapshot.Issues.Where(i=>i.BlocksStart).Select(i=>i.Failure+":"+i.EntityId));
                    outcome.shifts.Add(result);outcome.status="INVALID_START";outcome.failure=result.failure;outcome.finalMoney=c.CurrentSession.Snapshot.Shift.Money;return outcome;
                }
                var tactic=new Tactic(tacticName);
                var observation=new Observation(c.CurrentSession.Snapshot.Shift,c.CurrentSession.Snapshot.Layout);
                c.CurrentSession.AdvanceElapsedMilliseconds(0);
                while(c.CurrentSession.Snapshot.Shift.Phase==ShiftPhase.Running)
                {
                    var before=c.CurrentSession.Snapshot.Shift;
                    if(before.PauseReasons!=PauseReason.None)throw new InvalidOperationException("Unexpected pause in automatic campaign.");
                    tactic.Step(c);observation.Interval(before);int steps=c.CurrentSession.AdvanceElapsedMilliseconds(100);
                    if(steps!=1)throw new InvalidOperationException("Campaign runner did not advance one actual kernel tick.");
                }
                var pending=c.WaitForPendingAsync(CancellationToken.None).GetAwaiter().GetResult();if(!pending.Succeeded)throw new InvalidOperationException("Result persistence: "+pending.Failure+" "+pending.Detail);
                var final=c.CurrentSession.Snapshot;Measurements.Fill(result,final.Shift,final.Report??throw new InvalidOperationException("Kernel report missing."),observation);outcome.shifts.Add(result);outcome.interventions.Add(new{shift=n,actions=tactic.Commands});outcome.finalMoney=result.money;
                if(evidenceFolder!=null)File.WriteAllText(Path.Combine(evidenceFolder,input.id+"-result.json"),DataJson.Write(new{profile,profileVersion=version,configurationHash=hash,result,events=final.Shift.Events,persistedCampaign=c.Export()}));
                if(!final.Shift.GoalReached){outcome.status="FAILED_GOAL";outcome.failure="Shift "+n+": "+final.Shift.Delivered+"/"+final.Shift.Goal+", money="+final.Shift.Money;return outcome;}
                if(n==6)break;
                operation="Advance after shift "+n;
                Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Upgrades));Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Menu));SetMenu(c,Menu(n+1));
                Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Upgrades));Act(c,new GameAction(GameActionKind.SelectUpgrade,value:(int)UpgradeAfter(n)));Act(c,new GameAction(GameActionKind.ConfirmAdvance));
            }
            outcome.complete=c.Export().CampaignComplete;outcome.status=outcome.complete?"COMPLETE":"FAILED_PROGRESSION";
            if(!outcome.complete)outcome.failure="Actual controller did not mark campaign complete.";
        }
        catch(StrategyFailure e){outcome.status="STRATEGY_UNAFFORDABLE_OR_INVALID";outcome.failure=operation+" / "+e.Message;outcome.finalMoney=c.CurrentSession.Snapshot.Shift.Money;outcome.failureSnapshot=c.Export();}
        return outcome;
    }
    private static void Deploy(CampaignController c,int n,string arrangement)
    {
        foreach(var item in c.CurrentSession.Snapshot.Equipment.Owned.Where(i=>i.IsDeployed).ToArray())Act(c,new GameAction(GameActionKind.StoreEquipment,item.Id));
        var saved=c.Export();var template=Inputs.FromPreparedCampaign(saved);
        template.stations=template.stations.Where(s=>s.kind==StationKind.Hatch).Concat(saved.Checkpoint.Equipment.Select(e=>new StationInput(e.Id,"kitchen",(StationKind)e.Kind,0,0,0))).ToArray();
        var plan=Inputs.Arrangement(template,arrangement);
        foreach(var station in plan.stations.Where(s=>s.kind!=StationKind.Hatch))Act(c,new GameAction(GameActionKind.DeployEquipment,station.id,station.rotation,anchor:new Cell(station.x,station.y)));
    }
    private static void DeployReference(CampaignController c,int n)
    {
        // Existing published six-shift probe's plan; not selected from experimental outcomes.
        foreach(var item in c.CurrentSession.Snapshot.Equipment.Owned.Where(i=>i.IsDeployed).ToArray())Act(c,new GameAction(GameActionKind.StoreEquipment,item.Id));
        int[][] coords=n<=2?new[]{new[]{0,5,1},new[]{2,5,1},new[]{4,5,2},new[]{6,4,2}}:n<=4?new[]{new[]{6,6,2},new[]{3,6,3},new[]{3,1,2},new[]{0,1,2}}:n==5?new[]{new[]{3,2,1},new[]{8,2,3},new[]{5,2,2},new[]{0,1,1}}:new[]{new[]{2,5,3},new[]{5,2,1},new[]{3,2,2},new[]{8,3,3}};
        var kinds=new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly};
        for(int i=0;i<kinds.Length;i++){var item=c.CurrentSession.Snapshot.Equipment.Owned.First(e=>e.Kind==kinds[i]);var p=coords[i];Act(c,new GameAction(GameActionKind.DeployEquipment,item.Id,p[2],anchor:new Cell(p[0],p[1])));}
        if(n>=5){var prep=c.CurrentSession.Snapshot.Equipment.Owned.First(e=>e.Kind==StationKind.Prep&&!e.IsDeployed);Act(c,new GameAction(GameActionKind.DeployEquipment,prep.Id,n==5?0:3,anchor:n==5?new Cell(0,4):new Cell(1,2)));}
    }
    private static void SetMenu(CampaignController c,string[] menu)
    {
        foreach(var id in c.CurrentSession.Snapshot.DraftMenu.Except(menu).ToArray())Act(c,new GameAction(GameActionKind.ToggleRecipe,id));
        foreach(var id in menu.Except(c.CurrentSession.Snapshot.DraftMenu).ToArray())Act(c,new GameAction(GameActionKind.ToggleRecipe,id));
    }
    private static void SetCrew(CampaignController c,string[] crew)
    {
        foreach(var id in c.CurrentSession.Snapshot.DraftCrew.ToArray())Act(c,new GameAction(GameActionKind.ToggleChef,id));
        foreach(var id in crew)Act(c,new GameAction(GameActionKind.ToggleChef,id));
    }
    private static void Act(CampaignController c,GameAction action)
    {var r=c.ExecuteAsync(action,CancellationToken.None).GetAwaiter().GetResult();if(!r.Succeeded)throw new StrategyFailure(action.Kind+" "+action.TargetId+": "+r.Failure+" "+r.Detail);}
    private sealed class StrategyFailure:Exception {public StrategyFailure(string message):base(message){}}
}
