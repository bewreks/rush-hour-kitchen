using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Persistence;
using UnityEngine;

namespace RHK.G4.Editor
{
    /// <summary>Balance experiment: production commands and fixed seed, without changing any parameters.</summary>
    public static class BalanceCrewSweep
    {
        [Serializable] private sealed class Row
        {
            public string[] crew;
            public bool started,passed;
            public string rejected;
            public int delivered,lost,missed,money,stars;
            public long waitingStationTicks,waitingChefTicks,transportTicks,workingTicks,deliveredElapsedTicks;
        }
        [Serializable] private sealed class Report
        {
            public string scope="First shift, salad/burger/soup, compact authored layout, forecast cart, no upgrades; headless, not a human playtest";
            public string scenarioVersion=CampaignScenarios.Version;
            public List<Row> rows=new List<Row>();
        }
        public static void Run()
        {
            var report=new Report();string[] roster;
            using(var initial=NewController())roster=initial.CurrentSession.Snapshot.Crew.Select(c=>c.Id).ToArray();
            for(int first=0;first<roster.Length;first++)for(int second=first+1;second<roster.Length;second++)
            {
                using(var controller=NewController())
                {
                    var row=new Row{crew=new[]{roster[first],roster[second]}};report.rows.Add(row);
                    Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));
                    Move(controller,"fridge",0,5,1);Move(controller,"prep-counter",2,5,1);
                    Move(controller,"single-stove",4,5,2);Move(controller,"assembly-counter",6,4,2);
                    foreach(var id in controller.CurrentSession.Snapshot.DraftCrew.ToArray())Act(controller,new GameAction(GameActionKind.ToggleChef,id));
                    foreach(var id in row.crew)Act(controller,new GameAction(GameActionKind.ToggleChef,id));
                    Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Shopping));
                    Act(controller,new GameAction(GameActionKind.ForecastCart));Act(controller,new GameAction(GameActionKind.BuyCart));
                    Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));
                    var start=controller.ExecuteAsync(new GameAction(GameActionKind.Start),CancellationToken.None).GetAwaiter().GetResult();
                    row.started=start.Succeeded;
                    if(!row.started){row.rejected=start.Failure+": "+start.Detail;continue;}
                    var session=controller.CurrentSession;session.AdvanceElapsedMilliseconds(0);
                    for(int tick=0;tick<2400;tick++)session.AdvanceElapsedMilliseconds(100);
                    var saved=controller.WaitForPendingAsync(CancellationToken.None).GetAwaiter().GetResult();
                    if(!saved.Succeeded)throw new InvalidOperationException("Balance result save failed: "+saved.Detail);
                    var result=controller.Export().CurrentResult??throw new InvalidOperationException("No balance result.");
                    row.passed=result.GoalReached;row.delivered=result.Delivered;row.lost=result.Lost;row.missed=result.Missed;row.money=result.Money;row.stars=result.Stars;
                    row.waitingStationTicks=result.WaitingStationTicks;row.waitingChefTicks=result.WaitingChefTicks;row.transportTicks=result.TransportTicks;
                    row.workingTicks=result.WorkingTicks;row.deliveredElapsedTicks=result.DeliveredElapsedTicks;
                }
            }
            string path=Path.GetFullPath("../outputs/BALANCE-V1/first-shift-crew-sweep.json");Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path,JsonUtility.ToJson(report,true));Debug.Log("BALANCE_CREW_SWEEP_COMPLETE cases="+report.rows.Count+" started="+report.rows.Count(r=>r.started));
        }
        private static CampaignController NewController()
        {
            string directory=Path.GetFullPath("../work/balance-probe-"+Guid.NewGuid().ToString("N"));
            var controller=new CampaignController(new CampaignSaveRepository(new FileCampaignTextStorage(directory)),new JsonCampaignSaveCodec());
            try{Act(controller,new GameAction(GameActionKind.InitializeCampaign));Act(controller,new GameAction(GameActionKind.NewCampaign));Act(controller,new GameAction(GameActionKind.SkipTutorial));return controller;}
            catch{controller.Dispose();throw;}
        }
        private static void Move(CampaignController c,string id,int x,int y,int rotation)=>Act(c,new GameAction(GameActionKind.PlaceStation,id,rotation,anchor:new Cell(x,y)));
        private static void Act(CampaignController c,GameAction action)
        {var result=c.ExecuteAsync(action,CancellationToken.None).GetAwaiter().GetResult();if(!result.Succeeded)throw new InvalidOperationException(action.Kind+": "+result.Failure+" "+result.Detail);}
    }
}
