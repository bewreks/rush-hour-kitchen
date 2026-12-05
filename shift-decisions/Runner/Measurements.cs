using RHK.Application;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Staff;

namespace RHK.ShiftDecisions;

public sealed class ChefMeasurement
{
    public string id,role;
    public int observedTicks,walkingTicks,idleTicks;
    public Dictionary<string,int> workTicks=new(StringComparer.Ordinal),completedOperations=new(StringComparer.Ordinal),idleReasonTicks=new(StringComparer.Ordinal);
}
public sealed class StationMeasurement
{
    public string id,kind;
    public long reservationTicks,workTicks,readyBacklogSum;
    public int maxReadyBacklog,observedTicks;
    public double? utilization=>observedTicks==0?null:(double)workTicks/observedTicks;
    public double? meanSharedTypeBacklog=>observedTicks==0?null:(double)readyBacklogSum/observedTicks;
}
public sealed class QueuePoint {public int tick,active,unclaimed;public int? deadlineDoomed;}
public sealed class RunResult
{
    public string inputId,inputHash,scenario,kind,room,layout,assignment,pair,pairRoles,profile,profileVersion,configHash,status,failure;
    public uint seed;
    public int shift,initialMoney,goal,stopListDeclined,otherMissed;
    public int? delivered,lost,missed,accepted,notDeliveredAccepted,potentialDemand,revenue,purchaseCost,fixedCosts,fines,money,consumedIngredientCost,durationTicks;
    public bool? goalReached;
    public double? meanDeliveredSeconds,p95DeliveredSeconds,notDeliveredAcceptedFraction,unfulfilledDemandFraction;
    public ChefMeasurement[] chefs;
    public StationMeasurement[] stations;
    public string finalStateHash,eventHash,commandsHash;
    public int[] deliveredLatencyTicks;
    public QueuePoint[] queue;
    public bool zoneViolation;
}
public sealed class Observation
{
    public readonly List<QueuePoint> Queue=new();
    private readonly Dictionary<string,ChefMeasurement> chefs;
    private readonly Dictionary<string,StationMeasurement> stations;
    private readonly Dictionary<long,TaskSnapshot> taskHistory=new();
    private readonly Dictionary<string,StationPlacement> placement;
    private readonly Dictionary<long,OrderSnapshot> orders=new();
    private long eventSequence;
    private readonly KitchenLayout room;
    public bool ZoneViolation {get;private set;}
    public Observation(ShiftSnapshot start,KitchenLayout room)
    {
        this.room=room;
        chefs=start.CrewAssignments.ToDictionary(c=>c.ChefId,c=>new ChefMeasurement{id=c.ChefId,role=Role(c.ChefId)},StringComparer.Ordinal);
        placement=start.Stations.ToDictionary(s=>s.Id,StringComparer.Ordinal);
        stations=start.Stations.ToDictionary(s=>s.Id,s=>new StationMeasurement{id=s.Id,kind=s.Kind.ToString()},StringComparer.Ordinal);
        ProcessEvents(start);
    }
    public void Interval(ShiftSnapshot snapshot)
    {
        if(snapshot.Tick%50==0){var active=snapshot.Orders.Where(o=>o.Status==OrderStatus.Active).ToArray();Queue.Add(new QueuePoint{tick=snapshot.Tick,active=active.Length,unclaimed=active.Count(o=>!snapshot.Tasks.Any(t=>t.OrderId==o.Id)),
#if BASELINE
            deadlineDoomed=null
#else
            deadlineDoomed=active.Count(o=>o.WaitReason==OrderWaitReason.Deadline)
#endif
        });}

        foreach(var chef in snapshot.Chefs)
        {
            var data=chefs[chef.Id];data.observedTicks++;
            var task=snapshot.Tasks.SingleOrDefault(t=>t.Id==chef.TaskId);
            if(task==null){data.idleTicks++;Increment(data.idleReasonTicks,chef.IdleReason.ToString());}
            else if(task.Phase!=TaskPhase.Working)data.walkingTicks++;
            else Increment(data.workTicks,Operation(task));
            var assignment=snapshot.CrewAssignments.Single(c=>c.ChefId==chef.Id);
            if(assignment.ZoneId!=chef.ZoneId||!room.Zones.Single(z=>z.Id==assignment.ZoneId).Contains(chef.Position))ZoneViolation=true;
        }
        var waiting=snapshot.Orders.Where(o=>o.Status==OrderStatus.Active&&!snapshot.Tasks.Any(t=>t.OrderId==o.Id)).ToArray();
        foreach(var station in snapshot.Stations)
        {
            var data=stations[station.Id];data.observedTicks++;
            int backlog=waiting.Count(o=>o.ZoneId==station.ZoneId&&CurrentKind(o)==station.Kind&&(station.Kind!=StationKind.Hatch||o.ServingTargetId==null||o.ServingTargetId==station.Id));
            data.readyBacklogSum+=backlog;data.maxReadyBacklog=Math.Max(data.maxReadyBacklog,backlog);
        }
        foreach(var task in snapshot.Tasks)
        {
            taskHistory[task.Id]=task;var data=stations[task.StationId];data.reservationTicks++;
            if(task.Phase==TaskPhase.Working)data.workTicks++;
            var chef=snapshot.CrewAssignments.Single(c=>c.ChefId==task.ChefId);
            if(chef.ZoneId!=placement[task.StationId].ZoneId)ZoneViolation=true;
        }
        ProcessEvents(snapshot);
    }
    private void ProcessEvents(ShiftSnapshot snapshot)
    {
        foreach(var order in snapshot.Orders)orders[order.Id]=order;
        foreach(var task in snapshot.Tasks)taskHistory[task.Id]=task;
        foreach(var e in snapshot.Events.Where(e=>e.Sequence>eventSequence))
        {
            if(e.Kind==SimulationEventKind.OperationFinished&&taskHistory.TryGetValue(e.TaskId,out var task))Increment(chefs[task.ChefId].completedOperations,Operation(task));
            if(e.Kind==SimulationEventKind.Delivered&&taskHistory.TryGetValue(e.TaskId,out var delivery))Increment(chefs[delivery.ChefId].completedOperations,"serve");
            eventSequence=e.Sequence;
        }
    }
    public void Finish(ShiftSnapshot final)
    {
        ProcessEvents(final);
        long work=chefs.Values.Sum(c=>c.workTicks.Values.Sum());long walking=chefs.Values.Sum(c=>c.walkingTicks);
        if(work!=final.WorkingPersonTicks||walking!=final.MovementPersonTicks)throw new InvalidOperationException("Independent staff counters disagree with kernel metrics.");
        foreach(var c in chefs.Values)if(c.observedTicks!=final.Tick||c.workTicks.Values.Sum()+c.walkingTicks+c.idleTicks!=final.Tick)throw new InvalidOperationException("Staff time denominator does not reconcile.");
        foreach(var s in final.StationUsage)if(stations[s.StationId].workTicks!=s.WorkTicks||stations[s.StationId].reservationTicks!=s.ReservationTicks)throw new InvalidOperationException("Station metrics do not reconcile.");
    }
    public ChefMeasurement[] Chefs=>chefs.Values.OrderBy(x=>x.id,StringComparer.Ordinal).ToArray();
    public StationMeasurement[] Stations=>stations.Values.OrderBy(x=>x.id,StringComparer.Ordinal).ToArray();
    public static string Role(string id)
    {var c=StaffRoster.All.Single(c=>c.Id==id);return c.IsUniversal?"universal":c.Skills==RHK.Staff.Contracts.ChefSkill.Stove?"hot":"cold";}
    private string Operation(TaskSnapshot task)=>task.Kind==TaskKind.Pickup?"pickup":task.Kind==TaskKind.Serve?"serve":placement[task.StationId].Kind.ToString().ToLowerInvariant();
    private static StationKind CurrentKind(OrderSnapshot order)
    {
        if(order.Stage<0)return StationKind.Fridge;var recipe=PlanningRecipes.All.Single(r=>r.Id==order.RecipeId);
        return order.Stage>=recipe.Steps.Count?StationKind.Hatch:recipe.Steps[order.Stage].Station;
    }
    private static void Increment(Dictionary<string,int> values,string key)=>values[key]=values.GetValueOrDefault(key)+1;
}
public static class Measurements
{
    public static RunResult Independent(InputCase input,string profile,string version,string hash,Func<ShiftSetup,ShiftSimulation> factory,string traceDirectory=null,Action<ShiftSimulation,InputCase> tactic=null)
    {
        var r=Header(input,profile,version,hash);
        using var sim=factory(input.Setup());
        var purchase=sim.Execute(new ShiftCommand(1,1,ShiftCommandKind.ConfirmPurchase,cart:input.cart.Select(s=>new StockItem(s.zone,s.ingredient,s.quantity))));
        if(!purchase.Succeeded){r.status="INVALID_START";r.failure="ConfirmPurchase: "+purchase.Failure+" "+purchase.Detail;InvalidState(r,sim);return r;}
        var issues=sim.ValidatePreparation();var started=sim.Execute(new ShiftCommand(1,2,ShiftCommandKind.Start));
        if(!started.Succeeded)
        {
            r.status="INVALID_START";r.failure=started.Failure+" "+started.Detail+"; "+string.Join("; ",issues.Where(i=>i.BlocksStart).Select(i=>i.Failure+":"+i.EntityId));
            InvalidState(r,sim);
            return r;
        }
        var observation=new Observation(sim.Snapshot,input.Layout());
        while(sim.CanAdvance){tactic?.Invoke(sim,input);observation.Interval(sim.Snapshot);if(!sim.Step())throw new InvalidOperationException("Active simulation failed to step.");}
        var final=sim.Snapshot;Fill(r,final,sim.Report,observation);
        r.commandsHash=DataJson.Hash(DataJson.Write(sim.ReplayTrace));
        if(traceDirectory!=null)
        {
            Directory.CreateDirectory(traceDirectory);
            File.WriteAllText(Path.Combine(traceDirectory,input.id+"-"+profile+".json"),DataJson.Write(new{profile,profileVersion=version,configurationHash=hash,r.inputHash,commands=sim.ReplayTrace,finalStateHash=r.finalStateHash,events=final.Events}));
        }
        return r;
    }
    private static void InvalidState(RunResult r,ShiftSimulation sim)
    {r.finalStateHash=DataJson.Hash(sim.Snapshot.ToCanonicalString());r.eventHash=DataJson.Hash(DataJson.Write(sim.Snapshot.Events));r.commandsHash=DataJson.Hash(DataJson.Write(sim.ReplayTrace));}
    public static RunResult Header(InputCase input,string profile,string version,string hash)=>new()
    {
        inputId=input.id,inputHash=input.Fingerprint(),scenario=input.scenario,kind=input.kind,room=input.room,layout=input.layout,assignment=input.assignment,
        pair=string.Join("+",input.crew.Select(c=>c.id).OrderBy(x=>x,StringComparer.Ordinal)),pairRoles=string.Join("+",input.crew.Select(c=>Observation.Role(c.id)).OrderBy(x=>x,StringComparer.Ordinal)),
        profile=profile,profileVersion=version,configHash=hash,seed=input.seed,shift=input.shift,initialMoney=input.money,goal=input.goal
    };
    public static void Fill(RunResult r,ShiftSnapshot final,ShiftReport report,Observation observation)
    {
        observation.Finish(final);if(final.Phase!=ShiftPhase.Closed)throw new InvalidOperationException("Incomplete run.");
        r.stopListDeclined=final.Events.Count(e=>e.Kind.ToString()=="StopListDeclined"||e.Kind.ToString()=="Missed"&&e.EntityId=="closed-recipe");r.otherMissed=final.Missed-r.stopListDeclined;
        r.status="COMPLETE";r.delivered=final.Delivered;r.lost=final.Lost;r.missed=final.Missed;r.accepted=final.Orders.Count;r.notDeliveredAccepted=final.Orders.Count(o=>o.Status!=OrderStatus.Delivered);r.potentialDemand=final.PotentialDemand;
        r.revenue=final.Revenue;r.purchaseCost=final.PurchaseCost;r.fixedCosts=final.FixedCosts;r.fines=final.Fines;r.money=final.Money;r.consumedIngredientCost=report.ConsumedIngredientCost;r.durationTicks=final.Tick;r.goalReached=final.GoalReached;
        var latency=final.Orders.Where(o=>o.Status==OrderStatus.Delivered).Select(o=>(o.CompletedTick-o.ArrivalTick)/10d).OrderBy(x=>x).ToArray();
        r.deliveredLatencyTicks=final.Orders.Where(o=>o.Status==OrderStatus.Delivered).Select(o=>o.CompletedTick-o.ArrivalTick).OrderBy(x=>x).ToArray();
        r.meanDeliveredSeconds=latency.Length==0?null:latency.Average();r.p95DeliveredSeconds=latency.Length==0?null:latency[(int)Math.Ceiling(latency.Length*.95)-1];
        r.notDeliveredAcceptedFraction=r.accepted==0?null:(double)r.notDeliveredAccepted.Value/r.accepted.Value;
        r.unfulfilledDemandFraction=final.PotentialDemand==0?null:(double)(final.PotentialDemand-final.Delivered)/final.PotentialDemand;
        r.queue=observation.Queue.ToArray();r.chefs=observation.Chefs;r.stations=observation.Stations;r.zoneViolation=observation.ZoneViolation;
        r.finalStateHash=DataJson.Hash(final.ToCanonicalString());r.eventHash=DataJson.Hash(DataJson.Write(final.Events));
        if(r.zoneViolation)throw new InvalidOperationException("Chef crossed a zone boundary.");
        if(final.Money!=r.initialMoney-final.PurchaseCost+final.Revenue-final.FixedCosts-final.Fines)throw new InvalidOperationException("Money ledger does not reconcile.");
    }
}
