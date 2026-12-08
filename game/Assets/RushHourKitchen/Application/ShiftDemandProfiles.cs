using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Orders.Contracts;
using RHK.Application.Contracts;
namespace RHK.Application
{
 /// <summary>Single versioned source for generation, forecast and public warnings. Ticks are100ms.</summary>
 public static class ShiftDemandProfiles
 {
  public const string Version="campaign-eight-shifts-v7";
  public static int CloseTick(int shift)=>shift==1?1800:shift==8?3000:2400;
  public static SimulationRules Rules(int shift)=>new SimulationRules(closeTick:CloseTick(shift),acceptUntilTick:shift==1?1400:shift==8?2700:2100,finishAcceptedAfterClose:true);
  public const int WarningLeadTicks=250;
  public const int MeatLimitShift5=3;
  private static readonly int[] Boundaries={0,400,800,1100,1500,1700,2400};
  private static readonly int[][] Counts={Array.Empty<int>(),new[]{2,5,1,4,2,0},new[]{2,4,1,6,3,0},new[]{2,5,1,6,3,0},new[]{2,5,2,6,3,0},new[]{2,6,2,7,3,0}};
  public static IReadOnlyList<DemandPhase> Phases(int shift)
  {
   if(shift<1||shift>RHK.Campaign.Contracts.ShiftDefinition.Count)throw new ArgumentOutOfRangeException(nameof(shift));
   if(shift==1)return Array.AsReadOnly(new[]{new DemandPhase(0,100,0),new DemandPhase(100,500,5,true),new DemandPhase(500,800,0),new DemandPhase(800,1400,5,true),new DemandPhase(1400,1800,0)});
   if(shift==7)return Array.AsReadOnly(new[]{new DemandPhase(0,300,2),new DemandPhase(300,900,6,true,DemandBias.Cold),
    new DemandPhase(900,1200,2),new DemandPhase(1200,1800,6,true,DemandBias.Cold),new DemandPhase(1800,2100,4),new DemandPhase(2100,2400,0)});
   if(shift==8)return Array.AsReadOnly(new[]{new DemandPhase(0,300,2),new DemandPhase(300,1000,6,true,DemandBias.Hot),
    new DemandPhase(1000,1300,2),new DemandPhase(1300,2100,7,true,DemandBias.Cold),new DemandPhase(2100,2700,5),new DemandPhase(2700,3000,0)});
   return Array.AsReadOnly(Counts[shift-1].Select((count,i)=>new DemandPhase(Boundaries[i],Boundaries[i+1],count,i==1||i==3||i==4,
      shift==2||shift==3?DemandBias.Hot:shift==5?DemandBias.Cold:shift==6&&i==1?DemandBias.Hot:shift==6&&i==3?DemandBias.Cold:DemandBias.Balanced)).ToArray());
  }
  public static DemandOutlook Outlook(int shift,int tick)
  {
   var phases=Phases(shift);var current=phases.LastOrDefault(p=>p.FromTick<=tick)??phases[0];var next=phases.Where((p,i)=>p.IsBurst&&(i==0||!phases[i-1].IsBurst)&&p.FromTick>tick).FirstOrDefault();
   int lead=shift==1?150:WarningLeadTicks;
   return new DemandOutlook(current.FromTick,current.UntilTick,current.IsBurst,current.FromTick>=phases.Last(p=>p.Count>0).UntilTick,current.Bias,next?.FromTick,next?.Bias??DemandBias.Balanced,lead,tick,phases.Last(p=>p.Count>0).UntilTick);
  }
 }
}
