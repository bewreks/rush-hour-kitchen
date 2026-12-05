using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;
using RHK.Staff.Contracts;
using RHK.Persistence;
namespace RHK.UIFidelity.Captures
{
    // Controlled presenter readmodels: copied independent GDD literals, not a played campaign.
    // Keeping them outside production excludes debug page selection from the shipped game.
    public static class FidelityReadModels
    {
        public static GameSnapshot Planning(int shift,bool empty=false)
        {
            var s=Build(GamePage.Kitchen,richFixture:true,shiftMoney:empty?500:220,includeResult:false,draftMenu:shift==5?new[]{"salad","sandwich","cheese-salad"}:null);
            if(empty)
            {
                var directory=System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath,"../../work/capture-empty-"+Guid.NewGuid().ToString("N")));
                using(var actual=new CampaignController(new CampaignSaveRepository(new FileCampaignTextStorage(directory)),new JsonCampaignSaveCodec()))
                {
                    foreach(var action in new[]{new GameAction(GameActionKind.InitializeCampaign),new GameAction(GameActionKind.NewCampaign),new GameAction(GameActionKind.SkipTutorial),new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen)})
                    {var result=actual.ExecuteAsync(action,System.Threading.CancellationToken.None).GetAwaiter().GetResult();if(!result.Succeeded)throw new InvalidOperationException("Empty capture preparation: "+result.Failure);}
                    s=actual.CurrentSession.Snapshot;
                }
            }
            // Explicit valid room plans, independently exercised by the planning campaign probe.
            StationPlacement Place(string id,StationKind kind,int x,int y,int r)=>new StationPlacement(id,"kitchen",kind,new Cell(x,y),r);
            var movable=empty?Array.Empty<StationPlacement>():shift>=5?new[]{Place("fridge",StationKind.Fridge,3,2,1),Place("prep-counter",StationKind.Prep,8,2,3),Place("single-stove",StationKind.Stove,5,2,2),Place("assembly-counter",StationKind.Assembly,0,1,1),Place("spare-prep",StationKind.Prep,0,4,0)}:
                shift>=3?new[]{Place("fridge",StationKind.Fridge,6,6,2),Place("prep-counter",StationKind.Prep,3,6,3),Place("single-stove",StationKind.Stove,3,1,2),Place("assembly-counter",StationKind.Assembly,0,1,2)}:s.Layout.Stations.Where(x=>!x.IsFixed).ToArray();
            var layout=CampaignKitchenConfigurations.CreateLayout(shift,movable);var k=s.Shift;
            var definition=ShiftDefinition.Baseline[shift-1];var schedule=CampaignScenarios.Generate(shift,CampaignScenarios.Seed(shift),s.DraftMenu);
            var recipes=s.Recipes.Select(r=>new RecipeOption(r.Id,r.Name,r.Price,r.Cost,r.Unlocked,r.Steps,r.Stations,schedule.Count(d=>d.RecipeId==r.Id),r.Operations)).ToArray();
            var assignments=shift==5?new[]{new ChefAssignment("anya","kitchen",new Cell(2,0)),new ChefAssignment("misha","kitchen",new Cell(3,0))}:k.CrewAssignments.ToArray();
            var state=new ShiftSnapshot(k.AttemptId,k.Version,0,ShiftPhase.Preparation,PauseReason.None,k.Money,0,0,0,0,0,definition.DemandCount,0,Array.Empty<OrderSnapshot>(),Array.Empty<ProductSnapshot>(),Array.Empty<ChefSnapshot>(),Array.Empty<TaskSnapshot>(),k.Stock,layout.Stations,Array.Empty<SimulationEvent>(),definition.Goal,crew:assignments);
            var offers=new[]{new EquipmentOffer(StationKind.Fridge,"Холодильник",80,true),new EquipmentOffer(StationKind.Prep,"Стол разделки",60,true),new EquipmentOffer(StationKind.Stove,"Плита",80,true),new EquipmentOffer(StationKind.Assembly,"Стол сборки",60,true)};
            var equipment=new EquipmentSnapshot(offers,movable.Select(x=>new EquipmentItem(x.Id,x.Kind,EquipmentRules.Name(x.Kind),true,false,true)).Concat(empty||shift>=5?Array.Empty<EquipmentItem>():new[]{new EquipmentItem("spare-prep",StationKind.Prep,"Стол разделки",false,true,false)}),empty?302:22,true,"Оборудование остаётся в кампании. Размещение и склад бесплатны.");
            var campaign=new CampaignSnapshot(shift,CampaignScenarios.Title(shift),CampaignScenarios.Condition(shift),definition.DemandCount,definition.Goal,shifts:ShiftDefinition.Baseline.Select(d=>new CampaignShiftView(d.Number,d.DemandCount,d.Goal,CampaignKitchenConfigurations.Id(d.Number),CampaignKitchenConfigurations.Name(d.Number))));
            return new GameSnapshot(GamePage.Kitchen,state,layout,recipes,s.Crew,s.Cart,s.DraftMenu,assignments.Select(c=>c.ChefId),issues:empty?s.Issues:null,selectedStationId:empty?layout.Stations.First().Id:"assembly-counter",selectedChefId:"anya",hasCampaign:true,canStart:!empty,campaign:campaign,equipment:equipment,kitchenConfigurationId:CampaignKitchenConfigurations.Id(shift),kitchenConfigurationName:CampaignKitchenConfigurations.Name(shift));
        }
        public static GameSnapshot Build(GamePage page,CampaignSaveStatus status=CampaignSaveStatus.Ready,UpgradeFlags selected=UpgradeFlags.None,UpgradeFlags owned=UpgradeFlags.None,bool allowed=true,bool hasBackup=false,bool complete=false,TutorialStep tutorial=TutorialStep.Complete,bool tutorialVisible=false,PauseReason pause=PauseReason.None,bool includeResult=true,bool volatileMode=false,string campaignTitle=null,string campaignCondition=null,bool richFixture=false,string selectedStation="fridge",int shiftMoney=74,int activeCount=3,bool cartPaid=false,string[] draftMenu=null,bool hasCampaign=true,bool simultaneousWork=false)
        {
            var plan=CampaignPlans.Default();var stations=plan.Stations.Select(s=>new StationPlacement(s.Id,s.ZoneId,(StationKind)s.Kind,new Cell(s.X,s.Y),s.Rotation)).ToArray();
            var cells=Enumerable.Range(0,8).SelectMany(y=>Enumerable.Range(0,10).Select(x=>new Cell(x,y)));var layout=new KitchenLayout(10,8,new[]{new ZoneDefinition("kitchen",cells,new Cell(2,0))},stations);
            var crew=plan.Crew.Select(c=>new ChefAssignment(c.ChefId,c.ZoneId,new Cell(c.X,c.Y))).ToArray();
            var phase=page==GamePage.Service?ShiftPhase.Running:page==GamePage.Results?ShiftPhase.Closed:ShiftPhase.Preparation;
            var orderRecipes=draftMenu??(activeCount>3?new[]{"cheese-salad","sandwich","stew"}:new[]{"salad","burger","soup"});
            var orderViews=richFixture&&page==GamePage.Service?Enumerable.Range(0,activeCount).Select(index=>new OrderSnapshot(index+1,orderRecipes[index%3],"kitchen",index*50,650+index*50,0,0,OrderStatus.Active)).ToArray():Array.Empty<OrderSnapshot>();
            int sampleTick=activeCount>3?600:100;int goal=complete||activeCount>3?14:6;int potential=complete||activeCount>3?20:10;
            var taskViews=richFixture&&page==GamePage.Service?new[]{new TaskSnapshot(1,1,"anya","fridge",TaskKind.Pickup,TaskPhase.Working,sampleTick-5,sampleTick+5,50,0,new[]{stations.Single(station=>station.Id=="fridge").Access})}:Array.Empty<TaskSnapshot>();
            if(simultaneousWork)taskViews=taskViews.Concat(new[]{new TaskSnapshot(2,2,"timur","prep-counter",TaskKind.Work,TaskPhase.Working,sampleTick-10,sampleTick+30,0,0,new[]{stations.Single(station=>station.Id=="prep-counter").Access})}).ToArray();
            var chefViews=taskViews.Length>0?new[]{new ChefSnapshot("anya","kitchen",stations.Single(station=>station.Id=="fridge").Access,1,IdleReason.None),new ChefSnapshot("timur","kitchen",simultaneousWork?stations.Single(station=>station.Id=="prep-counter").Access:new Cell(4,5),simultaneousWork?2:0,simultaneousWork?IdleReason.None:IdleReason.WaitingForProduct)}:Array.Empty<ChefSnapshot>();
            var shift=new ShiftSnapshot(1,"qa-independent-campaign-presenter",sampleTick,phase,pause,shiftMoney,0,0,0,0,0,richFixture?potential:0,0,orderViews,Array.Empty<ProductSnapshot>(),chefViews,taskViews,Array.Empty<StockBalance>(),stations,Array.Empty<SimulationEvent>(),goal,crew:crew);
            var recipes=new[]{new RecipeOption("salad","Салат",14,5,true,"Разделка и сборка"),new RecipeOption("burger","Бургер",24,10,true,"Плита и сборка"),new RecipeOption("soup","Суп",20,7,true,"Плита и сборка"),new RecipeOption("sandwich","Холодный сэндвич",16,6,true,"Разделка и сборка"),new RecipeOption("stew","Овощное рагу",22,7,true,"Плита"),new RecipeOption("cheese-salad","Сырный салат",19,9,true,"Сборка")};
            if(richFixture)
            {
                // Independent GDD table literals, not values read from the production catalog.
                var operations=new Dictionary<string,RecipeOperationView[]>
                {
                    ["salad"]=new[]{new RecipeOperationView(StationKind.Prep,70),new RecipeOperationView(StationKind.Assembly,30)},
                    ["burger"]=new[]{new RecipeOperationView(StationKind.Prep,30),new RecipeOperationView(StationKind.Stove,100),new RecipeOperationView(StationKind.Assembly,40)},
                    ["soup"]=new[]{new RecipeOperationView(StationKind.Prep,50),new RecipeOperationView(StationKind.Stove,120),new RecipeOperationView(StationKind.Assembly,20)},
                    ["sandwich"]=new[]{new RecipeOperationView(StationKind.Prep,70),new RecipeOperationView(StationKind.Assembly,30)},
                    ["stew"]=new[]{new RecipeOperationView(StationKind.Prep,80),new RecipeOperationView(StationKind.Stove,90),new RecipeOperationView(StationKind.Assembly,20)},
                    ["cheese-salad"]=new[]{new RecipeOperationView(StationKind.Prep,50),new RecipeOperationView(StationKind.Assembly,50)}
                };
                recipes=recipes.Select(r=>new RecipeOption(r.Id,r.Name,r.Price,r.Cost,r.Unlocked,r.Steps,stations:operations[r.Id].Select(operation=>operation.Station),forecastCount:r.Id=="salad"?4:r.Id=="burger"?3:r.Id=="soup"?3:0,operations:operations[r.Id])).ToArray();
            }
            var people=new[]{new CrewOption("anya","Аня","Холодный · разделка, сборка","chef-prep",RHK.Staff.Contracts.ChefSkill.Cold),new CrewOption("misha","Миша","Холодный · разделка, сборка","chef-prep",RHK.Staff.Contracts.ChefSkill.Cold),new CrewOption("timur","Тимур","Горячий · плита ×1; разделка ×1,1, сборка ×1,4","chef-cook",RHK.Staff.Contracts.ChefSkill.Stove),new CrewOption("vera","Вера","Горячий · плита ×1; разделка ×1,1, сборка ×1,4","chef-cook",RHK.Staff.Contracts.ChefSkill.Stove),new CrewOption("sonya","Соня","Универсал · работа ×1,2","chef-prep",RHK.Staff.Contracts.ChefSkill.Universal),new CrewOption("lev","Лев","Универсал · работа ×1,2","chef-cook",RHK.Staff.Contracts.ChefSkill.Universal)};
            var result=includeResult&&activeCount<=3?new CampaignResultView(new ResultSave{ShiftNumber=complete?6:1,Delivered=complete?14:6,Missed=4,PotentialDemand=complete?20:10,Money=74,Stars=1,GoalReached=true,Revenue=84,FixedCosts=50}):null;
            var previous=richFixture&&page==GamePage.Results?new CampaignResultView(new ResultSave{ShiftNumber=1,AttemptId=1,Seed=1,Delivered=6,Missed=4,PotentialDemand=10,Revenue=84,PurchaseCost=30,FixedCosts=50,Money=224,Stars=1,GoalReached=true,DeliveredElapsedTicks=3000,ConsumedIngredientCost=30}):null;
            var campaign=new CampaignSnapshot(complete||activeCount>3?6:1,campaignTitle??(richFixture?"Ограниченная поставка":"QA вечер"),campaignCondition??(richFixture?"Можно купить не более 5 единиц мяса за подготовку. Остатки прошлой смены доступны.":"QA условие"),potential,goal,isComplete:complete,canReplayCompleted:true,canAdvance:allowed,selectedUpgrade:selected,ownedUpgrades:owned,upgradeQuote:new ResourceQuote(14,60,allowed?14:13,Array.Empty<StockItem>()),saveStatus:status,saveMessage:"Тестовый режим сохранения",tutorial:tutorial,tutorialVisible:tutorialVisible,currentResult:result,hasValidBackup:hasBackup,previousAttempt:previous,isVolatile:volatileMode,shifts:ShiftDefinition.Baseline.Select(d=>new CampaignShiftView(d.Number,d.DemandCount,d.Goal,CampaignKitchenConfigurations.Id(d.Number),CampaignKitchenConfigurations.Name(d.Number))));
            int forecastStoveTicks=recipes.Where(recipe=>orderRecipes.Contains(recipe.Id)).Sum(recipe=>Math.Max(0,recipe.ForecastCount)*recipe.Operations.Where(operation=>operation.Station==StationKind.Stove).Sum(operation=>operation.BaseTicks));
            return new GameSnapshot(page,shift,layout,recipes,people,richFixture?new[]{new CartLine("vegetables","Овощи",3,4,0),new CartLine("greens","Зелень",2,3,0),new CartLine("bun","Булочка",2,3,0),new CartLine("meat","Мясо",5,3,0),new CartLine("broth","Бульон",4,4,0),new CartLine("cheese","Сыр",4,3,0)}:new[]{new CartLine("vegetables","Овощи",3,0,0)},orderRecipes,new[]{"anya","timur"},selectedStationId:selectedStation,selectedChefId:"anya",hasCampaign:hasCampaign,canStart:true,cartPaid:cartPaid,forecastStoveTicks:forecastStoveTicks,campaign:campaign);
        }
    }
}
