using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.BalanceLab;
using RHK.BalanceLab.Unity;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Staff;
using RHK.Staff.Contracts;

namespace RHK.Tests.BalanceLab
{
    public sealed class BalancePolicyTests
    {
        private static string Json=>File.ReadAllText("Assets/ChefBalanceLab/Config/chef-balances.json");
        [Test] public void ConfigContainsExactlyFourImmutableProfilesAndExplicitPermissions()
        {
            var r=BalanceRegistry.Parse(Json);CollectionAssert.AreEqual(new[]{"baseline","variant-1","variant-2","variant-3"},r.Profiles.Select(p=>p.Id));
            var cold=StaffRoster.All.Single(c=>c.Id=="anya");var hot=StaffRoster.All.Single(c=>c.Id=="timur");var all=StaffRoster.All.Single(c=>c.Id=="sonya");
            Assert.That(r.Get("baseline").CanWork(cold,ChefSkill.Stove,true),Is.False);Assert.Throws<InvalidOperationException>(()=>r.Get("baseline").DurationTenths(cold,ChefSkill.Stove,true));
            Assert.That(r.Get("variant-1").DurationTenths(hot,ChefSkill.Assembly,true),Is.EqualTo(13));Assert.That(r.Get("variant-1").DurationTenths(all,ChefSkill.Prep,true),Is.EqualTo(11));
            Assert.That(r.Get("variant-2").DurationTenths(hot,ChefSkill.Prep,true),Is.EqualTo(10));Assert.That(r.Get("variant-2").DurationTenths(hot,ChefSkill.Prep,false),Is.EqualTo(13));
            Assert.That(r.Get("variant-3").CanWork(cold,ChefSkill.Stove,true),Is.True);Assert.That(r.Get("variant-3").DurationTenths(cold,ChefSkill.Stove,true),Is.EqualTo(14));Assert.That(r.Get("variant-3").DurationTenths(all,ChefSkill.Assembly,false),Is.EqualTo(11));
            Assert.Throws<ArgumentException>(()=>r.Get("missing"));Assert.That(r.Hash,Has.Length.EqualTo(64));
        }
        [TestCase("unknown-operation")][TestCase("unknown-profile")][TestCase("duplicate-profile")][TestCase("duplicate-rule")][TestCase("fractional-time")][TestCase("zero-time")][TestCase("negative-time")][TestCase("missing-rule")][TestCase("wrong-shared-time")][TestCase("drifted-baseline")][TestCase("unknown-property")][TestCase("denied-with-time")]
        public void InvalidConfigurationIsRejectedInsteadOfFallingBack(string error)
        {
            var d=JObject.Parse(Json);var p=(JObject)d["profiles"][0];var rules=(JArray)p["rules"];
            switch(error)
            {
                case "unknown-operation":rules[0]["operations"][0]="walk";break;
                case "unknown-profile":p["id"]="variant-99";break;
                case "duplicate-profile":((JArray)d["profiles"]).Add(p.DeepClone());break;
                case "duplicate-rule":rules.Add(rules[0].DeepClone());break;
                case "fractional-time":rules[0]["timeTenths"]=11.5;break;
                case "zero-time":rules[0]["timeTenths"]=0;break;
                case "negative-time":rules[0]["timeTenths"]=-1;break;
                case "missing-rule":rules.RemoveAt(0);break;
                case "wrong-shared-time":d["shared"]["deliveryTicks"]=10;break;
                case "drifted-baseline":rules[0]["timeTenths"]=11;break;
                case "unknown-property":p["silentFallback"]=true;break;
                case "denied-with-time":rules[1]["timeTenths"]=999;break;
            }
            Assert.Catch<ArgumentException>(()=>BalanceRegistry.Parse(d.ToString()),error);
        }
        [Test] public void DuplicateJsonPropertiesAreRejected()
        {Assert.Throws<ArgumentException>(()=>BalanceRegistry.Parse(Json.Replace("\"schemaVersion\": 1,","\"schemaVersion\": 1, \"schemaVersion\": 1,")));}
        [TestCase(70,12,true,68)][TestCase(70,11,true,62)][TestCase(30,13,true,32)][TestCase(30,11,false,33)]
        public void IntegerTimingRoundsUpOnlyAfterAllMultipliers(int ticks,int tenths,bool upgraded,int expected)
        {Assert.That(OperationTiming.WorkTicks(ticks,tenths,upgraded),Is.EqualTo(expected));}
        [Test] public void ProductionAndJsonBaselineHaveIdenticalEventsTimingEconomyAndRetry()
        {
            var json=BalanceRegistry.Parse(Json).Get("baseline");
            using(var normal=new ShiftSimulation(Setup(new[]{"anya","timur"})))using(var fromJson=new ShiftSimulation(Setup(new[]{"anya","timur"}),json))
            {
                Start(normal);Start(fromJson);for(int tick=0;tick<2400;tick++){Assert.That(normal.Step(),Is.True);Assert.That(fromJson.Step(),Is.True);}
                Assert.That(fromJson.Snapshot.ToCanonicalString(),Is.EqualTo(normal.Snapshot.ToCanonicalString()));
                using(var retry=fromJson.Retry(2)){Start(retry);while(retry.Step()){}Assert.That(retry.Snapshot.Delivered,Is.EqualTo(normal.Snapshot.Delivered));Assert.That(retry.Snapshot.Money,Is.EqualTo(normal.Snapshot.Money));}
            }
        }
        [TestCase("baseline")][TestCase("variant-1")][TestCase("variant-2")][TestCase("variant-3")]
        public void EachProfileReplaysDeterministically(string id)
        {
            var profile=BalanceRegistry.Parse(Json).Get(id);var setup=Setup(new[]{"sonya","lev"});
            using(var simulation=new ShiftSimulation(setup,profile))
            {
                Start(simulation);while(simulation.Step()){}
                using(var replay=ShiftReplay.Run(setup,simulation.ReplayTrace,2400,profile))Assert.That(replay.Snapshot.ToCanonicalString(),Is.EqualTo(simulation.Snapshot.ToCanonicalString()));
            }
        }
        [Test] public void SymmetricProfileEnablesColdStoveInPreparationStartAndActualExecution()
        {
            var setup=Setup(new[]{"anya","misha"});var profiles=BalanceRegistry.Parse(Json);
            using(var ordinary=new ShiftSimulation(setup,profiles.Get("baseline")))
            {Assert.That(ordinary.ValidatePreparation().Any(i=>i.Failure==FailureCode.MissingSkill&&i.BlocksStart),Is.True);Assert.That(ordinary.Execute(new ShiftCommand(1,1,ShiftCommandKind.Start)).Failure,Is.EqualTo(FailureCode.MissingSkill));}
            using(var symmetric=new ShiftSimulation(setup,profiles.Get("variant-3")))
            {
                Assert.That(symmetric.ValidatePreparation().Any(i=>i.BlocksStart),Is.False);Start(symmetric);while(symmetric.Step()){}
                Assert.That(symmetric.Snapshot.Events.Any(e=>e.Kind==SimulationEventKind.OperationFinished&&e.EntityId=="single-stove"),Is.True);Assert.That(symmetric.Snapshot.Delivered,Is.GreaterThan(0));
            }
        }
        [Test] public void RecipePolicyUsesActualStoveStepDespiteMisleadingIdAndLocalizedName()
        {
            var ingredients=new[]{new IngredientRequirement("vegetables")};
            var recipes=new[]{new RecipeDefinition("cold-id","Салат",10,ingredients,new[]{new RecipeStep(StationKind.Prep,ChefSkill.Prep,10),new RecipeStep(StationKind.Stove,ChefSkill.Stove,10),new RecipeStep(StationKind.Assembly,ChefSkill.Assembly,10)}),new RecipeDefinition("hot-id","Суп",10,ingredients,new[]{new RecipeStep(StationKind.Prep,ChefSkill.Prep,10),new RecipeStep(StationKind.Assembly,ChefSkill.Assembly,10)}),new RecipeDefinition("third","Третье",10,ingredients,new[]{new RecipeStep(StationKind.Assembly,ChefSkill.Assembly,10)})};
            var setup=new ShiftSetup(1,BaselineKitchen.CreateLayout(),recipes.Select(r=>r.Id),new[]{new ChefAssignment("timur","kitchen",new Cell(2,0)),new ChefAssignment("vera","kitchen",new Cell(3,0))},new AttemptCheckpoint(stock:new[]{new StockItem("kitchen","vegetables",20)}),new[]{new DemandRequest(1,0,"cold-id"),new DemandRequest(2,1000,"hot-id")},completedShifts:5,recipes:recipes,catalogVersion:"lab-recipe-heat-test");
            using(var sim=new ShiftSimulation(setup,BalanceRegistry.Parse(Json).Get("variant-2")))
            {
                Start(sim);while(sim.Step()){}
                Assert.That(sim.Snapshot.Events.Single(e=>e.Kind==SimulationEventKind.OperationStarted&&e.OrderId==1&&e.EntityId=="prep-counter").Amount,Is.EqualTo(10));
                Assert.That(sim.Snapshot.Events.Single(e=>e.Kind==SimulationEventKind.OperationStarted&&e.OrderId==2&&e.EntityId=="prep-counter").Amount,Is.EqualTo(13));
            }
        }
        [Test] public void TestSaveMetadataCannotBeReadAsAnotherProfileOrConfiguration()
        {
            var registry=BalanceRegistry.Parse(Json);var save=CampaignRules.NewCampaign("balance-lab-save-test");var baseline=new LabSaveCodec(registry.Get("baseline"));var text=baseline.Encode(save);
            Assert.That(baseline.TryDecode(text,out var actual),Is.True);Assert.That(actual.Checkpoint.Money,Is.EqualTo(500));Assert.That(new LabSaveCodec(registry.Get("variant-1")).TryDecode(text,out _),Is.False);
            var changed=JObject.Parse(Json);changed["version"]="different-configuration";Assert.That(new LabSaveCodec(BalanceRegistry.Parse(changed.ToString()).Get("baseline")).TryDecode(text,out _),Is.False);
            Assert.That(new LabRepository(registry.Get("baseline")).Prefix,Does.StartWith("rhk.chef-balance-lab.v1.").And.Contain(registry.Hash));
        }
        private static ShiftSetup Setup(string[] pair)
        {
            var menu=new[]{"salad","burger","soup"};var stock=new[]{"vegetables","greens","bun","meat","broth","cheese"}.Select(id=>new StockItem("kitchen",id,30));
            return new ShiftSetup(1,BaselineKitchen.CreateLayout(),menu,pair.Select((id,i)=>new ChefAssignment(id,"kitchen",new Cell(2+i,0))),new AttemptCheckpoint(stock:stock),DemandSchedule.Generate(17,menu,10),seed:17,completedShifts:5,recipes:PlanningRecipes.All,catalogVersion:PlanningRecipes.Version);
        }
        private static void Start(ShiftSimulation simulation)=>Assert.That(simulation.Execute(new ShiftCommand(simulation.Snapshot.AttemptId,1,ShiftCommandKind.Start)).Succeeded,Is.True);
    }
}
