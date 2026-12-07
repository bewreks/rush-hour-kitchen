using System;
using System.Collections.Generic;
using System.Linq;

namespace RHK.Application.Contracts
{
    /// <summary>Mutually exclusive reasons per active-order interval [T-1,T]. Units are order-ticks.</summary>
    public sealed class OrderDelaySnapshot
    {
        public long OrderId { get; }
        public long WaitingStationTicks { get; }
        public long WaitingChefTicks { get; }
        public long TransportTicks { get; }
        public long WorkingTicks { get; }
        public long TotalTicks=>WaitingStationTicks+WaitingChefTicks+TransportTicks+WorkingTicks;
        public OrderDelaySnapshot(long order,long station,long chef,long transport,long work)
        { OrderId=order;WaitingStationTicks=station;WaitingChefTicks=chef;TransportTicks=transport;WorkingTicks=work; }
    }
    public sealed class StationUsageSnapshot
    {
        public string StationId { get; }
        public long ReservationTicks { get; }
        public long WorkTicks { get; }
        public StationUsageSnapshot(string station,long reservation,long work) {StationId=station;ReservationTicks=reservation;WorkTicks=work;}
    }
    public sealed class ShiftReport
    {
        public ShiftSnapshot Snapshot { get; }
        public int NetCashFlow=>Snapshot.Revenue-Snapshot.PurchaseCost-Snapshot.FixedCosts-Snapshot.Fines;
        public int ConsumedIngredientCost { get; }
        public IReadOnlyList<OrderDelaySnapshot> OrderDelays=>Snapshot.OrderDelays;
        public IReadOnlyList<StationUsageSnapshot> StationUsage=>Snapshot.StationUsage;
        public long MovementPersonTicks=>Snapshot.MovementPersonTicks;
        public long WorkingPersonTicks=>Snapshot.WorkingPersonTicks;
        public long DeliveredElapsedTicks=>Snapshot.Orders.Where(o=>o.Status==RHK.Orders.Contracts.OrderStatus.Delivered&&o.CompletedTick<=Snapshot.CloseTick).Sum(o=>(long)o.CompletedTick-o.ArrivalTick);
        public ShiftReport(ShiftSnapshot snapshot,int consumedIngredientCost) {Snapshot=snapshot;ConsumedIngredientCost=consumedIngredientCost;}
    }
}
