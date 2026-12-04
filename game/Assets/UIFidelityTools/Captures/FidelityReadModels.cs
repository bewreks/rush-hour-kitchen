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
namespace RHK.UIFidelity.Captures
{
    // Controlled presenter readmodels: copied independent GDD literals, not a played campaign.
    // Keeping them outside production excludes debug page selection from the shipped game.
    public static class FidelityReadModels
    {
        public static GameSnapshot Build(GamePage page,CampaignSaveStatus status=CampaignSaveStatus.Ready,UpgradeFlags selected=UpgradeFlags.None,UpgradeFlags owned=UpgradeFlags.None,bool allowed=true,bool hasBackup=false,bool complete=false,TutorialStep tutorial=TutorialStep.Complete,bool tutorialVisible=false,PauseReason pause=PauseReason.None,bool includeResult=true,bool volatileMode=false,string campaignTitle=null,string campaignCondition=null,bool richFixture=false,string selectedStation="fridge",int shiftMoney=74,int activeCount=3,bool cartPaid=false,string[] draftMenu=null,bool hasCampaign=true)
        {
            var plan=CampaignPlans.Default();var stations=plan.Stations.Select(s=>new StationPlacement(s.Id,s.ZoneId,(StationKind)s.Kind,new Cell(s.X,s.Y),s.Rotation)).ToArray();
            var cells=Enumerable.Range(0,8).SelectMany(y=>Enumerable.Range(0,10).Select(x=>new Cell(x,y)));var layout=new KitchenLayout(10,8,new[]{new ZoneDefinition("kitchen",cells,new Cell(2,0))},stations);
            var crew=plan.Crew.Select(c=>new ChefAssignment(c.ChefId,c.ZoneId,new Cell(c.X,c.Y))).ToArray();
            var phase=page==GamePage.Service?ShiftPhase.Running:page==GamePage.Results?ShiftPhase.Closed:ShiftPhase.Preparation;
            var orderRecipes=draftMenu??(activeCount>3?new[]{"cheese-salad","sandwich","stew"}:new[]{"salad","burger","soup"});
            var orderViews=richFixture&&page==GamePage.Service?Enumerable.Range(0,activeCount).Select(index=>new OrderSnapshot(index+1,orderRecipes[index%3],"kitchen",index*50,650+index*50,0,0,OrderStatus.Active)).ToArray():Array.Empty<OrderSnapshot>();
            int sampleTick=activeCount>3?600:100;int goal=complete||activeCount>3?14:6;int potential=complete||activeCount>3?20:10;
            var taskViews=richFixture&&page==GamePage.Service?new[]{new TaskSnapshot(1,1,"anya","fridge",TaskKind.Pickup,TaskPhase.Working,sampleTick-5,sampleTick+5,50,0,new[]{stations.Single(station=>station.Id=="fridge").Access})}:Array.Empty<TaskSnapshot>();
            var chefViews=taskViews.Length>0?new[]{new ChefSnapshot("anya","kitchen",stations.Single(station=>station.Id=="fridge").Access,1,IdleReason.None),new ChefSnapshot("timur","kitchen",new Cell(4,5),0,IdleReason.NoCompatibleSkill)}:Array.Empty<ChefSnapshot>();
            var shift=new ShiftSnapshot(1,"qa-independent-campaign-presenter",sampleTick,phase,pause,shiftMoney,0,0,0,0,0,richFixture?potential:0,0,orderViews,Array.Empty<ProductSnapshot>(),chefViews,taskViews,Array.Empty<StockBalance>(),stations,Array.Empty<SimulationEvent>(),goal,crew:crew);
            var recipes=new[]{new RecipeOption("salad","Салат",14,5,true,"Разделка и сборка"),new RecipeOption("burger","Бургер",24,10,true,"Плита и сборка"),new RecipeOption("soup","Суп",20,7,true,"Плита и сборка"),new RecipeOption("sandwich","Горячий сэндвич",16,6,true,"Плита"),new RecipeOption("stew","Овощное рагу",22,7,true,"Плита"),new RecipeOption("cheese-salad","Сырный салат",19,9,true,"Сборка")};
            if(richFixture)
            {
                // Independent GDD table literals, not values read from the production catalog.
                var operations=new Dictionary<string,RecipeOperationView[]>
                {
                    ["salad"]=new[]{new RecipeOperationView(StationKind.Prep,70),new RecipeOperationView(StationKind.Assembly,30)},
                    ["burger"]=new[]{new RecipeOperationView(StationKind.Prep,30),new RecipeOperationView(StationKind.Stove,100),new RecipeOperationView(StationKind.Assembly,40)},
                    ["soup"]=new[]{new RecipeOperationView(StationKind.Prep,50),new RecipeOperationView(StationKind.Stove,120),new RecipeOperationView(StationKind.Assembly,20)},
                    ["sandwich"]=new[]{new RecipeOperationView(StationKind.Stove,70),new RecipeOperationView(StationKind.Assembly,30)},
                    ["stew"]=new[]{new RecipeOperationView(StationKind.Prep,80),new RecipeOperationView(StationKind.Stove,90),new RecipeOperationView(StationKind.Assembly,20)},
                    ["cheese-salad"]=new[]{new RecipeOperationView(StationKind.Prep,50),new RecipeOperationView(StationKind.Assembly,50)}
                };
                recipes=recipes.Select(r=>new RecipeOption(r.Id,r.Name,r.Price,r.Cost,r.Unlocked,r.Steps,stations:operations[r.Id].Select(operation=>operation.Station),forecastCount:r.Id=="salad"?4:r.Id=="burger"?3:r.Id=="soup"?3:0,operations:operations[r.Id])).ToArray();
            }
            var people=new[]{new CrewOption("anya","Аня","Холодный · разделка, сборка","chef-prep"),new CrewOption("misha","Миша","Холодный · разделка, сборка","chef-prep"),new CrewOption("timur","Тимур","Горячий · плита","chef-cook"),new CrewOption("vera","Вера","Горячий · плита","chef-cook"),new CrewOption("sonya","Соня","Универсал · работа ×1,2","chef-prep"),new CrewOption("lev","Лев","Универсал · работа ×1,2","chef-cook")};
            var result=includeResult&&activeCount<=3?new CampaignResultView(new ResultSave{ShiftNumber=complete?6:1,Delivered=complete?14:6,Missed=4,PotentialDemand=complete?20:10,Money=74,Stars=1,GoalReached=true,Revenue=84,FixedCosts=50}):null;
            var previous=richFixture&&page==GamePage.Results?new CampaignResultView(new ResultSave{ShiftNumber=1,AttemptId=1,Seed=1,Delivered=6,Missed=4,PotentialDemand=10,Revenue=84,PurchaseCost=30,FixedCosts=50,Money=224,Stars=1,GoalReached=true,DeliveredElapsedTicks=3000,ConsumedIngredientCost=30}):null;
            var campaign=new CampaignSnapshot(complete||activeCount>3?6:1,campaignTitle??(richFixture?"Ограниченная поставка":"QA вечер"),campaignCondition??(richFixture?"Можно купить не более 5 единиц мяса за подготовку. Остатки прошлой смены доступны.":"QA условие"),potential,goal,isComplete:complete,canReplayCompleted:true,canAdvance:allowed,selectedUpgrade:selected,ownedUpgrades:owned,upgradeQuote:new ResourceQuote(14,60,allowed?14:13,Array.Empty<StockItem>()),saveStatus:status,saveMessage:"Тестовый режим сохранения",tutorial:tutorial,tutorialVisible:tutorialVisible,currentResult:result,hasValidBackup:hasBackup,previousAttempt:previous,isVolatile:volatileMode,shifts:ShiftDefinition.Baseline.Select(d=>new CampaignShiftView(d.Number,d.DemandCount,d.Goal)));
            int forecastStoveTicks=recipes.Where(recipe=>orderRecipes.Contains(recipe.Id)).Sum(recipe=>Math.Max(0,recipe.ForecastCount)*recipe.Operations.Where(operation=>operation.Station==StationKind.Stove).Sum(operation=>operation.BaseTicks));
            return new GameSnapshot(page,shift,layout,recipes,people,richFixture?new[]{new CartLine("vegetables","Овощи",3,4,0),new CartLine("greens","Зелень",2,3,0),new CartLine("bun","Булочка",2,3,0),new CartLine("meat","Мясо",5,3,0),new CartLine("broth","Бульон",4,4,0),new CartLine("cheese","Сыр",4,3,0)}:new[]{new CartLine("vegetables","Овощи",3,0,0)},orderRecipes,new[]{"anya","timur"},selectedStationId:selectedStation,selectedChefId:"anya",hasCampaign:hasCampaign,canStart:true,cartPaid:cartPaid,forecastStoveTicks:forecastStoveTicks,campaign:campaign);
        }
    }
}
