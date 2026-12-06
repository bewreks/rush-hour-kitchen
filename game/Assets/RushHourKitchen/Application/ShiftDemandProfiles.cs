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
  public const string Version="campaign-training-v2";
  public const int WarningLeadTicks=250;
  public const int MeatLimitShift5=3;
  private static readonly int[] Boundaries={0,400,800,1100,1500,1700,2400};
  private static readonly int[][] Counts={Array.Empty<int>(),new[]{2,5,1,4,2,0},new[]{2,4,1,6,3,0},new[]{2,5,1,6,3,0},new[]{2,5,2,6,3,0},new[]{2,6,2,7,3,0}};
  public static IReadOnlyList<DemandPhase> Phases(int shift)
  {
   if(shift<1||shift>6)throw new ArgumentOutOfRangeException(nameof(shift));
   if(shift==1)return Array.AsReadOnly(new[]{new DemandPhase(0,100,0),new DemandPhase(100,300,5,true),new DemandPhase(300,900,0),new DemandPhase(900,1020,4,true),new DemandPhase(1020,1600,0),new DemandPhase(1600,1700,1),new DemandPhase(1700,2400,0)});
   return Array.AsReadOnly(Counts[shift-1].Select((count,i)=>new DemandPhase(Boundaries[i],Boundaries[i+1],count,i==1||i==3||i==4,
      shift==3?DemandBias.Hot:shift==5?DemandBias.Cold:shift==6&&i==1?DemandBias.Hot:shift==6&&i==3?DemandBias.Cold:DemandBias.Balanced)).ToArray());
  }
  public static DemandOutlook Outlook(int shift,int tick)
  {
   var phases=Phases(shift);var current=phases.LastOrDefault(p=>p.FromTick<=tick)??phases[0];var next=phases.Where((p,i)=>p.IsBurst&&(i==0||!phases[i-1].IsBurst)&&p.FromTick>tick).FirstOrDefault();
   int lead=shift==1?150:WarningLeadTicks;
   return new DemandOutlook(current.FromTick,current.UntilTick,current.IsBurst,current.FromTick>=phases.Last(p=>p.Count>0).UntilTick,current.Bias,next?.FromTick,next?.Bias??DemandBias.Balanced,lead,tick,phases.Last(p=>p.Count>0).UntilTick);
  }
 }
}
