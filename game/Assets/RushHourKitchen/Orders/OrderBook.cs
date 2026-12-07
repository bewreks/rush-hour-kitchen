using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Orders.Contracts;

namespace RHK.Orders
{
    public sealed class OrderRecord
    {
        public string AssignedChefId { get; internal set; }
        public int StartedTick { get; internal set; }=-1;
        public int Paid { get; internal set; }
        public long Id { get; }
        public RecipeDefinition Recipe { get; }
        public string ZoneId { get; }
        public string ServingTargetId {get;}
        public GuestPreference Preference {get;}
        public int ArrivalTick { get; }
        public int DeadlineTick { get; }
        public int CompletedTick { get; internal set; }=-1;
        public int Stage { get; internal set; }=-1;
        public OrderStatus Status { get; internal set; }
        public ProductLocation ProductLocation { get; internal set; }=ProductLocation.ReservedRaw;
        public string BufferStationId { get; internal set; }
        public string CarrierChefId { get; internal set; }
        public long OwnerTaskId { get; internal set; }
        internal OrderRecord(DemandRequest demand,RecipeDefinition recipe,string zone,int patience)
        { Id=demand.Id;ServingTargetId=demand.ServingTargetId;Preference=demand.Preference;Recipe=recipe;ZoneId=zone;ArrivalTick=demand.AtTick;DeadlineTick=checked(demand.AtTick+patience); }
    }
    public sealed class OrderBook
    {
        private readonly SortedDictionary<long,OrderRecord> orders=new SortedDictionary<long,OrderRecord>();
        public IReadOnlyList<OrderRecord> All=>Array.AsReadOnly(orders.Values.ToArray());
        public long PriorityOrderId { get; private set; }
        public OrderRecord Find(long id)=>orders.TryGetValue(id,out var order)?order:null;
        public bool Accept(DemandRequest demand,RecipeDefinition recipe,string zone,int patience)
        { if(orders.ContainsKey(demand.Id))return false;var order=new OrderRecord(demand,recipe,zone,patience);orders.Add(order.Id,order);return true; }
        public bool TogglePriority(long id)
        { var order=Find(id);if(order==null||order.Status!=OrderStatus.Active)return false;PriorityOrderId=PriorityOrderId==id?0:id;return true; }
        public bool AssignWholeOrder(long id,string chef)
        {var o=Find(id);if(o==null||o.Status!=OrderStatus.Active||o.StartedTick>=0)return false;o.AssignedChefId=chef;return true;}
        public bool TryClaim(long id,long task,int tick=-1)
        { var order=Find(id);if(order==null||order.Status!=OrderStatus.Active||order.OwnerTaskId!=0||task<=0)return false;order.OwnerTaskId=task;if(order.StartedTick<0&&tick>=0)order.StartedTick=tick;return true; }
        public bool ReleaseClaim(long id,long task)
        { var o=Find(id);if(o==null||task==0||o.OwnerTaskId!=task)return false;o.OwnerTaskId=0;return true; }
        public bool Collect(long id,long task,string chef)
        { var o=Find(id);if(o==null||o.Status!=OrderStatus.Active||o.OwnerTaskId!=task||o.ProductLocation!=ProductLocation.Buffer)return false;o.ProductLocation=ProductLocation.Carried;o.CarrierChefId=chef;o.BufferStationId=null;return true; }
        public bool BeginOperation(long id,long task)
        {var o=Find(id);if(o==null||o.Status!=OrderStatus.Active||o.OwnerTaskId!=task)return false;if(o.Stage>=0)o.ProductLocation=ProductLocation.Processing;return true;}
        public bool CompletePickup(long id,long task,string station)
        {var o=Find(id);if(o==null||o.Status!=OrderStatus.Active||o.OwnerTaskId!=task||o.Stage!=-1)return false;o.Stage=0;Buffer(o,station);return true;}
        public bool CompleteWork(long id,long task,string station)
        {var o=Find(id);if(o==null||o.Status!=OrderStatus.Active||o.OwnerTaskId!=task||o.Stage<0||o.Stage>=o.Recipe.Steps.Count)return false;o.Stage++;Buffer(o,station);return true;}
        private static void Buffer(OrderRecord o,string station) {o.ProductLocation=ProductLocation.Buffer;o.BufferStationId=station;o.CarrierChefId=null;o.OwnerTaskId=0;}
        public bool Deliver(long id,long task,int tick,int payment=0)
        {
            var o=Find(id);if(o==null||o.Status!=OrderStatus.Active||o.OwnerTaskId!=task||o.Stage!=o.Recipe.Steps.Count)return false;
            o.Status=OrderStatus.Delivered;o.Paid=payment;o.CompletedTick=tick;o.ProductLocation=ProductLocation.Served;o.OwnerTaskId=0;o.CarrierChefId=null;o.BufferStationId=null;if(PriorityOrderId==id)PriorityOrderId=0;return true;
        }
        public bool Lose(long id,int tick)
        {var o=Find(id);if(o==null||o.Status!=OrderStatus.Active)return false;o.Status=OrderStatus.Lost;o.CompletedTick=tick;if(PriorityOrderId==id)PriorityOrderId=0;return true;}
        public bool Discard(long id,long task=0)
        {var o=Find(id);if(o==null||(task!=0&&o.OwnerTaskId!=task))return false;o.ProductLocation=ProductLocation.Discarded;o.CarrierChefId=null;o.BufferStationId=null;o.OwnerTaskId=0;return true;}
    }
}
