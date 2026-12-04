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
using RHK.Persistence;
using RHK.Orders.Contracts;
using UnityEngine;

namespace RHK.G4.Editor
{
    /// <summary>Actual application/storage campaign probe. Does not claim rendered Web or user acceptance.</summary>
    public static class G4HeadlessProbe
    {
        [Serializable] private sealed class ShiftResult
        {
            public int shift, delivered, lost, missed, money, goal, stars, purchase, revenue;
            public long waitingStationTicks,waitingChefTicks,transportTicks,workingTicks,deliveredElapsedTicks;
            public int peakActiveOrders, scheduledPatienceWindowUpperBound;
            public int[] demandArrivalTicks;
            public string[] menu;
            public string[] crew;
            public int ownedUpgrades;
            public bool passed;
        }
        [Serializable] private sealed class Result
        {
            public string kind = "actual CampaignController/PlayableSession plus file storage and Unity codec; not rendered Web/user/audio acceptance";
            public string scenarioVersion = CampaignScenarios.Version;
            public List<ShiftResult> shifts = new List<ShiftResult>();
            public bool complete, reloadMatches;
            public int unlockedRecipes;
            public StationSave[] authoredPlan;
            public string error;
        }
        public static void Run()=>RunTo("../outputs/G4-QA/headless-campaign.json");
        public static void RunBalanceBaseline()=>RunTo("../outputs/BALANCE-V1/baseline-campaign.json");
        private static void RunTo(string reportPath)
        {
            var report = new Result();
            string directory = Path.GetFullPath("../work/g4-probe-" + Guid.NewGuid().ToString("N"));
            var repository = new CampaignSaveRepository(new FileCampaignTextStorage(directory));
            var codec = new JsonCampaignSaveCodec();
            try
            {
                using (var controller = new CampaignController(repository, codec))
                {
                    Check(controller, new GameAction(GameActionKind.InitializeCampaign));
                    Check(controller, new GameAction(GameActionKind.NewCampaign));
                    Check(controller, new GameAction(GameActionKind.SkipTutorial));
                    Check(controller, new GameAction(GameActionKind.Navigate, page: GamePage.Kitchen));
                    Move(controller, "fridge", 0, 5, 1);
                    Move(controller, "prep-counter", 2, 5, 1);
                    Move(controller, "single-stove", 4, 5, 2);
                    Move(controller, "assembly-counter", 6, 4, 2);
                    report.authoredPlan = controller.Export().Plan.Stations;
                    Check(controller, new GameAction(GameActionKind.Navigate, page: GamePage.Menu));
                    for (int shift = 1; shift <= 6; shift++)
                    {
                        string[] menu = shift < 3 ? new[] { "salad", "burger", "soup" }
                            : shift == 3 ? new[] { "salad", "burger", "sandwich" }
                            : shift == 4 ? new[] { "salad", "sandwich", "stew" }
                            : new[] { "salad", "sandwich", "cheese-salad" };
                        SetMenu(controller, menu);
                        Check(controller, new GameAction(GameActionKind.Navigate, page: GamePage.Shopping));
                        Check(controller, new GameAction(GameActionKind.ForecastCart));
                        Check(controller, new GameAction(GameActionKind.BuyCart));
                        Check(controller, new GameAction(GameActionKind.Navigate, page: GamePage.Kitchen));
                        if (shift == 5)
                        {
                            Check(controller, new GameAction(GameActionKind.ToggleChef, "timur"));
                            Check(controller, new GameAction(GameActionKind.ToggleChef, "sonya"));
                        }
                        Check(controller, new GameAction(GameActionKind.Start));
                        var session = controller.CurrentSession;
                        Require(session.Snapshot.Shift.Phase == ShiftPhase.Running, "Live Start did not retain the running candidate.");
                        session.AdvanceElapsedMilliseconds(0);
                        int peakActiveOrders = session.Snapshot.Shift.Orders.Count(o => o.Status == OrderStatus.Active);
                        for (int tick = 0; tick < 2400; tick++)
                        {
                            session.AdvanceElapsedMilliseconds(100);
                            peakActiveOrders = Math.Max(peakActiveOrders, session.Snapshot.Shift.Orders.Count(o => o.Status == OrderStatus.Active));
                        }
                        var schedule = CampaignScenarios.Generate(shift, CampaignScenarios.Seed(shift), menu);
                        int scheduleUpperBound = schedule.Max(d => schedule.Count(other => other.AtTick <= d.AtTick && other.AtTick > d.AtTick - 650));
                        Require(controller.WaitForPendingAsync(CancellationToken.None).GetAwaiter().GetResult().Succeeded, "Result save failed.");
                        var state = controller.Export();
                        Require(state.ResultPending && state.CurrentResult != null, "Missing committed result.");
                        var result = state.CurrentResult;
                        report.shifts.Add(new ShiftResult { shift = shift, delivered = result.Delivered, lost = result.Lost,
                            missed = result.Missed, money = result.Money, goal = session.Snapshot.Campaign.Goal, stars = result.Stars,
                            purchase = result.PurchaseCost, revenue = result.Revenue, waitingStationTicks=result.WaitingStationTicks, waitingChefTicks=result.WaitingChefTicks, transportTicks=result.TransportTicks, workingTicks=result.WorkingTicks, deliveredElapsedTicks=result.DeliveredElapsedTicks, menu = menu, crew = session.Snapshot.DraftCrew.ToArray(),
                            ownedUpgrades = state.Checkpoint.Upgrades, passed = result.GoalReached,
                            peakActiveOrders = peakActiveOrders, scheduledPatienceWindowUpperBound = scheduleUpperBound,
                            demandArrivalTicks = schedule.Select(d => d.AtTick).OrderBy(t => t).ToArray() });
                        Require(result.GoalReached, "Authored campaign plan failed at shift " + shift + ": " + result.Delivered + "/" + session.Snapshot.Campaign.Goal);
                        if (shift == 6) break;
                        Check(controller, new GameAction(GameActionKind.Navigate, page: GamePage.Upgrades));
                        UpgradeFlags upgrade = shift == 1 ? UpgradeFlags.SharpKnife : shift == 2 ? UpgradeFlags.Training
                            : shift == 3 ? UpgradeFlags.Assembly : shift == 4 ? UpgradeFlags.PowerfulBurner : UpgradeFlags.None;
                        Check(controller, new GameAction(GameActionKind.SelectUpgrade, value: (int)upgrade));
                        Check(controller, new GameAction(GameActionKind.ConfirmAdvance));
                    }
                    report.complete = controller.Export().CampaignComplete;
                    report.unlockedRecipes = controller.CurrentSession.Snapshot.Recipes.Count(r => r.Unlocked);
                    using (var reloaded = new CampaignController(repository, codec))
                    {
                        Check(reloaded, new GameAction(GameActionKind.InitializeCampaign));
                        var restored = reloaded.Export();
                        report.reloadMatches = restored.CampaignComplete && restored.CurrentResult.Money == controller.Export().CurrentResult.Money
                            && restored.CompletedResults.Length == 5 && restored.ShiftNumber == 6;
                    }
                    Require(report.complete && report.reloadMatches && report.unlockedRecipes == 6, "Full campaign/reload completion differs.");
                }
            }
            catch (Exception exception) { report.error = exception.ToString(); throw; }
            finally
            {
                string path = Path.GetFullPath(reportPath);
                Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, JsonUtility.ToJson(report, true));
                Debug.Log("G4_HEADLESS_CAMPAIGN " + JsonUtility.ToJson(report));
            }
        }
        private static void SetMenu(CampaignController controller, string[] menu)
        {
            foreach (string id in controller.CurrentSession.Snapshot.DraftMenu.Where(id => !menu.Contains(id)).ToArray())
                Check(controller, new GameAction(GameActionKind.ToggleRecipe, id));
            foreach (string id in menu.Where(id => !controller.CurrentSession.Snapshot.DraftMenu.Contains(id)))
                Check(controller, new GameAction(GameActionKind.ToggleRecipe, id));
        }
        private static void Move(CampaignController controller, string id, int x, int y, int rotation)
            => Check(controller, new GameAction(GameActionKind.PlaceStation, id, rotation, anchor: new Cell(x, y)));
        private static void Check(CampaignController controller, GameAction action)
        {
            // This probe intentionally uses a completed synchronous file adapter and no scene host.
            var result = controller.ExecuteAsync(action, CancellationToken.None).GetAwaiter().GetResult();
            Require(result.Succeeded, action.Kind + ": " + result.Failure + " " + result.Detail);
        }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
