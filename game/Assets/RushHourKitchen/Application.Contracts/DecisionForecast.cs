using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Kitchen.Contracts;
namespace RHK.Application.Contracts
{
 public enum DecisionRisk { Comfortable, Tight, AtRisk, Impossible, Unavailable }
 public sealed class OrderDecisionEstimate
 {
  public long OrderId {get;} public int? MinimumRemainingTicks {get;} public int? EstimatedFinishTick {get;} public int? SlackTicks {get;} public DecisionRisk Risk {get;}
  public OrderDecisionEstimate(long id,int? minimum,int? finish,int? slack,DecisionRisk risk){OrderId=id;MinimumRemainingTicks=minimum;EstimatedFinishTick=finish;SlackTicks=slack;Risk=risk;}
 }
 public sealed class StationWorkload
 {
  public string ZoneId {get;} public StationKind Kind {get;} public int Stations {get;} public int CompatibleChefs {get;} public int PendingOperations {get;} public int WorkTicks {get;} public int MinimumDrainTicks {get;}
  public StationWorkload(string zone,StationKind kind,int stations,int chefs,int jobs,int work){ZoneId=zone;Kind=kind;Stations=stations;CompatibleChefs=chefs;PendingOperations=jobs;WorkTicks=work;int capacity=Math.Min(stations,chefs);MinimumDrainTicks=capacity==0?0:(work+capacity-1)/capacity;}
 }
 public sealed class DecisionForecast
 {
  public const string Version="current-queue-events-v1";
  public int Tick {get;} public int EventsProcessed {get;} public IReadOnlyList<OrderDecisionEstimate> Orders {get;} public IReadOnlyList<StationWorkload> Workloads {get;}
  public DecisionForecast(int tick,IEnumerable<OrderDecisionEstimate> orders,IEnumerable<StationWorkload> loads,int eventsProcessed=0){Tick=tick;Orders=Array.AsReadOnly(orders.ToArray());Workloads=Array.AsReadOnly(loads.ToArray());EventsProcessed=eventsProcessed;}
 }
 public sealed class DecisionLessonView
 {
  public int SoupWorkTicks {get;} public int BurgerWorkTicks {get;} public int SoupDeadlineTicks=>250;public int BurgerDeadlineTicks=>270;public int BurgerTailTicks=>60;
  public int DefaultServed {get;} public int PriorityServed {get;} public int ExistingWorkTicks=>SoupWorkTicks+BurgerWorkTicks;public int OpenWorkTicks=>ExistingWorkTicks+SoupWorkTicks;public int FutureSoupPrice {get;}
  public DecisionLessonView(int soup,int burger,int defaultServed,int priorityServed,int price){SoupWorkTicks=soup;BurgerWorkTicks=burger;DefaultServed=defaultServed;PriorityServed=priorityServed;FutureSoupPrice=price;}
 }
}
