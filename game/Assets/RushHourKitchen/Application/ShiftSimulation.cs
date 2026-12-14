using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy;
using RHK.Economy.Contracts;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Staff;
using RHK.Staff.Contracts;

namespace RHK.Application
{
    /// <summary>Single-owner transaction/tick coordinator. No engine callbacks or presentation state.</summary>
    public sealed class ShiftSimulation : IDisposable
    {
        private readonly ShiftSetup setup;
        private readonly IChefWorkPolicy workPolicy;
        private static bool UsesStove(RecipeDefinition recipe)=>recipe.Steps.Any(step=>step.Station==StationKind.Stove);
        private bool CanWork(ChefDefinition chef,ChefSkill skill,RecipeDefinition recipe)=>workPolicy.CanWork(chef,skill,UsesStove(recipe));
        private readonly SimulationClock clock=new SimulationClock();
        private readonly Dictionary<string,RecipeDefinition> recipes;
        private readonly WalletLedger wallet;
        private StockLedger stock;
        private readonly OrderBook orders=new OrderBook();
        private readonly Dictionary<string,List<long>> queues=new Dictionary<string,List<long>>(StringComparer.Ordinal);
        private List<long> Queue(string id) {if(!queues.TryGetValue(id,out var q))queues.Add(id,q=new List<long>());return q;}
        private int QueueIndex(OrderRecord o)=>o.AssignedChefId==null?-1:Queue(o.AssignedChefId).IndexOf(o.Id);
        private bool IsHead(OrderRecord o,ChefAgent c)=>o.AssignedChefId==c.Definition.Id&&Queue(c.Definition.Id).FirstOrDefault()==o.Id;
        private int Limit(OrderRecord o)=>setup.Rules.TerminationTick(o.DeadlineTick);
        private bool GoalEligible(OrderRecord o)=>o.CompletedTick<=setup.Rules.CloseTick&&(o.CompletedTick<=o.DeadlineTick||setup.Rules.LateGoalPercent>0&&(long)o.Paid*100>=(long)o.Recipe.Price*setup.Rules.LateGoalPercent&&o.Paid>0);
        private void Dequeue(OrderRecord o){if(o.AssignedChefId!=null)Queue(o.AssignedChefId).Remove(o.Id);}
        public CommandResult CanAssign(long id,string chefId)
        {
            var o=orders.Find(id);if(o==null)return new CommandResult(FailureCode.UnknownId);
            if(o.Status!=OrderStatus.Active)return new CommandResult(FailureCode.TerminalOrder);
            if(o.StartedTick>=0)return new CommandResult(FailureCode.InvalidPhase,"Заказ уже начат: исполнитель закреплён до конца.");
            if(!chefs.TryGetValue(chefId??"",out var chef))return new CommandResult(FailureCode.UnknownId);
            if(chef.Assignment.ZoneId!=o.ZoneId)return new CommandResult(FailureCode.WrongZone,"Другой цех: местные запасы и выдача.");
            if(!layout.Stations.Any(st=>st.ZoneId==o.ZoneId&&st.Kind==StationKind.Fridge&&KitchenNavigation.FindPath(layout,o.ZoneId,chef.Position,st.Access).Count>0&&RemainingBound(o.Recipe,o.ZoneId,st,0,o.ServingTargetId,chef.Definition.Id)<int.MaxValue/4))return new CommandResult(FailureCode.Unreachable,"Нет доступной полной цепочки до выдачи.");
            return Ok();
        }
        private CommandResult QueueCommand(ShiftCommand command)
        {
            if(Phase!=ShiftPhase.Running)return new CommandResult(FailureCode.InvalidPhase);
            if(!long.TryParse(command.TargetId,out var id))return new CommandResult(FailureCode.UnknownId);
            var o=orders.Find(id);if(o==null)return new CommandResult(FailureCode.UnknownId);
            if(o.Status!=OrderStatus.Active)return new CommandResult(FailureCode.TerminalOrder);
            if(o.StartedTick>=0)return new CommandResult(FailureCode.InvalidPhase,"Заказ уже начат: исполнитель закреплён до конца.");
            string target=command.Kind==ShiftCommandKind.ReturnOrder?null:command.Kind==ShiftCommandKind.ReorderOrder?o.AssignedChefId:command.ChefId;
            if(command.Kind==ShiftCommandKind.ReorderOrder&&target==null)return new CommandResult(FailureCode.InvalidData);
            if(command.Kind==ShiftCommandKind.AssignOrder&&target==null)return new CommandResult(FailureCode.InvalidData);
            if(target!=null){var check=CanAssign(id,target);if(!check.Succeeded)return check;}
            if(command.QueueIndex<0)return new CommandResult(FailureCode.InvalidData);
            Dequeue(o);if(!orders.AssignWholeOrder(id,target))throw new InvalidOperationException("Queue admission changed.");
            if(target!=null){var q=Queue(target);int first=q.Count>0&&orders.Find(q[0]).StartedTick>=0?1:0;q.Insert(Math.Max(first,Math.Min(command.QueueIndex,q.Count)),id);}
            Emit(command.Kind==ShiftCommandKind.ReturnOrder?SimulationEventKind.OrderReturned:command.Kind==ShiftCommandKind.ReorderOrder?SimulationEventKind.OrderReordered:SimulationEventKind.OrderAssigned,id,entity:target,amount:QueueIndex(o));return Ok();
        }
        private readonly StationReservations stations=new StationReservations();
        private KitchenLayout layout;
        private string[] menu;
        private ChefAssignment[] crew;
        private StockItem[] cart=Array.Empty<StockItem>(),paidCart=Array.Empty<StockItem>();
        private string paidReceipt;
        private int receiptNumber;
        private readonly Dictionary<string,ChefAgent> chefs=new Dictionary<string,ChefAgent>(StringComparer.Ordinal);
        private readonly Dictionary<long,WorkTask> tasks=new Dictionary<long,WorkTask>();
        private readonly HashSet<string> closedRecipes=new HashSet<string>(StringComparer.Ordinal);
        private IReadOnlyList<DemandRequest> demand;
        private int demandIndex,missed;
        private readonly Dictionary<long,long[]> delayCounters=new Dictionary<long,long[]>();
        private readonly Dictionary<string,long[]> stationCounters=new Dictionary<string,long[]>(StringComparer.Ordinal);
        private long movementPersonTicks,workingPersonTicks;
        public ShiftReport Report=>new ShiftReport(Snapshot,checked(stock.Snapshot().Sum(s=>checked(s.Consumed*EconomyRules.Prices[s.IngredientId]))));
        private long nextTaskId=1,lastSequence;
        private readonly List<SimulationEvent> events=new List<SimulationEvent>();
        private readonly List<RecordedShiftCommand> trace=new List<RecordedShiftCommand>();
        public IReadOnlyList<RecordedShiftCommand> ReplayTrace=>Array.AsReadOnly(trace.ToArray());
        internal long TimingRevision { get; private set; }
        public bool CanAdvance=>!disposed&&Phase==ShiftPhase.Running&&!clock.IsPaused;
        private readonly Dictionary<long,(string signature,CommandResult result)> commandResults=new Dictionary<long,(string,CommandResult)>();
        private bool disposed;
        public ShiftPhase Phase { get; private set; }
        public AttemptCheckpoint Checkpoint=>setup.Checkpoint;
        private int Tick=>checked((int)clock.Ticks);
        private bool Trained=>(Checkpoint.Upgrades&UpgradeFlags.Training)!=0;

        private sealed class WorkTask
        {
            public long Id;
            public OrderRecord Order;
            public ChefAgent Chef;
            public StationPlacement Station;
            public TaskKind Kind;
            public TaskPhase Phase;
            public int AssignedTick,WorkStartTick,EndTick=-1,SourceIndex;
            public RouteMotion Motion;
            public Cell[] Path;
            public bool Collected;
        }
        private sealed class Candidate
        {
            public OrderRecord Order;
            public ChefAgent Chef;
            public StationPlacement Station;
            public TaskKind Kind;
            public Cell[] Path;
            public int SourceIndex;
            public TaskPriorityKey Key;
        }

        public ShiftSimulation(ShiftSetup setup,IChefWorkPolicy workPolicy=null)
        {
            this.setup=setup??throw new ArgumentNullException(nameof(setup));
            this.workPolicy=workPolicy??new ChefWorkPolicy();
            if(setup.Recipes!=null&&setup.CatalogVersion==BaselineRecipes.Version)throw new ArgumentException("Custom recipes need a distinct content version.");
            if(setup.Recipes==null&&setup.CatalogVersion!=BaselineRecipes.Version)throw new ArgumentException("Unsupported baseline catalog version.");
            recipes=(setup.Recipes??BaselineRecipes.All).ToDictionary(r=>r.Id,StringComparer.Ordinal);
            foreach(var recipe in recipes.Values)
            {
                foreach(var ingredient in recipe.Ingredients)if(!EconomyRules.Prices.ContainsKey(ingredient.IngredientId))throw new ArgumentException("Unknown ingredient.");
                foreach(var step in recipe.Steps)checked { _=setup.Rules.CloseTick+OperationTiming.WorkTicks(step.BaseTicks,14,false); }
            }
            checked { _=setup.Rules.CloseTick+setup.Rules.PatienceTicks; _=setup.Rules.CloseTick+Math.Max(setup.Rules.PickupTicks,setup.Rules.DeliveryTicks); }
            if(setup.Demand.Any(d=>!recipes.ContainsKey(d.RecipeId)))throw new ArgumentException("Unknown demand recipe.");
            layout=setup.Layout;menu=setup.Menu.ToArray();crew=setup.Crew.ToArray();
            if(setup.Checkpoint.Stock.Any(i=>!layout.Zones.Any(z=>z.Id==i.ZoneId)||!EconomyRules.Prices.ContainsKey(i.IngredientId)))throw new ArgumentException("Invalid checkpoint stock.");
            wallet=new WalletLedger(Checkpoint.Money);stock=new StockLedger(Checkpoint.Stock);demand=setup.Demand;
        }
        public ShiftSnapshot Snapshot=>new ShiftSnapshot(setup.AttemptId,setup.CatalogVersion+"/"+workPolicy.Version+"/"+setup.Rules.Signature+(setup.DemandVersion==null?"":"/"+setup.DemandVersion+"/completion-bound-v1"),Tick,Phase,clock.PauseReasons,wallet.Money,wallet.Revenue,wallet.PurchaseCost,wallet.FixedCosts,wallet.Fines,missed,
            setup.IsExplicitDemand?setup.Demand.Count(d=>d.AtTick<setup.Rules.AcceptUntilTick):setup.GeneratedDemandCount,orders.PriorityOrderId,
            orders.All.Select(o=>new OrderSnapshot(o.Id,o.Recipe.Id,o.ZoneId,o.ArrivalTick,o.DeadlineTick,o.CompletedTick,o.Stage,o.Status,o.ServingTargetId,OrderWait(o),o.AssignedChefId,QueueIndex(o),o.StartedTick,o.Paid,o.Recipe.Price,Limit(o),GoalEligible(o),o.Preference)),
            orders.All.Select(o=>new ProductSnapshot(o.Id,o.ProductLocation,o.BufferStationId,o.CarrierChefId,o.OwnerTaskId)),
            Phase==ShiftPhase.Preparation?crew.Select(c=>new ChefSnapshot(c.ChefId,c.ZoneId,c.Spawn,0,IdleReason.None)):chefs.Values.Select(c=>new ChefSnapshot(c.Definition.Id,c.Assignment.ZoneId,c.Position,c.TaskId,ExplainIdle(c))),
            tasks.Values.Select(t=>new TaskSnapshot(t.Id,t.Order.Id,t.Chef.Definition.Id,t.Station.Id,t.Kind,t.Phase,t.Phase==TaskPhase.Working?t.WorkStartTick:t.AssignedTick,t.EndTick,t.Motion.ProgressUnits,t.SourceIndex,t.Path)),
            stock.Snapshot(),layout.Stations,events,setup.Goal,menu,closedRecipes,crew,Checkpoint.Upgrades,setup.Seed,
            orders.All.Select(o=>{delayCounters.TryGetValue(o.Id,out var n);return new OrderDelaySnapshot(o.Id,n?[0]??0,n?[1]??0,n?[2]??0,n?[3]??0);}),
            layout.Stations.Select(s=>{stationCounters.TryGetValue(s.Id,out var n);return new StationUsageSnapshot(s.Id,n?[0]??0,n?[1]??0);}),movementPersonTicks,workingPersonTicks,setup.DemandVersion,setup.Rules.CloseTick);

        private void Emit(SimulationEventKind kind,long order=0,long task=0,string entity=null,int amount=0)
        { events.Add(new SimulationEvent(events.Count+1L,Tick,kind,order,task,entity,amount)); }
        public CommandResult Execute(ShiftCommand command)
        {
            if(disposed)return new CommandResult(FailureCode.Disposed);
            if(command==null)return new CommandResult(FailureCode.InvalidData);
            if(command.AttemptId!=setup.AttemptId)return new CommandResult(FailureCode.StaleContext);
            if(command.Sequence<=0)return new CommandResult(FailureCode.SequenceConflict);
            if(commandResults.TryGetValue(command.Sequence,out var previous))return previous.signature==command.Signature?previous.result:new CommandResult(FailureCode.SequenceConflict);
            if(command.Sequence<=lastSequence)return new CommandResult(FailureCode.SequenceConflict);
            var result=ExecuteNew(command);
            lastSequence=command.Sequence;commandResults.Add(command.Sequence,(command.Signature,result));trace.Add(new RecordedShiftCommand(Tick,command,result));return result;
        }
        private static CommandResult Ok()=>new CommandResult(FailureCode.None);
        private CommandResult ExecuteNew(ShiftCommand command)
        {
            bool prep=Phase==ShiftPhase.Preparation;
            switch(command.Kind)
            {
                case ShiftCommandKind.SetMenu:
                    if(!prep)return new CommandResult(FailureCode.InvalidPhase);
                    var menuError=ValidateMenu(command.Menu);if(menuError!=FailureCode.None)return new CommandResult(menuError);
                    RefundPurchase();menu=command.Menu.OrderBy(s=>s,StringComparer.Ordinal).ToArray();return Ok();
                case ShiftCommandKind.SetCrew:
                    if(!prep)return new CommandResult(FailureCode.InvalidPhase);
                    var crewError=ValidateCrew(command.Crew);if(crewError!=FailureCode.None)return new CommandResult(crewError);
                    crew=command.Crew.OrderBy(c=>c.ChefId,StringComparer.Ordinal).ToArray();return Ok();
                case ShiftCommandKind.PlaceStation:
                    if(!prep)return new CommandResult(FailureCode.InvalidPhase);
                    if(command.Station==null)return new CommandResult(FailureCode.InvalidData);
                    var old=layout.Stations.FirstOrDefault(s=>s.Id==command.Station.Id);
                    if(old==null)return new CommandResult(FailureCode.UnknownId);
                    if(old.Kind!=command.Station.Kind||old.ZoneId!=command.Station.ZoneId)return new CommandResult(FailureCode.InvalidPlacement,"Station kind/zone is immutable.");
                    var placement=PlacementRules.Validate(layout,command.Station);
                    if(!placement.Allowed)return new CommandResult(FailureCode.InvalidPlacement,placement.Failure+":"+placement.StationId);
                    layout=layout.Replace(command.Station);return Ok();
                case ShiftCommandKind.ReplaceLayout:
                    if(!prep)return new CommandResult(FailureCode.InvalidPhase);
                    if(command.Layout.Count!=layout.Stations.Count||command.Layout.Any(s=>s==null)||command.Layout.Select(s=>s.Id).Distinct().Count()!=command.Layout.Count)return new CommandResult(FailureCode.InvalidPlacement);
                    foreach(var proposed in command.Layout)
                    {
                        var known=layout.Stations.FirstOrDefault(s=>s.Id==proposed.Id);
                        if(known==null||known.Kind!=proposed.Kind||known.ZoneId!=proposed.ZoneId||known.IsFixed&&(known.Anchor!=proposed.Anchor||known.Rotation!=proposed.Rotation))return new CommandResult(FailureCode.InvalidPlacement);
                    }
                    var replacement=new KitchenLayout(layout.Width,layout.Height,layout.Zones,command.Layout,layout.Blocked);
                    foreach(var proposed in replacement.Stations)
                        if(!PlacementRules.Validate(replacement,proposed).Allowed)return new CommandResult(FailureCode.InvalidPlacement);
                    layout=replacement;return Ok();
                case ShiftCommandKind.EditCart:
                    if(!prep)return new CommandResult(FailureCode.InvalidPhase);
                    if(!ValidCart(command.Cart))return new CommandResult(FailureCode.InvalidData);
                    RefundPurchase();cart=command.Cart.ToArray();return Ok();
                case ShiftCommandKind.ConfirmPurchase:
                    if(!prep||paidReceipt!=null)return new CommandResult(FailureCode.InvalidPhase);
                    var desired=command.Cart.Count>0?command.Cart:cart;
                    if(!ValidCart(desired))return new CommandResult(FailureCode.InvalidData);
                    int price;StockLedger candidate;
                    try
                    {
                        price=EconomyRules.PurchasePrice(desired);
                        candidate=new StockLedger(stock.Snapshot().Select(s=>new StockItem(s.ZoneId,s.IngredientId,s.Available)));candidate.Add(desired);
                    }
                    catch(OverflowException){return new CommandResult(FailureCode.InvalidData,"Quantity overflow.");}
                    if(price>0&&wallet.Money<price)return new CommandResult(FailureCode.InsufficientMoney);
                    string receipt="cart-"+(receiptNumber+1);
                    if(!wallet.Buy(receipt,price))return new CommandResult(FailureCode.InvalidData);
                    receiptNumber++;paidReceipt=receipt;paidCart=desired.ToArray();cart=desired.ToArray();stock=candidate;Emit(SimulationEventKind.Purchase,amount:price);return Ok();
                case ShiftCommandKind.Start:
                    if(!prep)return new CommandResult(FailureCode.InvalidPhase);
                    var issue=ValidatePreparation().FirstOrDefault(i=>i.BlocksStart);
                    if(issue!=null)return new CommandResult(issue.Failure,issue.EntityId);
                    demand=setup.IsExplicitDemand?setup.Demand:setup.GeneratedDemandCount==0?Array.Empty<DemandRequest>():DemandSchedule.Generate(setup.Seed,menu,setup.GeneratedDemandCount,setup.Rules.AcceptUntilTick);
                    foreach(var assignment in crew.OrderBy(c=>c.ChefId,StringComparer.Ordinal))chefs.Add(assignment.ChefId,new ChefAgent(StaffRoster.All.Single(c=>c.Id==assignment.ChefId),assignment));
                    Phase=ShiftPhase.Running;TimingRevision++;Emit(SimulationEventKind.Started);Arrivals();Dispatch();return Ok();
                case ShiftCommandKind.AssignOrder:
                case ShiftCommandKind.ReturnOrder:
                case ShiftCommandKind.ReorderOrder:return QueueCommand(command);
                case ShiftCommandKind.TogglePriority:
                    return new CommandResult(FailureCode.InvalidData,"Порядок задаётся очередью повара.");
                case ShiftCommandKind.SetRecipeClosed:
                    if(Phase!=ShiftPhase.Running)return new CommandResult(FailureCode.InvalidPhase);
                    if(!menu.Contains(command.TargetId))return new CommandResult(FailureCode.UnknownId);
                    if(command.Flag)closedRecipes.Add(command.TargetId);else closedRecipes.Remove(command.TargetId);
                    Emit(SimulationEventKind.RecipeClosed,entity:command.TargetId,amount:command.Flag?1:0);return Ok();
                case ShiftCommandKind.SetPause:
                    if(Phase!=ShiftPhase.Running)return new CommandResult(FailureCode.InvalidPhase);
                    if((command.Pause&~(PauseReason.Manual|PauseReason.Settings|PauseReason.Focus|PauseReason.Tutorial))!=0||command.Pause==PauseReason.None)return new CommandResult(FailureCode.InvalidData);
                    if((command.Pause&PauseReason.Focus)!=0&&!command.Flag)return new CommandResult(FailureCode.InvalidData,"Focus remains sticky until explicit Resume.");
                    var before=clock.PauseReasons;clock.SetPause(command.Pause,command.Flag);if(before!=clock.PauseReasons)TimingRevision++;Emit(SimulationEventKind.PauseChanged,amount:(int)clock.PauseReasons);return Ok();
                case ShiftCommandKind.Resume:
                    if(Phase!=ShiftPhase.Running)return new CommandResult(FailureCode.InvalidPhase);
                    if((clock.PauseReasons&(PauseReason.Settings|PauseReason.Tutorial))!=0)return new CommandResult(FailureCode.InvalidPhase,"Settings still block resuming.");
                    var oldPause=clock.PauseReasons;clock.ResumeUserPauses();if(oldPause!=clock.PauseReasons)TimingRevision++;Emit(SimulationEventKind.PauseChanged,amount:(int)clock.PauseReasons);return Ok();
                default:return new CommandResult(FailureCode.InvalidData);
            }
        }
        private bool ValidCart(IEnumerable<StockItem> desired)=>desired.All(i=>i.IngredientId!=null&&i.ZoneId!=null&&i.Quantity>=0&&EconomyRules.Prices.ContainsKey(i.IngredientId)&&layout.Zones.Any(z=>z.Id==i.ZoneId));
        private void RefundPurchase()
        {
            if(paidReceipt==null)return;
            int amount=EconomyRules.PurchasePrice(paidCart);
            if(!stock.Remove(paidCart)||!wallet.Refund(paidReceipt,amount))throw new InvalidOperationException("Preparation receipt ownership is inconsistent.");
            paidReceipt=null;paidCart=Array.Empty<StockItem>();Emit(SimulationEventKind.Refund,amount:amount);
        }
        private FailureCode ValidateMenu(IEnumerable<string> selected)
        {
            var ids=selected.ToArray();if(ids.Length!=3||ids.Distinct().Count()!=3)return FailureCode.InvalidMenu;
            if(ids.Any(i=>i==null||!recipes.ContainsKey(i)))return FailureCode.UnknownId;
            return ids.Any(i=>recipes[i].UnlockedAfterShift>setup.CompletedShifts)?FailureCode.LockedRecipe:FailureCode.None;
        }
        private FailureCode ValidateCrew(IEnumerable<ChefAssignment> assignments)
        {
            var values=assignments.ToArray();if(values.Length!=2||values.Any(c=>c==null)||values.Select(c=>c.ChefId).Distinct().Count()!=2)return FailureCode.InvalidCrew;
            foreach(var assignment in values)
            {
                if(!StaffRoster.All.Any(c=>c.Id==assignment.ChefId))return FailureCode.UnknownId;
                if(!layout.Zones.Any(z=>z.Id==assignment.ZoneId&&z.Contains(assignment.Spawn)))return FailureCode.WrongZone;
                if(KitchenNavigation.FindPath(layout,assignment.ZoneId,assignment.Spawn,assignment.Spawn).Count==0)return FailureCode.Unreachable;
            }
            return FailureCode.None;
        }
        public IReadOnlyList<PreparationIssue> ValidatePreparation()
        {
            var result=new List<PreparationIssue>();
            var menuError=ValidateMenu(menu);if(menuError!=FailureCode.None)result.Add(new PreparationIssue(menuError,"menu",true));
            var crewError=ValidateCrew(crew);if(crewError!=FailureCode.None)result.Add(new PreparationIssue(crewError,"crew",true));
            foreach(var station in layout.Stations)
            {
                var placed=PlacementRules.Validate(layout,station);
                if(!placed.Allowed)result.Add(new PreparationIssue(FailureCode.InvalidPlacement,station.Id+":"+placed.Failure,true));
                else if(!crew.Any(c=>c!=null&&c.ZoneId==station.ZoneId&&KitchenNavigation.FindPath(layout,c.ZoneId,c.Spawn,station.Access).Count>0))result.Add(new PreparationIssue(FailureCode.Unreachable,station.Id,false));
            }
            if(menuError==FailureCode.None&&crewError==FailureCode.None)
            {
                foreach(var id in menu)
                {
                    var recipe=recipes[id];
                    if(recipe.Steps.Any(s=>!crew.Any(c=>CanWork(StaffRoster.All.Single(r=>r.Id==c.ChefId),s.RequiredSkill,recipe))))result.Add(new PreparationIssue(FailureCode.MissingSkill,id,true));
                    else if(!FeasibleZones(recipe).Any())result.Add(new PreparationIssue(FailureCode.Unreachable,id,true));
                }
                if(!result.Any(i=>i.BlocksStart)&&QuoteMinimumResources().MinimumCost>0)result.Add(new PreparationIssue(FailureCode.InsufficientStock,"One portion of each selected recipe required.",true));
            }
            if(menuError==FailureCode.None&&crewError==FailureCode.None)
                foreach(var request in demand.Where(d=>d.ServingTargetId!=null&&menu.Contains(d.RecipeId)).GroupBy(d=>d.RecipeId+"|"+d.ServingTargetId).Select(g=>g.First()))
                    if(!FeasibleZones(recipes[request.RecipeId],request.ServingTargetId).Any())result.Add(new PreparationIssue(FailureCode.Unreachable,request.ServingTargetId+":"+request.RecipeId,true));
            if(setup.IsExplicitDemand&&setup.Demand.Any(d=>d.AtTick<setup.Rules.AcceptUntilTick&&!menu.Contains(d.RecipeId)))result.Add(new PreparationIssue(FailureCode.InvalidData,"Explicit demand fixture does not match the selected menu.",true));
            if(!setup.IsExplicitDemand&&setup.GeneratedDemandCount>setup.Rules.AcceptUntilTick)result.Add(new PreparationIssue(FailureCode.InvalidData,"Generated demand requires at least one tick bucket per request.",true));
            return result.AsReadOnly();
        }
        private IEnumerable<string> FeasibleZones(RecipeDefinition recipe,string servingTargetId=null)
        {
            foreach(var zone in layout.Zones)
                if(layout.Stations.Any(s=>s.ZoneId==zone.Id&&s.Kind==StationKind.Fridge&&CanAnyChefReach(zone.Id,s.Access,ChefSkill.None,recipe)&&CanContinue(recipe,zone.Id,s,0,servingTargetId)))yield return zone.Id;
        }
        private bool CanAnyChefReach(string zone,Cell cell,ChefSkill skill,RecipeDefinition recipe)=>crew.Any(c=>c.ZoneId==zone&&CanWork(StaffRoster.All.Single(r=>r.Id==c.ChefId),skill,recipe)&&KitchenNavigation.FindPath(layout,zone,c.Spawn,cell).Count>0);
        private bool CanContinue(RecipeDefinition recipe,string zone,StationPlacement source,int stage,string servingTargetId=null)
        {
            var kind=stage<recipe.Steps.Count?recipe.Steps[stage].Station:StationKind.Hatch;
            var skill=stage<recipe.Steps.Count?recipe.Steps[stage].RequiredSkill:ChefSkill.None;
            foreach(var next in layout.Stations.Where(s=>s.ZoneId==zone&&s.Kind==kind&&(kind!=StationKind.Hatch||servingTargetId==null||s.Id==servingTargetId)))
                if(CanAnyChefReach(zone,source.Access,skill,recipe)&&KitchenNavigation.FindPath(layout,zone,source.Access,next.Access).Count>0&&(stage==recipe.Steps.Count||CanContinue(recipe,zone,next,stage+1,servingTargetId)))return true;
            return false;
        }
        public ResourceQuote QuoteMinimumResources(UpgradeFlags upgrade=UpgradeFlags.None)
        {
            if(ValidateMenu(menu)!=FailureCode.None||ValidateCrew(crew)!=FailureCode.None)throw new InvalidOperationException("A complete menu and crew are required for a quote.");
            if(upgrade!=UpgradeFlags.None&&(Checkpoint.Upgrades&upgrade)!=0)throw new InvalidOperationException("Upgrade already owned.");
            var choices=menu.Select(id=>new ResourceAllocationChoice(recipes[id],FeasibleZones(recipes[id]))).ToArray();
            return EconomyRules.QuoteDistributed(wallet.Money,upgrade,choices,stock.Snapshot().Select(s=>new StockItem(s.ZoneId,s.IngredientId,s.Available)));
        }
        public bool Step()
        {
            if(!CanAdvance)return false;
            AccumulateMetrics();clock.Step();
            foreach(var task in tasks.Values.Where(t=>t.Phase==TaskPhase.Working&&t.Kind==TaskKind.Serve&&t.EndTick<=Tick).OrderBy(t=>t.Id).ToArray())Complete(task);
            bool closing=Tick>=setup.Rules.CloseTick;
            foreach(var order in orders.All.Where(o=>o.Status==OrderStatus.Active&&(closing&&!setup.Rules.FinishAcceptedAfterClose||Limit(o)<=Tick)).ToArray())Cancel(order,closing&&!setup.Rules.FinishAcceptedAfterClose);
            if(closing&&!setup.Rules.FinishAcceptedAfterClose)
            {
                FinishShift();return true;
            }
            foreach(var task in tasks.Values.OrderBy(t=>t.Id).ToArray())
            {
                if(task.Phase==TaskPhase.Working){if(task.EndTick<=Tick)Complete(task);}
                else Move(task);
            }
            Arrivals();Dispatch();
            if(closing&&orders.All.All(o=>o.Status!=OrderStatus.Active)&&tasks.Count==0)FinishShift();
            return true;
        }
        private void FinishShift()
        {
            foreach(var task in tasks.Values.OrderBy(t=>t.Id).ToArray()){orders.Discard(task.Order.Id,task.Id);Release(task);}
            wallet.Close();Phase=ShiftPhase.Closed;TimingRevision++;Emit(SimulationEventKind.Closed,amount:wallet.FixedCosts);
        }
        private void Arrivals()
        {
            if(Tick>=setup.Rules.AcceptUntilTick)return;
            while(demandIndex<demand.Count&&demand[demandIndex].AtTick<=Tick)
            {
                var request=demand[demandIndex++];var recipe=recipes[request.RecipeId];
                var matching=request.Preference==GuestPreference.Exact?new[]{recipe}:menu.Select(id=>recipes[id]).Where(r=>UsesStove(r)==(request.Preference==GuestPreference.Hot)).OrderBy(r=>r.Id,StringComparer.Ordinal).ToArray();
                var available=matching.Where(r=>!closedRecipes.Contains(r.Id)&&FeasibleZones(r,request.ServingTargetId).Any(zone=>r.Ingredients.All(i=>stock.Available(zone,i.IngredientId)>=i.Quantity))).ToArray();
                if(available.Length==0)
                {
                    missed++;bool stopped=matching.Length>0&&matching.All(r=>closedRecipes.Contains(r.Id));
                    Emit(stopped?SimulationEventKind.StopListDeclined:SimulationEventKind.Missed,request.Id,entity:stopped?"closed-category-or-recipe":"no-available-local-dish");continue;
                }
                // Preserve the guest's nominal favourite while available. Substitution only
                // uses the chosen category, open menu, local stock and complete physical chains.
                // It does not optimize the player's queues, staff or revenue.
                recipe=available.FirstOrDefault(r=>r.Id==request.RecipeId)??available[(int)(((ulong)request.Id+setup.Seed)%(uint)available.Length)];
                var zones=FeasibleZones(recipe,request.ServingTargetId).Where(zone=>recipe.Ingredients.All(i=>stock.Available(zone,i.IngredientId)>=i.Quantity))
                    .OrderBy(zone=>orders.All.Count(o=>o.ZoneId==zone&&o.Status==OrderStatus.Active)).ThenBy(zone=>zone,StringComparer.Ordinal).ToArray();
                if(zones.Length==0){missed++;Emit(SimulationEventKind.Missed,request.Id,entity:FeasibleZones(recipe,request.ServingTargetId).Any()?"insufficient-local-stock":"no-feasible-chain");continue;}
                string selected=zones[0];var bundle=recipe.Ingredients.Select(i=>new StockItem(selected,i.IngredientId,i.Quantity)).ToArray();
                if(!stock.TryReserve(request.Id,bundle))throw new InvalidOperationException("Single-owner admission precondition changed.");
                if(!orders.Accept(request,recipe,selected,setup.Rules.PatienceTicks)){stock.Release(request.Id);throw new InvalidOperationException("Duplicate scheduled order.");}
                Emit(SimulationEventKind.Accepted,request.Id,entity:selected);
            }
        }
        // The L40 forecast is advice, not permission to stop an accepted manual order.
        // Keep completion-bound admission only in the separate hard-deadline control.
        private bool EnforceCompletionForecast=>setup.DemandVersion!=null&&setup.Rules.LateWindowTicks==0;
        private IEnumerable<Candidate> Candidates()
        {
            foreach(var chef in chefs.Values.Where(c=>c.TaskId==0).OrderBy(c=>c.Definition.Id,StringComparer.Ordinal))
                foreach(var order in orders.All.Where(o=>o.Status==OrderStatus.Active&&o.OwnerTaskId==0&&o.ZoneId==chef.Assignment.ZoneId&&IsHead(o,chef)))
                {
                    var kind=order.Stage<0?StationKind.Fridge:order.Stage==order.Recipe.Steps.Count?StationKind.Hatch:order.Recipe.Steps[order.Stage].Station;
                    var skill=order.Stage<0||order.Stage==order.Recipe.Steps.Count?ChefSkill.None:order.Recipe.Steps[order.Stage].RequiredSkill;
                    if(!CanWork(chef.Definition,skill,order.Recipe))continue;
                    foreach(var station in layout.Stations.Where(s=>s.ZoneId==order.ZoneId&&s.Kind==kind&&(kind!=StationKind.Hatch||order.ServingTargetId==null||s.Id==order.ServingTargetId)&&stations.Owner(s.Id)==0))
                    {
                        IReadOnlyList<Cell> first,second;int sourceIndex;
                        if(order.Stage<0)
                        {
                            if(!CanContinue(order.Recipe,order.ZoneId,station,0,order.ServingTargetId))continue;
                            first=KitchenNavigation.FindPath(layout,order.ZoneId,chef.Position,station.Access);second=Array.Empty<Cell>();sourceIndex=0;
                        }
                        else
                        {
                            if(order.ProductLocation!=ProductLocation.Buffer)continue;
                            var source=layout.Stations.Single(s=>s.Id==order.BufferStationId);
                            first=KitchenNavigation.FindPath(layout,order.ZoneId,chef.Position,source.Access);
                            second=KitchenNavigation.FindPath(layout,order.ZoneId,source.Access,station.Access);sourceIndex=first.Count-1;
                            if(second.Count==0||order.Stage<order.Recipe.Steps.Count&&!CanContinue(order.Recipe,order.ZoneId,station,order.Stage+1,order.ServingTargetId))continue;
                        }
                        if(first.Count==0)continue;
                        var path=first.Concat(second.Skip(1)).ToArray();
                        if(EnforceCompletionForecast&&(long)Tick+EstimatedTaskTicks(path.Length-1,order,chef,station)+(order.Stage==order.Recipe.Steps.Count?0:RemainingBound(order.Recipe,order.ZoneId,station,order.Stage+1,order.ServingTargetId,chef.Definition.Id))>Limit(order))continue;
                        yield return new Candidate {Order=order,Chef=chef,Station=station,Kind=order.Stage<0?TaskKind.Pickup:order.Stage==order.Recipe.Steps.Count?TaskKind.Serve:TaskKind.Work,Path=path,SourceIndex=sourceIndex,
                            Key=new TaskPriorityKey(false,order.DeadlineTick,order.ArrivalTick,path.Length-1,order.Id,order.Stage,station.Id,chef.Definition.Id)};
                    }
                }
        }
        private int EstimatedTaskTicks(int cells,OrderRecord order,ChefAgent chef,StationPlacement station)
        {
            int walk=checked((cells*100+(Trained?22:19))/(Trained?23:20));
            int work=order.Stage<0?setup.Rules.PickupTicks:order.Stage==order.Recipe.Steps.Count?setup.Rules.DeliveryTicks:
                OperationTiming.WorkTicks(order.Recipe.Steps[order.Stage].BaseTicks,workPolicy.DurationTenths(chef.Definition,order.Recipe.Steps[order.Stage].RequiredSkill,UsesStove(order.Recipe)),IsUpgraded(station.Kind));
            return checked(walk+work);
        }
        private readonly Dictionary<(string recipe,string zone,string source,int stage,string hatch,string chef),int> remainingBounds=new Dictionary<(string,string,string,int,string,string),int>();
        private int RemainingBound(RecipeDefinition recipe,string zone,StationPlacement source,int stage,string servingTargetId,string chefId=null)
        {
            var key=(recipe.Id,zone,source.Id,stage,servingTargetId,chefId);
            if(remainingBounds.TryGetValue(key,out var cached))return cached;
            int best=int.MaxValue/4;
            bool serve=stage==recipe.Steps.Count;
            var kind=serve?StationKind.Hatch:recipe.Steps[stage].Station;
            var skill=serve?ChefSkill.None:recipe.Steps[stage].RequiredSkill;
            var workers=chefs.Values.Where(c=>c.Assignment.ZoneId==zone&&(chefId==null||c.Definition.Id==chefId)&&CanWork(c.Definition,skill,recipe)).ToArray();
            if(workers.Length==0)return best;
            foreach(var next in layout.Stations.Where(s=>s.ZoneId==zone&&s.Kind==kind&&(!serve||servingTargetId==null||s.Id==servingTargetId)))
            {
                var path=KitchenNavigation.FindPath(layout,zone,source.Access,next.Access);if(path.Count==0)continue;
                int walk=((path.Count-1)*100+(Trained?22:19))/(Trained?23:20);
                int work=serve?setup.Rules.DeliveryTicks:workers.Min(c=>OperationTiming.WorkTicks(recipe.Steps[stage].BaseTicks,workPolicy.DurationTenths(c.Definition,skill,UsesStove(recipe)),IsUpgraded(next.Kind)));
                int remaining=serve?0:RemainingBound(recipe,zone,next,stage+1,servingTargetId,chefId);
                best=Math.Min(best,walk+work+remaining);
            }
            remainingBounds[key]=best;return best;
        }
        private void Dispatch()
        {
            // At most one newly admitted task per available chef in this dispatch pass.
            for(int count=0;count<chefs.Count;count++)
            {
                var candidate=Candidates().OrderBy(c=>c.Key).FirstOrDefault();if(candidate==null)break;
                long id=nextTaskId;
                if(!stations.TryClaim(candidate.Station.Id,id))continue;
                if(!candidate.Chef.TryClaim(id)){stations.Release(candidate.Station.Id,id);continue;}
                if(!orders.TryClaim(candidate.Order.Id,id,Tick)){candidate.Chef.Release(id);stations.Release(candidate.Station.Id,id);continue;}
                nextTaskId++;
                var task=new WorkTask {Id=id,Order=candidate.Order,Chef=candidate.Chef,Station=candidate.Station,Kind=candidate.Kind,Phase=candidate.Kind!=TaskKind.Pickup&&candidate.SourceIndex>0?TaskPhase.ToSource:TaskPhase.ToStation,AssignedTick=Tick,Path=candidate.Path,SourceIndex=candidate.SourceIndex,Motion=new RouteMotion(candidate.Path,Trained)};
                tasks.Add(id,task);Emit(SimulationEventKind.TaskAssigned,task.Order.Id,id,task.Station.Id);
                if(task.Kind!=TaskKind.Pickup&&task.SourceIndex==0)Collect(task);
                if(task.Motion.Arrived)Begin(task);
            }
        }
        private void Move(WorkTask task)
        {
            if(task.Order.Status!=OrderStatus.Active){orders.Discard(task.Order.Id,task.Id);Release(task);return;}
            task.Motion.Step();task.Chef.Move(task.Id,task.Motion.Position);
            if(task.Kind!=TaskKind.Pickup&&!task.Collected&&task.Motion.TraversedCells>=task.SourceIndex)Collect(task);
            if(task.Motion.Arrived)Begin(task);
        }
        private void Collect(WorkTask task)
        {
            if(!orders.Collect(task.Order.Id,task.Id,task.Chef.Definition.Id))throw new InvalidOperationException("Task lost its owned source product.");
            task.Collected=true;task.Phase=TaskPhase.ToStation;Emit(SimulationEventKind.ProductPickedUp,task.Order.Id,task.Id,task.Chef.Definition.Id);
        }
        private void Begin(WorkTask task)
        {
            if(task.Kind!=TaskKind.Pickup&&!task.Collected)Collect(task);
            if(!orders.BeginOperation(task.Order.Id,task.Id))return;
            int duration=task.Kind==TaskKind.Pickup?setup.Rules.PickupTicks:task.Kind==TaskKind.Serve?setup.Rules.DeliveryTicks:
                OperationTiming.WorkTicks(task.Order.Recipe.Steps[task.Order.Stage].BaseTicks,workPolicy.DurationTenths(task.Chef.Definition,task.Order.Recipe.Steps[task.Order.Stage].RequiredSkill,UsesStove(task.Order.Recipe)),IsUpgraded(task.Station.Kind));
            task.Phase=TaskPhase.Working;task.WorkStartTick=Tick;task.EndTick=checked(Tick+duration);Emit(SimulationEventKind.OperationStarted,task.Order.Id,task.Id,task.Station.Id,duration);
        }
        private bool IsUpgraded(StationKind kind)=>kind==StationKind.Prep?(Checkpoint.Upgrades&UpgradeFlags.SharpKnife)!=0:kind==StationKind.Stove?(Checkpoint.Upgrades&UpgradeFlags.PowerfulBurner)!=0:kind==StationKind.Assembly&&(Checkpoint.Upgrades&UpgradeFlags.Assembly)!=0;
        private void Complete(WorkTask task)
        {
            bool active=task.Order.Status==OrderStatus.Active;
            if(active&&task.Kind==TaskKind.Serve)
            {
                if(orders.Deliver(task.Order.Id,task.Id,Tick,setup.Rules.Payment(task.Order.Recipe.Price,task.Order.DeadlineTick,Tick))){wallet.Deliver(task.Order.Id,task.Order.Paid);Dequeue(task.Order);Emit(SimulationEventKind.Delivered,task.Order.Id,task.Id,amount:task.Order.Paid);}
            }
            else if(active&&task.Kind==TaskKind.Pickup)
            {
                if(!stock.Consume(task.Order.Id)||!orders.CompletePickup(task.Order.Id,task.Id,task.Station.Id))throw new InvalidOperationException("Raw pickup ownership mismatch.");
                Emit(SimulationEventKind.OperationFinished,task.Order.Id,task.Id,task.Station.Id);
            }
            else if(active)
            {if(!orders.CompleteWork(task.Order.Id,task.Id,task.Station.Id))throw new InvalidOperationException("Work ownership mismatch.");Emit(SimulationEventKind.OperationFinished,task.Order.Id,task.Id,task.Station.Id);}
            else orders.Discard(task.Order.Id,task.Id);
            Release(task);
        }
        private void Cancel(OrderRecord order,bool closing)
        {
            if(!orders.Lose(order.Id,Tick))return;
            Dequeue(order);stock.Release(order.Id);wallet.Lose(order.Id);Emit(SimulationEventKind.Lost,order.Id,entity:closing?"shift-closed":setup.Rules.LateWindowTicks>0?"late-window-end":"deadline",amount:2);
            if(order.OwnerTaskId!=0&&tasks.TryGetValue(order.OwnerTaskId,out var task))
            {
                if(closing||task.Phase!=TaskPhase.Working){orders.Discard(order.Id,task.Id);Release(task);}
            }
            else orders.Discard(order.Id);
        }
        private void Release(WorkTask task)
        {stations.Release(task.Station.Id,task.Id);task.Chef.Release(task.Id);orders.ReleaseClaim(task.Order.Id,task.Id);tasks.Remove(task.Id);}
        private IdleReason ExplainIdle(ChefAgent chef)
        {
            if(chef.TaskId!=0)return IdleReason.None;
            var active=orders.All.Where(o=>o.Status==OrderStatus.Active&&o.ZoneId==chef.Assignment.ZoneId&&IsHead(o,chef)).ToArray();if(active.Length==0)return IdleReason.NoAcceptedOrder;
            var compatible=active.Where(o=>o.Stage<0||o.Stage==o.Recipe.Steps.Count||CanWork(chef.Definition,o.Recipe.Steps[o.Stage].RequiredSkill,o.Recipe)).ToArray();
            if(compatible.Length==0)return IdleReason.NoCompatibleSkill;
            if(compatible.All(o=>o.OwnerTaskId!=0))return IdleReason.WaitingForProduct;
            if(EnforceCompletionForecast&&compatible.Where(o=>o.OwnerTaskId==0).All(o=>OrderWait(o)==OrderWaitReason.Deadline))return IdleReason.NoFeasibleDeadline;
            foreach(var order in compatible.Where(o=>o.OwnerTaskId==0))
            {
                var reachable=ReachableTargets(order,chef).ToArray();
                if(reachable.Length>0&&reachable.All(s=>stations.Owner(s.Id)!=0))return IdleReason.StationBusy;
            }
            return IdleReason.Unreachable;
        }
        private IEnumerable<StationPlacement> ReachableTargets(OrderRecord order,ChefAgent specificChef=null)
        {
            var kind=order.Stage<0?StationKind.Fridge:order.Stage==order.Recipe.Steps.Count?StationKind.Hatch:order.Recipe.Steps[order.Stage].Station;
            var skill=order.Stage<0||order.Stage==order.Recipe.Steps.Count?ChefSkill.None:order.Recipe.Steps[order.Stage].RequiredSkill;
            var source=order.Stage<0?null:layout.Stations.FirstOrDefault(s=>s.Id==order.BufferStationId);
            if(order.Stage>=0&&source==null)yield break;
            foreach(var target in layout.Stations.Where(s=>s.ZoneId==order.ZoneId&&s.Kind==kind&&(kind!=StationKind.Hatch||order.ServingTargetId==null||s.Id==order.ServingTargetId)))
            {
                var from=source==null?target.Access:source.Access;
                bool chefCanReach=specificChef==null?CanAnyChefReach(order.ZoneId,from,skill,order.Recipe)
                    :specificChef.Assignment.ZoneId==order.ZoneId&&CanWork(specificChef.Definition,skill,order.Recipe)&&KitchenNavigation.FindPath(layout,order.ZoneId,specificChef.Position,from).Count>0;
                if(!chefCanReach||KitchenNavigation.FindPath(layout,order.ZoneId,from,target.Access).Count==0)continue;
                int nextStage=order.Stage<0?0:order.Stage+1;
                if(order.Stage<order.Recipe.Steps.Count&&!CanContinue(order.Recipe,order.ZoneId,target,nextStage,order.ServingTargetId))continue;
                yield return target;
            }
        }
        private OrderWaitReason OrderWait(OrderRecord order)
        {
            if(order.Status!=OrderStatus.Active)return OrderWaitReason.None;
            if(order.AssignedChefId==null)return OrderWaitReason.Chef;
            if(order.OwnerTaskId!=0&&tasks.TryGetValue(order.OwnerTaskId,out var task))return task.Phase==TaskPhase.Working?OrderWaitReason.Working:OrderWaitReason.Transport;
            if(EnforceCompletionForecast)
            {
                int bound;
                if(order.Stage<0)bound=layout.Stations.Where(s=>s.ZoneId==order.ZoneId&&s.Kind==StationKind.Fridge).Select(s=>setup.Rules.PickupTicks+RemainingBound(order.Recipe,order.ZoneId,s,0,order.ServingTargetId,order.AssignedChefId)).DefaultIfEmpty(int.MaxValue/4).Min();
                else {var source=layout.Stations.FirstOrDefault(s=>s.Id==order.BufferStationId);bound=source==null?int.MaxValue/4:RemainingBound(order.Recipe,order.ZoneId,source,order.Stage,order.ServingTargetId,order.AssignedChefId);}
                if((long)Tick+bound>Limit(order))return OrderWaitReason.Deadline;
            }
            var matching=ReachableTargets(order).ToArray();if(matching.Length==0)return OrderWaitReason.Unavailable;
            return matching.All(s=>stations.Owner(s.Id)!=0)?OrderWaitReason.Station:OrderWaitReason.Chef;
        }
        private void AccumulateMetrics()
        {
            // One interval [T-1,T] per Step. Order categories are mutually exclusive;
            // staff person-ticks and per-station wall-ticks are separate units.
            foreach(var task in tasks.Values)
            {
                if(!stationCounters.TryGetValue(task.Station.Id,out var usage)){usage=new long[2];stationCounters.Add(task.Station.Id,usage);}
                usage[0]++;
                if(task.Phase==TaskPhase.Working){usage[1]++;workingPersonTicks++;}else movementPersonTicks++;
            }
            foreach(var order in orders.All.Where(o=>o.Status==OrderStatus.Active))
            {
                if(!delayCounters.TryGetValue(order.Id,out var delay)){delay=new long[4];delayCounters.Add(order.Id,delay);}
                if(order.OwnerTaskId!=0&&tasks.TryGetValue(order.OwnerTaskId,out var task)){delay[task.Phase==TaskPhase.Working?3:2]++;continue;}
                var matching=ReachableTargets(order).ToArray();
                // If chef and target station are both busy, classify station once.
                delay[matching.Length>0&&matching.All(s=>stations.Owner(s.Id)!=0)?0:1]++;
            }
        }
        public ShiftSimulation Retry(long newAttemptId)
        {
            if(disposed)throw new ObjectDisposedException(nameof(ShiftSimulation));
            if(newAttemptId<=setup.AttemptId)throw new ArgumentException("Retry requires a strictly newer attempt context.");
            var fresh=new ShiftSimulation(new ShiftSetup(newAttemptId,layout,menu,crew,Checkpoint,setup.IsExplicitDemand?setup.Demand:null,setup.Seed,setup.CompletedShifts,setup.Rules,setup.Recipes,setup.CatalogVersion,setup.Goal,setup.GeneratedDemandCount,setup.DemandVersion),workPolicy);
            fresh.cart=cart.ToArray();Dispose();return fresh;
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;TimingRevision++;
            foreach(var task in tasks.Values.ToArray()){orders.Discard(task.Order.Id,task.Id);Release(task);}
            foreach(var order in orders.All)stock.Release(order.Id);
        }
    }
}
