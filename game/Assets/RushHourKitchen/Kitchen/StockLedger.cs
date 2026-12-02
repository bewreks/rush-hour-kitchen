using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Kitchen.Contracts;

namespace RHK.Kitchen
{
    public sealed class StockLedger
    {
        private readonly Dictionary<(string zone,string ingredient),int> available = new Dictionary<(string,string),int>();
        private readonly Dictionary<(string zone,string ingredient),int> consumed = new Dictionary<(string,string),int>();
        private readonly Dictionary<long,StockItem[]> reserved = new Dictionary<long,StockItem[]>();
        public StockLedger(IEnumerable<StockItem> stock) { Add(stock); }
        private static StockItem[] Aggregate(IEnumerable<StockItem> stock) => stock.GroupBy(i => (i.ZoneId,i.IngredientId)).Select(g => new StockItem(g.Key.ZoneId,g.Key.IngredientId,g.Aggregate(0,(n,i)=>checked(n+i.Quantity)))).ToArray();
        public int Available(string zone,string ingredient) => available.TryGetValue((zone,ingredient),out var n) ? n : 0;
        public int Consumed(string zone,string ingredient) => consumed.TryGetValue((zone,ingredient),out var n) ? n : 0;
        public int Reserved(long orderId,string ingredient) => reserved.TryGetValue(orderId,out var items) ? items.Where(i=>i.IngredientId==ingredient).Sum(i=>i.Quantity) : 0;
        public void Add(IEnumerable<StockItem> stock)
        {
            var items=Aggregate(stock ?? throw new ArgumentNullException(nameof(stock)));
            foreach(var item in items) checked { _ = Available(item.ZoneId,item.IngredientId)+item.Quantity; }
            foreach(var item in items) available[(item.ZoneId,item.IngredientId)] = Available(item.ZoneId,item.IngredientId)+item.Quantity;
        }
        public bool Remove(IEnumerable<StockItem> stock)
        {
            var items=Aggregate(stock);
            if(items.Any(i=>Available(i.ZoneId,i.IngredientId)<i.Quantity)) return false;
            foreach(var item in items) available[(item.ZoneId,item.IngredientId)]=Available(item.ZoneId,item.IngredientId)-item.Quantity;
            return true;
        }
        public bool TryReserve(long orderId,IEnumerable<StockItem> requirements)
        {
            if(orderId<=0 || reserved.ContainsKey(orderId)) return false;
            var items=Aggregate(requirements);
            if(items.Length==0 || items.All(i=>i.Quantity==0) || items.Any(i=>Available(i.ZoneId,i.IngredientId)<i.Quantity)) return false;
            foreach(var item in items) available[(item.ZoneId,item.IngredientId)]=Available(item.ZoneId,item.IngredientId)-item.Quantity;
            reserved.Add(orderId,items); return true;
        }
        public bool Release(long orderId)
        {
            if(!reserved.TryGetValue(orderId,out var items)) return false;
            Add(items); reserved.Remove(orderId); return true;
        }
        public bool Consume(long orderId)
        {
            if(!reserved.TryGetValue(orderId,out var items)) return false;
            foreach(var item in items) checked { _ = Consumed(item.ZoneId,item.IngredientId)+item.Quantity; }
            foreach(var item in items) consumed[(item.ZoneId,item.IngredientId)] = Consumed(item.ZoneId,item.IngredientId)+item.Quantity;
            reserved.Remove(orderId); return true;
        }
        public IReadOnlyList<StockBalance> Snapshot()
        {
            var keys=available.Keys.Concat(consumed.Keys).Concat(reserved.Values.SelectMany(i=>i).Select(i=>(i.ZoneId,i.IngredientId))).Distinct().OrderBy(k=>k.Item1,StringComparer.Ordinal).ThenBy(k=>k.Item2,StringComparer.Ordinal);
            return Array.AsReadOnly(keys.Select(k=>new StockBalance(k.Item1,k.Item2,Available(k.Item1,k.Item2),reserved.Values.SelectMany(i=>i).Where(i=>i.ZoneId==k.Item1&&i.IngredientId==k.Item2).Sum(i=>i.Quantity),Consumed(k.Item1,k.Item2))).ToArray());
        }
    }
    public sealed class StationReservations
    {
        private readonly Dictionary<string,long> owners=new Dictionary<string,long>(StringComparer.Ordinal);
        public long Owner(string stationId)=>owners.TryGetValue(stationId,out var id)?id:0;
        public bool TryClaim(string stationId,long taskId) { if(taskId<=0||owners.ContainsKey(stationId))return false; owners.Add(stationId,taskId);return true; }
        public bool Release(string stationId,long taskId) { if(Owner(stationId)!=taskId||taskId==0)return false;owners.Remove(stationId);return true; }
    }
}
