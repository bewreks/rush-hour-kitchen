using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Orders.Contracts;
namespace RHK.Application
{
 public static class FirstShiftDemand
 {
  public const string Version="first-shift-three-minutes-v4";
  public static IReadOnlyList<DemandRequest> Generate(IEnumerable<string> menu)
  {
   if(!menu.OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(new[]{"burger","salad","soup"}))return null;
   int[] ticks={100,180,260,380,400,800,900,1050,1150,1350};string[] dishes={"burger","burger","burger","salad","soup","soup","soup","soup","salad","soup"};
   return Array.AsReadOnly(ticks.Select((tick,i)=>new DemandRequest(i+1,tick,dishes[i],"serving-hatch")).ToArray());
  }
 }
}
