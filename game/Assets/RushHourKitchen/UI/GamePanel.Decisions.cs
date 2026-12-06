using System;
using System.Linq;
using UnityEngine.UIElements;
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
  void UpdateOrderEstimate(UnityEngine.UIElements.VisualElement row,OrderSnapshot order,GameSnapshot state)
  {
   var label=row.Q<UnityEngine.UIElements.Label>("order-slack");var estimate=state.Decisions?.Orders.FirstOrDefault(e=>e.OrderId==order.Id);label.style.display=estimate==null?UnityEngine.UIElements.DisplayStyle.None:UnityEngine.UIElements.DisplayStyle.Flex;
   row.Q<UnityEngine.UIElements.Button>().tooltip="Выбрать заказ, затем нажать повара. Начатый заказ переназначить нельзя.";if(estimate==null)return;
   label.EnableInClassList("slack-risk",estimate.Risk==DecisionRisk.AtRisk||estimate.Risk==DecisionRisk.Impossible||estimate.Risk==DecisionRisk.Unavailable);label.EnableInClassList("slack-tight",estimate.Risk==DecisionRisk.Tight);
   label.text=estimate.Risk==DecisionRisk.Impossible?localization.Text("text.865cff4184cd"):estimate.Risk==DecisionRisk.Unavailable?localization.Text("text.bda050585a00"):!estimate.SlackTicks.HasValue?localization.Text("text.0fd13c627925"):localization.Text("text.50ba351f0e04",estimate.SlackTicks>=0?"+":"−",(Math.Abs(estimate.SlackTicks.Value)+(estimate.SlackTicks<0?9:0))/10);
   label.tooltip=order.AssignedChefId==null?"Назначьте повара, чтобы получить прогноз выдачи. Минимум не включает ожидание команды.":estimate.Risk==DecisionRisk.Impossible?localization.Text("text.52bffca90364",(estimate.MinimumRemainingTicks.Value+9)/10):estimate.Risk==DecisionRisk.Unavailable?localization.Text("text.ad2f1b5a3a2c"):localization.Text("text.f8ff944813a2",Math.Max(0,(estimate.EstimatedFinishTick??state.Shift.Tick)-state.Shift.Tick)/10f,(estimate.SlackTicks??0)/10f);
  }
  void RenderDecisionForecast(GameSnapshot state)
  {
   var legend=screen.Q<UnityEngine.UIElements.Label>("order-forecast-legend");if(legend==null){legend=new UnityEngine.UIElements.Label{name="order-forecast-legend"};legend.AddToClassList("decision-legend");var list=screen.Q("order-list");list.parent.Insert(list.parent.IndexOf(list),legend);}
   legend.text=localization.Text("text.968bd8df14fa");legend.style.display=state.Decisions==null?UnityEngine.UIElements.DisplayStyle.None:UnityEngine.UIElements.DisplayStyle.Flex;
   var line=screen.Q<UnityEngine.UIElements.Label>("station-workloads");if(line==null){line=new UnityEngine.UIElements.Label{name="station-workloads"};line.AddToClassList("decision-loads");var stop=screen.Q("stop-list");stop.parent.Insert(stop.parent.IndexOf(stop),line);}
   line.style.display=state.Decisions==null?UnityEngine.UIElements.DisplayStyle.None:UnityEngine.UIElements.DisplayStyle.Flex;if(state.Decisions==null)return;
   var loads=state.Decisions.Workloads.Where(w=>w.WorkTicks>0).ToArray();
   line.text=loads.Length==0?localization.Text(state.Decisions.Orders.Count==0?"text.e5a536e11347":"text.32f165898be9"):localization.Text("text.15d351b662b5",string.Join(" · ",loads.Select(w=>localization.Text("text.1d67d300b1b6",StationName(w.Kind),w.Stations>1?"×"+w.Stations:"",(w.MinimumDrainTicks+9)/10))));
   line.tooltip=string.Join("\n",loads.Select(w=>localization.Text("text.b2be77779d74",StationName(w.Kind)+" ["+w.ZoneId+"]",w.Stations,w.CompatibleChefs,w.PendingOperations,(w.WorkTicks+9)/10)));
  }
 }
}
