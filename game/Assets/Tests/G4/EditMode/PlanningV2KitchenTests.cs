using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Staff.Contracts;

namespace RHK.Tests.G4
{
    public sealed class PlanningV2KitchenTests
    {
        [TestCase(1,"A",0,1)] [TestCase(2,"A",0,1)]
        [TestCase(3,"B",4,1)] [TestCase(4,"B",4,1)]
        [TestCase(5,"C",6,2)] [TestCase(6,"C",6,2)]
        public void V2_ROOM_001_AuthoredRoomHasOnlyItsFixedWindowsAndEveryWindowIsReachable(int shift,string id,int blocked,int windows)
        {
            var room=CampaignKitchenConfigurations.CreateLayout(shift);
            Assert.That(CampaignKitchenConfigurations.Id(shift),Is.EqualTo(id));
            Assert.That(room.Width,Is.EqualTo(10));Assert.That(room.Height,Is.EqualTo(8));
            Assert.That(room.Blocked.Count,Is.EqualTo(blocked));Assert.That(room.Stations.Count,Is.EqualTo(windows));
            Assert.That(room.Stations.All(s=>s.IsFixed&&s.Kind==StationKind.Hatch),Is.True);
            Assert.That(room.Stations.Select(s=>s.Id),Is.Unique);
            foreach(var hatch in room.Stations)
            {
                Assert.That(hatch.Anchor.Y,Is.EqualTo(8),"The fixed window occupies the wall, not a floor row.");
                Assert.That(hatch.Access.Y,Is.EqualTo(7));
                var path=KitchenNavigation.FindPath(room,"kitchen",room.Zones.Single().Entry,hatch.Access);
                Assert.That(path.Count,Is.GreaterThan(0),hatch.Id);
                Assert.That(path.All(c=>!room.Blocked.Contains(c)),Is.True);
            }
        }
        [Test] public void V2_ROOM_002_IslandAndDividerDifferAndFrontPassageConnectsBothServingPockets()
        {
            var island=CampaignKitchenConfigurations.CreateLayout(3);var divided=CampaignKitchenConfigurations.CreateLayout(5);
            CollectionAssert.AreEquivalent(new[]{new Cell(4,3),new Cell(5,3),new Cell(4,4),new Cell(5,4)},island.Blocked);
            CollectionAssert.AreEquivalent(new[]{new Cell(4,5),new Cell(5,5),new Cell(4,6),new Cell(5,6),new Cell(4,7),new Cell(5,7)},divided.Blocked);
            var west=divided.Stations.Single(s=>s.Id=="serving-hatch-west");var east=divided.Stations.Single(s=>s.Id=="serving-hatch-east");
            var path=KitchenNavigation.FindPath(divided,"kitchen",west.Access,east.Access);
            Assert.That(path,Is.Not.Empty);Assert.That(path.Any(c=>c.Y<5),Is.True,"The actual route must go around the divider through the common front aisle.");
        }
        [TestCase(5)] [TestCase(6)]
        public void V2_ROOM_003_ScheduleAssignsBothRealServingTargetsDeterministically(int shift)
        {
            var menu=shift==5?new[]{"salad","sandwich","cheese-salad"}:new[]{"salad","burger","soup"};
            var a=CampaignScenarios.Generate(shift,CampaignScenarios.Seed(shift),menu);
            var b=CampaignScenarios.Generate(shift,CampaignScenarios.Seed(shift),menu.Reverse());
            CollectionAssert.AreEquivalent(new[]{"serving-hatch-west","serving-hatch-east"},a.Select(d=>d.ServingTargetId).Distinct());
            CollectionAssert.AreEqual(a.Select(d=>$"{d.Id}/{d.AtTick}/{d.RecipeId}/{d.ServingTargetId}"),b.Select(d=>$"{d.Id}/{d.AtTick}/{d.RecipeId}/{d.ServingTargetId}"));
            var realIds=CampaignKitchenConfigurations.CreateLayout(shift).Stations.Select(s=>s.Id).ToArray();
            Assert.That(a.All(d=>realIds.Contains(d.ServingTargetId)),Is.True);
        }
        [Test] public void V2_ROUTE_001_TwoColdChefsActuallyCookColdSandwichAndDeliverEachOrderToItsSpecifiedWindow()
        {
            var room=ColdRoom();
            var demand=new[]{new DemandRequest(1,1,"sandwich","serving-hatch-west"),new DemandRequest(2,400,"salad","serving-hatch-east")};
            var crew=new[]{new ChefAssignment("anya","kitchen",new Cell(2,0)),new ChefAssignment("misha","kitchen",new Cell(3,0))};
            var stock=new[]{"vegetables","greens","bun","meat","broth","cheese"}.Select(id=>new StockItem("kitchen",id,20));
            using(var sim=new ShiftSimulation(new ShiftSetup(1,room,new[]{"salad","sandwich","cheese-salad"},crew,new AttemptCheckpoint(200,stock),demand,
                completedShifts:4,recipes:PlanningRecipes.All,catalogVersion:PlanningRecipes.Version,goal:2)))
            {
                Assert.That(sim.ValidatePreparation().Where(i=>i.BlocksStart),Is.Empty);
                Assert.That(sim.Execute(new ShiftCommand(1,1,ShiftCommandKind.Start)).Succeeded,Is.True);
                var observed=new Dictionary<long,HashSet<string>>();
                while(sim.Snapshot.Phase!=ShiftPhase.Closed)
                {
                    Assert.That(sim.Step(),Is.True);
                    foreach(var task in sim.Snapshot.Tasks.Where(t=>t.Kind==TaskKind.Serve))
                    {
                        if(!observed.ContainsKey(task.OrderId))observed[task.OrderId]=new HashSet<string>();
                        observed[task.OrderId].Add(task.StationId);
                    }
                    Assert.That(sim.Snapshot.Tasks.Any(t=>t.StationId=="stove"),Is.False);
                    foreach(var chef in sim.Snapshot.Chefs)Assert.That(room.Blocked.Contains(chef.Position),Is.False);
                }
                Assert.That(sim.Snapshot.Delivered,Is.EqualTo(2));Assert.That(sim.Snapshot.Lost,Is.Zero);
                foreach(var request in demand)
                {
                    Assert.That(observed.ContainsKey(request.Id),Is.True,"A real serving task must execute for each order.");
                    CollectionAssert.AreEquivalent(new[]{request.ServingTargetId},observed[request.Id]);
                    Assert.That(sim.Snapshot.Orders.Single(o=>o.Id==request.Id).ServingTargetId,Is.EqualTo(request.ServingTargetId));
                }
            }
        }
        [Test] public void V2_ROUTE_002_MissingAssignedServingTargetBlocksStartInsteadOfSilentlyUsingTheOtherWindow()
        {
            var room=ColdRoom();var stock=new[]{"vegetables","greens","bun","meat","broth","cheese"}.Select(id=>new StockItem("kitchen",id,20));
            using(var sim=new ShiftSimulation(new ShiftSetup(1,room,new[]{"salad","sandwich","cheese-salad"},
                new[]{new ChefAssignment("anya","kitchen",new Cell(2,0)),new ChefAssignment("misha","kitchen",new Cell(3,0))},
                new AttemptCheckpoint(200,stock),new[]{new DemandRequest(1,1,"sandwich","missing-window")},
                completedShifts:4,recipes:PlanningRecipes.All,catalogVersion:PlanningRecipes.Version)))
            {
                Assert.That(sim.ValidatePreparation().Any(i=>i.BlocksStart&&i.Failure==FailureCode.Unreachable),Is.True);
                Assert.That(sim.Execute(new ShiftCommand(1,1,ShiftCommandKind.Start)).Succeeded,Is.False);
                Assert.That(sim.Snapshot.Phase,Is.EqualTo(ShiftPhase.Preparation));Assert.That(sim.Snapshot.Stock.Sum(s=>s.Reserved),Is.Zero);
            }
        }
        [Test] public void V2_CAPACITY_001_TwoIndependentlyOwnedPrepStationsCanWorkAtTheSameTime()
        {
            var room=ColdRoom().Replace(new StationPlacement("second-prep","kitchen",StationKind.Prep,new Cell(0,5)));
            var stock=new[]{"vegetables","greens","bun","meat","broth","cheese"}.Select(id=>new StockItem("kitchen",id,20));
            using(var sim=new ShiftSimulation(new ShiftSetup(1,room,new[]{"salad","sandwich","cheese-salad"},
                new[]{new ChefAssignment("anya","kitchen",new Cell(2,0)),new ChefAssignment("misha","kitchen",new Cell(3,0))},
                new AttemptCheckpoint(200,stock),new[]{new DemandRequest(1,1,"sandwich","serving-hatch-west"),new DemandRequest(2,1,"sandwich","serving-hatch-east")},
                completedShifts:4,recipes:PlanningRecipes.All,catalogVersion:PlanningRecipes.Version,goal:2)))
            {
                Assert.That(sim.Execute(new ShiftCommand(1,1,ShiftCommandKind.Start)).Succeeded,Is.True);
                bool concurrent=false;
                while(sim.Snapshot.Phase!=ShiftPhase.Closed)
                {
                    Assert.That(sim.Step(),Is.True);
                    var work=sim.Snapshot.Tasks.Where(t=>t.Kind==TaskKind.Work&&t.Phase==TaskPhase.Working&&(t.StationId=="prep"||t.StationId=="second-prep")).ToArray();
                    if(work.Length==2){Assert.That(work.Select(t=>t.StationId),Is.Unique);Assert.That(work.Select(t=>t.ChefId),Is.Unique);concurrent=true;}
                }
                Assert.That(concurrent,Is.True,"Buying a duplicate station must add actual preparation capacity, not just another selectable mesh.");
                Assert.That(sim.Snapshot.Delivered,Is.EqualTo(2));
            }
        }
        private static KitchenLayout ColdRoom()=>CampaignKitchenConfigurations.CreateLayout(5,new[]{
            new StationPlacement("fridge","kitchen",StationKind.Fridge,new Cell(0,2)),
            new StationPlacement("prep","kitchen",StationKind.Prep,new Cell(6,2)),
            new StationPlacement("assembly","kitchen",StationKind.Assembly,new Cell(6,5))});
    }
}
