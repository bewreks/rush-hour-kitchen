using System;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Orders.Contracts;
namespace RHK.UI
{
 public sealed partial class GamePanel
 {
  private string DemandBiasText(DemandBias bias)=>localization.Text(bias==DemandBias.Hot?"text.7905e37165b5":bias==DemandBias.Cold?"text.221907617b5b":"text.2e90a89994e3");
  private string DemandAnnouncement(GameSnapshot state)
  {
   var d=state.DemandOutlook;if(d==null)return state.Campaign?.Condition??"";
   if(state.Shift.Phase==ShiftPhase.Preparation)return (state.Campaign?.Condition??"")+" · "+localization.Text("text.37b656156aca",(d.NextBurstTick??0)/600,(d.NextBurstTick??0)/10%60,d.LastArrivalTick/600,d.LastArrivalTick/10%60);
   if(d.IsWarning)return localization.Text("text.d299f3e35c43",(d.NextBurstTick.Value-d.Tick+9)/10,DemandBiasText(d.NextBias));
   if(d.IsFinishing)return localization.Text("text.c5c2c72a73c6");
   return d.IsBurst?localization.Text("text.720a85506e66",DemandBiasText(d.Bias)):localization.Text("text.a0f4fb963c01");
  }
  private string OrderWaitingText(OrderSnapshot order)
  {
   switch(order.WaitReason)
   {
    case OrderWaitReason.Working:return localization.Text("text.47375978f98a");
    case OrderWaitReason.Transport:return localization.Text("text.4a7facdb2ddf");
    case OrderWaitReason.Station:return localization.Text("text.3e9496d72b4f");
    case OrderWaitReason.Chef:return localization.Text("text.3e934ce0477a");
    case OrderWaitReason.Unavailable:return localization.Text("text.ea97e63e3825");
    case OrderWaitReason.Deadline:return localization.Text("text.69fec840ac5e");
    default:return localization.Text("text.93d8aae664e5");
   }
  }
  private string StopListStatus(GameSnapshot state)
  {
   var text=localization.Text("text.5ca3110a7874",string.Join(" · ",state.DraftMenu.Select(id=>(state.Recipes.FirstOrDefault(r=>r.Id==id)?.Name??id)+": "+localization.Text(state.Shift.ClosedRecipes.Contains(id)?"text.70099fd4677a":"text.ec1c3400654c"))));
   if(state.Recipes.Any(r=>state.DraftMenu.Contains(r.Id)&&r.Id=="burger"))text+=" · "+localization.Text("text.27c47e276c2e",state.Shift.Stock.Where(s=>s.IngredientId=="meat").Sum(s=>s.Available),state.Shift.Stock.Where(s=>s.IngredientId=="meat").Sum(s=>s.Reserved));
   if(state.Shift.Missed>0)text+=" · "+localization.Text("text.2a9de0b7de71",state.Shift.StopListDeclined,state.Shift.OtherMissed);
   return text;
  }
 }
}
