using RHK.Orders.Contracts;
namespace RHK.Application.Contracts
{
 public sealed class DemandOutlook
 {
  public int FromTick {get;}public int UntilTick {get;}public bool IsBurst {get;}public bool IsFinishing {get;}
  public DemandBias Bias {get;}public int? NextBurstTick {get;}public DemandBias NextBias {get;}
  public int LastArrivalTick {get;}public int WarningLeadTicks {get;}public int Tick {get;}
  public bool IsWarning=>NextBurstTick.HasValue&&NextBurstTick.Value-Tick<=WarningLeadTicks;
  public DemandOutlook(int from,int until,bool burst,bool finishing,DemandBias bias,int? next,DemandBias nextBias,int lead,int tick,int lastArrivalTick)
  {LastArrivalTick=lastArrivalTick;FromTick=from;UntilTick=until;IsBurst=burst;IsFinishing=finishing;Bias=bias;NextBurstTick=next;NextBias=nextBias;WarningLeadTicks=lead;Tick=tick;}
 }
}
