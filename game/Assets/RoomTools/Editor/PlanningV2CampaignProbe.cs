using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Persistence;
using UnityEngine;
namespace RHK.RoomsV2.Editor
{
    /// <summary>Real controller/file-store campaign, with no grants or altered economic rules.</summary>
    public static class PlanningV2CampaignProbe
    {
        [Serializable] public sealed class ShiftCheck
        {
            public int shift,startMoney,foodCost,equipmentCost,money,delivered,goal,lost,missed,revenue,fixedCosts,fines,upgrades;public StockSave[] stockBefore;
            public long stationWait,chefWait,transport,working;public uint seed;
            public string room;public string[] menu,crew;public EquipmentSave[] owned;public StationSave[] layout;public bool passed,reloadMatches;
        }
        [Serializable] public sealed class Comparison {public string name;public ShiftCheck first,second;public bool sameMenuCrewStockOwnershipAndBudget;public long transportDelta,stationWaitDelta,chefWaitDelta;public int deliveredDelta;}
        [Serializable] public sealed class Report
        {
            public string kind="Actual CampaignController + FileCampaignTextStorage + JsonCampaignSaveCodec; no grants, no rendered/browser claim";
            public string scenario=CampaignScenarios.Version;public int initialMoney;public bool initiallyEmpty,complete,reloadMatches;
            public List<ShiftCheck> shifts=new List<ShiftCheck>();public List<Comparison> comparisons=new List<Comparison>();public string error;
        }
        public static void Run()
        {
            var report=new Report();CampaignSave seedA=null,seedC=null;string directory=Path.GetFullPath("../work/planning-v2-campaign-"+Guid.NewGuid().ToString("N"));
            var repository=new CampaignSaveRepository(new FileCampaignTextStorage(directory));var codec=new JsonCampaignSaveCodec();
            try
            {
                using(var controller=new CampaignController(repository,codec))
                {
                    Act(controller,new GameAction(GameActionKind.InitializeCampaign));Act(controller,new GameAction(GameActionKind.NewCampaign));Act(controller,new GameAction(GameActionKind.SkipTutorial));
                    report.initialMoney=controller.CurrentSession.Snapshot.Shift.Money;report.initiallyEmpty=controller.Export().Checkpoint.Equipment.Length==0&&controller.Export().Plan.Stations.All(s=>s.IsFixed);
                    Require(report.initialMoney==500&&report.initiallyEmpty,"New campaign must begin empty with 500.");
                    Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));
                    foreach(var kind in new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly})Act(controller,new GameAction(GameActionKind.BuyEquipment,value:(int)kind));
                    Require(controller.CurrentSession.Snapshot.Shift.Money==220,"First line must cost exactly 280.");seedA=controller.Export();
                    for(int shift=1;shift<=6;shift++)
                    {
                        string[] menu=Menu(shift);Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Menu));SetMenu(controller,menu);
                        int beforeEquipment=controller.CurrentSession.Snapshot.Shift.Money;
                        if(shift==5)Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));
                        if(shift==5)Act(controller,new GameAction(GameActionKind.BuyEquipment,value:(int)StationKind.Prep));
                        if(shift==5)seedC=controller.Export();
                        int capital=beforeEquipment-controller.CurrentSession.Snapshot.Shift.Money+(shift==1?280:0);
                        Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));DeployPlan(controller,shift);
                        SetCrew(controller,shift==5?new[]{"anya","misha"}:shift==6?new[]{"anya","sonya"}:shift>=3?new[]{"sonya","lev"}:new[]{"anya","timur"});
                        Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Shopping));Act(controller,new GameAction(GameActionKind.ForecastCart));
                        int food=controller.CurrentSession.Snapshot.CartCost;int startMoney=controller.CurrentSession.Snapshot.Shift.Money;
                        Act(controller,new GameAction(GameActionKind.BuyCart));Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));
                        var setup=controller.Export();Act(controller,new GameAction(GameActionKind.Start));var session=controller.CurrentSession;
                        Require(session.Snapshot.Shift.Phase==ShiftPhase.Running,"Start must enter Running.");session.AdvanceElapsedMilliseconds(0);
                        for(int tick=0;tick<2400;tick++)session.AdvanceElapsedMilliseconds(100);
                        Require(controller.WaitForPendingAsync(CancellationToken.None).GetAwaiter().GetResult().Succeeded,"Result persistence failed.");
                        var state=controller.Export();Require(state.ResultPending&&state.CurrentResult!=null,"Result not committed.");var result=state.CurrentResult;Require(result.Money==startMoney-food+result.Revenue-result.FixedCosts-result.Fines,"Financial reconciliation differs "+shift);
                        var check=new ShiftCheck{shift=shift,seed=setup.Seed,startMoney=startMoney,foodCost=food,revenue=result.Revenue,fixedCosts=result.FixedCosts,fines=result.Fines,upgrades=state.Checkpoint.Upgrades,stockBefore=session.Snapshot.Shift.Stock.Select(x=>new StockSave{ZoneId=x.ZoneId,IngredientId=x.IngredientId,Quantity=x.Available+x.Reserved+x.Consumed}).ToArray(),equipmentCost=capital,money=result.Money,delivered=result.Delivered,goal=session.Snapshot.Campaign.Goal,lost=result.Lost,missed=result.Missed,stationWait=result.WaitingStationTicks,chefWait=result.WaitingChefTicks,transport=result.TransportTicks,working=result.WorkingTicks,room=session.Snapshot.KitchenConfigurationId,menu=menu,crew=setup.Plan.Crew.Select(c=>c.ChefId).ToArray(),owned=state.Checkpoint.Equipment,layout=setup.Plan.Stations,passed=result.GoalReached};
                        using(var reload=new CampaignController(repository,codec))
                        {Act(reload,new GameAction(GameActionKind.InitializeCampaign));var actual=reload.Export();check.reloadMatches=actual.ResultPending&&actual.CurrentResult.Money==result.Money&&actual.CurrentResult.Delivered==result.Delivered&&SameOwnership(state,actual)&&SamePlan(state,actual);}
                        report.shifts.Add(check);Debug.Log("PLANNING_V2_SHIFT "+shift+" delivered="+result.Delivered+" goal="+check.goal+" money="+result.Money);
                        Require(check.reloadMatches,"Per-shift reload mismatch "+shift);Require(result.GoalReached,"Legitimate campaign failed shift "+shift+": "+result.Delivered+"/"+check.goal);
                        if(shift==6)break;
                        Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Upgrades));
                        Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Menu));SetMenu(controller,Menu(shift+1));Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Upgrades));
                        Act(controller,new GameAction(GameActionKind.SelectUpgrade,value:(int)(shift==4?UpgradeFlags.SharpKnife:shift==5?UpgradeFlags.Training:UpgradeFlags.None)));Act(controller,new GameAction(GameActionKind.ConfirmAdvance));
                    }
                    report.complete=controller.Export().CampaignComplete;
                    using(var reload=new CampaignController(repository,codec))
                    {Act(reload,new GameAction(GameActionKind.InitializeCampaign));var state=reload.Export();report.reloadMatches=state.CampaignComplete&&state.ShiftNumber==6&&state.CompletedResults.Length==5&&SameOwnership(state,controller.Export())&&SamePlan(state,controller.Export());}
                    Require(report.complete&&report.reloadMatches,"Campaign completion or reload missing.");
                    report.comparisons.Add(Compare("A: two valid arrangements; identical flow, crew, stock, ownership and budget",seedA,true));
                    report.comparisons.Add(Compare("C: one deployed prep versus two; same owned equipment and all other inputs",seedC,false));
                }
            }
            catch(Exception exception){report.error=exception.ToString();throw;}
            finally{string path=Path.GetFullPath("../outputs/PLANNING-V2-QA/headless-campaign.json");Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,JsonUtility.ToJson(report,true));Debug.Log("PLANNING_V2_CAMPAIGN "+JsonUtility.ToJson(report));}
        }
        static string[] Menu(int n)=>n==5?new[]{"salad","sandwich","cheese-salad"}:n==6?new[]{"salad","sandwich","burger"}:new[]{"salad","burger","soup"};
        static bool SameOwnership(CampaignSave a,CampaignSave b)=>a.Checkpoint.Money==b.Checkpoint.Money&&a.Checkpoint.NextEquipmentId==b.Checkpoint.NextEquipmentId&&a.Checkpoint.Upgrades==b.Checkpoint.Upgrades&&a.Checkpoint.Equipment.OrderBy(e=>e.Id).Select(e=>e.Id+":"+e.Kind).SequenceEqual(b.Checkpoint.Equipment.OrderBy(e=>e.Id).Select(e=>e.Id+":"+e.Kind));
        static bool SamePlan(CampaignSave a,CampaignSave b)=>a.Plan.Stations.OrderBy(s=>s.Id).Select(s=>s.Id+":"+s.Kind+":"+s.ZoneId+":"+s.IsFixed+":"+s.X+":"+s.Y+":"+s.Rotation).SequenceEqual(b.Plan.Stations.OrderBy(s=>s.Id).Select(s=>s.Id+":"+s.Kind+":"+s.ZoneId+":"+s.IsFixed+":"+s.X+":"+s.Y+":"+s.Rotation));
        static Comparison Compare(string name,CampaignSave seed,bool distances)
        {
            var first=Case(seed,false,false);var second=Case(seed,distances,true);
            string Stock(ShiftCheck c)=>string.Join(";",c.stockBefore.OrderBy(x=>x.IngredientId).Select(x=>x.ZoneId+":"+x.IngredientId+":"+x.Quantity));
            string Owned(ShiftCheck c)=>string.Join(";",c.owned.OrderBy(x=>x.Id).Select(x=>x.Id+":"+x.Kind));
            bool identical=first.seed==second.seed&&first.shift==second.shift&&first.startMoney==second.startMoney&&first.foodCost==second.foodCost&&first.upgrades==second.upgrades&&first.menu.SequenceEqual(second.menu)&&first.crew.SequenceEqual(second.crew)&&Stock(first)==Stock(second)&&Owned(first)==Owned(second);
            Require(identical,"Comparison inputs differ: "+name);
            return new Comparison{name=name,first=first,second=second,sameMenuCrewStockOwnershipAndBudget=identical,transportDelta=second.transport-first.transport,stationWaitDelta=second.stationWait-first.stationWait,chefWaitDelta=second.chefWait-first.chefWait,deliveredDelta=second.delivered-first.delivered};
        }
        static ShiftCheck Case(CampaignSave seed,bool distant,bool secondPrep)
        {
            string directory=Path.GetFullPath("../work/planning-v2-comparison-"+Guid.NewGuid().ToString("N"));var storage=new FileCampaignTextStorage(directory);var codec=new JsonCampaignSaveCodec();storage.Write("primary",codec.Encode(CampaignSaveCopy.Clone(seed)));
            using(var c=new CampaignController(new CampaignSaveRepository(storage),codec))
            {
                Act(c,new GameAction(GameActionKind.InitializeCampaign));Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Menu));Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));DeployPlan(c,seed.ShiftNumber,distant,secondPrep);
                SetCrew(c,seed.ShiftNumber==5?new[]{"anya","misha"}:new[]{"anya","timur"});
                Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Shopping));Act(c,new GameAction(GameActionKind.ForecastCart));int cost=c.CurrentSession.Snapshot.CartCost;int money=c.CurrentSession.Snapshot.Shift.Money;
                Act(c,new GameAction(GameActionKind.BuyCart));Act(c,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));var before=c.CurrentSession.Snapshot;var authored=c.Export();
                Act(c,new GameAction(GameActionKind.Start));var session=c.CurrentSession;session.AdvanceElapsedMilliseconds(0);for(int tick=0;tick<2400;tick++)session.AdvanceElapsedMilliseconds(100);
                Require(c.WaitForPendingAsync(CancellationToken.None).GetAwaiter().GetResult().Succeeded,"Comparison save failed");var state=c.Export();var r=state.CurrentResult;Require(r!=null,"Comparison did not close");Require(r.Money==money-cost+r.Revenue-r.FixedCosts-r.Fines,"Comparison financial reconciliation differs");
                bool reloadMatches;using(var reload=new CampaignController(new CampaignSaveRepository(storage),codec)){Act(reload,new GameAction(GameActionKind.InitializeCampaign));var restored=reload.Export();reloadMatches=restored.CurrentResult!=null&&restored.CurrentResult.Money==r.Money&&SameOwnership(state,restored)&&SamePlan(state,restored);Require(reloadMatches,"Comparison reload differs");}
                return new ShiftCheck{shift=seed.ShiftNumber,seed=seed.Seed,startMoney=money,foodCost=cost,money=r.Money,delivered=r.Delivered,goal=session.Snapshot.Campaign.Goal,lost=r.Lost,missed=r.Missed,revenue=r.Revenue,fixedCosts=r.FixedCosts,fines=r.Fines,upgrades=seed.Checkpoint.Upgrades,stockBefore=before.Shift.Stock.Select(x=>new StockSave{ZoneId=x.ZoneId,IngredientId=x.IngredientId,Quantity=x.Available}).ToArray(),stationWait=r.WaitingStationTicks,chefWait=r.WaitingChefTicks,transport=r.TransportTicks,working=r.WorkingTicks,room=before.KitchenConfigurationId,menu=before.DraftMenu.ToArray(),crew=before.DraftCrew.ToArray(),owned=state.Checkpoint.Equipment,layout=authored.Plan.Stations,passed=r.GoalReached,reloadMatches=reloadMatches};
            }
        }
        static void SetMenu(CampaignController c,string[] menu){foreach(var id in c.CurrentSession.Snapshot.DraftMenu.Except(menu).ToArray())Act(c,new GameAction(GameActionKind.ToggleRecipe,id));foreach(var id in menu.Except(c.CurrentSession.Snapshot.DraftMenu).ToArray())Act(c,new GameAction(GameActionKind.ToggleRecipe,id));}
        static void SetCrew(CampaignController c,string[] crew){foreach(var id in c.CurrentSession.Snapshot.DraftCrew.Except(crew).ToArray())Act(c,new GameAction(GameActionKind.ToggleChef,id));foreach(var id in crew.Except(c.CurrentSession.Snapshot.DraftCrew).ToArray())Act(c,new GameAction(GameActionKind.ToggleChef,id));}
        static void DeployPlan(CampaignController c,int n,bool distant=false,bool secondPrep=true)
        {
            foreach(var item in c.CurrentSession.Snapshot.Equipment.Owned.Where(e=>e.IsDeployed).ToArray())Act(c,new GameAction(GameActionKind.StoreEquipment,item.Id));
            int[][] coords=distant?new[]{new[]{8,5,1},new[]{6,5,1},new[]{4,5,2},new[]{1,4,2}}:n<=2?new[]{new[]{0,5,1},new[]{2,5,1},new[]{4,5,2},new[]{6,4,2}}:n<=4?new[]{new[]{6,6,2},new[]{3,6,3},new[]{3,1,2},new[]{0,1,2}}:n==5?new[]{new[]{3,2,1},new[]{8,2,3},new[]{5,2,2},new[]{0,1,1}}:new[]{new[]{2,5,3},new[]{5,2,1},new[]{3,2,2},new[]{8,3,3}};
            var kinds=new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly};
            for(int i=0;i<kinds.Length;i++){var item=c.CurrentSession.Snapshot.Equipment.Owned.First(e=>e.Kind==kinds[i]);var p=coords[i];Act(c,new GameAction(GameActionKind.DeployEquipment,item.Id,p[2],anchor:new Cell(p[0],p[1])));}
            if(n>=5&&secondPrep){var prep=c.CurrentSession.Snapshot.Equipment.Owned.First(e=>e.Kind==StationKind.Prep&&!e.IsDeployed);Act(c,new GameAction(GameActionKind.DeployEquipment,prep.Id,n==5?0:3,anchor:n==5?new Cell(0,4):new Cell(1,2)));}
        }
        static void Act(CampaignController c,GameAction a){var result=c.ExecuteAsync(a,CancellationToken.None).GetAwaiter().GetResult();Require(result.Succeeded,a.Kind+" "+a.TargetId+": "+result.Failure+" "+result.Detail);}
        static void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    }
}
