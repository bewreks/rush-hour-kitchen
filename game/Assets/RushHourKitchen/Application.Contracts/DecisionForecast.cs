using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Kitchen.Contracts;
namespace RHK.Application.Contracts
{
 public sealed class OrderAssignmentEstimate
 {
  public string ChefId {get;} public int? FinishTick {get;} public int? Payment {get;} public FailureCode Failure {get;} public string Reason {get;}
  public OrderAssignmentEstimate(string chef,int? finish,int? payment,FailureCode failure,string reason=null){ChefId=chef;FinishTick=finish;Payment=payment;Failure=failure;Reason=reason;}
 }
 public interface IOrderAssignmentPreview {IReadOnlyList<OrderAssignmentEstimate> PreviewAssignment(long orderId);}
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
 public sealed class RecipeAdmissionEstimate
 {
  public string RecipeId {get;} public int Accepted {get;} public int AvailablePortions {get;} public string ChefId {get;}
  public int? FinishTick {get;} public int? Payment {get;} public int Price {get;} public int SampleTick {get;} public string Reason {get;}
  public RecipeAdmissionEstimate(string recipe,int accepted,int portions,string chef,int? finish,int? payment,int price,int tick,string reason=null)
  {RecipeId=recipe;Accepted=accepted;AvailablePortions=portions;ChefId=chef;FinishTick=finish;Payment=payment;Price=price;SampleTick=tick;Reason=reason;}
 }
 public sealed class DecisionForecast
 {
  public const string Version="manual-queue-events-v1";
  public IReadOnlyList<RecipeAdmissionEstimate> Admissions {get;}
  public int Tick {get;} public int EventsProcessed {get;} public IReadOnlyList<OrderDecisionEstimate> Orders {get;} public IReadOnlyList<StationWorkload> Workloads {get;}
  public DecisionForecast(int tick,IEnumerable<OrderDecisionEstimate> orders,IEnumerable<StationWorkload> loads,int eventsProcessed=0,IEnumerable<RecipeAdmissionEstimate> admissions=null){Admissions=Array.AsReadOnly((admissions??Array.Empty<RecipeAdmissionEstimate>()).ToArray());Tick=tick;Orders=Array.AsReadOnly(orders.ToArray());Workloads=Array.AsReadOnly(loads.ToArray());EventsProcessed=eventsProcessed;}
 }
 public enum DecisionLessonStep { Priority, PriorityApplied, StopAdmission, WatchingQueue, ReopenAdmission, Complete, PriorityInFlight,ManualAssign,ManualAssigned,PaymentRisk,PaymentDelivered,WaveWarning,AdmissionStopped,ReopenReady,AdmissionHint }
 public sealed class DecisionLessonView
 {
  public DecisionLessonStep Step {get;} public long OrderId {get;} public string RecipeId {get;} public int Declined {get;} public int QueueBefore {get;} public int QueueNow {get;} public int? BeforeSlack {get;} public int? AfterSlack {get;}
  public DecisionLessonView(DecisionLessonStep step,long orderId=0,string recipeId=null,int declined=0,int queueBefore=0,int queueNow=0,int? beforeSlack=null,int? afterSlack=null){Step=step;OrderId=orderId;RecipeId=recipeId;Declined=declined;QueueBefore=queueBefore;QueueNow=queueNow;BeforeSlack=beforeSlack;AfterSlack=afterSlack;}
 }
}
