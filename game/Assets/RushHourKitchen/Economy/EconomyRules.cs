using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using RHK.Economy.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;

namespace RHK.Economy
{
    public static class EconomyRules
    {
        public static IReadOnlyDictionary<string,int> Prices { get; }=new ReadOnlyDictionary<string,int>(new Dictionary<string,int>(StringComparer.Ordinal) {
            ["vegetables"]=3,["greens"]=2,["bun"]=2,["meat"]=5,["broth"]=4,["cheese"]=4 });
        public static int UpgradePrice(UpgradeFlags upgrade)
        { switch(upgrade){case UpgradeFlags.None:return 0;case UpgradeFlags.SharpKnife:return 60;case UpgradeFlags.PowerfulBurner:return 80;case UpgradeFlags.Assembly:return 60;case UpgradeFlags.Training:return 75;default:throw new ArgumentException("Choose at most one upgrade.");} }
        public static int PurchasePrice(IEnumerable<StockItem> items)=>items.Aggregate(0,(sum,i)=>checked(sum+checked(Prices[i.IngredientId]*i.Quantity)));
        public static ResourceQuote Quote(int money,UpgradeFlags upgrade,IEnumerable<RecipeDefinition> menu,IEnumerable<StockItem> eligibleStock,string zoneId)
        {
            return QuoteDistributed(money,upgrade,menu.Select(r=>new ResourceAllocationChoice(r,new[]{zoneId})),eligibleStock);
        }
        public static ResourceQuote QuoteDistributed(int money,UpgradeFlags upgrade,IEnumerable<ResourceAllocationChoice> eligibleChoices,IEnumerable<StockItem> eligibleStock)
        {
            var choices=eligibleChoices.OrderBy(c=>c.Recipe.Id,StringComparer.Ordinal).ToArray();
            if(choices.Length!=3||choices.Select(c=>c.Recipe.Id).Distinct().Count()!=3)throw new ArgumentException("Three distinct recipe choices required.");
            var available=eligibleStock.GroupBy(i=>(i.ZoneId,i.IngredientId)).ToDictionary(g=>g.Key,g=>g.Aggregate(0,(n,i)=>checked(n+i.Quantity)));
            int Available(string zone,string ingredient)=>available.TryGetValue((zone,ingredient),out var n)?n:0;
            StockItem[] best=null;int minimum=int.MaxValue,forecast=int.MaxValue;
            void Visit(int index,List<StockItem> bundle)
            {
                if(index==choices.Length)
                {
                    var required=bundle.GroupBy(i=>(i.ZoneId,i.IngredientId)).Select(g=>new StockItem(g.Key.ZoneId,g.Key.IngredientId,g.Sum(i=>i.Quantity))).OrderBy(i=>i.ZoneId,StringComparer.Ordinal).ThenBy(i=>i.IngredientId,StringComparer.Ordinal).ToArray();
                    var missing=required.Select(i=>new StockItem(i.ZoneId,i.IngredientId,Math.Max(0,i.Quantity-Available(i.ZoneId,i.IngredientId)))).ToArray();
                    int cost=PurchasePrice(missing);
                    if(cost<minimum){minimum=cost;best=missing;}
                    int four=PurchasePrice(required.Select(i=>new StockItem(i.ZoneId,i.IngredientId,Math.Max(0,checked(i.Quantity*4)-Available(i.ZoneId,i.IngredientId)))));
                    forecast=Math.Min(forecast,four);return;
                }
                foreach(var zone in choices[index].ZoneIds)
                {var next=new List<StockItem>(bundle);next.AddRange(choices[index].Recipe.Ingredients.Select(i=>new StockItem(zone,i.IngredientId,i.Quantity)));Visit(index+1,next);}
            }
            Visit(0,new List<StockItem>());
            return new ResourceQuote(minimum,forecast,checked(money-UpgradePrice(upgrade)),best);
        }
    }
    public sealed class WalletLedger
    {
        private readonly HashSet<string> receipts=new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string,int> purchases=new Dictionary<string,int>(StringComparer.Ordinal);
        public int Money { get; private set; }
        public int Revenue { get; private set; }
        public int PurchaseCost { get; private set; }
        public int FixedCosts { get; private set; }
        public int Fines { get; private set; }
        public WalletLedger(int initialMoney) { Money=initialMoney; }
        public bool Buy(string receipt,int price)
        { if(string.IsNullOrWhiteSpace(receipt)||price<0||receipts.Contains("purchase:"+receipt)||price>0&&Money<price)return false;int next=checked(PurchaseCost+price);receipts.Add("purchase:"+receipt);purchases.Add(receipt,price);Money-=price;PurchaseCost=next;return true; }
        public bool Refund(string receipt,int price)
        { if(!purchases.TryGetValue(receipt,out var original)||original!=price)return false;int next=checked(Money+original);purchases.Remove(receipt);Money=next;PurchaseCost-=original;return true; }
        public bool Deliver(long order,int price)
        { if(order<=0||receipts.Contains("order:"+order))return false;int money=checked(Money+price),revenue=checked(Revenue+Math.Max(0,price)),fines=checked((int)(Fines+Math.Max(0L,-(long)price)));receipts.Add("order:"+order);Money=money;Revenue=revenue;Fines=fines;return true; }
        public bool Lose(long order)
        { if(order<=0||receipts.Contains("order:"+order))return false;int money=checked(Money-2),fines=checked(Fines+2);receipts.Add("order:"+order);Money=money;Fines=fines;return true; }
        public bool Close() { if(receipts.Contains("fixed"))return false;int next=checked(Money-50);receipts.Add("fixed");Money=next;FixedCosts=50;return true; }
    }
}
