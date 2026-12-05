using System;
namespace RHK.Orders.Contracts
{
 public enum DemandBias { Balanced,Hot,Cold }
 public sealed class DemandPhase
 {
  public int FromTick {get;} public int UntilTick {get;} public int Count {get;}
  public bool IsBurst {get;} public DemandBias Bias {get;}
  public DemandPhase(int from,int until,int count,bool burst=false,DemandBias bias=DemandBias.Balanced)
  {if(from<0||until<=from||count<0||count>until-from)throw new ArgumentException("Invalid demand phase");FromTick=from;UntilTick=until;Count=count;IsBurst=burst;Bias=bias;}
 }
}
