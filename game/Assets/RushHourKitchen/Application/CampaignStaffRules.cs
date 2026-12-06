using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Campaign.Contracts;
namespace RHK.Application
{
 public static class CampaignStaffRules
 {
  public static bool Fixed(int shift)=>shift==1;
  public static bool Starter(string id)=>id=="anya"||id=="timur";
  public static bool ValidFirst(IEnumerable<string> ids)=>ids.OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(new[]{"anya","timur"});
  public static void NormalizeFirst(PlanSave plan)
  {
   var slots=plan.ConfirmedCrew;var crew=new[]{CampaignSaveCopy.Clone(slots[0]),CampaignSaveCopy.Clone(slots[1])};crew[0].ChefId="anya";crew[1].ChefId="timur";plan.Crew=crew;plan.ConfirmedCrew=crew.Select(CampaignSaveCopy.Clone).ToArray();
  }
 }
}
