using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Staff;

namespace RHK.Application
{
    public sealed class PlayableSession : IPlayableSession, IRetryCandidateSource, IOrderAssignmentPreview
    {
        private ShiftSimulation simulation;
        private readonly Staff.Contracts.IChefWorkPolicy workPolicy;
        private FixedStepRunner runner;
        private readonly KitchenLayout baseLayout;
        private readonly HashSet<string> draftMenu=new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> draftCrew=new List<string>();
        private readonly Dictionary<string,int> cart=new Dictionary<string,int>(StringComparer.Ordinal);
        private GamePage page,continuePage=GamePage.Menu;
        private string error,selectedStation="fridge",selectedChef="anya";
        private long sequence;
        private bool disposed,hasCampaign;
        private readonly ShiftSnapshot previousAttempt;
        private GameSnapshot cached;
        private readonly ShiftDefinition definition=ShiftDefinition.Baseline[0];
        private readonly int completedShifts;
        private readonly bool campaignScenario;
        private SimulationRules Rules=>campaignScenario?ShiftDemandProfiles.Rules(definition.Number):new SimulationRules();
        private readonly CampaignSave campaignContext;
        private System.Collections.Generic.IReadOnlyList<Orders.Contracts.RecipeDefinition> Catalog=>campaignScenario?PlanningRecipes.All:BaselineRecipes.All;
        public event Action<GameSnapshot> Changed;
        private static readonly Dictionary<string,string> IngredientNames=new Dictionary<string,string> { ["vegetables"]=RHK.Localization.DefaultText.Text("text.c2c61722545d"),["greens"]=RHK.Localization.DefaultText.Text("text.0d5ef063e817"),["bun"]=RHK.Localization.DefaultText.Text("text.273a47e69ca2"),["meat"]=RHK.Localization.DefaultText.Text("text.1b1b0252905c"),["broth"]=RHK.Localization.DefaultText.Text("text.d3f330963c6a"),["cheese"]=RHK.Localization.DefaultText.Text("text.83771ced7d0c") };
        public PlayableSession(GamePage initialPage=GamePage.MainMenu,Staff.Contracts.IChefWorkPolicy workPolicy=null)
        {
            this.workPolicy=workPolicy??new ChefWorkPolicy();
            baseLayout=BaselineKitchen.CreateLayout();page=initialPage;hasCampaign=initialPage!=GamePage.MainMenu;
            foreach(var id in new[]{"salad","burger","soup"})draftMenu.Add(id);
            draftCrew.AddRange(new[]{"anya","timur"});
            simulation=new ShiftSimulation(new ShiftSetup(1,baseLayout,draftMenu,Assignments(),new AttemptCheckpoint(),null,seed:1,goal:definition.Goal,generatedDemandCount:definition.DemandCount,rules:Rules,demandVersion:campaignScenario?CampaignScenarios.Version:null),workPolicy);runner=new FixedStepRunner(simulation);
            foreach(var id in EconomyRules.Prices.Keys)cart.Add(id,0);
        }
        private PlayableSession(PlayableSession previous,bool candidate=false)
        {
            workPolicy=previous.workPolicy;
            baseLayout=previous.baseLayout;definition=previous.definition;completedShifts=previous.completedShifts;campaignScenario=previous.campaignScenario;previousAttempt=previous.simulation.Snapshot;
            simulation=candidate?new ShiftSimulation(new ShiftSetup(previousAttempt.AttemptId+1,previous.CurrentLayout,previousAttempt.Menu,previousAttempt.CrewAssignments,previous.simulation.Checkpoint,null,
                seed:previousAttempt.Seed,goal:definition.Goal,generatedDemandCount:definition.DemandCount,rules:Rules,demandVersion:campaignScenario?CampaignScenarios.Version:null),workPolicy):previous.simulation.Retry(previousAttempt.AttemptId+1);
            runner=new FixedStepRunner(simulation);
            page=GamePage.Menu;hasCampaign=true;foreach(var id in previous.draftMenu)draftMenu.Add(id);draftCrew.AddRange(previous.draftCrew);
            foreach(var pair in previous.cart)cart.Add(pair.Key,pair.Value);selectedStation=previous.selectedStation;selectedChef=previous.selectedChef;
        }
        internal PlayableSession(CampaignSave save,GamePage initialPage=GamePage.Menu,Staff.Contracts.IChefWorkPolicy workPolicy=null)
        {
            this.workPolicy=workPolicy??new ChefWorkPolicy();
            definition=ShiftDefinition.Baseline[save.ShiftNumber-1];completedShifts=save.CompletedResults.Length;campaignScenario=true;campaignContext=CampaignSaveCopy.Clone(save);
            baseLayout=CampaignKitchenConfigurations.CreateLayout(save.ShiftNumber);page=initialPage;hasCampaign=true;
            foreach(var id in save.Plan.Menu)draftMenu.Add(id);draftCrew.AddRange(save.Plan.Crew.Select(c=>c.ChefId));
            if(!draftCrew.Contains(selectedChef))selectedChef=draftCrew.FirstOrDefault();
            var placements=save.Plan.Stations.Select(s=>new StationPlacement(s.Id,s.ZoneId,(StationKind)s.Kind,new Cell(s.X,s.Y),s.Rotation));
            var layout=new KitchenLayout(baseLayout.Width,baseLayout.Height,baseLayout.Zones,placements,baseLayout.Blocked);
            if(!layout.Stations.Any(s=>s.Id==selectedStation))selectedStation=layout.Stations.FirstOrDefault()?.Id;
            var crew=save.Plan.ConfirmedCrew.Select(c=>new Staff.Contracts.ChefAssignment(c.ChefId,c.ZoneId,new Cell(c.X,c.Y)));
            var checkpoint=new AttemptCheckpoint(save.Checkpoint.Money,save.Checkpoint.Stock.Select(i=>new StockItem(i.ZoneId,i.IngredientId,i.Quantity)),(Economy.Contracts.UpgradeFlags)save.Checkpoint.Upgrades,true,allowDebt:save.Checkpoint.AllowDebt);
            simulation=new ShiftSimulation(new ShiftSetup(save.AttemptId,layout,save.Plan.ConfirmedMenu,crew,checkpoint,
                CampaignScenarios.Generate(save.ShiftNumber,save.Seed,save.Plan.ConfirmedMenu),save.Seed,completedShifts,recipes:PlanningRecipes.All,catalogVersion:PlanningRecipes.Version,goal:definition.Goal,generatedDemandCount:definition.DemandCount,rules:Rules,demandVersion:campaignScenario?CampaignScenarios.Version:null),workPolicy);
            runner=new FixedStepRunner(simulation);
            foreach(var id in EconomyRules.Prices.Keys)cart.Add(id,save.Plan.Cart.Where(i=>i.IngredientId==id&&i.ZoneId=="kitchen").Sum(i=>i.Quantity));
            if(save.Plan.CartPaid){var bought=Apply(ShiftCommandKind.ConfirmPurchase,items:CartItems());if(!bought.Succeeded)throw new ArgumentException("Saved preparation purchase is invalid.");}
        }
        // Candidate transactions retain ephemeral inspection/selection without persisting it in saves.
        internal void CopyPresentationSelection(GameSnapshot source)
        {
            if(source==null)throw new ArgumentNullException(nameof(source));
            var stations=simulation.Snapshot.Stations;
            if(stations.Any(s=>s.Id==source.SelectedStationId))selectedStation=source.SelectedStationId;
            else if(!stations.Any(s=>s.Id==selectedStation))selectedStation=stations.FirstOrDefault()?.Id;
            if(draftCrew.Contains(source.SelectedChefId))selectedChef=source.SelectedChefId;
            else if(!draftCrew.Contains(selectedChef))selectedChef=draftCrew.FirstOrDefault();
            cached=null;
        }
        private IReadOnlyList<Orders.Contracts.DemandRequest> Prediction(IEnumerable<string> menu)
            =>campaignScenario?CampaignScenarios.Generate(definition.Number,simulation.Snapshot.Seed,menu):DemandSchedule.Generate(simulation.Snapshot.Seed,menu,definition.DemandCount);
        internal PlanSave ExportPlan()
        {
            var state=simulation.Snapshot;
            CrewSave Crew(Staff.Contracts.ChefAssignment c)=>new CrewSave {ChefId=c.ChefId,ZoneId=c.ZoneId,X=c.Spawn.X,Y=c.Spawn.Y};
            return new PlanSave {Menu=draftMenu.OrderBy(x=>x,StringComparer.Ordinal).ToArray(),ConfirmedMenu=state.Menu.ToArray(),Crew=Assignments().Select(Crew).ToArray(),ConfirmedCrew=state.CrewAssignments.Select(Crew).ToArray(),
                Stations=state.Stations.Select(x=>new StationSave {Id=x.Id,ZoneId=x.ZoneId,Kind=(int)x.Kind,X=x.Anchor.X,Y=x.Anchor.Y,Rotation=x.Rotation,IsFixed=x.IsFixed}).ToArray(),
                Cart=CartItems().Select(x=>new StockSave {ZoneId=x.ZoneId,IngredientId=x.IngredientId,Quantity=x.Quantity}).ToArray(),CartPaid=state.PurchaseCost>0};
        }
        internal Economy.Contracts.ResourceQuote QuoteMinimum(Economy.Contracts.UpgradeFlags upgrade)=>campaignScenario?EquipmentRules.Quote(campaignContext,draftMenu,simulation.Snapshot.Money,simulation.Snapshot.Stock.Select(s=>new StockItem(s.ZoneId,s.IngredientId,s.Available)),upgrade):simulation.QuoteMinimumResources(upgrade);
        internal ShiftReport CurrentReport=>simulation.Report;
        internal DecisionForecast PreviewPriority(long id)
        {var s=Snapshot;return (decisionEstimator??(decisionEstimator=new ShiftDecisionEstimator(CurrentLayout,Catalog,workPolicy,Rules))).Estimate(s.Shift,id);}
        internal CommandResult SetTutorialPause(bool active)
        {
            if(simulation.Phase!=ShiftPhase.Running)return new CommandResult(FailureCode.None);
            return Finish(Apply(ShiftCommandKind.SetPause,flag:active,pause:PauseReason.Tutorial));
        }
        private KitchenLayout CurrentLayout {get{var state=simulation.Snapshot;return new KitchenLayout(baseLayout.Width,baseLayout.Height,baseLayout.Zones,state.Stations,baseLayout.Blocked);}}
        private Staff.Contracts.ChefAssignment[] Assignments()=>draftCrew.Select((id,i)=>new Staff.Contracts.ChefAssignment(id,"kitchen",new Cell(2+i,0))).ToArray();
        private StockItem[] CartItems()=>cart.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>new StockItem("kitchen",p.Key,p.Value)).ToArray();
        private CommandResult Apply(ShiftCommandKind kind,string target=null,bool flag=false,PauseReason pause=PauseReason.None,IEnumerable<string> menu=null,IEnumerable<Staff.Contracts.ChefAssignment> crew=null,StationPlacement station=null,IEnumerable<StockItem> items=null,IEnumerable<StationPlacement> layout=null,string chefId=null,int queueIndex=int.MaxValue)
            =>simulation.Execute(new ShiftCommand(simulation.Snapshot.AttemptId,++sequence,kind,target,flag,pause,menu,crew,station,items,layout,chefId,queueIndex));
        private ShiftDecisionEstimator decisionEstimator;
        public IReadOnlyList<OrderAssignmentEstimate> PreviewAssignment(long id)
        {
            var s=simulation.Snapshot;var chosen=s.Orders.FirstOrDefault(o=>o.Id==id);var result=new List<OrderAssignmentEstimate>();var rules=Rules;
            foreach(var chef in s.Chefs)
            {
                var check=simulation.CanAssign(id,chef.Id);if(!check.Succeeded){result.Add(new OrderAssignmentEstimate(chef.Id,null,null,check.Failure,check.Detail));continue;}
                int next=s.Orders.Count(o=>o.Status==Orders.Contracts.OrderStatus.Active&&o.AssignedChefId==chef.Id&&o.Id!=id);
                var projected=s.Orders.Select(o=>{
                    string owner=o.Id==id?chef.Id:o.AssignedChefId;int index=o.Id==id?next:o.QueueIndex;
                    if(o.Id!=id&&o.AssignedChefId==chosen.AssignedChefId&&o.QueueIndex>chosen.QueueIndex&&chosen.AssignedChefId!=null)index--;
                    return new OrderSnapshot(o.Id,o.RecipeId,o.ZoneId,o.ArrivalTick,o.DeadlineTick,o.CompletedTick,o.Stage,o.Status,o.ServingTargetId,o.WaitReason,owner,index,o.StartedTick,o.Paid,o.FullPrice,o.TerminationTick,o.GoalEligible,o.Preference);
                });
                var probe=new ShiftSnapshot(s.AttemptId,s.Version,s.Tick,s.Phase,s.PauseReasons,s.Money,s.Revenue,s.PurchaseCost,s.FixedCosts,s.Fines,s.Missed,s.PotentialDemand,s.PriorityOrderId,projected,s.Products,s.Chefs,s.Tasks,s.Stock,s.Stations,s.Events,s.Goal,s.Menu,s.ClosedRecipes,s.CrewAssignments,s.Upgrades,closeTick:s.CloseTick);
                var forecast=(decisionEstimator??(decisionEstimator=new ShiftDecisionEstimator(CurrentLayout,Catalog,workPolicy,Rules))).Estimate(probe).Orders.Single(o=>o.OrderId==id);
                int? finish=forecast.EstimatedFinishTick;result.Add(new OrderAssignmentEstimate(chef.Id,finish,finish.HasValue?rules.Payment(chosen.FullPrice,chosen.DeadlineTick,finish.Value):(int?)null,FailureCode.None,finish.HasValue?null:"Нет прогноза до предела/закрытия"));
            }
            return result.AsReadOnly();
        }
        private AdmissionEstimator admissionEstimator;
        private DecisionForecast Forecast(ShiftSnapshot state)
        {
            var estimator=decisionEstimator??(decisionEstimator=new ShiftDecisionEstimator(CurrentLayout,Catalog,workPolicy,Rules));
            var forecast=estimator.Estimate(state);
            var admissions=(admissionEstimator??(admissionEstimator=new AdmissionEstimator(estimator,Catalog,Rules))).Estimate(state);
            return new DecisionForecast(forecast.Tick,forecast.Orders,forecast.Workloads,forecast.EventsProcessed,admissions);
        }
        public GameSnapshot Snapshot
        {
            get
            {
                if(cached!=null)return cached;
                var state=simulation.Snapshot;
                var issues=state.Phase==ShiftPhase.Preparation?simulation.ValidatePreparation().ToList():new List<PreparationIssue>();
                if(draftCrew.Count!=2)issues.Add(new PreparationIssue(FailureCode.InvalidCrew,RHK.Localization.DefaultText.Text("text.b357922e80a8"),true));
                if(campaignScenario&&definition.Number==1&&!CampaignStaffRules.ValidFirst(draftCrew))issues.Add(new PreparationIssue(FailureCode.InvalidCrew,"fixed-first-crew",true));
                if(draftMenu.Count!=3)issues.Add(new PreparationIssue(FailureCode.InvalidMenu,RHK.Localization.DefaultText.Text("text.dfccb65ce5e7"),true));
                else if(campaignScenario&&!CampaignScenarios.MenuAllowed(definition.Number,draftMenu))issues.Add(new PreparationIssue(FailureCode.InvalidMenu,CampaignScenarios.MenuRequirement(definition.Number),true));
                var forecast=draftMenu.Count==3?Prediction(draftMenu).GroupBy(d=>d.RecipeId).ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.Ordinal):null;
                var recipes=Catalog.Select(r=>new RecipeOption(r.Id,r.Name,r.Price,r.Ingredients.Sum(i=>i.Quantity*EconomyRules.Prices[i.IngredientId]),r.UnlockedAfterShift<=completedShifts,
                    string.Join(" · ",r.Steps.Select(s=>RHK.Localization.DefaultText.Text("text.28d3b635cfa2", (s.Station==StationKind.Prep?RHK.Localization.DefaultText.Text("text.3fdf7bc304ae"):s.Station==StationKind.Stove?RHK.Localization.DefaultText.Text("text.ceca0b6fe220"):RHK.Localization.DefaultText.Text("text.8c39bb691b95")), s.BaseTicks/10))),r.Steps.Select(s=>s.Station),forecast==null?-1:forecast.TryGetValue(r.Id,out var expected)?expected:0,r.Steps.Select(step=>new RecipeOperationView(step.Station,step.BaseTicks))));
                var roster=StaffRoster.All.Where(c=>!campaignScenario||!CampaignStaffRules.Fixed(definition.Number)||CampaignStaffRules.Starter(c.Id)).Select(c=>new CrewOption(c.Id,c.Name,c.DefinitionLabel(),c.Id=="anya"||c.Id=="vera"||c.Id=="sonya"?"chef-prep":"chef-cook",c.Skills));
                var lines=EconomyRules.Prices.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>new CartLine(p.Key,IngredientNames[p.Key],p.Value,cart[p.Key],state.Stock.Where(s=>s.ZoneId=="kitchen"&&s.IngredientId==p.Key).Sum(s=>s.Available)));
                return cached=new GameSnapshot(page,state,CurrentLayout,recipes,roster,lines,draftMenu.OrderBy(s=>s,StringComparer.Ordinal),draftCrew,issues,selectedStation,page==GamePage.Service?null:selectedChef,error,hasCampaign,continuePage,
                    state.Phase==ShiftPhase.Preparation&&draftCrew.Count==2&&draftMenu.Count==3&&!issues.Any(i=>i.BlocksStart),state.PurchaseCost>0,previousAttempt,simulation.Report,
                    forecast==null?0:Catalog.Sum(r=>(forecast.TryGetValue(r.Id,out var n)?n:0)*r.Steps.Where(s=>s.Station==StationKind.Stove).Sum(s=>s.BaseTicks)),demandOutlook:campaignScenario?CampaignScenarios.Outlook(definition.Number,state.Seed,draftMenu,state.Tick):null,decisions:state.Phase==ShiftPhase.Running?Forecast(state):null);
            }
        }
        private CommandResult Finish(CommandResult result)
        {error=result.Succeeded?null:result.Detail??Explain(result.Failure,result.Detail);cached=null;Changed?.Invoke(Snapshot);return result;}
        public CommandResult Execute(GameAction action)
        {
            if(disposed)return new CommandResult(FailureCode.Disposed);
            if(action==null)return Finish(new CommandResult(FailureCode.InvalidData));
            var state=simulation.Snapshot;bool prep=state.Phase==ShiftPhase.Preparation;
            CommandResult result=new CommandResult(FailureCode.None);
            switch(action.Kind)
            {
                case GameActionKind.Navigate:
                    if(action.Page==GamePage.MainMenu)
                    {if(page!=GamePage.MainMenu)continuePage=page;if(state.Phase==ShiftPhase.Running)Apply(ShiftCommandKind.SetPause,flag:true,pause:PauseReason.Manual);page=GamePage.MainMenu;break;}
                    if(page==GamePage.MainMenu)
                    {page=hasCampaign?continuePage:GamePage.Menu;hasCampaign=true;break;}
                    if(!prep||action.Page!=GamePage.Menu&&action.Page!=GamePage.Shopping&&action.Page!=GamePage.Kitchen)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    if(action.Page!=GamePage.Menu){result=CommitMenu();if(!result.Succeeded)break;}page=action.Page;break;
                case GameActionKind.ToggleRecipe:
                    if(!prep||page!=GamePage.Menu)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    if(!Catalog.Any(r=>r.Id==action.TargetId&&r.UnlockedAfterShift<=completedShifts))return Finish(new CommandResult(FailureCode.LockedRecipe));
                    if(!draftMenu.Contains(action.TargetId)&&draftMenu.Count==3)return Finish(new CommandResult(FailureCode.InvalidMenu));
                    if(state.PurchaseCost>0)Apply(ShiftCommandKind.EditCart,items:CartItems());
                    if(!draftMenu.Remove(action.TargetId))draftMenu.Add(action.TargetId);break;
                case GameActionKind.ToggleChef:
                    if(campaignScenario&&CampaignStaffRules.Fixed(definition.Number))return Finish(new CommandResult(FailureCode.InvalidCrew,"fixed-first-crew"));
                    if(!prep||page!=GamePage.Kitchen)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    if(!StaffRoster.All.Any(c=>c.Id==action.TargetId))return Finish(new CommandResult(FailureCode.UnknownId));
                    if(draftCrew.Contains(action.TargetId))draftCrew.Remove(action.TargetId);else if(draftCrew.Count<2)draftCrew.Add(action.TargetId);else return Finish(new CommandResult(FailureCode.InvalidCrew));
                    if(!draftCrew.Contains(selectedChef))selectedChef=draftCrew.FirstOrDefault();
                    if(draftCrew.Count==2)result=Apply(ShiftCommandKind.SetCrew,crew:Assignments());break;
                case GameActionKind.SetCartQuantity:
                    if(!prep||page!=GamePage.Shopping)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    if(!cart.ContainsKey(action.TargetId)||action.Value<0||action.Value>999||campaignScenario&&action.TargetId=="meat"&&action.Value>CampaignScenarios.MeatPurchaseLimit(definition.Number))return Finish(new CommandResult(FailureCode.InvalidData));
                    var desired=cart.Select(p=>new StockItem("kitchen",p.Key,p.Key==action.TargetId?action.Value:p.Value)).ToArray();result=Apply(ShiftCommandKind.EditCart,items:desired);if(result.Succeeded)cart[action.TargetId]=action.Value;break;
                case GameActionKind.ForecastCart:
                    if(!prep||page!=GamePage.Shopping)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    result=CommitMenu();if(!result.Succeeded)break;
                    result=Apply(ShiftCommandKind.EditCart,items:Array.Empty<StockItem>());if(!result.Succeeded)break;
                    var available=simulation.Snapshot.Stock;var prediction=Prediction(draftMenu);
                    var ingredients=prediction.SelectMany(d=>Catalog.Single(r=>r.Id==d.RecipeId).Ingredients).ToArray();
                    foreach(var id in cart.Keys.ToArray())cart[id]=Math.Max(0,ingredients.Where(i=>i.IngredientId==id).Sum(i=>i.Quantity)-available.Where(s=>s.ZoneId=="kitchen"&&s.IngredientId==id).Sum(s=>s.Available));
                    if(campaignScenario)cart["meat"]=Math.Min(cart["meat"],CampaignScenarios.MeatPurchaseLimit(definition.Number));
                    result=Apply(ShiftCommandKind.EditCart,items:CartItems());break;
                case GameActionKind.BuyCart:
                    if(!prep||page!=GamePage.Shopping)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    if(campaignScenario&&cart["meat"]>CampaignScenarios.MeatPurchaseLimit(definition.Number))return Finish(new CommandResult(FailureCode.InvalidData));
                    result=Apply(ShiftCommandKind.ConfirmPurchase,items:CartItems());break;
                case GameActionKind.Start:
                    if(!prep||page!=GamePage.Kitchen)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    result=CommitMenu();if(!result.Succeeded)break;if(campaignScenario&&definition.Number==1&&!CampaignStaffRules.ValidFirst(draftCrew))return Finish(new CommandResult(FailureCode.InvalidCrew,"fixed-first-crew"));if(draftCrew.Count!=2)return Finish(new CommandResult(FailureCode.InvalidCrew));
                    result=Apply(ShiftCommandKind.SetCrew,crew:Assignments());if(!result.Succeeded)break;result=Apply(ShiftCommandKind.Start);if(result.Succeeded)page=GamePage.Service;break;
                case GameActionKind.SelectStation:
                    if(!state.Stations.Any(s=>s.Id==action.TargetId))return Finish(new CommandResult(FailureCode.UnknownId));selectedStation=action.TargetId;break;
                case GameActionKind.PlaceStation:
                case GameActionKind.RotateStation:
                    if(!prep||page!=GamePage.Kitchen)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    var original=state.Stations.FirstOrDefault(s=>s.Id==(action.TargetId??selectedStation));
                    if(original==null||original.IsFixed)return Finish(new CommandResult(FailureCode.InvalidPlacement));
                    var proposed=action.Kind==GameActionKind.RotateStation?original.Rotate(action.Value):new StationPlacement(original.Id,original.ZoneId,original.Kind,action.Anchor,action.Value);
                    if(!TutorialKitchen.Allows(CurrentLayout,proposed))return Finish(new CommandResult(FailureCode.InvalidPlacement,"В учебной кухне поставь станцию на отмеченное место."));result=Apply(ShiftCommandKind.PlaceStation,station:proposed);break;
                case GameActionKind.ResetLayout:
                    if(!prep||page!=GamePage.Kitchen)return Finish(new CommandResult(FailureCode.InvalidPhase));result=Apply(ShiftCommandKind.ReplaceLayout,layout:baseLayout.Stations);break;
                case GameActionKind.AssignOrder:result=Apply(ShiftCommandKind.AssignOrder,action.TargetId,chefId:action.ChefId);break;
                case GameActionKind.ReturnOrder:result=Apply(ShiftCommandKind.ReturnOrder,action.TargetId);break;
                case GameActionKind.ReorderOrder:result=Apply(ShiftCommandKind.ReorderOrder,action.TargetId,queueIndex:action.Value);break;
                case GameActionKind.TogglePriority:if(page!=GamePage.Service)return Finish(new CommandResult(FailureCode.InvalidPhase));result=Apply(ShiftCommandKind.TogglePriority,action.TargetId);break;
                case GameActionKind.SetRecipeClosed:if(page!=GamePage.Service)return Finish(new CommandResult(FailureCode.InvalidPhase));result=Apply(ShiftCommandKind.SetRecipeClosed,action.TargetId,action.Flag);break;
                case GameActionKind.TogglePause:
                    if(page!=GamePage.Service||state.Phase!=ShiftPhase.Running)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    result=state.PauseReasons!=PauseReason.None?Apply(ShiftCommandKind.Resume):Apply(ShiftCommandKind.SetPause,flag:true,pause:PauseReason.Manual);break;
                case GameActionKind.OpenSettings:if(state.Phase==ShiftPhase.Running)result=Apply(ShiftCommandKind.SetPause,flag:true,pause:PauseReason.Settings);break;
                case GameActionKind.CloseSettings:if(state.Phase==ShiftPhase.Running)result=Apply(ShiftCommandKind.SetPause,flag:false,pause:PauseReason.Settings);break;
                case GameActionKind.LoseFocus:if(state.Phase==ShiftPhase.Running)result=Apply(ShiftCommandKind.SetPause,flag:true,pause:PauseReason.Focus);break;
                case GameActionKind.Resume:if(page!=GamePage.Service)return Finish(new CommandResult(FailureCode.InvalidPhase));result=Apply(ShiftCommandKind.Resume);break;
                case GameActionKind.SelectChef:
                    if(page==GamePage.Service)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    if(!draftCrew.Contains(action.TargetId))return Finish(new CommandResult(FailureCode.UnknownId));selectedChef=action.TargetId;break;
                default:result=new CommandResult(FailureCode.InvalidData);break;
            }
            return Finish(result);
        }
        private CommandResult CommitMenu()
        {
            if(draftMenu.Count!=3)return new CommandResult(FailureCode.InvalidMenu);
            if(campaignScenario&&!CampaignScenarios.MenuAllowed(definition.Number,draftMenu))return new CommandResult(FailureCode.InvalidMenu,CampaignScenarios.MenuRequirement(definition.Number));
            if(simulation.Snapshot.Menu.OrderBy(s=>s,StringComparer.Ordinal).SequenceEqual(draftMenu.OrderBy(s=>s,StringComparer.Ordinal)))return new CommandResult(FailureCode.None);
            if(campaignScenario)
            {
                var previous=simulation;var state=previous.Snapshot;
                var candidate=new ShiftSimulation(new ShiftSetup(state.AttemptId,CurrentLayout,draftMenu,state.CrewAssignments,previous.Checkpoint,
                    Prediction(draftMenu),state.Seed,completedShifts,recipes:PlanningRecipes.All,catalogVersion:PlanningRecipes.Version,goal:definition.Goal,generatedDemandCount:definition.DemandCount,rules:Rules,demandVersion:campaignScenario?CampaignScenarios.Version:null),workPolicy);
                runner.Dispose();previous.Dispose();simulation=candidate;runner=new FixedStepRunner(candidate);sequence=0;return new CommandResult(FailureCode.None);
            }
            return Apply(ShiftCommandKind.SetMenu,menu:draftMenu.OrderBy(s=>s,StringComparer.Ordinal));
        }
        public PlacementPreview PreviewPlacement(string stationId,Cell anchor,int rotation)
        {
            if(disposed)return new PlacementPreview(null,false,RHK.Localization.DefaultText.Text("text.1dac6a3a804f"));
            if(page!=GamePage.Kitchen||simulation.Phase!=ShiftPhase.Preparation)return new PlacementPreview(null,false,RHK.Localization.DefaultText.Text("text.e6e93c98804e"));
            var original=simulation.Snapshot.Stations.FirstOrDefault(s=>s.Id==stationId);
            if(original==null||original.IsFixed||rotation<0||rotation>3)return new PlacementPreview(original,false,RHK.Localization.DefaultText.Text("text.9392bfa0d787"));
            var proposed=new StationPlacement(original.Id,original.ZoneId,original.Kind,anchor,rotation);if(!TutorialKitchen.Allows(CurrentLayout,proposed))return new PlacementPreview(proposed,false,"В учебной кухне поставь станцию на отмеченное место.");var verdict=PlacementRules.Validate(CurrentLayout,proposed);
            return new PlacementPreview(proposed,verdict.Allowed,verdict.Allowed?null:Explain(FailureCode.InvalidPlacement,verdict.Failure.ToString()));
        }
        public int AdvanceElapsedMilliseconds(long milliseconds)
        {
            if(disposed)return 0;int count=runner.AdvanceElapsedMilliseconds(milliseconds);
            if(count>0){if(simulation.Phase==ShiftPhase.Closed)page=GamePage.Results;cached=null;Changed?.Invoke(Snapshot);}return count;
        }
        public IPlayableSession CreateRetry()
        {if(disposed)throw new ObjectDisposedException(nameof(PlayableSession));var next=new PlayableSession(this);Dispose();return next;}
        public IPlayableSession CreateRetryCandidate()
        {if(disposed)throw new ObjectDisposedException(nameof(PlayableSession));return new PlayableSession(this,true);}
        public void Dispose() {if(disposed)return;disposed=true;Changed=null;runner.Dispose();simulation.Dispose();}
        internal static string Explain(FailureCode failure,string detail)
        {
            switch(failure){case FailureCode.InvalidMenu:return RHK.Localization.DefaultText.Text("text.88aeb2f37db3");case FailureCode.InvalidCrew:return RHK.Localization.DefaultText.Text("text.e3cf1a7962b4");case FailureCode.MissingSkill:return RHK.Localization.DefaultText.Text("text.2a308faacf5e");case FailureCode.InsufficientStock:return RHK.Localization.DefaultText.Text("text.ae4d981ef0e4");case FailureCode.InsufficientMoney:return RHK.Localization.DefaultText.Text("text.c956ca6786d9");case FailureCode.InvalidPlacement:return detail!=null&&detail.Contains("AccessBlocked")?RHK.Localization.DefaultText.Text("text.c8c2a410933f"):detail!=null&&detail.Contains("OutsideFloor")?RHK.Localization.DefaultText.Text("text.6f16e2b8fbec"):detail!=null&&detail.Contains("FixedStation")?RHK.Localization.DefaultText.Text("text.ecf35336b62c"):RHK.Localization.DefaultText.Text("text.d04269187100");case FailureCode.Unreachable:return RHK.Localization.DefaultText.Text("text.e18d0be44cfb");case FailureCode.LockedRecipe:return RHK.Localization.DefaultText.Text("text.74327a573bb4");case FailureCode.InvalidPhase:return RHK.Localization.DefaultText.Text("text.a64f9e3cf84d");default:return RHK.Localization.DefaultText.Text("text.de90cb6daabb");}
        }
    }
    internal static class ChefDisplay
    {
        public static string DefinitionLabel(this Staff.Contracts.ChefDefinition chef)=>chef.IsUniversal?"Универсал · все операции ×1,1":chef.Skills==Staff.Contracts.ChefSkill.Stove?"Горячий · разделка ×1,1 · плита ×1 · сборка ×1,3":"Холодный · разделка ×1 · плита ×1,4 · сборка ×1";
    }
}
