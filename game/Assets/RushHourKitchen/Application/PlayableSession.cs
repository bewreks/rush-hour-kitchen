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
    public sealed class PlayableSession : IPlayableSession, IRetryCandidateSource
    {
        private readonly ShiftSimulation simulation;
        private readonly FixedStepRunner runner;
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
        private static readonly ShiftDefinition FirstShift=ShiftDefinition.Baseline[0];
        public event Action<GameSnapshot> Changed;
        private static readonly Dictionary<string,string> IngredientNames=new Dictionary<string,string> { ["vegetables"]="Овощи",["greens"]="Зелень",["bun"]="Булка",["meat"]="Мясо",["broth"]="Бульон",["cheese"]="Сыр" };
        public PlayableSession(GamePage initialPage=GamePage.MainMenu)
        {
            baseLayout=BaselineKitchen.CreateLayout();page=initialPage;hasCampaign=initialPage!=GamePage.MainMenu;
            foreach(var id in new[]{"salad","burger","soup"})draftMenu.Add(id);
            draftCrew.AddRange(new[]{"anya","timur"});
            simulation=new ShiftSimulation(new ShiftSetup(1,baseLayout,draftMenu,Assignments(),new AttemptCheckpoint(),null,seed:1,goal:FirstShift.Goal,generatedDemandCount:FirstShift.DemandCount));runner=new FixedStepRunner(simulation);
            foreach(var id in EconomyRules.Prices.Keys)cart.Add(id,0);
        }
        private PlayableSession(PlayableSession previous,bool candidate=false)
        {
            baseLayout=previous.baseLayout;previousAttempt=previous.simulation.Snapshot;
            simulation=candidate?new ShiftSimulation(new ShiftSetup(previousAttempt.AttemptId+1,previous.CurrentLayout,previousAttempt.Menu,previousAttempt.CrewAssignments,previous.simulation.Checkpoint,null,
                seed:previousAttempt.Seed,goal:FirstShift.Goal,generatedDemandCount:FirstShift.DemandCount)):previous.simulation.Retry(previousAttempt.AttemptId+1);
            runner=new FixedStepRunner(simulation);
            page=GamePage.Menu;hasCampaign=true;foreach(var id in previous.draftMenu)draftMenu.Add(id);draftCrew.AddRange(previous.draftCrew);
            foreach(var pair in previous.cart)cart.Add(pair.Key,pair.Value);selectedStation=previous.selectedStation;selectedChef=previous.selectedChef;
        }
        private KitchenLayout CurrentLayout {get{var state=simulation.Snapshot;return new KitchenLayout(baseLayout.Width,baseLayout.Height,baseLayout.Zones,state.Stations,baseLayout.Blocked);}}
        private Staff.Contracts.ChefAssignment[] Assignments()=>draftCrew.Select((id,i)=>new Staff.Contracts.ChefAssignment(id,"kitchen",new Cell(2+i,0))).ToArray();
        private StockItem[] CartItems()=>cart.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>new StockItem("kitchen",p.Key,p.Value)).ToArray();
        private CommandResult Apply(ShiftCommandKind kind,string target=null,bool flag=false,PauseReason pause=PauseReason.None,IEnumerable<string> menu=null,IEnumerable<Staff.Contracts.ChefAssignment> crew=null,StationPlacement station=null,IEnumerable<StockItem> items=null,IEnumerable<StationPlacement> layout=null)
            =>simulation.Execute(new ShiftCommand(simulation.Snapshot.AttemptId,++sequence,kind,target,flag,pause,menu,crew,station,items,layout));
        public GameSnapshot Snapshot
        {
            get
            {
                if(cached!=null)return cached;
                var state=simulation.Snapshot;
                var issues=state.Phase==ShiftPhase.Preparation?simulation.ValidatePreparation().ToList():new List<PreparationIssue>();
                if(draftCrew.Count!=2)issues.Add(new PreparationIssue(FailureCode.InvalidCrew,"Выберите двух поваров",true));
                if(draftMenu.Count!=3)issues.Add(new PreparationIssue(FailureCode.InvalidMenu,"Выберите три блюда",true));
                var forecast=draftMenu.Count==3?DemandSchedule.Generate(state.Seed,draftMenu,FirstShift.DemandCount).GroupBy(d=>d.RecipeId).ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.Ordinal):null;
                var recipes=BaselineRecipes.All.Select(r=>new RecipeOption(r.Id,r.Name,r.Price,r.Ingredients.Sum(i=>i.Quantity*EconomyRules.Prices[i.IngredientId]),r.UnlockedAfterShift==0,
                    string.Join(" · ",r.Steps.Select(s=>(s.Station==StationKind.Prep?"Разделка":s.Station==StationKind.Stove?"Плита":"Сборка")+" "+s.BaseTicks/10+"с")),r.Steps.Select(s=>s.Station),forecast==null?-1:forecast.TryGetValue(r.Id,out var expected)?expected:0));
                var roster=StaffRoster.All.Select(c=>new CrewOption(c.Id,c.Name,c.DefinitionLabel(),c.Skills==Staff.Contracts.ChefSkill.Stove?"chef-cook":"chef-prep"));
                var lines=EconomyRules.Prices.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>new CartLine(p.Key,IngredientNames[p.Key],p.Value,cart[p.Key],state.Stock.Where(s=>s.ZoneId=="kitchen"&&s.IngredientId==p.Key).Sum(s=>s.Available)));
                return cached=new GameSnapshot(page,state,CurrentLayout,recipes,roster,lines,draftMenu.OrderBy(s=>s,StringComparer.Ordinal),draftCrew,issues,selectedStation,selectedChef,error,hasCampaign,continuePage,
                    state.Phase==ShiftPhase.Preparation&&draftCrew.Count==2&&draftMenu.Count==3&&!issues.Any(i=>i.BlocksStart),state.PurchaseCost>0,previousAttempt,simulation.Report,
                    forecast==null?0:BaselineRecipes.All.Sum(r=>(forecast.TryGetValue(r.Id,out var n)?n:0)*r.Steps.Where(s=>s.Station==StationKind.Stove).Sum(s=>s.BaseTicks)));
            }
        }
        private CommandResult Finish(CommandResult result)
        {error=result.Succeeded?null:Explain(result.Failure,result.Detail);cached=null;Changed?.Invoke(Snapshot);return result;}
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
                    if(!BaselineRecipes.All.Any(r=>r.Id==action.TargetId&&r.UnlockedAfterShift==0))return Finish(new CommandResult(FailureCode.LockedRecipe));
                    if(!draftMenu.Contains(action.TargetId)&&draftMenu.Count==3)return Finish(new CommandResult(FailureCode.InvalidMenu));
                    if(state.PurchaseCost>0)Apply(ShiftCommandKind.EditCart,items:CartItems());
                    if(!draftMenu.Remove(action.TargetId))draftMenu.Add(action.TargetId);break;
                case GameActionKind.ToggleChef:
                    if(!prep||page!=GamePage.Kitchen)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    if(!StaffRoster.All.Any(c=>c.Id==action.TargetId))return Finish(new CommandResult(FailureCode.UnknownId));
                    if(draftCrew.Contains(action.TargetId))draftCrew.Remove(action.TargetId);else if(draftCrew.Count<2)draftCrew.Add(action.TargetId);else return Finish(new CommandResult(FailureCode.InvalidCrew));
                    if(!draftCrew.Contains(selectedChef))selectedChef=draftCrew.FirstOrDefault();
                    if(draftCrew.Count==2)result=Apply(ShiftCommandKind.SetCrew,crew:Assignments());break;
                case GameActionKind.SetCartQuantity:
                    if(!prep||page!=GamePage.Shopping)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    if(!cart.ContainsKey(action.TargetId)||action.Value<0||action.Value>999)return Finish(new CommandResult(FailureCode.InvalidData));
                    var desired=cart.Select(p=>new StockItem("kitchen",p.Key,p.Key==action.TargetId?action.Value:p.Value)).ToArray();result=Apply(ShiftCommandKind.EditCart,items:desired);if(result.Succeeded)cart[action.TargetId]=action.Value;break;
                case GameActionKind.ForecastCart:
                    if(!prep||page!=GamePage.Shopping)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    result=CommitMenu();if(!result.Succeeded)break;
                    result=Apply(ShiftCommandKind.EditCart,items:Array.Empty<StockItem>());if(!result.Succeeded)break;
                    var available=simulation.Snapshot.Stock;var prediction=DemandSchedule.Generate(state.Seed,draftMenu,FirstShift.DemandCount);
                    var ingredients=prediction.SelectMany(d=>BaselineRecipes.All.Single(r=>r.Id==d.RecipeId).Ingredients).ToArray();
                    foreach(var id in cart.Keys.ToArray())cart[id]=Math.Max(0,ingredients.Where(i=>i.IngredientId==id).Sum(i=>i.Quantity)-available.Where(s=>s.ZoneId=="kitchen"&&s.IngredientId==id).Sum(s=>s.Available));
                    result=Apply(ShiftCommandKind.EditCart,items:CartItems());break;
                case GameActionKind.BuyCart:
                    if(!prep||page!=GamePage.Shopping)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    result=Apply(ShiftCommandKind.ConfirmPurchase,items:CartItems());break;
                case GameActionKind.Start:
                    if(!prep||page!=GamePage.Kitchen)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    result=CommitMenu();if(!result.Succeeded)break;if(draftCrew.Count!=2)return Finish(new CommandResult(FailureCode.InvalidCrew));
                    result=Apply(ShiftCommandKind.SetCrew,crew:Assignments());if(!result.Succeeded)break;result=Apply(ShiftCommandKind.Start);if(result.Succeeded)page=GamePage.Service;break;
                case GameActionKind.SelectStation:
                    if(!state.Stations.Any(s=>s.Id==action.TargetId))return Finish(new CommandResult(FailureCode.UnknownId));selectedStation=action.TargetId;break;
                case GameActionKind.PlaceStation:
                case GameActionKind.RotateStation:
                    if(!prep||page!=GamePage.Kitchen)return Finish(new CommandResult(FailureCode.InvalidPhase));
                    var original=state.Stations.FirstOrDefault(s=>s.Id==(action.TargetId??selectedStation));
                    if(original==null||original.IsFixed)return Finish(new CommandResult(FailureCode.InvalidPlacement));
                    var proposed=action.Kind==GameActionKind.RotateStation?original.Rotate(action.Value):new StationPlacement(original.Id,original.ZoneId,original.Kind,action.Anchor,action.Value);
                    result=Apply(ShiftCommandKind.PlaceStation,station:proposed);break;
                case GameActionKind.ResetLayout:
                    if(!prep||page!=GamePage.Kitchen)return Finish(new CommandResult(FailureCode.InvalidPhase));result=Apply(ShiftCommandKind.ReplaceLayout,layout:baseLayout.Stations);break;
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
                    if(!draftCrew.Contains(action.TargetId))return Finish(new CommandResult(FailureCode.UnknownId));selectedChef=action.TargetId;break;
                default:result=new CommandResult(FailureCode.InvalidData);break;
            }
            return Finish(result);
        }
        private CommandResult CommitMenu()
        {
            if(draftMenu.Count!=3)return new CommandResult(FailureCode.InvalidMenu);
            if(simulation.Snapshot.Menu.OrderBy(s=>s,StringComparer.Ordinal).SequenceEqual(draftMenu.OrderBy(s=>s,StringComparer.Ordinal)))return new CommandResult(FailureCode.None);
            return Apply(ShiftCommandKind.SetMenu,menu:draftMenu.OrderBy(s=>s,StringComparer.Ordinal));
        }
        public PlacementPreview PreviewPlacement(string stationId,Cell anchor,int rotation)
        {
            if(disposed)return new PlacementPreview(null,false,"Смена завершена");
            if(page!=GamePage.Kitchen||simulation.Phase!=ShiftPhase.Preparation)return new PlacementPreview(null,false,"Расстановка доступна только при подготовке кухни");
            var original=simulation.Snapshot.Stations.FirstOrDefault(s=>s.Id==stationId);
            if(original==null||original.IsFixed||rotation<0||rotation>3)return new PlacementPreview(original,false,"Фиксированная станция");
            var proposed=new StationPlacement(original.Id,original.ZoneId,original.Kind,anchor,rotation);var verdict=PlacementRules.Validate(CurrentLayout,proposed);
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
        private static string Explain(FailureCode failure,string detail)
        {
            switch(failure){case FailureCode.InvalidMenu:return "Выберите ровно три открытых блюда";case FailureCode.InvalidCrew:return "Выберите ровно двух разных поваров";case FailureCode.MissingSkill:return "В команде не хватает навыка";case FailureCode.InsufficientStock:return "Нужны продукты минимум на одну порцию каждого блюда";case FailureCode.InsufficientMoney:return "Недостаточно денег";case FailureCode.InvalidPlacement:return detail!=null&&detail.Contains("AccessBlocked")?"Рабочий подход перекрыт":detail!=null&&detail.Contains("OutsideFloor")?"Корпус должен находиться в кухне":detail!=null&&detail.Contains("FixedStation")?"Окно выдачи закреплено в стене":"Место занято или перекрывает рабочий подход";case FailureCode.Unreachable:return "Нет пути к обязательной станции. Проверьте проходы и состав команды";case FailureCode.LockedRecipe:return "Блюдо откроется в кампании; здесь первый вечер";case FailureCode.InvalidPhase:return "Действие недоступно на этом этапе";default:return "Проверьте выбранные данные и повторите действие";}
        }
    }
    internal static class ChefDisplay
    {
        public static string DefinitionLabel(this Staff.Contracts.ChefDefinition chef)=>chef.IsUniversal?"Универсал · работа ×1,2":chef.Skills==Staff.Contracts.ChefSkill.Stove?"Горячий · плита":"Холодный · разделка, сборка";
    }
}
