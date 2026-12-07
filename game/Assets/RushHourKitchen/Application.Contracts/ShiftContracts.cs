using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Staff.Contracts;
using RHK.Orders.Contracts;
using RHK.Economy.Contracts;
using RHK.Campaign.Contracts;

namespace RHK.Application.Contracts
{
    public sealed class SimulationRules
    {
        #if RHK_LINEAR_PAYMENT
        public const int DefaultLateWindowTicks=400;
#else
        public const int DefaultLateWindowTicks=0;
#endif
        public int LateWindowTicks { get; }
        public int LateGoalPercent { get; }
        public int Payment(int price,int deadline,int atTick)
        {
            if(price<0)throw new ArgumentOutOfRangeException(nameof(price));
            long late=Math.Max(0L,(long)atTick-deadline);
            if(late==0)return price;
            if(LateWindowTicks==0)return 0;
            long numerator=(long)price*(LateWindowTicks-2*Math.Min(late,LateWindowTicks));
            long value=numerator/LateWindowTicks;if(numerator<0&&numerator%LateWindowTicks!=0)value--;
            return checked((int)value);
        }
        public bool FinishAcceptedAfterClose { get; }
        public int TerminationTick(int deadline)=>(int)Math.Min((long)deadline+LateWindowTicks,FinishAcceptedAfterClose?int.MaxValue:CloseTick);
        public int CloseTick { get; }
        public int AcceptUntilTick { get; }
        public int PatienceTicks { get; }
        public int PickupTicks { get; }
        public int DeliveryTicks { get; }
        public int BufferPickupTicks => 0;
        public SimulationRules(int closeTick=2400,int acceptUntilTick=2100,int patienceTicks=650,int pickupTicks=10,int deliveryTicks=5,int lateWindowTicks=DefaultLateWindowTicks,int lateGoalPercent=0,bool finishAcceptedAfterClose=false)
        {
            if(lateWindowTicks<0||lateGoalPercent<0||lateGoalPercent>100)throw new ArgumentException("Invalid payment rules.");
            LateWindowTicks=lateWindowTicks;LateGoalPercent=lateGoalPercent;FinishAcceptedAfterClose=finishAcceptedAfterClose;
            if(closeTick<=0||acceptUntilTick<0||acceptUntilTick>closeTick||patienceTicks<=0||pickupTicks<=0||deliveryTicks<=0)throw new ArgumentException("Invalid simulation rules.");
            CloseTick=closeTick;AcceptUntilTick=acceptUntilTick;PatienceTicks=patienceTicks;PickupTicks=pickupTicks;DeliveryTicks=deliveryTicks;
        }
        public string Signature => $"100:{CloseTick}:{AcceptUntilTick}:{PatienceTicks}:{PickupTicks}:{DeliveryTicks}:0:manual-whole-order-v1:{LateWindowTicks}:floor:symmetric-net-v2:{LateGoalPercent}:after-close:{FinishAcceptedAfterClose}";
    }
    public sealed class ShiftSetup
    {
        public long AttemptId { get; }
        public string CatalogVersion { get; }
        public string DemandVersion { get; }
        public uint Seed { get; }
        public int CompletedShifts { get; }
        public KitchenLayout Layout { get; }
        public IReadOnlyList<string> Menu { get; }
        public IReadOnlyList<ChefAssignment> Crew { get; }
        public AttemptCheckpoint Checkpoint { get; }
        public IReadOnlyList<DemandRequest> Demand { get; }
        public SimulationRules Rules { get; }
        public IReadOnlyList<RecipeDefinition> Recipes { get; }
        public int Goal { get; }
        public bool IsExplicitDemand { get; }
        public int GeneratedDemandCount { get; }
        public ShiftSetup(long attemptId,KitchenLayout layout,IEnumerable<string> menu,IEnumerable<ChefAssignment> crew,AttemptCheckpoint checkpoint,
            IEnumerable<DemandRequest> demand,uint seed=1,int completedShifts=0,SimulationRules rules=null,IEnumerable<RecipeDefinition> recipes=null,string catalogVersion="gdd-0.14-v1",int goal=6,int generatedDemandCount=10,string demandVersion=null)
        {
            if(attemptId<=0||completedShifts<0||string.IsNullOrWhiteSpace(catalogVersion)||goal<0||generatedDemandCount<0)throw new ArgumentException("Invalid attempt context.");
            AttemptId=attemptId;CatalogVersion=catalogVersion;DemandVersion=demandVersion;Seed=seed;CompletedShifts=completedShifts;Goal=goal;Layout=layout??throw new ArgumentNullException(nameof(layout));
            Menu=Array.AsReadOnly(menu.ToArray());Crew=Array.AsReadOnly(crew.ToArray());Checkpoint=checkpoint??throw new ArgumentNullException(nameof(checkpoint));
            IsExplicitDemand=demand!=null;GeneratedDemandCount=generatedDemandCount;
            Demand=Array.AsReadOnly((demand??Array.Empty<DemandRequest>()).OrderBy(d=>d.AtTick).ThenBy(d=>d.Id).ToArray());
            if(Demand.Select(d=>d.Id).Distinct().Count()!=Demand.Count)throw new ArgumentException("Duplicate demand id.");
            Recipes=recipes==null?null:Array.AsReadOnly(recipes.ToArray());Rules=rules??new SimulationRules();
        }
    }
    public enum ShiftPhase { Preparation, Running, Closed }
    public enum ShiftCommandKind { SetMenu,SetCrew,PlaceStation,ConfirmPurchase,EditCart,Start,TogglePriority,SetRecipeClosed,SetPause,Resume,ReplaceLayout,AssignOrder,ReturnOrder,ReorderOrder }
    public enum FailureCode { None,InvalidPhase,InvalidMenu,LockedRecipe,InvalidCrew,MissingSkill,InvalidPlacement,Unreachable,WrongZone,InsufficientStock,InsufficientMoney,UnknownId,TerminalOrder,StaleContext,SequenceConflict,InvalidData,Disposed }
    public sealed class ShiftCommand
    {
        public long AttemptId { get; }
        public long Sequence { get; }
        public ShiftCommandKind Kind { get; }
        public string ChefId { get; }
        public int QueueIndex { get; }
        public string TargetId { get; }
        public bool Flag { get; }
        public PauseReason Pause { get; }
        public IReadOnlyList<string> Menu { get; }
        public IReadOnlyList<ChefAssignment> Crew { get; }
        public StationPlacement Station { get; }
        public IReadOnlyList<StockItem> Cart { get; }
        public IReadOnlyList<StationPlacement> Layout { get; }
        public ShiftCommand(long attemptId,long sequence,ShiftCommandKind kind,string targetId=null,bool flag=false,PauseReason pause=PauseReason.None,
            IEnumerable<string> menu=null,IEnumerable<ChefAssignment> crew=null,StationPlacement station=null,IEnumerable<StockItem> cart=null,IEnumerable<StationPlacement> layout=null,string chefId=null,int queueIndex=int.MaxValue)
        {
            ChefId=chefId;QueueIndex=queueIndex;AttemptId=attemptId;Sequence=sequence;Kind=kind;TargetId=targetId;Flag=flag;Pause=pause;Station=station;
            Menu=Array.AsReadOnly((menu??Array.Empty<string>()).ToArray());Crew=Array.AsReadOnly((crew??Array.Empty<ChefAssignment>()).ToArray());Cart=Array.AsReadOnly((cart??Array.Empty<StockItem>()).ToArray());
            Layout=Array.AsReadOnly((layout??Array.Empty<StationPlacement>()).ToArray());
        }
        public string Signature => Kind+"|"+ChefId+"|"+QueueIndex+"|"+TargetId+"|"+Flag+"|"+Pause+"|"+string.Join(",",Menu)+"|"+string.Join(";",Crew.Select(c=>c==null?"<null>":c.ChefId+":"+c.ZoneId+":"+c.Spawn))+"|"+(Station==null?"":Station.Id+":"+Station.ZoneId+":"+Station.Kind+":"+Station.Anchor+":"+Station.Rotation)+"|"+string.Join(";",Cart.Select(i=>i.ZoneId+":"+i.IngredientId+":"+i.Quantity))+"|"+string.Join(";",Layout.Select(s=>s==null?"<null>":s.Id+":"+s.ZoneId+":"+s.Kind+":"+s.Anchor+":"+s.Rotation));
    }
    public sealed class CommandResult
    {
        public bool Succeeded => Failure==FailureCode.None;
        public FailureCode Failure { get; }
        public string Detail { get; }
        public CommandResult(FailureCode failure,string detail=null) { Failure=failure;Detail=detail; }
    }
    public sealed class RecordedShiftCommand
    {
        public int Tick { get; }
        public ShiftCommand Command { get; }
        public CommandResult Result { get; }
        public RecordedShiftCommand(int tick,ShiftCommand command,CommandResult result) { Tick=tick;Command=command;Result=result; }
    }
    public sealed class PreparationIssue
    {
        public FailureCode Failure { get; }
        public string EntityId { get; }
        public bool BlocksStart { get; }
        public PreparationIssue(FailureCode failure,string entityId,bool blocksStart) { Failure=failure;EntityId=entityId;BlocksStart=blocksStart; }
    }
    public enum TaskPhase { ToSource,ToStation,Working }
    public enum TaskKind { Pickup,Work,Serve }
    public enum IdleReason { None,NoAcceptedOrder,NoCompatibleSkill,WaitingForProduct,StationBusy,Unreachable,NoFeasibleDeadline }
    public sealed class TaskSnapshot
    {
        public long Id { get; }
        public long OrderId { get; }
        public string ChefId { get; }
        public string StationId { get; }
        public TaskKind Kind { get; }
        public TaskPhase Phase { get; }
        public int StartTick { get; }
        public int EndTick { get; }
        public int ProgressUnits { get; }
        public int SourcePathIndex { get; }
        public IReadOnlyList<Cell> Path { get; }
        public TaskSnapshot(long id,long order,string chef,string station,TaskKind kind,TaskPhase phase,int start,int end,int progress,int sourceIndex,IEnumerable<Cell> path)
        { Id=id;OrderId=order;ChefId=chef;StationId=station;Kind=kind;Phase=phase;StartTick=start;EndTick=end;ProgressUnits=progress;SourcePathIndex=sourceIndex;Path=Array.AsReadOnly(path.ToArray()); }
    }
    public sealed class ChefSnapshot
    {
        public string Id { get; }
        public string ZoneId { get; }
        public Cell Position { get; }
        public long TaskId { get; }
        public IdleReason IdleReason { get; }
        public ChefSnapshot(string id,string zone,Cell position,long task,IdleReason idle) { Id=id;ZoneId=zone;Position=position;TaskId=task;IdleReason=idle; }
    }
    public enum OrderWaitReason { None,Working,Transport,Chef,Station,Unavailable,Deadline }
    public sealed class OrderSnapshot
    {
        public string AssignedChefId { get; }
        public int QueueIndex { get; }
        public int StartedTick { get; }
        public int Paid { get; }
        public GuestPreference Preference {get;}
        public int FullPrice { get; }
        public int TerminationTick { get; }
        public bool GoalEligible { get; }
        public long Id { get; }
        public string RecipeId { get; }
        public string ZoneId { get; }
        public int ArrivalTick { get; }
        public int DeadlineTick { get; }
        public int CompletedTick { get; }
        public int Stage { get; }
        public OrderStatus Status { get; }
        public string ServingTargetId {get;}
        public OrderWaitReason WaitReason {get;}
        public OrderSnapshot(long id,string recipe,string zone,int arrival,int deadline,int completed,int stage,OrderStatus status,string servingTargetId=null,OrderWaitReason waitReason=OrderWaitReason.None,string assignedChefId=null,int queueIndex=-1,int startedTick=-1,int paid=0,int fullPrice=0,int terminationTick=0,bool goalEligible=true,GuestPreference preference=GuestPreference.Exact)
        { Preference=preference;AssignedChefId=assignedChefId;QueueIndex=queueIndex;StartedTick=startedTick;Paid=paid;FullPrice=fullPrice;TerminationTick=terminationTick;GoalEligible=goalEligible;Id=id;RecipeId=recipe;ZoneId=zone;ArrivalTick=arrival;DeadlineTick=deadline;CompletedTick=completed;Stage=stage;Status=status;ServingTargetId=servingTargetId;WaitReason=waitReason; }
    }
    public sealed class ProductSnapshot
    {
        public long OrderId { get; }
        public ProductLocation Location { get; }
        public string StationId { get; }
        public string ChefId { get; }
        public long OwnerTaskId { get; }
        public ProductSnapshot(long order,ProductLocation location,string station,string chef,long owner) { OrderId=order;Location=location;StationId=station;ChefId=chef;OwnerTaskId=owner; }
    }
    public enum SimulationEventKind { Started,Accepted,Missed,TaskAssigned,ProductPickedUp,OperationStarted,OperationFinished,Delivered,Lost,Closed,Purchase,Refund,Priority,RecipeClosed,PauseChanged,StopListDeclined,OrderAssigned,OrderReturned,OrderReordered }
    public sealed class SimulationEvent
    {
        public long Sequence { get; }
        public int Tick { get; }
        public SimulationEventKind Kind { get; }
        public long OrderId { get; }
        public long TaskId { get; }
        public string EntityId { get; }
        public int Amount { get; }
        public SimulationEvent(long sequence,int tick,SimulationEventKind kind,long order=0,long task=0,string entity=null,int amount=0)
        { Sequence=sequence;Tick=tick;Kind=kind;OrderId=order;TaskId=task;EntityId=entity;Amount=amount; }
    }
    public sealed class ShiftSnapshot
    {
        public int CloseTick { get; }
        public long AttemptId { get; }
        public string Version { get; }
        public int Tick { get; }
        public ShiftPhase Phase { get; }
        public PauseReason PauseReasons { get; }
        public int Money { get; }
        public int Revenue { get; }
        public int PurchaseCost { get; }
        public int FixedCosts { get; }
        public int Fines { get; }
        public int Missed { get; }
        public int StopListDeclined=>Events.Count(e=>e.Kind==SimulationEventKind.StopListDeclined||e.Kind==SimulationEventKind.Missed&&e.EntityId=="closed-recipe");
        public int OtherMissed=>Missed-StopListDeclined;
        public string DemandVersion {get;}
        public int PotentialDemand { get; }
        public long PriorityOrderId { get; }
        public IReadOnlyList<OrderSnapshot> Orders { get; }
        public IReadOnlyList<ProductSnapshot> Products { get; }
        public IReadOnlyList<ChefSnapshot> Chefs { get; }
        public IReadOnlyList<TaskSnapshot> Tasks { get; }
        public IReadOnlyList<StockBalance> Stock { get; }
        public IReadOnlyList<StationPlacement> Stations { get; }
        public IReadOnlyList<SimulationEvent> Events { get; }
        public bool IsFinishingAfterClose=>Phase==ShiftPhase.Running&&Tick>=CloseTick;
        public int AfterHoursDelivered=>Orders.Count(o=>o.Status==OrderStatus.Delivered&&o.CompletedTick>CloseTick);
        public int Delivered => Orders.Count(o=>o.Status==OrderStatus.Delivered&&o.CompletedTick<=CloseTick);
        public int OnTimeDelivered => Orders.Count(o=>o.Status==OrderStatus.Delivered&&o.CompletedTick<=CloseTick&&o.CompletedTick<=o.DeadlineTick);
        public int LateDelivered => Delivered-OnTimeDelivered;
        public int GoalDelivered => Orders.Count(o=>o.Status==OrderStatus.Delivered&&o.CompletedTick<=CloseTick&&o.GoalEligible);
        public int LateDiscount => Orders.Where(o=>o.Status==OrderStatus.Delivered).Sum(o=>o.FullPrice-Math.Max(0,o.Paid));
        public int LateFines=>Orders.Where(o=>o.Status==OrderStatus.Delivered).Sum(o=>Math.Max(0,-o.Paid));
        public int Lost => Orders.Count(o=>o.Status==OrderStatus.Lost);
        public bool GoalReached { get; }
        public int Stars { get; }
        public int Goal { get; }
        public IReadOnlyList<string> Menu { get; }
        public IReadOnlyList<string> ClosedRecipes { get; }
        public IReadOnlyList<ChefAssignment> CrewAssignments { get; }
        public UpgradeFlags Upgrades { get; }
        public uint Seed { get; }
        public IReadOnlyList<OrderDelaySnapshot> OrderDelays { get; }
        public IReadOnlyList<StationUsageSnapshot> StationUsage { get; }
        public long MovementPersonTicks { get; }
        public long WorkingPersonTicks { get; }
        public ShiftSnapshot(long attempt,string version,int tick,ShiftPhase phase,PauseReason pause,int money,int revenue,int purchase,int fixedCosts,int fines,int missed,int potential,long priority,
            IEnumerable<OrderSnapshot> orders,IEnumerable<ProductSnapshot> products,IEnumerable<ChefSnapshot> chefs,IEnumerable<TaskSnapshot> tasks,IEnumerable<StockBalance> stock,IEnumerable<StationPlacement> stations,IEnumerable<SimulationEvent> events,int goal,
            IEnumerable<string> menu=null,IEnumerable<string> closedRecipes=null,IEnumerable<ChefAssignment> crew=null,UpgradeFlags upgrades=UpgradeFlags.None,uint seed=1,
            IEnumerable<OrderDelaySnapshot> orderDelays=null,IEnumerable<StationUsageSnapshot> stationUsage=null,long movementPersonTicks=0,long workingPersonTicks=0,string demandVersion=null,int closeTick=2400)
        {
            if(closeTick<=0)throw new ArgumentOutOfRangeException(nameof(closeTick));
            CloseTick=closeTick;
            DemandVersion=demandVersion;AttemptId=attempt;Version=version;Tick=tick;Phase=phase;PauseReasons=pause;Money=money;Revenue=revenue;PurchaseCost=purchase;FixedCosts=fixedCosts;Fines=fines;Missed=missed;PotentialDemand=potential;PriorityOrderId=priority;
            Orders=Array.AsReadOnly(orders.OrderBy(o=>o.Id).ToArray());Products=Array.AsReadOnly(products.OrderBy(p=>p.OrderId).ToArray());Chefs=Array.AsReadOnly(chefs.OrderBy(c=>c.Id,StringComparer.Ordinal).ToArray());Tasks=Array.AsReadOnly(tasks.OrderBy(t=>t.Id).ToArray());Stock=Array.AsReadOnly(stock.ToArray());Stations=Array.AsReadOnly(stations.ToArray());Events=Array.AsReadOnly(events.ToArray());
            Menu=Array.AsReadOnly((menu??Array.Empty<string>()).OrderBy(s=>s,StringComparer.Ordinal).ToArray());ClosedRecipes=Array.AsReadOnly((closedRecipes??Array.Empty<string>()).OrderBy(s=>s,StringComparer.Ordinal).ToArray());CrewAssignments=Array.AsReadOnly((crew??Array.Empty<ChefAssignment>()).OrderBy(c=>c.ChefId,StringComparer.Ordinal).ToArray());Upgrades=upgrades;Seed=seed;
            OrderDelays=Array.AsReadOnly((orderDelays??Array.Empty<OrderDelaySnapshot>()).OrderBy(o=>o.OrderId).ToArray());StationUsage=Array.AsReadOnly((stationUsage??Array.Empty<StationUsageSnapshot>()).OrderBy(s=>s.StationId,StringComparer.Ordinal).ToArray());MovementPersonTicks=movementPersonTicks;WorkingPersonTicks=workingPersonTicks;
            Goal=goal;GoalReached=phase==ShiftPhase.Closed&&GoalDelivered>=goal&&money>=0;
            Stars=phase!=ShiftPhase.Closed?0:(GoalReached?1:0)+(potential>0&&(long)GoalDelivered*5>=(long)potential*4?1:0)+(Delivered>0&&Orders.Where(o=>o.Status==OrderStatus.Delivered&&o.CompletedTick<=CloseTick).Sum(o=>(long)o.CompletedTick-o.ArrivalTick)<=Delivered*400L?1:0);
        }
        public string ToCanonicalString()
        {
            var b=new StringBuilder();b.Append(AttemptId).Append('|').Append(Version).Append('|').Append(Tick).Append('|').Append(Phase).Append('|').Append(PauseReasons).Append('|').Append(Money).Append('|').Append(Revenue).Append('|').Append(PurchaseCost).Append('|').Append(FixedCosts).Append('|').Append(Fines).Append('|').Append(Missed).Append('|').Append(PotentialDemand).Append('|').Append(PriorityOrderId);
            foreach(var o in Orders){b.Append("\nQ:").Append(o.AssignedChefId).Append(':').Append(o.QueueIndex).Append(':').Append(o.StartedTick).Append(':').Append(o.Paid).Append(':').Append(o.GoalEligible).Append(":Guest:").Append(o.Preference);b.Append("\nO:").Append(o.Id).Append(':').Append(o.RecipeId).Append(':').Append(o.ZoneId).Append(':').Append(o.ArrivalTick).Append(':').Append(o.DeadlineTick).Append(':').Append(o.CompletedTick).Append(':').Append(o.Stage).Append(':').Append(o.Status);if(o.ServingTargetId!=null)b.Append(":Target:").Append(o.ServingTargetId);}
            foreach(var p in Products)b.Append("\nP:").Append(p.OrderId).Append(':').Append(p.Location).Append(':').Append(p.StationId).Append(':').Append(p.ChefId).Append(':').Append(p.OwnerTaskId);
            foreach(var c in Chefs)b.Append("\nC:").Append(c.Id).Append(':').Append(c.ZoneId).Append(':').Append(c.Position).Append(':').Append(c.TaskId).Append(':').Append(c.IdleReason);
            foreach(var t in Tasks)b.Append("\nT:").Append(t.Id).Append(':').Append(t.OrderId).Append(':').Append(t.ChefId).Append(':').Append(t.StationId).Append(':').Append(t.Kind).Append(':').Append(t.Phase).Append(':').Append(t.StartTick).Append(':').Append(t.EndTick).Append(':').Append(t.ProgressUnits).Append(':').Append(t.SourcePathIndex).Append(':').Append(string.Join(";",t.Path));
            foreach(var s in Stock)b.Append("\nS:").Append(s.ZoneId).Append(':').Append(s.IngredientId).Append(':').Append(s.Available).Append(':').Append(s.Reserved).Append(':').Append(s.Consumed);
            b.Append("\nMenu:").Append(string.Join(",",Menu)).Append("\nClosed:").Append(string.Join(",",ClosedRecipes)).Append("\nUpgrades:").Append(Upgrades).Append("\nSeed:").Append(Seed);
            foreach(var c in CrewAssignments)b.Append("\nAssignment:").Append(c.ChefId).Append(':').Append(c.ZoneId).Append(':').Append(c.Spawn);
            foreach(var s in Stations)b.Append("\nStation:").Append(s.Id).Append(':').Append(s.ZoneId).Append(':').Append(s.Kind).Append(':').Append(s.Anchor).Append(':').Append(s.Rotation);
            b.Append("\nPersonTicks:").Append(MovementPersonTicks).Append(':').Append(WorkingPersonTicks);
            foreach(var d in OrderDelays)b.Append("\nDelay:").Append(d.OrderId).Append(':').Append(d.WaitingStationTicks).Append(':').Append(d.WaitingChefTicks).Append(':').Append(d.TransportTicks).Append(':').Append(d.WorkingTicks);
            foreach(var s in StationUsage)b.Append("\nUsage:").Append(s.StationId).Append(':').Append(s.ReservationTicks).Append(':').Append(s.WorkTicks);
            foreach(var e in Events)b.Append("\nE:").Append(e.Sequence).Append(':').Append(e.Tick).Append(':').Append(e.Kind).Append(':').Append(e.OrderId).Append(':').Append(e.TaskId).Append(':').Append(e.EntityId).Append(':').Append(e.Amount);
            return b.ToString();
        }
    }
}
